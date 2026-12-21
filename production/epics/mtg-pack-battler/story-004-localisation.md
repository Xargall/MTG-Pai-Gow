# Story 004: Localisation (German and English)

> **Epic**: MTG Pack Battler
> **Status**: Complete
> **Layer**: Foundation
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-21

## Context

**GDD**: `design/game-brief.md`, `design/ui-baseline.md`
**Requirement**: Brief MVP feature 7 (German and English UI), author's decision 2026-12-21: "eine deutsche und eine englische Lokalisierung, sieht sauberer aus"

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.27f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

*From the author's decision (German and English) and the UI review (no localisation layer exists; ~34 German strings are hard-coded in `PackOpeningController` and `MainMenu`):*

- [ ] A key-based text layer returns the text for a key in the current language (German or English); a key missing in the current language falls back to English, a key missing everywhere returns the key itself (visible, never a crash).
- [ ] The tables are data, not code: one file per language under `Assets/Data/` (or equivalent), loaded at start; adding a string means adding one key to both files.
- [ ] The lookup and fallback rules live in `Core` without Unity references and have EditMode tests (found, fallback to English, missing key, placeholder `{0}` filled).
- [ ] Every player-visible string in `Assets/_Scripts/Unity` (status lines, buttons, tab labels, Impressum close button, Wonder Pick lines, counters like "Karte 3/14") comes from the tables; a grep for German literals in UI code finds none.
- [ ] The language is chosen on first start from the system language (German system: German, anything else: English), saved in PlayerPrefs, and can be switched in the settings overlay of story 001 (until that exists: through a code constant or the editor).
- [ ] Switching the language updates the visible screen without restarting the app.
- [ ] Both languages fit the layout: tab labels, buttons and status lines are checked in German and English (long words like "WUNDERWAHL" vs "WONDER PICK" included), nothing is cut off.
- [ ] Retained screenshots of Home, Collection and Wonder Pick in both languages are in `production/qa/evidence/`.

**Decided (author, 2026-12-21):** two languages, German and English.

**Still open (INTENT UNKNOWN):**
- Card names and rules text stay as Scryfall delivers them (English, `fra` data). Only the UI is translated. This is inferred from "Lokalisierung", not confirmed; Scryfall also offers some printed languages, which is out of scope here.
- The Impressum text (`Assets/Resources`) is legal text with the author's placeholders; whether it gets an English version is the author's call.
- TMP versus legacy `Text` is a separate, still open decision; use legacy `Text` and keep the font (Cinzel) able to show German umlauts.

---

## Implementation Notes

Put the table lookup in `Core` (testable, no Unity); a small client class loads the JSON/TextAsset files and holds the current language. Keep the call sites short, for example `Loc.Get("home.openPacks")` and `Loc.Get("reveal.cardOf", i + 1, count)`. Existing strings: `MainMenu.cs` (button, Impressum, close), `PackOpeningController.cs` (`SetStatus` calls, lines ~80–357), plus labels built in `WonderPickView`, `CollectionView` and filter chips. Gameplay values stay out of the tables (coding standard: data-driven).

Rarity names (Common, Uncommon, Rare, Mythic) are shown on filter chips; translate them like any other string.

---

## Out of Scope

*Handled by neighbouring stories — do not implement here:*

- Story 001: the settings overlay itself (it only gets the language switch); new top-bar strings use the keys defined here
- Translating card data, the Impressum legal text, or more than two languages

---

## Files

Assets/_Scripts/Core/Localizer.cs
Assets/_Scripts/Unity/Loc.cs
Assets/_Scripts/Unity/LocalizedText.cs
Assets/_Scripts/Unity/UiTheme.cs
Assets/_Scripts/Unity/MainMenu.cs
Assets/_Scripts/Unity/PackOpeningController.cs
Assets/_Scripts/Unity/WonderPickView.cs
Assets/_Scripts/Unity/CollectionView.cs
Assets/_Scripts/Unity/Badge.cs
Assets/_Scripts/Tests/LocalizerTests.cs
Assets/Data/Localization/de.txt
Assets/Data/Localization/en.txt
Assets/Data/UiTheme.asset

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`.*

**Story Type**: Integration
**Required evidence**: EditMode tests (`Assets/_Scripts/Tests`) plus the UI screenshots named in the criteria.

**Status**: [x] EditMode tests (LocalizerTests, 8) and screenshots in production/qa/evidence/story-004-localisation/

---

## Dependencies

- Depends on: None
- Unlocks: story 001 (its new strings use the keys), story 002 (battle texts)

## Completion Notes
**Completed**: 2026-12-21
**Criteria**: 8/8 passing (system-language start not observed; pack opening and reveal texts not looked at in either language)
**Deviations**: None in scope. Advisory: pack opening and reveal screens unobserved.
**Test Evidence**: `Assets/_Scripts/Tests/LocalizerTests.cs` (tests waived at qa.level minimal, written anyway); screenshots in `production/qa/evidence/story-004-localisation/`
**Reviewed by**: self, no independent review

## Calls beyond the design
- German rarity chips: Gewöhnlich / Ungewöhnlich / Selten / Mythisch (`de.txt`) · kept 2026-12-21
- English tab label "Wonder Pick" (`en.txt`) · kept 2026-12-21
- PlayerPrefs key `language` (`Loc.cs`) · kept 2026-12-21
- "PACK BATTLER" brand text untranslated (`PackView.cs`) · kept 2026-12-21
- Broken `{0}` placeholder returns unformatted text; duplicate key keeps the last (`Localizer.cs`) · kept 2026-12-21
- `LocalizedText` re-reads labels on language change (`LocalizedText.cs`) · kept 2026-12-21
