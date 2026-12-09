# Lumen

A light, good-looking music player for Windows: your Spotify playlists and the music on your PC,
behind rain-streaked tinted glass.

## Get Lumen
**Windows app:** download **[Lumen-Windows.zip](../../releases/latest/download/Lumen-Windows.zip)**, unzip it, double-click
`Lumen.exe`. It opens in its own window and always loads the newest version, so you never download it again.

**Or without downloading anything:** open **https://bigwern35-ai.github.io/lumen/** in Edge or Chrome and click
the **Install** icon in the address bar.

## Features
- Spotify: sign in, your playlists, Liked Songs, search, playback (Spotify Premium needed to play)
- Music from your PC: open a folder or drag files in; reads tags and cover art
- Rain on glass: drops land, merge and run down the window; rain sounds and thunderstorms
- Clear tinted or frosted glass, colour tint, themes or your own picture
- Equalizer with presets (Bass boost, Mega bass, Vocal, Rock, ...) and a volume leveler (songs from your PC)
- Media keys work in the background: double-tap play/pause = next, triple-tap = previous
- Mini player that stays on top, full-screen view with visualizer, sleep timer, queue
- Very light: no bundled browser engine, and its helper closes when idle

## Spotify setup (one time)
1. <https://developer.spotify.com/dashboard> → Create app
2. Redirect URI: `https://bigwern35-ai.github.io/lumen/` (exactly, with the slash)
3. Tick **Web API** and **Web Playback SDK**
4. Paste the Client ID into Lumen (palette icon → Connect Spotify)

Spotify keeps personal apps in development mode: the app owner adds each friend's email under
**User Management** in the dashboard, or each person makes their own Client ID.

## Shortcuts
`Space` play/pause · double-tap `→`/`←` next/previous · `↑`/`↓` volume · `M` mute · `S` shuffle ·
`R` repeat · `E` equalizer · `P` mini player · `N` full screen · `/` search · `?` all shortcuts

## Building
Windows app (`app/LumenApp.cs`, a WebView2 window): unzip the `Microsoft.Web.WebView2` NuGet package, then
`powershell -ExecutionPolicy Bypass -File app\build.ps1 -WebView2Package <that folder>` → `dist\Lumen-Windows.zip`.

Web app / updates:
`powershell -ExecutionPolicy Bypass -File exe\build.ps1 -UpdateBase https://raw.githubusercontent.com/bigwern35-ai/lumen/main/publish/app/`

To ship an update: raise `APP_VERSION` in `Lumen/index.html`, run the build, commit and push.
The web app (`docs/`, served by GitHub Pages) updates on its next start; older Lumen.exe copies
pick up `publish/app` within 30 minutes and show a link to the web app.
Each file is checked against its SHA-256 in `version.json` before it is installed.
