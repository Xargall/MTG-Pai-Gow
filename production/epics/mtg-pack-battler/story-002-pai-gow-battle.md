# Story 002: Pai Gow battle against Kai

> **Epic**: MTG Pack Battler
> **Status**: Ready
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**:

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief MVP feature 5 (Pai Gow battle vs Kai; low priority)

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.27f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

*From the author's battle rules (project notes, confirmed by the author) and the brief's Features item:*

- [ ] Player and Kai each open one pack of the same series.
- [ ] Each side builds 4 mini-decks of 3 cards from its own pack; lands and spells may sit in a mini-deck (the player decides).
- [ ] The match has 4 rounds; each round the player picks which mini-deck fights.
- [ ] Each round has 5 life per side (20 total); mana is unlimited (no stack, no priority).
- [ ] The winner takes both packs into their collection; the loser gets nothing; on a draw each keeps their own pack.
- [ ] Kai builds his decks and picks his deck per round with a simple AI.
- [ ] The match rules live in `Core` without Unity references and have EditMode tests (round result, match result, pack transfer incl. draw).
- [ ] A battle UI lets the player build decks, play the 4 rounds and see the result; a retained screenshot of each screen is in `production/qa/evidence/`.
- [ ] Taking the packs updates the saved collection.
- [ ] All battle texts come from the localisation tables (German and English, story 004).
- [ ] The battle is entered through a 4th tab in the bottom bar, next to Wonder Pick (author's decision, 2026-12-21); the bar stays readable with 4 tabs (270 px each, "WUNDERWAHL" label re-fitted).

**Open questions (INTENT UNKNOWN), decide with the author before implementing:**
- How lands and spells score in a round (author's earlier proposal, NOT confirmed: only creatures fight, lands count nothing, each spell gives +1/+1 to its mini-deck).
- How Kai builds decks (random, by power, ...).

---

## Implementation Notes

Keep `Core` free of Unity references (asmdef `noEngineReferences`). Card data: `Card` already has power/toughness (null for lands and spells). Collection updates go through `Core/Collection` and `CollectionStore`. Pass `Random` in, as `PackGenerator` does, so tests are deterministic.

---

## Out of Scope

*Handled by neighbouring stories — do not implement here:*

- Story 001: release pacing
- Online or multiplayer battles (brief: out of scope)

---

## Files

- `Assets/_Scripts/Core/` (new battle types)
- `Assets/_Scripts/Unity/` (battle UI and controller)
- `Assets/_Scripts/Tests/` (battle tests)

---

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`.*

**Story Type**: Integration
**Required evidence**: EditMode tests (`Assets/_Scripts/Tests`) OR playtest note, plus UI screenshots named in the criteria.

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: story 001 (screen control and safe-area bar; planned after it by the brief's Build order), story 004 (localisation keys)
- Unlocks: None
