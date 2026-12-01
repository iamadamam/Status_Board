# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](https://semver.org/).

## [1.3.0] - 2026-12-01

### Added

- **Import settings from another copy…** in Settings › Profiles and on the first screen of first-time setup. Choose the
  folder of an older copy and each of its profiles (vendors, groups, theme and the rest) is added here as a new profile,
  with its uploaded logos. Nothing in either copy is replaced or deleted.

### Fixed

- Uploaded logos used only by a profile that wasn't open could be deleted when the open profile loaded its logos.

## [1.2.0] - 2026-12-01

### Added

- Tiles fill in as each vendor answers, so one slow status page no longer holds the whole board back.
- Problem tiles show how long the outage has lasted (e.g. "for 2h 14m"), updated every minute.
- A tile glows briefly in its new colour when its status changes. It never glows on first load or when a feed can't
  be reached.
- A 24-hour history strip on every tile: 48 half-hour blocks coloured by the worst status seen, kept in
  `history.json` next to the exe.
- Every few minutes the header clock briefly shows how far through the year we are. It can be turned off, and its
  interval set (1–60 minutes), in Settings.
- Obsidianite theme: violet-black with a cyan accent.

### Changed

- Faster startup: the release build is compiled ahead of time (ReadyToRun). The exe grows from about 118 MB to 135 MB.
- On first launch the header says "Checking vendor status… n of N checked" until every vendor has answered.

## [1.1.0] - 2026-11-24

### Changed

- The news ticker is 1.4× larger and the clock is bigger (time 45 pt, date 18 pt), for reading across a room.
- "Needs attention" chips are smaller, and each row of chips is centred.
- A partly filled last row of tiles is centred, as are group headings.
- Slightly less empty space in the header and status bar.

## [1.0.0] - 2026-11-22

First public release.

### Added

- Dashboard of 187 built-in public status sources, with a status bar, counters, "Needs attention" chips and a live
  incident news ticker.
- Tiles and list views, problems first, with a resizable details panel showing incident stages and affected components.
- Vendors pane: watch or hide vendors, narrow them to products, regions or components, and arrange them into groups.
- Add any Atlassian Statuspage, status.io page or RSS/Atom feed, plus website checks, ping checks and LibreNMS alerts.
- Profiles with first-run setup; System, Light, Dark, AMOLED and Hacker themes; custom vendor logos.
- TV mode for wall screens, with pinned counters and ticker, auto-scroll and idle-hiding controls.
- Tray icon coloured by overall status and optional change notifications.
- Portable, self-contained build that writes only to its own folder.
- Licensed under the PolyForm Strict License 1.0.0.
