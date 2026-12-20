# VerseDB releases in Wanted

Spec 3, second slice. The This week and Releases tabs show VerseDB releases beside the primary list (Metron, or ComicVine).

## Fetch

`GET issues?release_date_from&release_date_to&include=series&languages=en&sort=release_date&direction=asc&limit=100`, following `links.next`, at most 60 pages. Each issue carries its series (publisher, start year, publication type), so no per-series lookups are made. A failed page fails the whole VerseDB fetch, so nothing is removed on partial data, and never fails the primary refresh. VerseDB offers no price in this list, so VerseDB rows are unpriced.

It runs inside the weekly releases task and the per-week fetch whenever a VerseDB token is saved. With no Metron or ComicVine login, VerseDB is the only source. Removing the token removes the VerseDB rows on the next refresh.

## Storage

`PullListReleases` and `ReleaseSeries` are already keyed by provider. `Store` now only replaces rows of its own provider, except that a switch between Metron and ComicVine still drops the old primary's rows. No migration.

## Merge

A VerseDB release and a primary release are one issue when the series names match (`SeriesNames.Same`), the issue numbers are equal and the store dates are at most 3 days apart. The primary row is shown; it counts as followed or requested if either side is; hiding it hides both.

## Tags

When VerseDB rows exist, every release tile is tagged "Metron", "VerseDB" or "Metron + VerseDB".

## Not covered

Matching a Metron-followed series to a VerseDB-only release, VerseDB prices and FOC-only discovery.
