# Seek Browser

A small, quiet web browser for Windows: an unofficial port of [Search](https://github.com/driceroland/Search), Office Commun's open source Mac browser.
Search runs on the WebKit already in macOS; Seek runs on the WebView2 already in Windows, so the whole app is about 1 MB.

![Seek](docs/seek.png)

## Download

**[SeekBrowser-Setup.exe](https://github.com/skibididomdomye123-ui/seek-browser/releases/latest/download/SeekBrowser-Setup.exe)** installs Seek for you alone, without administrator rights. If the PC is missing what Seek runs on, the setup fetches it from Microsoft, checks Microsoft's signature on it and installs it:

- **WebView2 Runtime**, the engine. Windows 11 and most Windows 10 PCs already have it.
- **.NET Framework 4.8**. Windows 10 (since 1903) and 11 already have it. This one asks for administrator rights.

Prefer no installer? Take the zip from the [releases](https://github.com/skibididomdomye123-ui/seek-browser/releases/latest), unpack it and run `Seek.exe`. Needs 64-bit Windows 10 or 11.

The setup isn't code-signed, so SmartScreen may say "Windows protected your PC". Choose *More info*, then *Run anyway*. SHA-256 sums are with each release.

Setup's switches: `/S` silent, `/nodesktop`, `/open`, `/D=folder`. Uninstall from Windows' Settings → Apps; your data stays unless you remove it with `Uninstall.exe /uninstall /S /wipe`.

## What it does

Tabs on the side or on top, spaces, split view, reading mode, floating video, ad and tracker blocking, per-site dark mode and styles, hiding parts of a page for good, private tabs, bookmarks and history, Chrome Web Store extensions, page translation, and links copied without their tracking parts.

## Keys

| | |
|---|---|
| `Ctrl+L` address · `Ctrl+T` new tab · `Ctrl+W` close · `Ctrl+Shift+T` reopen | `Ctrl+K` search tabs · `Ctrl+Tab` last used · `Ctrl+1`–`9` jump |
| `Ctrl+S` fold the sidebar · `Ctrl+Shift+S` tabs on the side or on top | `Ctrl+Alt+N` split view · `Alt+1`–`9` spaces |
| `Ctrl+Shift+R` reading mode · `Ctrl+Shift+H` hide something for good | `Ctrl+Shift+P` float the video · `Ctrl+Shift+D` darken a site |
| `Ctrl+F` find · `Ctrl+Y` history · `Ctrl+Shift+J` downloads | `Ctrl+Shift+N` private tab · `Ctrl+,` settings |
| `F11` full screen · `Esc` stop loading | `Shift+Esc` memory, tab by tab |

Every shortcut can be changed in Settings → Keyboard. Type `>` in the address field for every command, among them Close Empty Tabs, Close Duplicate Tabs, Sort Tabs by Site, Bookmark All Tabs and Recently Closed.

## Dragging

Hold any empty part of the window to move it: the strip above the page, the column, the background of a new tab, or a button pulled instead of clicked. Drag a tab along the others to reorder it, off the column to give it a window of its own, and over another window's tabs to put it there. The page is not loaded again.

## Language

English and Vietnamese (Settings → General). The words are in `ui/vi.txt`.

## Memory

An empty tab costs nothing. A page you leave hands back what it isn't using after a few seconds and stops running after 45; after five minutes, or two when many are loaded, it sleeps and is loaded again when you return. Settings → Tabs has how soon, and how many pages are kept loaded. "Keep this site awake", in a tab's menu, leaves a site out of all this.

Seek and its engine also hand back to Windows what starting up and loading leave behind, whenever you pause or go to another app. Measured on one Windows 11 PC, in private working set of all of Seek's processes together: an empty tab went from 91 MB to 31 MB after 40 seconds, one simple page from 114 MB to 43 MB. It climbs again as you use it. What the engine has reserved (commit) hardly changes. While you scroll or something plays it goes a little at a time, oldest first, so that nothing stutters. A page's scripts get less room for scraps, and what it loaded isn't kept in memory once nothing shows it. *Free Memory Now* does the same at once.

Everything Seek keeps is in `%LOCALAPPDATA%\Seek Browser` (`%LOCALAPPDATA%\Seek` if you began with an early version). Delete that folder and it is as new.

The foot of the column shows what Seek and its engine use together, memory and processor. Click it, or press `Shift+Esc`, for the parts. Settings → Tabs turns it off.

## Blocking ads

The engine stops ads and trackers by itself, from Seek's own short list and from [EasyList and EasyPrivacy](https://easylist.to/). Seek fetches those two from easylist.to a few seconds after it first opens and again every four days, while blocking is on; nothing about you goes with the request. They are their authors' work (GPLv3 or CC BY-SA 3.0) and are not part of this repository. Private tabs, where the engine runs no extensions, use the short list only. Ads inside YouTube's own videos need more than this: Settings → Browsing adds uBlock Origin Lite.

## Updates

Settings → About → Check for updates asks GitHub, and only when you press it. Extensions have the same button in their own panel.

## Building

`powershell -ExecutionPolicy Bypass -File build.ps1 -Setup` makes `dist\` and `SeekBrowser-Setup.exe`. It fetches Microsoft's compiler and WebView2 library from nuget.org; nothing is installed.

## Licence

MIT, see [LICENSE](LICENSE). WebView2's loader and library are Microsoft's, under their own licence, which comes with each release. The design, the behaviour and part of the block list come from Search, © 2026 Office Commun.
"Search" and its icon are theirs and are not used here. Seek is not made, endorsed or supported by them.
