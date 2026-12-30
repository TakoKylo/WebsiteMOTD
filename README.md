# WebsiteMOTD

A Puck mod that shows a webpage when you join a server and lets players queue
videos/streams onto shared in-game screens. Server admins can point it at any
URL; clients get a built-in browser overlay with a URL bar and a trusted-sites
prompt. On the shared screens everyone sees the same moment of the same video.

It also comes with a cinema: type `/mode cinema`, and the rink becomes a movie
palace where everyone watches the queue together (see _Cinema_ below).

## What's in this repo

- **[src/](src/)** — the Unity mod itself (C#, net48, built as `WebsiteMOTD.dll`).
  - [Plugin.cs](src/Plugin.cs) — entry point, netcode wiring, shared-queue server logic, chat commands.
  - [Config.cs](src/Config.cs) — `ServerConfig` (server/host JSON) and `ClientConfig` (client-only JSON).
  - [MOTDUI.cs](src/MOTDUI.cs) — the confirmation dialog and the browser overlay: URL bar, back/forward, queue panel, settings, corner bar while minimised.
  - [PanelTheme.cs](src/PanelTheme.cs) — colours, sizes and controls of the overlay.
  - [GameGlass.cs](src/GameGlass.cs) — Puck's own panel glass, button looks and screen dimming, used by the overlay.
  - [PuckCompat.cs](src/PuckCompat.cs) — the parts of the game's code that change between builds, in one place.
  - [MOTDWebView.cs](src/MOTDWebView.cs) — the page inside the overlay: its picture, mouse and keyboard.
  - [WebViewGate.cs](src/WebViewGate.cs) — decides whether the in-game browser may run (platform, runtime, crashes), and whether it runs in safe mode. [CrashRecord.cs](src/CrashRecord.cs) — what Windows has on record about a crash.
  - [MOTDWorldScreen.cs](src/MOTDWorldScreen.cs) — the 3D in-world screens that play whatever the queue is showing.
  - [Browser/](src/Browser/) — the in-game browser and the queue's videos:
    - [Browser.cs](src/Browser/Browser.cs), [WebPage.cs](src/Browser/WebPage.cs), [WebPicture.cs](src/Browser/WebPicture.cs) — starting it, one page of it, and that page's picture as a texture. [Native.cs](src/Browser/Native.cs) lists the calls into the plugin.
    - [EdgePage.cs](src/Browser/EdgePage.cs) — a page in WebView2. [SteamPage.cs](src/Browser/SteamPage.cs), [SteamBrowser.cs](src/Browser/SteamBrowser.cs) and [steam.js](src/Browser/steam.js) — one in the browser that is part of Steam.
    - [ScreenPage.cs](src/Browser/ScreenPage.cs) — the one page all screens share. The overlay can show it too ("Watch it here").
    - [QueueLink.cs](src/Browser/QueueLink.cs) — what kind of link was queued, and which of the sites' own players shows it.
    - [QueueSync.cs](src/Browser/QueueSync.cs) — the server's clock, and what players tell it.
    - [stage.html](src/Browser/stage.html), [page.js](src/Browser/page.js) — the page with the players in it, and the script that keeps a video at the server's clock.
  - [OWPUIBridge.cs](src/OWPUIBridge.cs), [TheatreVideoScreenBridge.cs](src/TheatreVideoScreenBridge.cs) — optional hooks into OpenWorldPracticeMod.
  - [Cinema/](src/Cinema/) — the cinema. The best places to start reading:
    - [CinemaGameMode.cs](src/Cinema/CinemaGameMode.cs) — the game mode on the server: where players start, and the seats.
    - [CinemaWalk.cs](src/Cinema/CinemaWalk.cs), [CinemaLook.cs](src/Cinema/CinemaLook.cs) — walking, on the server, and the view that the mouse turns.
    - [CinemaPlan.cs](src/Cinema/CinemaPlan.cs) — the floor plan. The walls players bump into, the seats and the model are all made from it.
    - [CinemaView.cs](src/Cinema/CinemaView.cs) — what a player sees in place of the rink. Light, sound, doors, screen and so on have a class each.
    - [CinemaSnacks.cs](src/Cinema/CinemaSnacks.cs), [CinemaHands.cs](src/Cinema/CinemaHands.cs) — what the snack bar sells, on the server, and how it looks in the hand.
    - [CinemaPlay.cs](src/Cinema/CinemaPlay.cs) — who plays at which machine. The games themselves are in [Arcade/](src/Cinema/Arcade/).
    - [CinemaFoosball.cs](src/Cinema/CinemaFoosball.cs), [CinemaBooth.cs](src/Cinema/CinemaBooth.cs), [CinemaTeller.cs](src/Cinema/CinemaTeller.cs) — the foosball table, the photo booth and the fortune teller.
    - [GameModes.cs](src/Cinema/GameModes.cs), [ModeCommand.cs](src/Cinema/ModeCommand.cs) — adding and switching game modes, and `/mode`.
- **[assets/cinema/](assets/cinema/)** — the cinema's model, light, pictures and sounds, copied into the mod's folder.
- **[tools/cinema/](tools/cinema/)** — the programs those are made with, and where the pictures, recordings and fonts come from. Not needed to build the mod.
- **[libs/](libs/)** — Puck game DLLs referenced at build time (not copied into the output). Only the ones named in `MOTD.csproj` are used.
- **[native/](native/)** — `MotdWeb.dll`, the plugin that gets WebView2's pages into the game, copied into the mod's folder.
- **[tools/browser/](tools/browser/)** — the source of that plugin, and a program that tries it without the game. Not needed to build the mod.
- **[native/fetch-ublock.ps1](native/fetch-ublock.ps1)** — one-shot helper to grab the latest uBlock Origin chromium build into `native/x64/extensions/ublock0/` so the mod loads it as a real WebView2 extension (see _Ad-block_ below).
- **[MOTD.csproj](MOTD.csproj)** — SDK-style project. Output drops directly into `Puck/Plugins/WebsiteMOTD/B<game build>/`.

## Build

From the repo root:

```
dotnet build
```

The build writes into `C:\Program Files (x86)\Steam\steamapps\common\Puck\Plugins\WebsiteMOTD\`:

- `B1692\WebsiteMOTD.dll` — Puck loads the highest `B<n>` folder that isn't newer than the game.
- `native\` — `MotdWeb.dll` and the browser extensions, shared by all builds.
- `cinema\` — the cinema's three asset bundles, shared by all builds too. Without them the cinema is bare floors and walls.

To build somewhere else: `dotnet build -p:PluginDir=C:\some\folder`. The mod creates its config files on first run (see below).

### After a Puck update

1. Copy the DLLs named under `GameRef` in `MOTD.csproj` from `Puck_Data\Managed\` into `libs\`.
2. Set `<GameBuild>` in `MOTD.csproj` to the new build number.
3. Build. If the game renamed a method the mod patches, the log says which one "is left out"; the rest keeps working.
4. If the game moved to another version of Unity, look at the cinema. Should something be missing or pink, make its bundles again with that version (see [tools/cinema](tools/cinema/)).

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
  "cinema_enabled": true,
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
- **`cinema_enabled`** — whether players can change to the cinema with `/mode cinema`. Starts **on** everywhere. When off, this mod adds no `/mode` command either.
- **`queue_allowed_sites`** — host allowlist for `/q` requests. Matches subdomains (so `youtube.com` also allows `m.youtube.com`). Empty list = no restriction.

### Client — `ClientMOTD.json`

Auto-created on clients the first time the UI settings change or a site is trusted.

```json
{
  "volume": 0.5,
  "muted": false,
  "screens_disabled": false,
  "cinema_screens_enabled": true,
  "zoom": 1.0,
  "trusted_sites": ["poncepuck.net"],
  "opted_out": false,
  "screen_resolution_scale": 1.0,
  "webview_enabled": true,
  "webview_safe": false,
  "steam_browser": false,
  "webview_crash_count": 0
}
```

- **`volume`**, **`muted`**, **`zoom`** — overlay UI preferences. Zoom goes from 0.5 to 2.
- **`screens_disabled`** — per-user override to hide the two screens at the rink even when the server has them on.
- **`cinema_screens_enabled`** — the big screen in the cinema and the one in OpenWorldPracticeMod's theatre. Starts **on**, and has nothing to do with the screens at the rink. When off, the cinema only shows its slides, and the theatre its own video.
- **`trusted_sites`** — domains the user has switched "Don't ask again" on for in the confirmation dialog.
- **`opted_out`** — set by "Deny & opt out": no dialog on join and no in-world screens. Opening any page in the overlay clears it.
- **`screen_resolution_scale`** (0.4–1) — how sharp the picture on the in-world screens is. 1 is 1920×1080.
- **`webview_enabled`**, **`webview_safe`**, **`webview_crash_count`** — the in-game browser and its crash protection. See _If the game crashes with the browser_ below.
- **`steam_browser`** — shows the pages in the browser that is part of Steam instead of WebView2. See _Steam's own browser_ below.

### Legacy migration

First launch after upgrading looks for the old files (`server_config.json`,
`client_config.json`, and the split `server_config.ini`, `motd_settings.ini`,
`trusted_sites.txt`) and folds them into the new JSON. The old files are left on
disk so you can downgrade without losing data.

## Where the in-game browser works

| | In the game | Otherwise |
|---|---|---|
| Windows 10 and 11 | pages in the overlay, videos on the screens | |
| Linux, macOS | the queue, voting, the cinema with its slides | pages and videos open in the Steam overlay |
| The Windows version under Wine or Proton | same as Linux | same as Linux |

It draws with Microsoft's WebView2 Runtime, which comes with Windows 11 and with
nearly every Windows 10. Where it is missing, the mod says so and pages open in
the Steam overlay. Players with and without the browser can be on the same
server.

Without the browser, Ctrl+F2 brings up the queue on its own. **Watch in Steam**
opens the video that is on, at the second where the others are.

### Steam's own browser

Steam brings a browser along on every system. The mod can show its pages and
videos in that one as well: for players on Linux and macOS, for anyone without
WebView2, and for those whose game crashes with it, as nothing of Steam's browser
runs inside the game. It stays off until somebody asks for it, with **Try it** in
the window that says there is no browser, or with `/motd webview steam`.

**So far it has only been tried on Windows.** If you play on Linux or a Mac, please
say whether you get a picture, sound and the keyboard.

The queue, the clock and the cinema are the same as with WebView2, and the two can
be mixed in one match. The differences:

- It needs more of the processor. Steam hands every picture over in memory, where WebView2's stay on the graphics card.
- It takes no extensions, so there is no uBlock. The mod still skips YouTube's ads by itself.
- What a page shows from another site inside itself can't be reached. The volume and mute of the overlay have no effect on its sound.

### If the game crashes with the browser

The next start looks at when and where that was:

- **Right after a page had opened, or in the browser's part of the game:** the browser goes into safe mode. It then has only WebView2 itself in the game and nothing else, at the cost of choppier video, about 14 pictures a second. If that crashes too, the browser is turned off.
- **Any other crash** may have nothing to do with the browser. It stays off for one session, and is turned off after two crashes in a row.

The chat says so when it happens. The way out of safe mode is in the settings of the
browser, and `/motd webview` has all the switches. For a crash report, the log
(`Puck.log`) of the **next** start is the one to look at: it names the module that
crashed, the graphics card, the WebView2 version, and what other programs have put
into the game.

## Using it (client)

When the server's page isn't on a trusted site, a dialog asks first. **Open**
shows the page, **Deny** (or Esc) skips it this time, **Deny & opt out** turns
the MOTD off until you open it yourself.

- **Ctrl+F2** — opens the server's page with the queue beside it, or puts away whatever the mod has open. With the browser minimised, brings it back.
- **Esc** — closes the dialog or the browser. The game's pause menu needs a second press.
- **Min** — shrinks the browser to a bar in the corner. The page plays on and all controls, Esc included, belong to the game again.

### Chat commands

- `/web <url>`, `/motd <url>`, or `/browser <url>` — open any URL in the overlay. With no arg, the server's page.
- `/q <url>` or `/queue <url>` — add a URL to the shared screen queue. With no arg, opens the same as Ctrl+F2, so you can see the queue.
- `/fskip` or `/forceskip` — admins: skip the item that is playing.
- `/mode cinema` — change to the cinema, `/mode public` — back to hockey. Moderators change at once, for everyone else it starts a vote. With no arg, lists the server's game modes.
- `/sit` — in the cinema: take the nearest free seat.
- `/motd webview on|off|safe|fast|steam` — turn the in-game browser on or off, turn its safe mode on or off, or use the one that is part of Steam. Off, pages open in the Steam overlay. With no arg, says which it is.

## Shared queue

- Server is authoritative: clients send `add`/`vote`/`remove` via a named-message channel and the server broadcasts the full state back.
- Vote-skip threshold is majority of connected clients (including the server). The owner of the item can skip it alone, and so can an admin.
- At most 50 items in the queue and 5 per player.
- Items are rejected if the host isn't on `queue_allowed_sites`; the requester gets a chat message listing the permitted domains.
- Disconnecting clients have their queued items and votes cleaned up automatically; if the owner of the currently playing item leaves, the queue advances.

### How a video plays

- YouTube, Twitch and Kick are shown with their own players for embedding, not with their websites. A video may start at a time that is in its link (`?t=1m30s`). Videos that may only be watched on YouTube itself are shown there. Any other link opens as a page, and the video on it plays.
- Everyone's game loads the video up to its first picture and says so. When most are ready, but after 25 seconds at the latest, the server starts the clock.
- From then on every player's video keeps to that clock: a little faster or slower when it is a bit off, with a jump when it is far off. So everyone hears the same joke at the same time, and whoever joins late comes in where the others are. Live streams just play.
- The queue goes on when the video is over. When nobody can show it, because it is gone, private, has an age limit, or the channel isn't live, it is skipped, and who queued it reads why in chat.
- With "Watch it here" the overlay shows the same page as the screens. A click pauses the video for you, and it catches up afterwards.
- Players with version 1.2 or older can be on the same server. They see the same items, but nothing keeps their video at the clock.

## Cinema

`/mode cinema` takes everyone on the server from the rink to the Puck Palace, without a reconnect. It works on dedicated servers and in a match or practice you host yourself.

- Players start in the street, on the red carpet. The way in leads under the marquee, through the lobby and down to the hall.
- There are 324 seats in the hall and 60 more on the balcony. The stairs up to it are at the back of the lobby on the left, under the sign.
- Nobody has a stick. The mouse turns the view all the way round, as in a shooter, and A and D step to the side instead of turning. Sprint, slide and jump work as on the ice. The mouse is as fast as the look sensitivity in the game's settings.
- Look at a free seat and press the Use key (F) to sit down. Any move key, or jumping, gets you up again. While sitting, the mouse wheel moves the picture closer, and the Look key (right mouse button) turns you back to the screen.
- The big screen plays the shared queue. Add a film with Ctrl+F2, with `/q <url>`, or at the machine in the lobby. The curtain shuts, the lights go down, and the film begins. The marquee says what is on and who picked it.
- **Snacks:** look at something on the counter of the snack bar and press F to buy it. There is popcorn, drinks, hot dogs, doughnuts, pretzels and sweets. You carry it in your hand and can take it to your seat. The left mouse button takes a bite or a sip. Hold the button and let go to throw what you have. Popcorn scatters, and a drink leaves a puddle.
- **Money** is only for the cinema: you come in with $20, and when you have less, you find another dollar every 30 seconds. The games pay up to $3 for a good round.
- **Games:** the lobby has eight arcade cabinets with three games, a claw machine full of soft toys, and an air hockey table for two, or for one against a robot. F starts a game and leaves it, and everybody else can watch. The five best scores of each arcade game are kept in `config\CinemaScores.txt` on the server.
- **Foosball** is for up to four: two on each side share the rods, and an empty side is played by the machine. Move the mouse to push and turn the rods, and kick with the left mouse button or Space. The first to 5 wins.
- **The photo booth** has room for two. W and S change what is behind you, A and D what you wear, and Space takes four photos. The strip comes out at the front, and the latest ones hang on the wall beside the booth. While you look at yours, the left mouse button saves it to `Puck Palace` in your pictures folder.
- **The All-Seeing Goalie** in the corner tells your fortune when you press F. The card is for everybody to read.
- Who doesn't want to see films can switch off "Cinema screens" in the overlay's settings. That is a switch of its own: "Level screens" is only about the two at the rink.
- In the cinema the queue works even on a server that has `queue_enabled` and `screens_enabled` off. `queue_allowed_sites` and `max_item_seconds` still count.
- The film is at your volume in the hall, faint in the lobby, and silent in the street. The game's own volume sliders are for all other sounds.
- Spectators fly through the building. Bots walk in, most of them get something at the snack bar, and take a seat.
- Players without the mod, or with a version from before the cinema, only see an empty rink, and they still turn with A and D. The server tells them in chat what they need. With version 1.3 or 1.4 one can be in the same cinema, but without the balcony, the foosball table, the photo booth and the fortune teller.
- To start a server in the cinema, set `gameMode` to `cinema` in its `server_config.json`.
- Other mods with game modes of their own work next to it, and `/mode` lists theirs too. It also works next to OpenWorldPracticeMod, and next to CompetitiveAdjustments with a resized rink.

## Ad-block (uBlock Origin)

WebView2 can load Chromium browser extensions (runtime 119 or newer). The mod takes the first folder in `native/x64/extensions/` that has a `manifest.json`.

To install uBlock Origin:

```
pwsh native/fetch-ublock.ps1
```

The script pulls the latest `uBlock0_*.chromium.zip` from [gorhill/uBlock](https://github.com/gorhill/uBlock) releases and unpacks the contents (including `manifest.json`) into `native/x64/extensions/ublock0/`. Run it again to get the newest release.

If the log says "The ad blocker could not be loaded", the player's WebView2 runtime is too old: they need a Windows Update or the [Evergreen Standalone runtime](https://developer.microsoft.com/microsoft-edge/webview2/). Without uBlock the mod still skips YouTube's ads by itself.

The browser keeps cookies, logins, its cache and the extension in `%LOCALAPPDATA%\WebsiteMOTD\Browser`. Until version 1.2 that was `%LOCALAPPDATA%\UnityWebView2`, which other games may use too; the mod leaves it alone. Deleting the folder while the game is closed resets the browser.

## Companion website

The mod works against a PHP backend on cPanel (`poncepuck.net`) that hosts the
MOTD content, player stats, Steam-login profiles, admin panel, and Discord
linking. That code is kept in a sibling repo (`Poncepuck.net/`)
and isn't required for the mod to run — any URL in `motd_url` works.

## License

Personal project — no license declared. Ask before redistributing.
