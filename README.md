# Spotify Wrapper

A small Windows desktop overlay prototype built with WPF. A thin green bar sits at the top of the primary display; moving the mouse over it reveals a compact player panel.

## Features so far

- **Top-edge bar:** A 6-pixel Spotify-green strip stays visible along the top of the primary display. The transparent, borderless, always-on-top window starts at 8 pixels tall and spans the screen width.
- **Hover to reveal:** Moving the pointer into the bar expands the window to 166 pixels tall. A dark player card slides and fades into view, centered at the top of the display. Its width is capped at 560 pixels and adapts to narrower screens.
- **Auto-hide:** When the pointer leaves the window, a 220 ms timer starts. If the pointer is still outside when it fires, the card fades out and the window collapses to the 8-pixel strip. Re-entering before the timer fires cancels the collapse, so the controls stay open while you use them.
- **Windows media controls:** The card reads the active Windows media session's title, artist, playback state, and timeline. Previous, play/pause, and next control that session. No Spotify API or sign-in is used.
- **Playlist selector:** The disabled selector is reserved for Spotify playlist selection, which will be added in a later step.
- **Exit menu:** Right-click the bar or panel and choose **Exit Spotify Wrapper** to close the app.

## Current state

The overlay controls the current Windows media session exposed by Windows. Apps that do not publish a media session cannot be controlled here. Spotify playlist selection is not implemented yet.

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
