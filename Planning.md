# Spotify Wrapper — Remaining Plan

## Goal

A small Windows desktop overlay with a floating green bar that expands on hover into a compact music player. The first working version should control the active Windows media session; Spotify playlist selection comes after the basic controls work.

## Current state

- [x] WPF project and always-on-top, hover-expandable overlay shell.
- [x] Compact player layout and floating rounded bar.
- [x] Visual placeholders for track details, progress, playlist toggle, and transport controls.
- [ ] Media controls are not connected yet. The playlist button and playback controls are still visual placeholders.

## Remaining steps

### 1. Connect Windows media sessions

- Add a media-session service around `GlobalSystemMediaTransportControlsSessionManager`.
- Find the active session and read its title, artist, album/artwork, playback state, and timeline.
- Refresh the player when the active session or its metadata changes.
- Handle no session and session changes without leaving stale track information on screen.

### 2. Make the transport controls work

- Connect play/pause, previous, and next buttons to the selected Windows media session.
- Reflect the current playback state in the play/pause button.
- Update the progress display from the session timeline and keep it current during playback.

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
