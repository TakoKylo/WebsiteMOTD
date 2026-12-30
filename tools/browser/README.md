# The in-game browser

`native/x64/MotdWeb.dll` puts pages into the game: it runs Microsoft's WebView2, which draws them, and hands their pictures to the mod as textures. The C# side of it is in [src/Browser](../../src/Browser), and [Native.cs](../../src/Browser/Native.cs) lists every call. None of this is needed to build the mod.

## Building it

With Visual Studio 2022 or its Build Tools, and "Desktop development with C++":

```
powershell -File build.ps1            # into native\x64, for the mod
powershell -File build.ps1 -Out out\dll -Test    # beside it, with the program that tries it
```

Microsoft's WebView2 SDK (1 MB of it ends up in the DLL) is fetched the first time. When a call changes, raise the version in `Exports.cpp` and `Native.cs`: the mod doesn't start a plugin of another version than its own.

## How it works

- **A thread of its own.** WebView2 wants a thread with a message loop. The game's thread only leaves orders for it and collects what has come, so nothing the browser does holds up a frame. Opening a page takes the game 0.05 ms.
- **Pictures** (`Picture.cpp`). The page isn't in a window. WebView2 draws it into a visual of `Windows.UI.Composition`, and Windows' own screen capture delivers each new picture as a texture. It is copied on the graphics card into one of five textures that the game's device can read as well. The game draws the newest finished one into a texture that stays the same.
- **Through memory** when the game doesn't draw with Direct3D 11. Under Direct3D 12 that costs it about 2 ms per picture.
- **The slow road** where Windows captures nothing: the browser is asked for one JPEG after the other, 15 to 20 a second.
- **Safe mode** (`Motd_Safe`) for a PC where the game has crashed with all this. Nothing but WebView2 itself is in the game then: no visuals, no capture, no graphics device, no shared textures. The pictures take the slow road. [WebViewGate.cs](../../src/WebViewGate.cs) decides about it, and `MOTD_PICTURES=slow` in the environment forces it.
- **Mouse and keyboard** go in as Chrome's developer tools would do it. WebView2's own way makes the browser take the keyboard away from the game at every click.
- **Messages** come back as text, `<word>:<rest>`: `ready`, `start`, `loaded`, `broken`, `url`, `title`, `history`, `js` (what a page's script says), `cursor`, `crashed`, `lost` (the browser has ended and is started again), `failed`.
- **Made-up addresses.** `Motd_Serve` answers for a page that isn't on the internet. The mod's stage is one: YouTube's and Twitch's players want to be on a page with a proper `https` address.

## Trying it without the game

`out\bench.exe` opens a page in a texture of its own, where nobody sees it, and says how many pictures came, how old they were, and what it cost.

```
cd out
bench.exe --dll %CD%\dll\MotdWeb.dll --profile %TEMP%\bench --page ..\test\page.html --seconds 7 --quiet
bench.exe --dll %CD%\dll\MotdWeb.dll --profile %TEMP%\bench --url https://www.youtube.com --shot page.bmp
```

| | |
|---|---|
| `--size 1920x1080`, `--scale 1.5` | the picture, and how many of its pixels go into one of the page's |
| `--bytes` | the way through memory |
| `--safe` | safe mode |
| `--input` | clicks, types, scrolls and drags on `page.html`, and says what arrived |
| `--kill` | ends the browser in the middle, and says how long it takes to come back |
| `--kill-until 1500` | ends every browser that starts in the first 1.5 seconds; the page has to come all the same |
| `--crash 3000` | two pages, whose processes are ended every 3 seconds; both have to go on drawing each time |
| `--opens 40` | that many pages one after the other, and which handles are left over |
| `--script`, `--every` | runs a script in the page, or the one in this file in every page and frame |
| `--serve <address>=<file>` | answers for a made-up address |
| `--loud` | with sound |

## Good to know

- While the display is off Windows puts together only four pictures a second. Measure with it on.
- By itself Windows leaves a 60th of a second between two captured pictures and then waits for the display: 48 a second at 144 Hz. `MinUpdateInterval` makes it 60 to 100.
- A profile belongs to one running browser. A second game with the same one can't start its browser, so tests set `WEBVIEW2_USER_DATA_FOLDER` to a folder of their own.
- The DLL stays in the game until it ends, also when the mod is switched off and on.
- Each page leaves about four handles behind, inside WebView2 and Windows' capture. Closing visuals and sessions in another order doesn't change that.
