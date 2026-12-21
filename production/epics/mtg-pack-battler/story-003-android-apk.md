# Story 003: Android APK build

> **Epic**: MTG Pack Battler
> **Status**: Ready
> **Layer**: Presentation
> **Type**: Integration
> **Estimate**: M
> **Manifest Version**: N/A (minimal — no control manifest)
> **Last Updated**:

## Context

**GDD**: `design/game-brief.md`
**Requirement**: Brief MVP feature 6 (Android APK build, sideload)

**ADR Governing Implementation**: N/A (minimal — no ADRs)
**ADR Decision Summary**: N/A (minimal — no ADRs)
**ADR Version**: N/A (minimal — no ADRs)

**Engine**: Unity 6000.3.27f1 | **Risk**: HIGH
**Engine Notes**: none (no ADR engine-compatibility analysis at minimal)

**Control Manifest Rules (this layer)**: N/A (minimal — no control manifest)

---

## Acceptance Criteria

*From the brief's Controls (mouse and touch), Out of scope (private, no shop) and the author's plan (Android via sideloaded APK):*

- [ ] The Android build support is installed for Unity 6000.3.27f1 (NOT CHECKED when this story was written).
- [ ] The project builds an APK from the editor or `commands.build`-style batch command.
- [ ] The APK installs by sideload on a real device and starts to the main menu.
- [ ] The portrait UI (1080x1920 canvas) fits the device without cut-off buttons.
- [ ] Touch works for the tear-open swipe, the carousel swipe, scrolling lists and tapping cards (not only mouse).
- [ ] Card data and images load on the device (network permission set); the collection is saved and survives an app restart.
- [ ] No personal data is sent to Scryfall (generic User-Agent stays).
- [ ] The release build uses the real pacing (story 001), not the unlimited dev rules.
- [ ] Retained screenshots from the device are in `production/qa/evidence/`.

---

## Implementation Notes

Android needs the module installed via Unity Hub. Save path is `Application.persistentDataPath` (`CollectionStore`); `Resources/Local` and `LocalOnly` assets are git-ignored and must not end up in a build that is shared. The Impressum placeholders in `Assets/Resources` still need the author's data before the APK goes to friends.

---

## Out of Scope

*Handled by neighbouring stories — do not implement here:*

- Store release (brief: private only, out of scope)

---

## Files

- `ProjectSettings/ProjectSettings.asset` (Android player settings)
- `Assets/_Scripts/Unity/` (only if touch fixes are needed)

---

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

---

## Test Evidence

*Governed by `qa.level`.*

**Story Type**: Integration
**Required evidence**: playtest note on a real device plus the screenshots named in the criteria.

**Status**: [ ] Not yet created

---

## Dependencies

- Depends on: None (planned last by the brief's Build order; story 001's release pacing should be in before friends get the APK)
- Unlocks: None
