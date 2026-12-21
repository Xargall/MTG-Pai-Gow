# Story 001: Release pacing, top bar and UI foundation

> **Epic**: MTG Pack Battler
> **Status**: Complete
> **Layer**: Feature
> **Type**: Integration
> **Estimate**: L
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**: 2026-12-21

## Context

**GDD**: `design/game-brief.md`, `design/ui-baseline.md`
**Requirement**: Brief MVP feature 4 (Release pacing: 1 pack per 6 h), plus the UI baseline's "Fix before Story 001" and "Fix with the top bar"

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.27f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

*From the brief, the author's pacing decision (1 pack per 6 h, max 4 stored, unlimited in the dev build) and the 2026-12-21 design review (`design/ui-baseline.md`):*

- [ ] **Pacing rule:** in a release build, opening a pack costs 1 pack from a stock (max 4) that regenerates by 1 every 6 hours; in the editor and debug/dev builds opening stays unlimited (as today).
- [ ] **Empty stock:** the open button is disabled and the time until the next pack is shown, using one shared state component (empty, disabled with countdown) that later also serves offline and error states.
- [ ] **Header zone:** the empty title banner is replaced by a fixed top bar: pack stock with countdown on the left, Wonder Pick energy as icons (max 5, plus "+") on the right, a gear at the far end; the screen title becomes small. The text "Energie unbegrenzt (Dev)" no longer appears on screen.
- [ ] **Wonder Pick cost:** every Wonder Pick row shows its cost ("1 Energie").
- [ ] **Settings overlay:** the gear opens an overlay with the language switch (German/English, from story 004), Reduce Motion, Reduce Flashing and the Impressum; the Impressum link leaves Home.
- [ ] **Safe area:** a root RectTransform under the canvas converts `Screen.safeArea` to anchors; the top bar and the bottom bar hang on it, the backdrop stays full screen.
- [ ] **Screen control:** one `Show(Screen)` keeps exactly one screen active; `PackOpeningController` no longer switches screens with scattered `SetActive`; the pacing rule lives in its own class, not in the controller.
- [ ] **Design tokens:** everything new uses `UiStyle` tokens (type scale, colour roles Surface/SurfaceRaised/Border/New/Danger, spacing 8/16/24/32, one corner radius); no new hard-coded colours; every new tappable element is at least 120 px.
- [ ] **State and tests:** the stock and its timer survive an app restart; a clock set back never grants extra packs and never takes packs away; the rule lives in `Core` without Unity references and never reads the clock itself (`now` is passed in, like `Energy`); EditMode tests cover regeneration, full stock, clock set back and spending at 0.
- [ ] **Evidence:** retained screenshots in `production/qa/evidence/`: top bar (stock, empty state with countdown), settings overlay, and the layout with a simulated safe-area inset.

**Decided (author, 2026-12-21):** the pack stock holds at most 4 (= one day of regeneration).

**Still open (INTENT UNKNOWN), decide with the author while implementing:**
- Icon language: energy and timer icons use the existing Kenney set until the author decides on slimmer own icons.
- The type-scale values (Display 70 / H1 54 / H2 44 / Body 44 / Caption 34) and the colour roles are the art director's proposal in `design/ui-baseline.md`, not confirmed.
- TMP versus legacy `Text`: not decided; keep legacy `Text`. All new strings of this story go through the localisation keys of story 004 (German and English), none are hard-coded.

---

## Implementation Notes

`Assets/_Scripts/Core/Energy.cs` already implements "stored value + since timestamp, +1 per interval, max N" with the clock passed in. Reuse or generalise it instead of writing a second timer. Persistence for energy is in `PackOpeningController` (`EnergyKey`, `EnergySinceKey` in PlayerPrefs); move it out together with the pacing rule.

Order of work (each step ends in a commit): tokens in `UiStyle` → safe-area root → screen control → top bar with state component → pacing rule and tests → settings overlay → screenshots. Keep the timer tick at one update per second, and put the top bar on its own sub-canvas so the backdrop animation does not rebuild it every frame (review finding, unmeasured).

