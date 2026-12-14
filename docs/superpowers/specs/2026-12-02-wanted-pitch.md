# Wanted pitch (2026-12-02)

Status: all ten designed and built 2026-12-02 except following creators and characters (cut). See the redesign design and plan. Anything picked goes through brainstorming + grilling first (CLAUDE.md).

## Where Wanted stands

- Three tabs: **Queue** (wanted issues by stage: Wanted, Snatched, Downloading, Imported, Failed, Ignored, with Grab, Retry,
  "I have this"), **Series** (tracked and followed series, Track a series search) and **Releases** (one week per page, calendar,
  publisher / Followed only / Show hidden filters, Request, Follow, Hide, FOC dates).
- The header's only primary action is **Search now**, which runs the Prowlarr search and refuses while acquisition is off.
- Since 2026-12-02 the weekly list comes from the "Fetch weekly releases" task, which needs only Metron. The rest of the screen is
  still built around the download pipeline: the Queue tab opens first and the "automatic searching is off" notice sits on top of it.

The user's direction: Wanted must stand on its own with a Metron login. Prowlarr and other services come afterwards, as optional ways
for an issue to arrive.

## Ten ideas

1. **Wanted without a download service (the redesign's backbone).** Split "what I want" from "how it arrives". With only Metron, the
   screen is a complete pull-list tool. The header action depends on what's set up: *Refresh releases* with no download service,
   *Search now* once one is connected. A slim setup strip shows Metron ✓ → weekly list ✓ → download service (optional), in place of the
   "automatic searching is off" notice.
2. **"This week" landing view.** The screen opens on a weekly digest instead of the Queue: issues from followed series out this week,
   new #1s, FOC deadlines in the next 7 days, and what arrived in the library since last week. The same digest feeds a Home card and a
   Wednesday Activity Center notice ("6 new from your pull list today").
3. **New #1s and new series spotlight.** Mark #1 issues and series that started this month on the Releases shelf, with a "New series"
   filter chip and one-click Follow. This is how most people discover what to add to a pull list.
4. **FOC planner and shop pull sheet.** We already store FOC dates. A "Final order cutoff" list for followed series plus anything you
   flag, with **Copy pull sheet** / export as a plain list for a local comic shop pull box. Useful to anyone who buys physical
   issues, even with no downloads at all.
5. **One pull list with Metron.** Metron account sync already moves the pull list and wish list. Show it on the shelf ("on your Metron pull
   list"), and make Follow here and the Metron pull list the same thing, so following on the phone or the website shows up here.
6. **Format and variant awareness.** Releases shows every item Metron lists. Add chips for Issues / Collected editions / One-shots and
   hide variants and reprints by default; follow rules can say "main issues only". (Metron's series type and variant data exist; we
   read variants from issue detail but not from the weekly list, so this needs a check of what the list endpoint returns.)
7. **Fill the gaps from everywhere.** Library Health's Collection gaps, a series' missing issues and a reading list's missing issues
   each get **Request all missing**, previewed before it adds anything, so Wanted becomes the single inbox for "things I don't
   have yet".
8. **Smarter follow rules.** Per series: main issues only, skip variants, stop after issue N, pause when the series ends (the
   `SeriesStatusChanged` signal already exists). Plus **follow a creator or character** from Metron credits: "everything Tom King
   writes" shows up on the shelf with a reason label.
9. **Weekly cost.** Metron issues carry a cover price (we don't read it yet). Show "This week's pull: 7 issues, $31.93" and a monthly
   total. Mostly for physical buyers, and a cheap add once the field is read.
10. **Arrival and read-next handoff.** When a wanted issue lands in the library, by download or because you added the file, move it to an
   "Arrived" strip with its cover and a **Read** button, and hand it to Home's Up next. That closes the loop between wanting and
   reading.

## Redesign direction

Reorganise the screen around wanting, not downloading:

| Tab | Holds | From today's screen |
|---|---|---|
| **This week** (default) | Digest: followed releases, new #1s, FOC soon, arrived | new (ideas 2, 3, 4, 10) |
| **Releases** | The week shelf and calendar, with format chips | Releases, plus idea 6 |
| **Pull list** | Followed and tracked series, follow rules, creator follows | Series, plus ideas 5 and 8 |
| **Queue** | Wanted issues and their stages | Queue; the download stages appear only once a download service is connected |

Header: state-aware primary action (idea 1) and the setup strip. Open questions for the grilling round: whether Queue stays a tab or becomes a
section of This week when no download service exists; how much of the digest belongs on Home; whether creator follows (idea 8) are in
scope for the first slice.

Suggested slices if all ten are taken: (A) ideas 1 and 2 plus the tab restructure; (B) ideas 3, 4 and 6; (C) ideas 5 and 8; (D) ideas 7, 9 and 10.
