# Spotify Wrapper — Remaining Plan

## Goal

A small Windows desktop overlay with a floating green bar that expands on hover into a compact music player. The first working version should control the active Windows media session; Spotify playlist selection comes after the basic controls work.

## Current state

- [x] WPF project and always-on-top, hover-expandable overlay shell.
- [x] Compact player layout and floating rounded bar.
- [x] Compact player layout with track details, progress, and transport controls; playlist selection remains a placeholder.
- [x] Windows media-session metadata and transport controls are connected. Playlist selection remains a placeholder for the Spotify API step.

## Remaining steps

### 1. Connect Windows media sessions

- [x] Add a media-session service around `GlobalSystemMediaTransportControlsSessionManager`.
- [x] Read the current session's title, artist, playback state, and timeline.
- [x] Refresh on session, metadata, playback, and timeline changes; show a clean no-session state.
- [ ] Read album artwork and add a fallback (polish step).

### 2. Make the transport controls work

- [x] Connect play/pause, previous, and next to the current Windows media session.
- [x] Reflect playback state in the play/pause button.
- [x] Keep the progress display current during playback.


### 3. Try the Windows media-session version

- Check the app against Spotify and at least one other app that exposes a Windows media session.
- Check session switching, missing metadata, and the no-player state.
- Adjust the overlay behavior and layout for these real session states.

### 4. Add Spotify playlist selection

- Register/configure a Spotify developer app and implement desktop sign-in with OAuth Authorization Code + PKCE.
- Request only the permissions needed to list the user's playlists and control playback.
- Load the user's playlists into the square artwork toggle's dropdown.
- Selecting a playlist should start it on the active Spotify device; keep Windows media-session metadata as the source for now-playing details.
- Handle sign-in cancellation, expired authorization, no active Spotify device, and API errors.

**Access constraint:** playlist listing and remote playback depend on Spotify Web API access and its current account, scope, and quota requirements. Confirm those requirements before treating playlist playback as guaranteed.

### 5. Polish and package

- Replace placeholder artwork with the active album art and add a sensible fallback.
- Refine transitions, hover/focus states, and keyboard accessibility.
- Consider startup behavior, settings, and multi-monitor placement after the core flow is stable.
- Document setup, sign-in, and run instructions.

## Suggested implementation order

Complete steps 1–3 before step 4. This keeps the core player useful with any compatible Windows media app and makes the Spotify-specific playlist work a separate layer.
