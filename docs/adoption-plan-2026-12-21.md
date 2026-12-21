# Adoption Plan

> **Generated**: 2026-12-21
> **Project phase**: Production (inferred: 39 source files; no `project.stage` set)
> **Engine**: Unity 6000.3.27f1 (6.3 LTS)
> **Workflow tier**: minimal (rigor:minimal), review mode solo
> **Template version**: v1.3.0

Work through these steps in order. Check off each item as you complete it.
Re-run `/adopt` anytime to check remaining gaps.

Config migration: not needed (`migrate-v1-config.sh --dry-run`: project.yaml exists, legacy files agree).

---

## Step 1: Fix Blocking Gaps

None.

---

## Step 2: Fix High-Priority Gaps

### 2a. `design/game-brief.md` is missing
On `minimal` the one-page brief is the whole design record. `/cut`, `/create-stories` and `/dev-story` read it; today the knowledge sits in `CLAUDE.md` and memory only.
Fix: `/reverse-document` (writes the brief from the existing code and notes; review it, the pitch and out-of-scope fields are yours to confirm).
**Time**: 30 min
- [x] design/game-brief.md written, six required fields filled (Pitch, Core loop, Goal & fail state, Features, Out of scope, Build order)

---

## Step 3: Bootstrap Infrastructure

Not on the minimal path — the brief's build order is the plan. Next: `/create-stories` (or `/dev-story` once stories exist).

---

## Step 4: Medium-Priority Gaps

### 4a. Tests live in `Assets/_Scripts/Tests/`, not `Assets/Tests/EditMode/`
The 29 EditMode tests run (own asmdef), but skills look at the default test root.
Fix: add `engine.test_root: "Assets/_Scripts/Tests"` to `project.yaml`. Do not move the tests.
**Time**: 5 min
- [x] engine.test_root set

---

## Step 5: Optional Improvements

### 5a. `production/qa/evidence/` does not exist
Coding standards want retained screenshots for UI changes there. Create it when the first UI story closes.
- [ ] folder created and first screenshot kept

### 5b. Forbidden Patterns / Allowed Libraries are empty
By design; fill in when decisions are made.
- [ ] (optional)

---

## What to Expect from Existing Stories

No stories exist yet. Nothing to regenerate.

---

## Re-run

Run `/adopt` again after Step 2 to verify the HIGH gap is resolved.
