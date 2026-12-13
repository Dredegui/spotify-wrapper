using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Web;
using System.Net.Http.Json;

namespace SpotifyWrapper;

internal sealed record SpotifyPlaylist(string Name, string Uri, string? ImageUrl, int? ItemCount);
internal sealed record SpotifyPlaylistArtwork(string Name, string Uri, string? ImageUrl);

internal sealed class SpotifyPlaylistService
{
    private const string TokenEndpoint = "https://accounts.spotify.com/api/token";
    private const string ApiRoot = "https://api.spotify.com/v1/";
    private static readonly string[] Scopes =
    [
        "playlist-read-private",
        "playlist-read-collaborative",
        "user-modify-playback-state",
        "user-read-playback-state"
    ];
    private static readonly HttpClient Http = new();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly SpotifyTokenStore _tokenStore = new();
    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private TokenSet? _tokens;
    private string? _cachedArtworkContextUri;
    private SpotifyPlaylistArtwork? _cachedArtwork;
    private DateTimeOffset _cachedArtworkExpiresAtUtc;

    public void Initialize() => _tokens = _tokenStore.Load();

    public async Task<bool> IsAuthorizedAsync(CancellationToken cancellationToken)
    {
        if (_tokens is null) return false;
        try
        {
            await GetAccessTokenAsync(false, cancellationToken);
            return true;
        }
        catch (SpotifyAuthorizationRequiredException)
        {
            return false;
        }
    }

