LUMEN - a light music player for Spotify and your own music
============================================================

INSTALL
1. Unzip this folder anywhere.
2. Double-click "Install Lumen.cmd".
   Lumen is copied to your user folder (no admin needed) and gets a Desktop
   and Start menu shortcut. It opens straight away.
   To remove it later: "Uninstall Lumen.cmd" (in %LOCALAPPDATA%\Programs\Lumen).
If Windows shows "Windows protected your PC", click More info > Run anyway
(it says this for any script that isn't from a big publisher).

CONNECT SPOTIFY (one time, needs Spotify Premium to play songs)
1. https://developer.spotify.com/dashboard > Create app (any name).
2. Redirect URI:  http://127.0.0.1:43117/   (exactly, with the slash) > Add.
3. Tick "Web API" and "Web Playback SDK", save.
4. Copy the Client ID, paste it in Lumen's settings (palette icon, top right),
   click Connect Spotify.
Spotify only lets personal developer apps open playlists you own or
collaborate on. Liked Songs and search work as usual.

LOOK
Palette icon > Background: glass style (clear tinted / frosted), tint colour
and strength, raindrops on/off, themes, or your own picture. Tip: a screenshot
of your desktop as "Your picture" makes the clear glass look see-through.
Low-power mode turns off the rain animation and blur.

SHORTCUTS  (press ? inside Lumen for the full list)
  Media play/pause key  - works even when Lumen is in the background
                          double-tap = next song, triple-tap = previous
  Space / K             - play / pause
  Double-tap -> / <-    - next / previous song  (single tap seeks 5 s)
  Up / Down             - volume       M mute    S shuffle    R repeat
  N                     - full-screen now playing      / search
  Right-click a song    - Play next / Add to queue

FILES
  index.html              the whole app
  sw.js, manifest, icons  app install + offline support
  serve.ps1               tiny local server, only reachable from this PC,
                          quits by itself after 3 idle minutes
  Start Lumen.cmd         opens Lumen in its own window
  install.ps1             used by Install / Uninstall Lumen.cmd
