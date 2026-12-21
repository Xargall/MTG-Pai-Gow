# UI Baseline: MTG Pack Battler

> **Source**: design review of 2026-12-21 (art-director, ux-designer, audio-director, ui-programmer),
> commit `1c0327f`. Based on 5 static screenshots and partial code reading; nothing was measured
> at runtime (editor ~10 fps) and no audio was heard. Treat as a baseline to confirm, not as fact.

## Fix before Story 001 (top bar)
1. **Header zone.** Replace the empty title banner (y≈120–250) with a fixed top bar:
   packs + timer left, energy icons right, gear (settings) far right. Screen title becomes small or goes.
2. **Safe area.** One root RectTransform under the canvas converts `Screen.safeArea` to anchors;
   top bar and bottom bar hang on it, the backdrop stays full screen. Android orientation locked to portrait.
3. **Screen control.** One small `Show(Screen)` that keeps exactly one screen active; `PackOpeningController`
   becomes an orchestrator, energy/pack logic move to their own classes.
4. **Design tokens in `UiStyle`.** Type scale (proposal: Display 70 / H1 54 / H2 44 / Body 44 / Caption 34, one body font),
   colour roles (Surface, SurfaceRaised, Border, New, Danger), spacing 8/16/24/32, one corner radius,
   one reusable rounded progress bar. All hard-coded colours (Impressum panel, progress bar) move into it.

## Fix with the top bar
- Badges (count, NEU) get a fixed slot at the card corner, never over card text.
- Rarity coded twice: colour plus symbol or text.
- Touch targets at least 120 px (filter chips are 75 px, Impressum link 80 px).
- Remove "Energie unbegrenzt (Dev)" from the screen; one shared component for states
  (empty, disabled with countdown, offline, error).
- Settings overlay behind the gear: Reduce Motion, Reduce Flashing, volume, Impressum (leaves Home).

## Audio foundation
- AudioMixer with Master / SFX / UI / Music / Ambience; volume and mute in `GameSettings`.
- `SfxPlayer` moves from 5 fixed methods to an event enum with clip arrays, pitch variation and a small pool.
- Reserved event names: ui_tap, ui_tab, ui_error, wonder_shuffle, wonder_pick, badge_new, energy_spend, pack_rare_hint.
- Licence table in `Assets/Audio/README.md` (file, author, licence, link, date); add the missing licence texts.

## Decided (author, 2026-12-21)
- Battle entry: a 4th tab in the bottom bar, next to Wonder Pick (not a Home button). Tab width drops to 270 px
  (`MainMenu.cs` divides the bar by 3); the long label "WUNDERWAHL" (label width 320) must be re-fitted.
- Music: yes. The author chose "Ambient Relaxing Loop" (isaiah658, CC0, 24.5 s seamless loop) after hearing the
  description; it is in `Assets/Audio/music-ambient-loop.ogg`, imported but NOT yet wired into the game.
  Wiring comes with the audio foundation (mixer Music group, volume setting, streaming import). The author has not
  listened to it in the game yet; the author's own judgement of how it sounds is still to come.

- Localisation: German and English UI, key-based text layer before more strings appear (story 004). Card data stays English *(inferred)*.

## Open decisions (author) — INTENT UNKNOWN
- Icon language: stay with Kenney, or slimmer own icons (also for energy and timer)? The Wonder Pick icon is unclear.
- Pack carousel: calm it (dim neighbours, drop the dark lower row)?
- Text rendering: TMP or legacy `Text` (the localisation layer itself is decided).

## Later / performance (infer from code, measure first)
- `PackCarousel.Layout()` allocates a list every frame; `BackdropView` touches every sparkle each frame;
  a single canvas rebuilds fully on every animation. Split the top bar into a sub-canvas, tick the timer once per second.
- Android: check short-SFX import settings and audio latency on a device before the APK step.
- `DateTime.UtcNow` for the timer can be cheated via the system clock: acceptable, mark as `// shortcut:`.

## Not checked
Pack tear and reveal motion, collection detail view, foil in motion, sound, contrast and touch sizes on a real device,
the scene's actual raycast targets.
