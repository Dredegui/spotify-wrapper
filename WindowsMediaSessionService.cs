using Windows.Media.Control;

namespace SpotifyWrapper;

internal sealed record MediaSessionSnapshot(
    string Title,
    string Artist,
    bool IsPlaying,
    TimeSpan Position,
    TimeSpan Duration,
    bool HasSession);

internal sealed class WindowsMediaSessionService : IAsyncDisposable
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _session;

    public event Action<MediaSessionSnapshot>? SnapshotChanged;

    public async Task InitializeAsync()
    {
        _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        _manager.CurrentSessionChanged += Manager_CurrentSessionChanged;
        _manager.SessionsChanged += Manager_SessionsChanged;
        await SelectCurrentSessionAsync();
    }

    public async Task TogglePlaybackAsync()
    {
        if (_session is null) return;
        var playback = _session.GetPlaybackInfo()?.PlaybackStatus;
        if (playback == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
            await _session.TryPauseAsync();
        else
            await _session.TryPlayAsync();
        await RefreshAsync();
    }

    public async Task PreviousAsync()
    {
        if (_session is null) return;
        await _session.TrySkipPreviousAsync();
        await RefreshAsync();
    }

    public async Task NextAsync()
    {
        if (_session is null) return;
        await _session.TrySkipNextAsync();
        await RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        if (_session is null)
        {
            SnapshotChanged?.Invoke(new("Nothing is playing", "Start playback in a media app", false, TimeSpan.Zero, TimeSpan.Zero, false));
            return;
        }

        try
        {
            var session = _session;
            var properties = await session.TryGetMediaPropertiesAsync();
            if (!ReferenceEquals(session, _session)) return;
            var playback = session.GetPlaybackInfo();
            var timeline = session.GetTimelineProperties();
            if (playback is null || timeline is null)
            {
                await HandleSessionUnavailableAsync(session);
                return;
            }

            var duration = timeline.EndTime - timeline.StartTime;
            var position = timeline.Position - timeline.StartTime;
            if (duration < TimeSpan.Zero) duration = TimeSpan.Zero;
            if (position < TimeSpan.Zero) position = TimeSpan.Zero;
            if (position > duration) position = duration;

            SnapshotChanged?.Invoke(new(
                string.IsNullOrWhiteSpace(properties?.Title) ? "Unknown title" : properties.Title,
                string.IsNullOrWhiteSpace(properties?.Artist)
                    ? session.SourceAppUserModelId ?? "Media player"
                    : properties.Artist,
                playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                position,
                duration,
                true));
        }
        catch (Exception)
        {
            // Media apps can close between the session lookup and any WinRT call.
            var session = _session;
            if (session is not null)
                await HandleSessionUnavailableAsync(session);
        }
    }

    private void Manager_CurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
        => _ = SelectCurrentSessionSafelyAsync();

    private void Manager_SessionsChanged(GlobalSystemMediaTransportControlsSessionManager sender, SessionsChangedEventArgs args)
        => _ = SelectCurrentSessionSafelyAsync();

    private async Task SelectCurrentSessionSafelyAsync()
    {
        try
        {
            await SelectCurrentSessionAsync();
        }
        catch (Exception)
        {
            var previousSession = _session;
            if (previousSession is not null)
                await HandleSessionUnavailableAsync(previousSession);
            else
                PublishNoSession();
        }
    }

    private async Task SelectCurrentSessionAsync()
    {
        if (_session is not null)
        {
            _session.MediaPropertiesChanged -= Session_Changed;
            _session.PlaybackInfoChanged -= Session_Changed;
            _session.TimelinePropertiesChanged -= Session_Changed;
        }

        _session = _manager?.GetCurrentSession();
        if (_session is null)
        {
            await RefreshAsync();
            return;
        }

        _session.MediaPropertiesChanged += Session_Changed;
        _session.PlaybackInfoChanged += Session_Changed;
        _session.TimelinePropertiesChanged += Session_Changed;
        await RefreshAsync();
    }

    private async void Session_Changed(GlobalSystemMediaTransportControlsSession sender, object args)
    {
        try
        {
            await RefreshAsync();
        }
        catch (Exception)
        {
            if (ReferenceEquals(sender, _session))
                await HandleSessionUnavailableAsync(sender);
        }
    }

    private async Task HandleSessionUnavailableAsync(GlobalSystemMediaTransportControlsSession session)
    {
        if (!ReferenceEquals(session, _session)) return;

        try
        {
            session.MediaPropertiesChanged -= Session_Changed;
            session.PlaybackInfoChanged -= Session_Changed;
            session.TimelinePropertiesChanged -= Session_Changed;
        }
        catch (Exception) { }

        _session = null;
        PublishNoSession();
    }

    private void PublishNoSession()
        => SnapshotChanged?.Invoke(new("Nothing is playing", "Start playback in a media app", false, TimeSpan.Zero, TimeSpan.Zero, false));

    public ValueTask DisposeAsync()
    {
        if (_session is not null)
        {
            _session.MediaPropertiesChanged -= Session_Changed;
            _session.PlaybackInfoChanged -= Session_Changed;
            _session.TimelinePropertiesChanged -= Session_Changed;
        }
        if (_manager is not null)
        {
            _manager.CurrentSessionChanged -= Manager_CurrentSessionChanged;
            _manager.SessionsChanged -= Manager_SessionsChanged;
        }
        return ValueTask.CompletedTask;
    }
}
