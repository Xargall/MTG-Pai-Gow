# Story 002: Pai Gow battle against the AI

> **Epic**: MTG Pack Battler
> **Status**: Ready
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**:

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief MVP feature 5 (Pai Gow battle vs the AI; low priority)

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.27f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

*From the author's battle rules (project notes, confirmed by the author) and the brief's Features item:*

- [ ] Player and the AI each open one pack of the same series.
- [ ] Each side builds 4 mini-decks of 3 cards from its own pack; lands and spells may sit in a mini-deck (the player decides).
- [ ] The match has 4 rounds; each round the player picks which mini-deck fights.
- [ ] Each round has 5 life per side (20 total); mana is unlimited (no stack, no priority).
- [ ] The winner takes both packs into their collection; the loser gets nothing; on a draw each keeps their own pack.
- [ ] The AI builds its decks and picks its deck per round with a simple AI.
- [ ] The match rules live in `Core` without Unity references and have EditMode tests (round result, match result, pack transfer incl. draw).
- [ ] A battle UI lets the player build decks, play the 4 rounds and see the result; a retained screenshot of each screen is in `production/qa/evidence/`.
- [ ] Taking the packs updates the saved collection.
- [ ] All battle texts come from the localisation tables (German and English, story 004).
- [ ] The battle is entered through a 4th tab in the bottom bar, next to Wonder Pick (author's decision, 2026-12-21); the bar stays readable with 4 tabs (270 px each, "WUNDERWAHL" label re-fitted).

**Rules decided by the author (2026-12-23):**
- A mini-deck's attack is the sum of its creatures' power, its defense the sum of their toughness. Each non-creature spell adds +1 attack, lands add nothing. Later extension: recognise common effects in the card text.
- A round is an exchange of blows: both deal `attack - enemy defense` (not below 0) at the same time, repeated until a side has no life left. If nobody gets through, or both fall together, the round is a draw.
- The match goes to the side with more round wins; with equal wins the higher remaining life over all rounds decides; still equal is a draw (each keeps their own pack).
- The AI builds its mini-decks at random and picks them in random order.
- A battle costs the player 1 pack from the stock.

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

## Rules added in the polish round (2026-12-23)

- Before the player picks a deck, the AI's next deck shows one card.
- Keywords of fighting cards count: Flying (its power ignores the defense unless the other deck has Flying or
  Reach), First strike / Double strike (hits first, a felled side does not hit back), Lifelink (heals 1 per blow
  that hurts, up to 5), Deathtouch (at least 1 damage).
- A round stops after 10 blows; then more remaining life wins it.
- The author approved "the AI shows a card, then keywords"; the exact effect of each keyword is a first proposal.

## Rules changed after the comparison with the real format (2026-12-28)

This replaces the exchange of blows, the summed attack/defense and the life tie-break above.
Sources and numbers: `design/research/pai-gow-rules.md`.

- Three lanes: card i of a mini-deck faces card i of the other; the player may reorder the laid cards before the fight.
- The sides attack in turns, the player starts rounds 1 and 3. The creature opposite blocks; an unblocked one hits the life.
- Fallen creatures stay down, damage heals at the end of a turn, a stalemate (or 20 turns) is a draw.
- Equal round wins are a draw, each keeps the own pack.
- Every non-creature spell gives the own creatures +1 attack.
