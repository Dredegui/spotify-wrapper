# Spotify Wrapper

A small Windows desktop overlay prototype built with WPF. A thin green bar sits at the top of the primary display; moving the mouse over it reveals a compact player panel.

## Features so far

- **Top-edge bar:** A 6-pixel Spotify-green strip stays visible along the top of the primary display. The transparent, borderless, always-on-top window starts at 8 pixels tall and spans the screen width.
- **Hover to reveal:** Moving the pointer into the bar expands the window to 166 pixels tall. A dark player card slides and fades into view, centered at the top of the display. Its width is capped at 560 pixels and adapts to narrower screens.
- **Auto-hide:** When the pointer leaves the window, a 220 ms timer starts. If the pointer is still outside when it fires, the card fades out and the window collapses to the 8-pixel strip. Re-entering before the timer fires cancels the collapse, so the controls stay open while you use them.
- **Windows media controls:** The card reads the active Windows media session's title, artist, playback state, and timeline. Previous, play/pause, and next control that session. No Spotify API or sign-in is used.
- **Spotify playlist selector:** The playlist button signs in through Spotify in the browser, loads your playlists, and starts the chosen playlist on your active Spotify device. Its artwork follows the active Spotify playlist when available, including playlists started outside the wrapper.
- **Exit menu:** Right-click the bar or panel and choose **Exit Spotify Wrapper** to close the app.

## Current state

The overlay reads now-playing details and transport state from the active Windows media session. Playlist selection uses the Spotify Web API; it requires an active Spotify playback device and a Spotify Premium account for playback.

## Spotify setup and token storage

- Create a Spotify Developer app and set its redirect URI to `http://127.0.0.1:8000/callback`.
- Set its Client ID in `SpotifyConfiguration.cs`. A desktop app uses Authorization Code with PKCE and does not use a client secret.
- The first playlist-button click opens Spotify sign-in in your browser and asks for playlist read, playback control, and active-device read access.
- OAuth access and refresh tokens are encrypted with Windows DPAPI for the current Windows user and stored under `%LOCALAPPDATA%\SpotifyWrapper`. Tokens are never written to the project folder.
- Spotify development-mode access requires a Premium account for the app owner; add any other test account to the app's user allowlist.

## Run it

From this folder, run:

```powershell
dotnet run
```

To build without launching:

```powershell
dotnet build
```

## What you need on Windows

- Windows 10 or 11.
- The .NET 10 SDK (or a newer SDK that can target .NET 10) to build the project.
- The .NET 10 Windows Desktop Runtime to run a framework-dependent build.
- An editor: Visual Studio Code with the **C# Dev Kit** extension works; Visual Studio 2022 with the **.NET desktop development** workload is another option and has a WPF designer.

This project uses WPF and has no third-party package dependencies. The development PC used for this setup already has the .NET 11 SDK and .NET 10 Windows Desktop Runtime installed.
