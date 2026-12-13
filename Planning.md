# Spotify Wrapper — Remaining Plan

## Goal

A small Windows desktop overlay with a floating green bar that expands on hover into a compact music player. The first working version should control the active Windows media session; Spotify playlist selection comes after the basic controls work.

## Current state

- [x] WPF project and always-on-top, hover-expandable overlay shell.
- [x] Compact player layout and floating rounded bar.
- [x] Windows media-session metadata and transport controls are connected.
- [x] Spotify playlist sign-in, listing, selection, and playback are implemented.
- [x] The selector button follows the active Spotify playlist artwork when the current playback context is a playlist.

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

- [x] Configure the Spotify app and desktop sign-in with OAuth Authorization Code + PKCE.
- [x] Request playlist read, playback control, and playback device read scopes.
- [x] Load playlist names and artwork into the selector.
- [x] Start a selected playlist on the active Spotify device while Windows media sessions remain the now-playing source.
- [x] Handle sign-in cancellation, expired authorization, missing active device, and API errors.

Runtime sign-in and playback still need a live check with the registered Spotify app and account.

**Access constraint:** playlist listing and remote playback depend on Spotify Web API access and its current account, scope, and quota requirements. Confirm those requirements before treating playlist playback as guaranteed.

### 5. Polish and package

- Replace placeholder artwork with the active album art and add a sensible fallback.
- Refine transitions, hover/focus states, and keyboard accessibility.
- Consider startup behavior, settings, and multi-monitor placement after the core flow is stable.
- Document setup, sign-in, and run instructions.

## Suggested implementation order

Complete steps 1–3 before step 4. This keeps the core player useful with any compatible Windows media app and makes the Spotify-specific playlist work a separate layer.