Test UI clicks through the EventSystem raycast, not only `onClick.Invoke()` (project rule in `CLAUDE.md`). Screen Y runs bottom-up.

---

## Out of Scope

*Handled by neighbouring stories — do not implement here:*

- Story 002: the battle, including the 4th bottom-bar tab for it (the bar must only not break when a 4th tab is added)
- Story 003: Android build and fixed portrait orientation
- Audio foundation (mixer, volume setting, wiring the ambient music): no story yet
- Wonder Pick skip button

---

## Files

Assets/_Scripts/Core/RechargeStock.cs
Assets/_Scripts/Core/PackStock.cs
Assets/_Scripts/Core/SafeArea.cs
Assets/_Scripts/Core/Energy.cs
Assets/_Scripts/Unity/UiStyle.cs
Assets/_Scripts/Unity/UiTheme.cs
Assets/_Scripts/Unity/ScreenControl.cs
Assets/_Scripts/Unity/SafeAreaRoot.cs
Assets/_Scripts/Unity/PacingStore.cs
Assets/_Scripts/Unity/TopBar.cs
Assets/_Scripts/Unity/StateBadge.cs
Assets/_Scripts/Unity/SettingsOverlay.cs
Assets/_Scripts/Unity/MainMenu.cs
Assets/_Scripts/Unity/PackOpeningController.cs
Assets/_Scripts/Unity/WonderPickView.cs
Assets/_Scripts/Unity/CollectionView.cs
Assets/_Scripts/Unity/BackdropView.cs
Assets/_Scripts/Tests/PackStockTests.cs
Assets/_Scripts/Tests/SafeAreaTests.cs
Assets/Data/Localization/de.txt
Assets/Data/Localization/en.txt

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`.*

**Story Type**: Integration
**Required evidence**: EditMode test (EditMode tests live in `Assets/_Scripts/Tests`) OR playtest note, plus the UI screenshots named in the criteria.

**Status**: [x] EditMode tests `PackStockTests` (7) and `SafeAreaTests` (2) in `Assets/_Scripts/Tests`; UI screenshots in `production/qa/evidence/story-001-release-pacing/`

---

## Dependencies

- Depends on: `production/epics/mtg-pack-battler/story-004-localisation.md` (key-based text layer, German and English)
- Unlocks: story 002 (battle tab, screen control), story 003 (safe area)

## Completion Notes
**Completed**: 2026-12-21
**Criteria**: 10/10 passing (none deferred)
**Deviations**: Advisory, logged as TD-001 to TD-003 in `docs/tech-debt-register.md`: pack touches the progress text at a 100 px inset; tear gesture, reveal/overview and Collection chips not observed; four older screenshots show the pre-icon gear and stars. Out of scope but committed: Kenney icons (`a684c2f`).
**Test Evidence**: `Assets/_Scripts/Tests/PackStockTests.cs`, `SafeAreaTests.cs`; screenshots in `production/qa/evidence/story-001-release-pacing/`
**Reviewed by**: self, no independent review

## Calls beyond the design
- UI tokens in `UiStyle.cs`: New = accent gold, Danger (0.90, 0.30, 0.30), Surface/SurfaceRaised/Border from the old Impressum panel, Scrim, Track, corner radius 28, type scale 70/54/44/44/34 · kept 2026-12-21
- Top bar 120 px, icons 56 px, energy icon = Kenney star placeholder (icon language still open) · kept 2026-12-21
- Wording in `de.txt`/`en.txt` (Packs 3/4, Nächstes in, Keine Packs, 1 Energie, Bewegung/Blitze reduzieren, Deutsch/English) · kept 2026-12-21
- Fresh install starts with a full stock of 4; a pack is spent on tap before the tear; "+" is not tappable; `PacingStore.ForceLimited`; chips 160x120 hit area; settings panel 960x1040; Reduce Motion and Reduce Flashing wiring · kept 2026-12-21
