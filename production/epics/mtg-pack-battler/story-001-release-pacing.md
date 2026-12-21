# Story 001: Release pacing: pack timer and top bar

> **Epic**: MTG Pack Battler
> **Status**: Ready
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**:

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief MVP feature 4 (Release pacing: 1 pack per 6 h)

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.27f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

*From the brief's Goal & fail state and the Features item, plus the author's pacing decision (4 packs per day = 1 pack per 6 h; unlimited in the dev build):*

- [ ] In a release build, opening a pack costs 1 pack from a stock that regenerates by 1 every 6 hours (4 per day).
- [ ] In the editor and in debug/dev builds, pack opening stays unlimited (as today).
- [ ] With an empty stock, the open button is disabled and the time until the next pack is shown.
- [ ] A top bar shows the pack stock with a countdown to the next pack, and the Wonder Pick energy as icons (max 5, plus a "+" for more).
- [ ] Every Wonder Pick row shows its cost ("1 Energie").
- [ ] The stock and its timer survive an app restart; a clock set back never grants extra packs and never takes packs away.
- [ ] The rule lives in `Core` without Unity references and never reads the clock itself (`now` is passed in), like `Energy`.
- [ ] EditMode tests cover: regeneration over time, full stock, clock set back, spending at 0.
- [ ] A retained screenshot of the top bar (stock, empty state, countdown) is in `production/qa/evidence/`.

**Open question (INTENT UNKNOWN):** maximum number of packs that can be stored. Decide with the author before implementing.

---

## Implementation Notes

`Assets/_Scripts/Core/Energy.cs` already implements "stored value + since timestamp, +1 per interval, max N" with the clock passed in. Reuse or generalise it instead of writing a second timer. Persistence for energy is in `PackOpeningController` (`EnergyKey`, `EnergySinceKey` in PlayerPrefs). Test UI clicks through the EventSystem raycast, not only `onClick.Invoke()` (project rule in `CLAUDE.md`).

---

## Out of Scope

*Handled by neighbouring stories — do not implement here:*

- Story 002: the battle
- Wonder Pick skip button (separate polish item, not in the brief's Features)

---

## Files

- `Assets/_Scripts/Core/Energy.cs` (reuse or generalise)
- `Assets/_Scripts/Unity/PackOpeningController.cs`
- `Assets/_Scripts/Unity/MainMenu.cs` (top bar)
- `Assets/_Scripts/Unity/WonderPickView.cs` (cost pill)
- `Assets/_Scripts/Tests/EnergyTests.cs` (plus tests for any new Core type)

---

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`.*

**Story Type**: Integration
**Required evidence**: EditMode test (EditMode tests live in `Assets/_Scripts/Tests`) OR playtest note, plus the UI screenshot named in the criteria.

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: None
- Unlocks: None
