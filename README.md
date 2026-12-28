# WebsiteMOTD

A Puck mod that shows a webpage when you join a server and lets players queue
videos/streams onto shared in-game screens. Server admins can point it at any
URL; clients get a built-in browser overlay with a URL bar, a trusted-sites
prompt, and WebView2-backed rendering of the page.

## What's in this repo

- **[src/](src/)** — the Unity mod itself (C#, net48, built as `WebsiteMOTD.dll`).
  - [Plugin.cs](src/Plugin.cs) — entry point, netcode wiring, shared-queue server logic, chat commands.
  - [Config.cs](src/Config.cs) — `ServerConfig` (server/host JSON) and `ClientConfig` (client-only JSON).
  - [MOTDUI.cs](src/MOTDUI.cs) — the confirmation dialog and the browser overlay: URL bar, back/forward, queue panel, settings, corner bar while minimised.
  - [PanelTheme.cs](src/PanelTheme.cs) — colours, sizes and controls of the overlay.
  - [GameGlass.cs](src/GameGlass.cs) — Puck's own panel glass, button looks and screen dimming, used by the overlay.
  - [PuckCompat.cs](src/PuckCompat.cs) — the parts of the game's code that change between builds, in one place.
  - [MOTDWebView.cs](src/MOTDWebView.cs) — WebView2 host for rendering web pages inside the overlay.
  - [WebViewGate.cs](src/WebViewGate.cs) — decides whether the in-game browser may run (platform, runtime, crash safe-mode).
  - [MOTDWorldScreen.cs](src/MOTDWorldScreen.cs) — the 3D in-world screens that play whatever the queue is showing.
  - [OWPUIBridge.cs](src/OWPUIBridge.cs), [TheatreVideoScreenBridge.cs](src/TheatreVideoScreenBridge.cs) — optional hooks into OpenWorldPracticeMod.
- **[libs/](libs/)** — Puck game DLLs referenced at build time (not copied into the output). Only the ones named in `MOTD.csproj` are used.
- **[native/](native/)** — WebView2 native binaries, copied into the mod's folder.
- **[native/fetch-ublock.ps1](native/fetch-ublock.ps1)** — one-shot helper to grab the latest uBlock Origin chromium build into `native/x64/extensions/ublock0/` so the mod loads it as a real WebView2 extension (see _Ad-block_ below).
- **[MOTD.csproj](MOTD.csproj)** — SDK-style project. Output drops directly into `Puck/Plugins/WebsiteMOTD/B<game build>/`.

## Build

From the repo root:

```
dotnet build
```

The build writes into `C:\Program Files (x86)\Steam\steamapps\common\Puck\Plugins\WebsiteMOTD\`:

- `B1692\WebsiteMOTD.dll` — Puck loads the highest `B<n>` folder that isn't newer than the game.
- `native\` — `WebView.dll` and the browser extensions, shared by all builds.

To build somewhere else: `dotnet build -p:PluginDir=C:\some\folder`. The mod creates its config files on first run (see below).

### After a Puck update

1. Copy the DLLs named under `GameRef` in `MOTD.csproj` from `Puck_Data\Managed\` into `libs\`.
2. Set `<GameBuild>` in `MOTD.csproj` to the new build number.
3. Build. If the game renamed a method the mod patches, the log says which one "is left out"; the rest keeps working.

## Configuration

Two JSON files live in `<puck-root>/config/`. Each is only created on the side
that needs it: a dedicated server never gets a client file, and a client gets
the server file only once it hosts a match itself.

- Windows client: `C:\Program Files (x86)\Steam\steamapps\common\Puck\config\`
- Linux server:   `/home/<user>/<unit>/config/`

The directory is created on demand. If you had configs sitting next to the DLL
from a pre-relocation build, they're moved into the new location on first run.

### Server — `ServerMOTD.json`

Auto-created the first time the mod runs on a dedicated server, or the first
time a player hosts a match.

```json
{
  "screens_enabled": true,
  "queue_enabled": true,
  "motd_url": "https://poncepuck.net/motd/",
  "browse_links": [
    "YouTube|https://www.youtube.com/",
    "Twitch|https://www.twitch.tv/directory"
  ],
  "max_item_seconds": 1800,
  "queue_allowed_sites": [
    "youtube.com",
    "youtu.be",
    "twitch.tv",
    "kick.com"
  ]
}
```

- **`screens_enabled`** — master switch for the 3D in-world screens. Disable for competitive lobbies.
- **`queue_enabled`** — master switch for the shared queue system. Both start **off** on a dedicated server and **on** for a player hosting a match.
- **`motd_url`** — the page pushed to every client on connect. Change without recompiling.
- **`browse_links`** — the buttons under "Browse" in the queue panel, as `Name|URL`.
- **`max_item_seconds`** — longest time one queue item may play before the server moves on. `0` = no limit.
- **`queue_allowed_sites`** — host allowlist for `/q` requests. Matches subdomains (so `youtube.com` also allows `m.youtube.com`). Empty list = no restriction.

### Client — `ClientMOTD.json`

Auto-created on clients the first time the UI settings change or a site is trusted.

```json
{
  "volume": 0.5,
  "muted": false,
  "screens_disabled": false,
  "zoom": 1.0,
  "trusted_sites": ["poncepuck.net"],
  "opted_out": false,
  "screen_capture_fps": 60,
  "screen_resolution_scale": 1.0,
  "webview_enabled": true,
  "webview_crash_count": 0
}
```

- **`volume`**, **`muted`**, **`zoom`** — overlay UI preferences. Zoom goes from 0.5 to 2.
- **`screens_disabled`** — per-user override to hide the in-world screens even when the server has them on.
- **`trusted_sites`** — domains the user has switched "Don't ask again" on for in the confirmation dialog.
- **`opted_out`** — set by "Deny & opt out": no dialog on join and no in-world screens. Opening any page in the overlay clears it.
- **`screen_capture_fps`** (30–140), **`screen_resolution_scale`** (0.4–1) — quality of the in-world screens.
- **`webview_enabled`**, **`webview_crash_count`** — the in-game browser and its crash protection. If the game crashes in a session that used the browser, it stays off for the next one; after two crashes in a row it stays off until `/motd webview on`.

### Legacy migration

First launch after upgrading looks for the old files (`server_config.json`,
`client_config.json`, and the split `server_config.ini`, `motd_settings.ini`,
`trusted_sites.txt`) and folds them into the new JSON. The old files are left on
disk so you can downgrade without losing data.

## Using it (client)

When the server's page isn't on a trusted site, a dialog asks first. **Open**
shows the page, **Deny** (or Esc) skips it this time, **Deny & opt out** turns
the MOTD off until you open it yourself.

- **Ctrl+F2** — opens the server's page, or puts away whatever the mod has open. With the browser minimised, brings it back.
- **Esc** — closes the dialog or the browser. The game's pause menu needs a second press.
- **Min** — shrinks the browser to a bar in the corner. The page plays on and all controls, Esc included, belong to the game again.

### Chat commands

- `/web <url>`, `/motd <url>`, or `/browser <url>` — open any URL in the overlay. With no arg, the server's page.
- `/q <url>` or `/queue <url>` — add a URL to the shared screen queue. With no arg, just opens the overlay so you can see the queue panel.
- `/fskip` or `/forceskip` — admins: skip the item that is playing.
- `/motd webview on|off` — turn the in-game browser on or off. Off, pages open in the Steam overlay. With no arg, says which it is.

## Shared queue

- Server is authoritative: clients send `add`/`vote`/`remove` via a named-message channel and the server broadcasts the full state back.
- Vote-skip threshold is majority of connected clients (including the server). The owner of the item can skip it alone, and so can an admin.
- At most 50 items in the queue and 5 per player.
- Items are rejected if the host isn't on `queue_allowed_sites`; the requester gets a chat message listing the permitted domains.
- Disconnecting clients have their queued items and votes cleaned up automatically; if the owner of the currently playing item leaves, the queue advances.

## Ad-block (uBlock Origin)

The overlay's WebView2 instance supports loading Chromium browser extensions via `ICoreWebView2Profile7::AddBrowserExtensionAsync` (WebView2 runtime ≥ Edge 119, June 2024). The mod auto-detects any unpacked extensions under `native/x64/extensions/<name>/` and loads them once per process into the shared profile.

To install uBlock Origin:

```
pwsh native/fetch-ublock.ps1
```

The script pulls the latest `uBlock0_*.chromium.zip` from [gorhill/uBlock](https://github.com/gorhill/uBlock) releases and unpacks the contents (including `manifest.json`) into `native/x64/extensions/ublock0/`. On next mod load you should see:

```
[WebsiteMOTD] Loading browser extension: ...\native\x64\extensions\ublock0
[WebsiteMOTD] Browser extension loaded: cjpalhdlnbpafiamejdnhcphjbkeiagm
```

Extensions are profile-bound: once installed, they persist in `%LOCALAPPDATA%\UnityWebView2`, so subsequent runs are idempotent (no re-install on every launch). Removing the folder + re-running the script upgrades to the latest uBlock release.

If you see `ExtensionError:no-icorewebview2profile7`, the user's WebView2 runtime is too old — they need a Windows Update or to install the [Evergreen Standalone runtime](https://developer.microsoft.com/microsoft-edge/webview2/). The mod degrades gracefully without uBlock: the legacy JS ad-block (YouTube CSS selectors, skip-button click) still runs.

Other ad-block extensions (AdBlock, Adblock Plus, etc.) work the same way — drop their unpacked Chromium folder into `native/x64/extensions/<whatever>/` and they'll be picked up. The mod loads every subfolder that contains a `manifest.json`.

## Companion website

The mod works against a PHP backend on cPanel (`poncepuck.net`) that hosts the
MOTD content, player stats, Steam-login profiles, admin panel, and Discord
linking. That code is kept in a sibling repo (`Poncepuck.net/`)
and isn't required for the mod to run — any URL in `motd_url` works.

## License

Personal project — no license declared. Ask before redistributing.