    public async Task AuthorizeAsync(CancellationToken cancellationToken)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 8000);
        try
        {
            listener.Start();
        }
        catch (SocketException exception)
        {
            throw new InvalidOperationException(
                "Could not open the Spotify sign-in callback on 127.0.0.1:8000. Close any other app using that port and try again.", exception);
        }

        var verifier = Base64UrlEncode(RandomNumberGenerator.GetBytes(64));
        var challenge = Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        var state = Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var query = new Dictionary<string, string>
        {
            ["client_id"] = SpotifyConfiguration.ClientId,
            ["response_type"] = "code",
            ["redirect_uri"] = SpotifyConfiguration.RedirectUri,
            ["scope"] = string.Join(' ', Scopes),
            ["state"] = state,
            ["code_challenge_method"] = "S256",
            ["code_challenge"] = challenge
        };
        var authorizationUrl = "https://accounts.spotify.com/authorize?" +
            string.Join("&", query.Select(pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));

        Process.Start(new ProcessStartInfo(authorizationUrl) { UseShellExecute = true });
        var authorizationCode = await WaitForAuthorizationCodeAsync(listener, state, cancellationToken);
        _tokens = await ExchangeCodeAsync(authorizationCode, verifier, cancellationToken);
        _tokenStore.Save(_tokens);
    }

    public async Task<IReadOnlyList<SpotifyPlaylist>> GetPlaylistsAsync(CancellationToken cancellationToken)
    {
        var playlists = new List<SpotifyPlaylist>();
        string? pageUrl = ApiRoot + "me/playlists?limit=50";
        while (pageUrl is not null)
        {
            using var response = await SendAuthorizedAsync(
                token => CreateRequest(HttpMethod.Get, pageUrl, token), cancellationToken);
            await EnsureSuccessAsync(response, cancellationToken);
            var page = await response.Content.ReadFromJsonAsync<PlaylistPage>(JsonOptions, cancellationToken)
                ?? throw new InvalidOperationException("Spotify returned an empty playlist response.");

            foreach (var item in page.Items ?? [])
            {
                if (string.IsNullOrWhiteSpace(item.Uri)) continue;
                playlists.Add(new SpotifyPlaylist(
                    string.IsNullOrWhiteSpace(item.Name) ? "Untitled playlist" : item.Name,
                    item.Uri,
                    item.Images?.FirstOrDefault()?.Url,
                    item.Items?.Total));
            }

            pageUrl = page.Next;
            if (pageUrl is not null) ValidateApiUrl(pageUrl);
        }

        return playlists;
    }

    public async Task<SpotifyPlaylistArtwork?> GetCurrentPlaylistArtworkAsync(CancellationToken cancellationToken)
    {
        using var playbackResponse = await SendAuthorizedAsync(
            token => CreateRequest(HttpMethod.Get, ApiRoot + "me/player", token), cancellationToken);
        if (playbackResponse.StatusCode == HttpStatusCode.NoContent)
            return null;

        await EnsureSuccessAsync(playbackResponse, cancellationToken);
        var playback = await playbackResponse.Content.ReadFromJsonAsync<PlaybackStateResponse>(JsonOptions, cancellationToken);
        var context = playback?.Context;
        if (context is null || !string.Equals(context.Type, "playlist", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(context.Uri))
            return null;

        if (string.Equals(context.Uri, _cachedArtworkContextUri, StringComparison.Ordinal) &&
            DateTimeOffset.UtcNow < _cachedArtworkExpiresAtUtc)
            return _cachedArtwork;

        var uriParts = context.Uri.Split(':');
        if (uriParts.Length != 3 || !string.Equals(uriParts[0], "spotify", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(uriParts[1], "playlist", StringComparison.OrdinalIgnoreCase))
            return null;

        var playlistId = Uri.EscapeDataString(uriParts[2]);
        using var playlistResponse = await SendAuthorizedAsync(
            token => CreateRequest(HttpMethod.Get, ApiRoot + $"playlists/{playlistId}", token), cancellationToken);
        await EnsureSuccessAsync(playlistResponse, cancellationToken);
        var playlist = await playlistResponse.Content.ReadFromJsonAsync<PlaylistArtworkResponse>(JsonOptions, cancellationToken);
        var imageUrl = playlist?.Images?.FirstOrDefault()?.Url;

        _cachedArtworkContextUri = context.Uri;
        _cachedArtwork = string.IsNullOrWhiteSpace(playlist?.Name)
            ? null
            : new SpotifyPlaylistArtwork(playlist.Name, context.Uri, imageUrl);
        // Spotify's playlist image URLs are temporary; refresh the cached URL periodically.
        _cachedArtworkExpiresAtUtc = DateTimeOffset.UtcNow.AddHours(6);
        return _cachedArtwork;
    }

    public async Task PlayPlaylistAsync(string playlistUri, CancellationToken cancellationToken)
    {
        using (var devicesResponse = await SendAuthorizedAsync(
            token => CreateRequest(HttpMethod.Get, ApiRoot + "me/player/devices", token), cancellationToken))
        {
            await EnsureSuccessAsync(devicesResponse, cancellationToken);
            var devices = await devicesResponse.Content.ReadFromJsonAsync<DeviceList>(JsonOptions, cancellationToken);
            var activeDevice = devices?.Devices?.FirstOrDefault(device => device.IsActive);
            if (activeDevice is null)
                throw new InvalidOperationException("Spotify has no active playback device. Open Spotify, choose a device, then try the playlist again.");
            if (activeDevice.IsRestricted)
                throw new InvalidOperationException("Spotify reports that the active playback device cannot be controlled through the Web API.");
        }

        using var response = await SendAuthorizedAsync(
            token =>
            {
                var request = CreateRequest(HttpMethod.Put, ApiRoot + "me/player/play", token);
                request.Content = JsonContent.Create(new { context_uri = playlistUri });
                return request;
            }, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendAuthorizedAsync(
        Func<string, HttpRequestMessage> createRequest,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var token = await GetAccessTokenAsync(attempt > 0, cancellationToken);
            using var request = createRequest(token);
            var response = await Http.SendAsync(request, cancellationToken);
            if (response.StatusCode != HttpStatusCode.Unauthorized)
                return response;
            response.Dispose();
            if (attempt == 1)
            {
                _tokens = null;
                _tokenStore.Delete();
                throw new SpotifyAuthorizationRequiredException("Spotify authorization expired. Sign in again to continue.");
            }
        }

        throw new InvalidOperationException("Spotify authorization failed. Please sign in again.");
    }

    private async Task<string> GetAccessTokenAsync(bool forceRefresh, CancellationToken cancellationToken)
    {
        await _tokenLock.WaitAsync(cancellationToken);
        try
        {
            if (_tokens is null)
                throw new SpotifyAuthorizationRequiredException();

            if (!forceRefresh && _tokens.ExpiresAtUtc > DateTimeOffset.UtcNow.AddMinutes(2))
                return _tokens.AccessToken;

            using var response = await Http.PostAsync(TokenEndpoint, new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = SpotifyConfiguration.ClientId,
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = _tokens.RefreshToken
            }), cancellationToken);
            if (response.StatusCode == HttpStatusCode.BadRequest || response.StatusCode == HttpStatusCode.Unauthorized)
            {
                _tokens = null;
                _tokenStore.Delete();
                throw new SpotifyAuthorizationRequiredException();
            }
            await EnsureSuccessAsync(response, cancellationToken);
            var refreshed = await response.Content.ReadFromJsonAsync<TokenResponse>(JsonOptions, cancellationToken)
                ?? throw new InvalidOperationException("Spotify returned an empty token response.");
            var oldRefreshToken = _tokens.RefreshToken;
            _tokens = CreateTokenSet(refreshed, refreshed.RefreshToken ?? oldRefreshToken, _tokens.Scope);
            _tokenStore.Save(_tokens);
            return _tokens.AccessToken;
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    private async Task<TokenSet> ExchangeCodeAsync(string code, string verifier, CancellationToken cancellationToken)
    {
        using var response = await Http.PostAsync(TokenEndpoint, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = SpotifyConfiguration.ClientId,
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = SpotifyConfiguration.RedirectUri,
            ["code_verifier"] = verifier
        }), cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(JsonOptions, cancellationToken)
            ?? throw new InvalidOperationException("Spotify returned an empty token response.");
        if (string.IsNullOrWhiteSpace(token.RefreshToken))
            throw new InvalidOperationException("Spotify did not return a refresh token. Please sign in again.");
        return CreateTokenSet(token, token.RefreshToken, token.Scope ?? string.Join(' ', Scopes));
    }

    private static TokenSet CreateTokenSet(TokenResponse response, string refreshToken, string scope)
    {
        if (string.IsNullOrWhiteSpace(response.AccessToken) || response.ExpiresIn <= 0)
            throw new InvalidOperationException("Spotify returned an invalid access token response.");
        return new TokenSet(response.AccessToken, refreshToken,
            DateTimeOffset.UtcNow.AddSeconds(response.ExpiresIn), response.Scope ?? scope);
    }

    private static async Task<string> WaitForAuthorizationCodeAsync(TcpListener listener, string expectedState, CancellationToken cancellationToken)
    {
        while (true)
        {
            using var client = await listener.AcceptTcpClientAsync(cancellationToken);
            await using var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true);
            var requestLine = await reader.ReadLineAsync(cancellationToken);
            string? headerLine;
            while (!string.IsNullOrEmpty(headerLine = await reader.ReadLineAsync(cancellationToken))) { }

            var requestParts = requestLine?.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
            if (requestParts is not { Length: 3 } || requestParts[0] != "GET" ||
                !requestParts[1].StartsWith('/') || requestParts[1].StartsWith("//", StringComparison.Ordinal))
            {
                await WriteCallbackResponseAsync(stream, HttpStatusCode.BadRequest, "Invalid Spotify callback request.", cancellationToken);
                continue;
            }

            var callbackUri = new Uri("http://127.0.0.1:8000" + requestParts[1]);
            if (callbackUri.AbsolutePath != "/callback")
            {
                await WriteCallbackResponseAsync(stream, HttpStatusCode.NotFound, "Callback path not found.", cancellationToken);
                continue;
            }

            var query = HttpUtility.ParseQueryString(callbackUri.Query);
            var returnedState = query["state"];
            if (string.IsNullOrWhiteSpace(returnedState) ||
                !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expectedState), Encoding.UTF8.GetBytes(returnedState)))
            {
                await WriteCallbackResponseAsync(stream, HttpStatusCode.BadRequest, "Spotify sign-in could not be verified. You can close this tab.", cancellationToken);
                throw new InvalidOperationException("Spotify sign-in could not be verified. Please try again.");
            }

            var error = query["error"];
            var code = query["code"];
            await WriteCallbackResponseAsync(stream, HttpStatusCode.OK,
                error is null ? "Spotify sign-in complete. You can close this tab." : "Spotify sign-in was cancelled. You can close this tab.", cancellationToken);
            if (error is not null)
                throw new InvalidOperationException("Spotify sign-in was cancelled or denied.");
            if (string.IsNullOrWhiteSpace(code))
                throw new InvalidOperationException("Spotify returned no authorization code.");
            return code;
        }
    }

    private static async Task WriteCallbackResponseAsync(NetworkStream stream, HttpStatusCode status, string message, CancellationToken cancellationToken)
    {
        var bytes = Encoding.UTF8.GetBytes($"<!doctype html><meta charset=\"utf-8\"><title>Spotify Wrapper</title><p>{WebUtility.HtmlEncode(message)}</p>");
        var header = Encoding.ASCII.GetBytes($"HTTP/1.1 {(int)status} {status}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(header, cancellationToken);
        await stream.WriteAsync(bytes, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, string url, string accessToken)
    {
        ValidateApiUrl(url);
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return request;
    }

    private static void ValidateApiUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            !string.Equals(uri.Host, "api.spotify.com", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Spotify returned an unexpected API URL.");
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode) return;

        var detail = await response.Content.ReadAsStringAsync(cancellationToken);
        var message = response.StatusCode switch
        {
            HttpStatusCode.Forbidden => "Spotify denied this request. Check the granted permissions, your app's development access, and Premium playback requirements.",
            HttpStatusCode.NotFound => "Spotify could not find the requested item or playback device.",
            (HttpStatusCode)429 => "Spotify is rate limiting requests. Wait a little and try again.",
            HttpStatusCode.Unauthorized => "Spotify authorization expired. Please sign in again.",
            _ => $"Spotify request failed ({(int)response.StatusCode} {response.ReasonPhrase})."
        };
        if (!string.IsNullOrWhiteSpace(detail) && (int)response.StatusCode >= 500)
            message += " Spotify reported a temporary server error.";
        throw new InvalidOperationException(message);
    }

    private static string Base64UrlEncode(byte[] bytes)
        => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private sealed record TokenSet(string AccessToken, string RefreshToken, DateTimeOffset ExpiresAtUtc, string Scope);

    private sealed class TokenResponse
    {
        [JsonPropertyName("access_token")] public string AccessToken { get; set; } = "";
        [JsonPropertyName("refresh_token")] public string? RefreshToken { get; set; }
        [JsonPropertyName("expires_in")] public int ExpiresIn { get; set; }
        [JsonPropertyName("scope")] public string? Scope { get; set; }
    }

    private sealed class PlaylistPage
    {
        [JsonPropertyName("items")] public List<PlaylistResponse>? Items { get; set; }
        [JsonPropertyName("next")] public string? Next { get; set; }
    }

    private sealed class PlaylistResponse
    {
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("uri")] public string? Uri { get; set; }
        [JsonPropertyName("images")] public List<PlaylistImage>? Images { get; set; }
        [JsonPropertyName("items")] public PlaylistItemCount? Items { get; set; }
    }

    private sealed class PlaybackStateResponse
    {
        [JsonPropertyName("context")] public PlaybackContext? Context { get; set; }
    }

    private sealed class PlaybackContext
    {
        [JsonPropertyName("type")] public string? Type { get; set; }
        [JsonPropertyName("uri")] public string? Uri { get; set; }
    }

    private sealed class PlaylistArtworkResponse
    {
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("images")] public List<PlaylistImage>? Images { get; set; }
    }

    private sealed class PlaylistImage
    {
        [JsonPropertyName("url")] public string? Url { get; set; }
    }

    private sealed class PlaylistItemCount
    {
        [JsonPropertyName("total")] public int Total { get; set; }
    }

    private sealed class DeviceList
    {
        [JsonPropertyName("devices")] public List<DeviceResponse>? Devices { get; set; }
    }

    private sealed class DeviceResponse
    {
        [JsonPropertyName("is_active")] public bool IsActive { get; set; }
        [JsonPropertyName("is_restricted")] public bool IsRestricted { get; set; }
    }

    private sealed class SpotifyTokenStore
    {
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("SpotifyWrapper|SpotifyOAuth|v1");
        private readonly string _path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SpotifyWrapper", "spotify-auth.dat");

        public TokenSet? Load()
        {
            if (!File.Exists(_path)) return null;
            try
            {
                var encrypted = File.ReadAllBytes(_path);
                var clear = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
                try
                {
                    return JsonSerializer.Deserialize<TokenSet>(clear, JsonOptions);
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(clear);
                }
            }
            catch (CryptographicException)
            {
                // A token encrypted for a different Windows account cannot be reused.
                Delete();
                return null;
            }
            catch (JsonException)
            {
                Delete();
                return null;
            }
        }

        public void Save(TokenSet tokens)
        {
            var folder = Path.GetDirectoryName(_path)!;
            Directory.CreateDirectory(folder);
            var clear = JsonSerializer.SerializeToUtf8Bytes(tokens, JsonOptions);
            byte[] encrypted;
            try
            {
                encrypted = ProtectedData.Protect(clear, Entropy, DataProtectionScope.CurrentUser);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(clear);
            }
            var temporaryPath = _path + ".tmp";
            try
            {
                File.WriteAllBytes(temporaryPath, encrypted);
                File.Move(temporaryPath, _path, overwrite: true);
            }
            finally
            {
                if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
            }
        }

        public void Delete()
        {
            if (File.Exists(_path)) File.Delete(_path);
        }
    }
}

internal sealed class SpotifyAuthorizationRequiredException(string? message = null)
    : Exception(message ?? "Spotify sign-in is required.");
