export interface Service {
  name: string;
  url: string;
  group: 'Comic data' | 'Trackers' | 'Books';
  color: string;
  does: string;
  needs: string;
  soon?: boolean;
  logo?: string;
  mono?: string;
  open?: string;
}

const files = import.meta.glob('../assets/logos/*.{svg,png}', { eager: true, query: '?url', import: 'default' }) as Record<string, string>;

export const logoUrl = (name?: string) => (name ? Object.entries(files).find(([path]) => path.includes(`/${name}.`))?.[1] : undefined);

export const SERVICES: Service[] = [
  { name: 'ComicVine', logo: 'comicvine', url: 'https://comicvine.gamespot.com', group: 'Comic data', color: '#7ddc6f', does: 'Scrapes series and issue details, covers, creators, characters and story arcs.', needs: 'Your own free API key.' },
  { name: 'Metron', logo: 'metron', open: 'GPL-3.0', url: 'https://metron.cloud', group: 'Comic data', color: '#3cc8ff', does: 'Metadata, the weekly release list, your Metron pull and reading lists, and MetronInfo.xml.', needs: 'Your own free account.' },
  { name: 'VerseDB', logo: 'versedb', url: 'https://versedb.com', group: 'Comic data', color: '#c58bff', does: 'Character, team, creator and publisher profiles, with links you review before they are saved.', needs: 'A VerseDB connection.', soon: true },
  { name: 'Grand Comics Database', mono: 'GCD', open: 'GPL-3.0', url: 'https://www.comics.org', group: 'Comic data', color: '#ffd23c', does: 'Optional download of series names, issue numbers, dates and series bonds. Data is CC BY-SA 4.0.', needs: 'Nothing. Matching runs on your PC.' },
  { name: 'Wikidata', logo: 'wikidata', open: 'CC0 data', url: 'https://www.wikidata.org', group: 'Comic data', color: '#ff9d2e', does: 'Suggests shared universes and which story events follow which.', needs: 'Nothing.' },
  { name: 'AniList', logo: 'anilist', url: 'https://anilist.co', group: 'Trackers', color: '#3cc8ff', does: 'Progress sync, manga metadata, creator bios and content type.', needs: 'Your AniList account.' },
  { name: 'MyAnimeList', logo: 'myanimelist', url: 'https://myanimelist.net', group: 'Trackers', color: '#6f8cff', does: 'Progress, score and finish date sync.', needs: 'Your account and an API client.' },
  { name: 'MangaBaka', logo: 'mangabaka', url: 'https://mangabaka.org', group: 'Trackers', color: '#ff6f91', does: 'Progress sync, series metadata, tags and content type.', needs: 'A personal access token.' },
  { name: 'MangaDex', logo: 'mangadex', url: 'https://mangadex.org', group: 'Trackers', color: '#ff7a45', does: 'Progress sync, series metadata, creator bios and content type.', needs: 'A personal API client and your login.' },
  { name: 'Kitsu', logo: 'kitsu', open: 'Apache-2.0', url: 'https://kitsu.app', group: 'Trackers', color: '#ff9d2e', does: 'Progress, score and finish date sync.', needs: 'Your Kitsu account.' },
  { name: 'MangaUpdates', logo: 'mangaupdates', url: 'https://www.mangaupdates.com', group: 'Trackers', color: '#7ddc6f', does: 'Progress sync.', needs: 'Your MangaUpdates account.' },
  { name: 'Shikimori', logo: 'shikimori', open: 'OSL-3.0', url: 'https://shikimori.one', group: 'Trackers', color: '#c58bff', does: 'Progress sync.', needs: 'Your account and an API client.' },
  { name: 'Bangumi', logo: 'bangumi', url: 'https://bgm.tv', group: 'Trackers', color: '#ffd23c', does: 'Progress sync.', needs: 'A personal access token.' },
  { name: 'Open Library', mono: 'OL', open: 'AGPL-3.0', url: 'https://openlibrary.org', group: 'Books', color: '#8fe3ff', does: 'Book details and covers.', needs: 'Nothing.' },
  { name: 'Google Books', mono: 'GB', url: 'https://books.google.com', group: 'Books', color: '#ffb37a', does: 'Book details.', needs: 'Nothing to start.' },
];

export const OPEN_SOURCE: { name: string; url: string; does: string; licence: string; logo?: string }[] = [
  { name: 'ComicRack Community Edition', url: 'https://github.com/maforget/ComicRackCE', does: 'The app that inspired this rewrite.', licence: 'Open source' },
  { name: 'Avalonia UI', url: 'https://github.com/AvaloniaUI/Avalonia', does: 'The whole interface.', licence: 'MIT', logo: 'avalonia' },
  { name: '.NET', url: 'https://github.com/dotnet/runtime', does: 'The runtime and Entity Framework Core.', licence: 'MIT', logo: 'dotnet' },
  { name: 'SQLite', url: 'https://sqlite.org', does: 'Your library database.', licence: 'Public domain', logo: 'sqlite' },
  { name: '7-Zip', url: 'https://www.7-zip.org', does: 'Opening comic archives.', licence: 'LGPL', logo: 'sevenzip' },
  { name: 'ONNX Runtime', url: 'https://github.com/microsoft/onnxruntime', does: 'Guided view panel detection on your PC.', licence: 'MIT', logo: 'onnx' },
  { name: 'ImageSharp', url: 'https://github.com/SixLabors/ImageSharp', does: 'Image handling.', licence: 'Apache-2.0' },
  { name: 'PDFium', url: 'https://pdfium.googlesource.com/pdfium/', does: 'PDF pages.', licence: 'BSD-3-Clause' },
  { name: 'DjVuLibre', url: 'https://djvu.sourceforge.net', does: 'DjVu pages.', licence: 'GPL' },
  { name: 'React', url: 'https://github.com/facebook/react', does: 'This website.', licence: 'MIT', logo: 'react' },
  { name: 'Astro', url: 'https://github.com/withastro/astro', does: 'This website.', licence: 'MIT', logo: 'astro' },
  { name: 'three.js', url: 'https://github.com/mrdoob/three.js', does: 'The 3D longbox.', licence: 'MIT', logo: 'threejs' },
];
