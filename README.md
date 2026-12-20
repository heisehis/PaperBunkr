<div align="center">
  <img src="site/src/assets/logo.png" alt="" width="96">
  <h1>PaperBunkr</h1>
  <p><strong>Your comics, manga and books in one Windows library and reader.<br>It runs on your PC. No server, no account.</strong></p>
  <p>
    <a href="https://github.com/heisehis/PaperBunkr/releases/latest"><strong>Download for Windows</strong></a>
    · <a href="https://heisehis.github.io/PaperBunkr/">Website</a>
    · <a href="https://heisehis.github.io/PaperBunkr/docs/">Docs</a>
    · <a href="CHANGELOG.md">Changelog</a>
  </p>
  <img src="site/src/assets/shots/home.png" alt="PaperBunkr Home with today's picks and continue reading" width="900">
</div>

## Start in three steps

1. Run the installer from the [latest release](https://github.com/heisehis/PaperBunkr/releases/latest). The .NET runtime is included. Needs Windows 10 or later.
2. Add the folders that hold your comics and books.
3. Read.

## What it does

| | |
| --- | --- |
| **Reads** | CBZ, CBR and PDF comics · EPUB, PDF, FB2, MOBI and AZW3 books |
| **Reading** | Spreads, continuous scroll, right-to-left, guided view, bookmarks, history |
| **Organises** | Series, collections, Smart Lists, reading lists, metadata editing |
| **Looks after** | Missing files, duplicates, items that need review |
| **Goes further** | Story events, continuity, insights, themes, plugins |

<table>
  <tr>
    <td width="50%"><img src="site/src/assets/shots/library.png" alt="Library of comic series"></td>
    <td width="50%"><img src="site/src/assets/shots/detail.png" alt="A series page"></td>
  </tr>
  <tr>
    <td width="50%"><img src="site/src/assets/shots/continuity.png" alt="A continuity and its timeline"></td>
    <td width="50%"><img src="site/src/assets/shots/lists.png" alt="Reading lists"></td>
  </tr>
</table>

## Connects to

Every connection is optional and uses your own account or key.

- **Comic data:** [ComicVine](https://comicvine.gamespot.com), [Metron](https://metron.cloud), [Grand Comics Database](https://www.comics.org) (data CC BY-SA 4.0), [Wikidata](https://www.wikidata.org). VerseDB arrives in the next release.
- **Trackers:** AniList, MyAnimeList, MangaBaka, MangaDex, Kitsu, MangaUpdates, Shikimori, Bangumi.
- **Books:** Open Library, Google Books.

## Coming from ComicRack CE?

PaperBunkr imports series, issues, metadata and reading progress from `ComicDb.xml`, and leaves your ComicRack install untouched. [How to import](https://heisehis.github.io/PaperBunkr/docs/importing-from-comicrack-ce/).

## Beta

Built by one developer. Keep backups of your library and report problems in [Issues](https://github.com/heisehis/PaperBunkr/issues).

## Build from source

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
dotnet run --project src/Paperbunkr.App/Paperbunkr.App.csproj
```

For the installer, install [Inno Setup 6](https://jrsoftware.org/isdl.php), then run `pwsh installer/BuildInstaller.ps1`.

## Open source

PaperBunkr is free software under the [AGPL-3.0](LICENSE). It is inspired by [ComicRack Community Edition](https://github.com/maforget/ComicRackCE) and built with [Avalonia](https://github.com/AvaloniaUI/Avalonia), [.NET](https://github.com/dotnet/runtime), SQLite, 7-Zip, ONNX Runtime and others listed in the [third-party notices](THIRD-PARTY-NOTICES.md).

[Contributing](CONTRIBUTING.md) · [Privacy](PRIVACY.md) · [ComicVine and Metron notice](COMICVINE_NOTICE.md)
