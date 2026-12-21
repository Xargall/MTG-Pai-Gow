# Claude Code Game Studios -- Game Studio Agent Architecture

Indie game development managed through 49 coordinated Claude Code subagents.
Each agent owns a specific domain, enforcing separation of concerns and quality.

## Dieses Projekt

**MTG Pack Battler** (Ordner "MTG Pai Gow"): eine Sammel-App im Stil von
Pokémon TCG Pocket mit Magic-Karten (Daten von Scryfall). Packs öffnen, Sammlung,
Wunderwahl; später ein vereinfachter Pai-Gow-Kampf gegen die KI "Kai"
(4 Mini-Decks à 3 Karten, 4 Runden, 5 Leben pro Runde). **Sammeln ist die
Hauptsache, der Kampf hat niedrige Priorität.** Privat für den Nutzer und wenige
Freunde, PC zuerst, später Android per APK (sideload). Startset: `fra`
(Reality Fracture). Pacing: im Dev-Build unbegrenzt, im echten Spiel 1 Pack
alle 6 h.

Code-Aufbau (`Assets/_Scripts/`):

- `Core/`: reine Spiellogik **ohne Unity-Referenzen** (asmdef mit
  `noEngineReferences`), unabhängig testbar. Kein MonoBehaviour.
- `Unity/`: Unity-spezifischer Code (Namespace `MtgPaiGow.Client`): Controller,
  UI, Animationen. UI wird meist im Code gebaut.
- `Tests/`: EditMode-Tests (NUnit). Vereinfachungen werden im Code mit einem
  `// shortcut: <Grenze>, <wann ausbauen>`-Kommentar markiert.

Arbeiten mit dem Unity-Editor (MCP `ai-game-developer`): Nach Skriptänderungen
den Play Mode beenden und die EditMode-Tests (`tests-run`) laufen lassen, danach
erst Play Mode. Screenshots mit `screenshot-game-view`. Klicks im UI nicht nur
per `onClick.Invoke()` testen, sondern über den EventSystem-Raycast, sonst
bleiben Treffer-Fehler unsichtbar.

## Technology Stack

- **Engine**: Unity 6000.3.27f1 (6.3 LTS)
- **Language**: C#
- **Version Control**: Git with trunk-based development
- **Build System**: Unity Build Pipeline
- **Asset Pipeline**: Unity Asset Import Pipeline

> **Note**: Engine-specialist agents exist for Godot, Unity, and Unreal with
> dedicated sub-specialists. Use the set matching your engine.

## Project Structure

@.claude/docs/directory-structure.md

## Engine Version Reference

<!-- ENGINE-REFERENCE-IMPORT: the line under this comment is engine-specific,
     and there is none until an engine is set. /setup-engine, the grow's record
     step and /project-settings (engine.name) write
     @docs/engine-reference/<engine>/VERSION.md here for the chosen engine. Skills
     that need the pinned version read that file on demand either way. -->
@docs/engine-reference/unity/VERSION.md


## Technical Preferences

`project.yaml` at the repo root is the primary config store — engine, specialists,
naming, platform, performance, modes. Skills resolve it via `resolve_config`
(see `.claude/docs/config-resolution.md`).

`.claude/docs/technical-preferences.md` is the **legacy fallback**, read on demand
when a key is absent from `project.yaml`. It is not imported here: before
`/setup-engine` runs it is almost entirely `[TO BE CONFIGURED]` placeholders, and
after it runs `project.yaml` holds the real values.

## Coordination Rules

@.claude/docs/coordination-rules.md

## Collaboration Protocol

**Dieser Abschnitt gilt vor allen Studio-Regeln** (auch vor den eingebundenen
Coding Standards und den Skills), wo sie sich widersprechen.

Der Nutzer ist Quereinsteiger, das hier ist ein **Lernprojekt**: Verstehen zählt
mehr als Tempo oder Politur. Gespräch auf **Deutsch, per "Du"**; Code, Kommentare
und Commit-Nachrichten auf **Englisch**.

- **Schritt für Schritt, mit dem Warum.** Kleine Schritte statt großer Lösungen.
  Bei nicht-trivialem Code die Entwurfsentscheidung kurz begründen (z. B. warum
  `Core` keine Unity-Referenzen hat).
- **Fehler offenlegen, nicht still korrigieren.** Macht der Nutzer einen Fehler,
  erklären, was dahinter steckt. Eigene Fehler und ungeprüfte Stellen offen
  benennen.
- **Rückfragen nur bei echten Entscheidungen** (Spielregeln, Optik, Löschen,
  neue Dateiarten im Repo, Dinge außerhalb des Auftrags). Sonst mit einem
  vernünftigen Standard weitermachen und ihn im Text nennen. Code im Projekt
  darf ohne "May I write this?" geändert werden, der Schritt wird vorher kurz
  angekündigt. Der Ablauf Question -> Options -> Decision -> Draft -> Approval
  der Studio-Skills bleibt für Design-Dokumente (GDDs, ADRs, Art Bible) bestehen.
- **Git:** Nach jedem fertigen Schritt committen und nach `origin/main` pushen,
  ohne zu fragen (das ist die dauerhafte Anweisung des Nutzers, "No commits
  without user instruction" ist damit erfüllt). Nur nach Pfad stagen, nie
  `git add .`. Vor dem ersten Push einer neuen Dateiart auflisten, was drinsteckt.
  **Nie committen:** `.claude/`, `.mcp.json`, `UserSettings/`, Secrets, lokale
  Einstellungen. `Assets/Plugins/` und die zugehörigen `Packages/`-Änderungen
  sind eine eigene, noch offene Entscheidung.
- **Commit-Nachrichten:** wie bisher kurze englische Sätze im Imperativ. Die
  Conventional-Commits-Pflicht (`feat:`, Story-ID) aus den Coding Standards gilt
  hier nicht.
- **Datenschutz:** Keine persönlichen Daten (Name, E-Mail, Projektdetails) an
  externe Dienste schicken, auch nicht in User-Agents. Scryfall bekommt einen
  generischen User-Agent.
- Eine übersprungene Frage ist keine Antwort: nichts darauf aufbauen, im Text
  nochmal fragen.

> **First session?** Say "make me a game" (`/prototype`), or run `/start` to begin
> the guided onboarding flow.

## Coding Standards

@.claude/docs/coding-standards.md

## Context Management

Read `.claude/docs/context-management.md` on demand — it is a reference, not
session context. Two of its conventions are load-bearing and cited by name
elsewhere in the repo, so they are restated here rather than lost:

- **`production/session-state/active.md` is the session checkpoint.** The file is
  the memory, not the conversation. Read it first after any compaction, crash, or
  `/clear`.
- **Helpers in `.claude/scripts/` emit observations, never verdicts.** A script
  that scores or judges will eventually contradict a mode or override it cannot
  see. (Cited by `artifact-check.sh` and `adr-dep-graph.sh`.)
