# Changelog

## 0.2.2 — 2026-12-13

- Added per-turn and per-session cost estimates using the saved model rates.
- Added per-model session aggregation, so mixed-model sessions use each model's configured rates.
- Kept USD and CNY totals separate and marked estimates partial when a rate or token category is unavailable.
- Added cache-write usage parsing where local logs expose those counters.
- Kept existing 0.2.1 settings storage so saved model prices and preferences carry forward.
- Added an automatically playing GIF preview to the GitHub README and retained the MP4 download.

## 0.2.1 — 2026-12-12

- Replaced the system-tray workflow with an in-panel settings and exit experience.
- Added a settings page for composer placement, session startup and host-exit behavior.
- Added per-model input, output, cache-read and cache-write price fields with USD/CNY selection.
- Added optional Codex hooks for following active sessions and starting the companion on session start.
- Improved the context dial, compact layouts, session picker and dashboard transitions.
- Kept local log reading and settings storage on the user's machine.

## 0.2.0

Earlier preview release. See the repository history for its source snapshot.
