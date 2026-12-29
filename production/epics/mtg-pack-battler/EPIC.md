# Epic: MTG Pack Battler

> **Source**: `design/game-brief.md` (workflow: minimal)
> **Goal**: A Pokémon-TCG-Pocket-style pack opener and collection app for Magic cards.
> **Scope**: the unbuilt Features of the brief, in its Build order.

## Stories

| # | Story | Type | Status | ADR |
|---|-------|------|--------|-----|
| 001 | Release pacing, top bar and UI foundation | Integration | Complete | N/A |
| 002 | Pai Gow battle against the AI | Integration | Ready | N/A |
| 003 | Android APK build | Integration | Ready | N/A |
| 004 | Localisation (German and English) | Integration | Complete | N/A |

Build order: 004 before 001 (the new top-bar strings use the localisation keys), then 002, then 003.

Built already (no story): pack opening, collection, Wonder Pick.
