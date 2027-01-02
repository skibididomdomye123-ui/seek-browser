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
| `Ctrl+D` bookmark · `Ctrl+S` save the page · `Ctrl+Shift+K` duplicate the tab | `Ctrl+P` print · `Ctrl+G` find next |
| `Ctrl+Alt+S` fold the sidebar · `Ctrl+Shift+S` tabs on the side or on top | `Ctrl+Alt+N` split view · `Alt+1`–`9` spaces |
| `Ctrl+Shift+R` reading mode · `Ctrl+Shift+H` hide something for good | `Ctrl+Shift+P` float the video · `Ctrl+Shift+D` darken a site |
| `Ctrl+F` find · `Ctrl+Y` history · `Ctrl+Shift+J` downloads | `Ctrl+Shift+N` private tab · `Ctrl+,` settings |
| `F11` full screen · `Esc` stop loading | `Shift+Esc` memory, tab by tab |

Up to 1.07, `Ctrl+D` duplicated the tab and `Ctrl+S` folded the sidebar; they now do what they do in other Windows browsers. A page that saves by itself, an online editor for one, gets `Ctrl+S` first. While finding, `Enter` and `↓` go to the next match, `Shift+Enter` and `↑` to the one before.

Every shortcut can be changed in Settings → Keyboard. Type `>` in the address field for every command, among them Close Empty Tabs, Close Duplicate Tabs, Sort Tabs by Site, Bookmark All Tabs and Recently Closed.

## Dragging

Hold any empty part of the window to move it: the strip above the page, the column, the background of a new tab, or a button pulled instead of clicked. Drag a tab along the others to reorder it, off the column to give it a window of its own, and over another window's tabs to put it there. The page is not loaded again.

## Language

The first time it opens, Seek asks for the language, the look, the search engine and whether to bring bookmarks over. Type `seek://setup` to have those choices again.

English and Vietnamese (Settings → General). The words are in `ui/vi.txt`.

## Reading mode

`Ctrl+Shift+R` keeps an article's words and pictures. On a front page it lists the headlines instead, each with its picture, source and time, and a headline you open stays in reading mode. Text size and background (light, sepia, dark) are at the top right; `Esc` leaves.

## Hiding parts of a page

`Ctrl+Shift+H`, then click what you don't want to see. It stays hidden on that site after Seek is closed, on its other pages too. Undo (`Ctrl+Z`) works there even for what was hidden long ago, "All hidden here" lists everything, and among things of a kind one click hides them all.

## Opening and closing

Seek opens on one empty tab. The tabs from last time are under Recently Closed (`Ctrl+Shift+T` brings them back one by one), and pinned tabs stay; Settings → General has "Last time's tabs" for those who want them back at once. Closing the last window ends Seek and every process of its engine; nothing is left running.

Closing a tab, or Seek, asks first only when the page says that something you wrote there isn't saved. A tab you reopen comes back in its place, scrolled where it was, with its way back.

## Memory

An empty tab costs nothing. A page you leave hands back what it isn't using after a few seconds and stops running after 45; after five minutes, or two when many are loaded, it sleeps and is loaded again when you return. Settings → Tabs has how soon, and how many pages are kept loaded. "Keep this site awake", in a tab's menu, leaves a site out of all this.

Seek and its engine also hand back to Windows what starting up and loading leave behind. Measured on one Windows 11 PC, in private working set of all of Seek's processes together: an empty tab went from 88 MB to about 45 MB within 30 seconds. What the engine has reserved (commit) hardly changes. It goes a little at a time, oldest first, and stops at what is being used, so that nothing stutters and the figure stays steady. The ad lists are read by a second Seek that lives for a few seconds, and what it took goes with it. A page's scripts get less room for scraps, and clear them away within seconds of your leaving the page, or once it is in and nobody has touched anything for a while. What it loaded isn't kept in memory once nothing shows it. *Free Memory Now* does the same at once.

Everything Seek keeps is in `%LOCALAPPDATA%\Seek Browser` (`%LOCALAPPDATA%\Seek` if you began with an early version). Delete that folder and it is as new.

The foot of the column shows what Seek and its engine use together, memory and processor. Click it, or press `Shift+Esc`, for the parts. Settings → Tabs turns it off.

Settings, the menu and finding on a page are drawn by Seek itself, without the engine. Settings is a window of its own: it stays beside the page while you read. Web pages, the column, the address box and the lists still run on WebView2.

What a page asks comes up in Seek's own cards, not Edge's: messages, permissions, signing in, opening an app, and whether to keep a download that Microsoft SmartScreen doesn't vouch for. Permissions you gave are on the site's card, behind the lock. Saved passwords, the print preview and the PDF toolbar are still the engine's.

## Saving a page

`Ctrl+S` saves the page in one file (`.mhtml`), as it looks at that moment; Seek, Edge and Chrome open it. The choice "with its pictures and scripts" makes an `.html` file and a folder. Opened again, its scripts run again, and a page that builds itself with them, example.org for one, can then show things twice. Every browser with this engine does that.

## PDFs

PDFs open in the viewer that comes with WebView2. Its Contents button lists the chapters when the file has an outline, with page thumbnails one button away. When the file has none, the same panel shows the thumbnails, still under the heading "Table of Contents". That heading is Microsoft's, and Seek can't change it.

## Blocking ads

The engine stops ads and trackers by itself, from Seek's own short list and from [EasyList and EasyPrivacy](https://easylist.to/). Seek fetches those two from easylist.to a few seconds after it first opens and again every four days, while blocking is on; nothing about you goes with the request. They are their authors' work (GPLv3 or CC BY-SA 3.0) and are not part of this repository. Private tabs, where the engine runs no extensions, use the short list only. What the lists hide on one site only is hidden there too, and where they leave something alone, so does Seek.

YouTube sends its ads from its own address, inside the answer that describes the video. Seek takes them out of that answer before the player reads it, in videos, Shorts and embedded players. YouTube then often makes the player wait before the video starts, mostly four to ten seconds; that wait is its server's and can't be skipped. YouTube changes how it does this from time to time, so an ad may come back until Seek is updated. For still more, Settings → Browsing adds uBlock Origin Lite.

## Updates

Settings → About → Check for updates asks GitHub, and only when you press it. Extensions have the same button in their own panel.

## Building

`powershell -ExecutionPolicy Bypass -File build.ps1 -Setup` makes `dist\` and `SeekBrowser-Setup.exe`. It fetches Microsoft's compiler and WebView2 library from nuget.org; nothing is installed.

## Testing

`node tests/download.mjs`, `node tests/find.mjs`, `node tests/keys.mjs`, `node tests/memory.mjs`, `node tests/pause.mjs`, `node tests/save.mjs` and `node tests/talk.mjs` (Node 22 or later, nothing to install) start the Seek in `dist\`, or the one `SEEK_EXE` names, with data of its own in a temporary folder. `--web` after the first also tries it on example.org and Wikipedia.

## Licence

MIT, see [LICENSE](LICENSE). WebView2's loader and library are Microsoft's, under their own licence, which comes with each release. The design, the behaviour and part of the block list come from Search, © 2026 Office Commun.
"Search" and its icon are theirs and are not used here. Seek is not made, endorsed or supported by them.
