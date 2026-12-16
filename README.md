<div align="center">
  <img src="src/Paperbunkr.App/Assets/paperbunkr-logo-source.png" alt="PaperBunkr logo" width="130">
  <h1>PaperBunkr</h1>
  <p><strong>Your comics. Your machine.</strong></p>
  <p>A Windows desktop library and reader for comics, manga and books you keep locally.</p>
  <p>
    <a href="https://github.com/heisehis/PaperBunkr/releases/latest"><strong>Download for Windows</strong></a>
    · <a href="https://heisehis.github.io/PaperBunkr/">Explore the website</a>
    · <a href="https://github.com/heisehis/PaperBunkr/wiki">Read the guides</a>
  </p>
  <p>
    <a href="https://github.com/heisehis/PaperBunkr/releases"><img alt="Latest release" src="https://img.shields.io/github/v/release/heisehis/PaperBunkr?include_prereleases&label=release"></a>
    <a href="LICENSE"><img alt="AGPL-3.0 license" src="https://img.shields.io/badge/license-AGPL--3.0-b64b1d"></a>
    <img alt="Windows" src="https://img.shields.io/badge/platform-Windows-25211c">
  </p>
</div>

---

PaperBunkr is for people who already have comic files and want one place to organise and read them. Install the app, add your folders, and build a library on your PC. There is **no server to run, account to create, or cloud library to maintain**.

It is a ground-up rewrite inspired by ComicRack Community Edition, with a path for importing a CE library. It is also for anyone starting with a folder of CBZs, CBRs or manga. PaperBunkr offers plenty of control over metadata, layouts, themes and reading; you can start with a folder and explore the deeper settings later.

<p align="center">
  <img src="docs/assets/home-current.png" alt="PaperBunkr Home with today's picks and local comics ready to read" width="900">
</p>

## What you can do

| Your collection | Your reading |
| --- | --- |
| Browse series, issues, books and collections | Read CBZ, CBR and PDF comics |
| Build Smart Lists and ordered Reading Lists | Read EPUB, PDF, FB2 and MOBI/AZW3 books |
| Edit metadata, with optional write-back | Use spreads, continuous scroll, right-to-left reading and guided view |
| Find missing files, duplicates and items needing review | Keep your place, bookmarks, notes and reading history |
| Choose themes, layouts and remappable shortcuts | Pick up from Home and follow a reading list |

<p align="center">
  <img src="docs/assets/library-current.png" alt="PaperBunkr library with comic series and cover art" width="900">
</p>

The app also has optional online metadata and manga tracking connections, a plugin system, automation, story events, continuity tools and reading insights. These are there when you want more than a basic library and reader.

<p align="center">
  <img src="docs/assets/reader-current.png" alt="Current PaperBunkr comic reader showing a comic page" width="900">
</p>

PaperBunkr is evolving quickly in beta. See the [changelog](CHANGELOG.md) for the latest released changes.

## Get started

1. Download the installer from the [latest release](https://github.com/heisehis/PaperBunkr/releases/latest). It includes the .NET runtime.
2. Install on Windows 10 or later.
3. Add the folders that hold your comics and books. PaperBunkr scans them into a local library.

Coming from ComicRack CE? Follow the [migration guide](https://github.com/heisehis/PaperBunkr/wiki/Importing-from-ComicRack-CE) to import your series, issues, metadata and reading progress from `ComicDb.xml`. Your ComicRack installation is left untouched.

PaperBunkr is **beta software** from a solo developer. Keep backups of your library and report rough edges in [Issues](https://github.com/heisehis/PaperBunkr/issues).

## Build from source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
dotnet build Paperbunkr.sln
dotnet run --project src/Paperbunkr.App/Paperbunkr.App.csproj
```

To build the Windows installer, install [Inno Setup 6](https://jrsoftware.org/isdl.php), then run `pwsh installer/BuildInstaller.ps1`.

## Project links

- [Website](https://heisehis.github.io/PaperBunkr/) · [Wiki and guides](https://github.com/heisehis/PaperBunkr/wiki) · [Release notes](CHANGELOG.md)
- [Contributing](CONTRIBUTING.md) · [Privacy](PRIVACY.md) · [ComicVine notice](COMICVINE_NOTICE.md)
- Licensed under the [GNU Affero General Public License v3.0](LICENSE).

PaperBunkr is built with .NET and Avalonia UI. It stands on the work of ComicRack CE and the open-source libraries credited in [Third-party notices](THIRD-PARTY-NOTICES.md).
