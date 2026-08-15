# DuploMR — Handoff

**Last updated: 2026-08-15, commit `f69a31d`. 103 EditMode tests green.**

Read this first, then `CLAUDE.md` (agent context and hard-won gotchas), then
`docs/spec-duplo-mr-phase2.md` if you need the reasoning behind the data model.

---

## Read this before anything else: the project changed direction

The original guide (`docs/00-original-phase1-guide.md`) and both specs describe a
**build guide** — an app that shows ghosted target positions so you can assemble a
physical Duplo model step by step.

**On 2026-08-15 the owner deliberately changed direction to an interactive sandbox:** you
build with *virtual* bricks in AR rather than being guided to place real ones. This was an
explicit, informed choice, not drift.

What that means when reading the older documents:

| Document | Still authoritative? |
|---|---|
| `CLAUDE.md` | **Yes** — hard constraints, conventions, gotchas |
| `docs/spec-duplo-mr-phase2.md` decisions D1–D21 | **Yes** for the data model, which carried over intact |
| `docs/spec-duplo-mr-phase2.md` framing as a build guide | Superseded |
| `docs/00-original-phase1-guide.md` Phases 4–9 | Superseded — they describe guide UI that is no longer the target |
| `docs/spec-duplo-mr-phase1.md` | Historical; its Decisions Log D20/D21 still matter (XR init flags, URP renderer feature) |

The entire Phase 2 data model — stud lattice, rotation, validation, palette — survived the
change and is arguably more useful to a sandbox than it was to a guide.

---

## What actually works today

Open the project in **Unity 6000.3.22f1** (URP, AR Foundation + ARCore XR Plugin 6.6.1).

### 1. AR sandbox — `Assets/_Project/Scenes/DuploSandbox.unity`

The main deliverable. Press Play (see the focus caveat below) and:

1. Hold **right mouse + WASD** to fly until planes appear on a floor or table
2. **Left-click a plane** — an 8×8 green baseplate anchors there, yawed to face you
3. **Left-click to build.** Tapping an existing brick stacks on top of it
4. Toggle **BUILD / DELETE** (leftmost HUD button, or **X**) to remove bricks

| Control | Button | Key |
|---|---|---|
| Build/Delete mode | BUILD / DELETE | `X` |
| Cycle shape (1×2, 2×2, 2×4, 2×6) | shape | `Tab` |
| Cycle colour (6) | colour | `C` |
| Rotate 90° | ° | `R` |
| Remove last brick | Undo | `Z` |
| Re-place baseplate | Reset | — |

### 2. Pattern editor — `DuploMR → Pattern Editor`

Per-layer 2D grid painter for authoring stored patterns. Live-rebuilds the 3D preview as
you paint if `PatternPreview.unity` is open.

### 3. Preview scene — `Assets/_Project/Scenes/PatternPreview.unity`

Renders a `PatternAsset` as real geometry, non-AR. Useful for checking the data model
without AR in the way.

### 4. Phase 1 demo — `Assets/_Project/Scenes/ARSandbox.unity`

Original tap-to-place anchored cube. Verified working; kept as the reference AR rig.
**`DuploSandbox.unity` is a copy of this scene**, so if you fix the rig, fix both.

---

## Menu commands (all under `DuploMR/`)

| Command | Purpose |
|---|---|
| Create Seed Assets | Brick definitions, colour palette, sample pattern |
| Create Brick Materials | Six brick materials + baseplate; **required** or preview colours vanish on Play |
| Create Preview Scene | Rebuilds the non-AR preview scene |
| Create Sandbox Scene | Rebuilds the AR sandbox by copying the ARSandbox rig |
| Pattern Editor | Opens the grid painter |
| Validate All Patterns | Validates every `PatternAsset` in the project |

---

## Architecture

```
Assets/_Project/Scripts/
  Runtime/          DuploMR.Runtime.asmdef
    TapToPlaceAnchoredCube.cs   Phase 1 demo
    ARStatusHud.cs              Phase 1 HUD
    Pattern/
      BrickConstants.cs     16mm stud pitch, 19.2mm layer, 0.2mm clearance
      Rot90.cs              quarter turns only - Duplo snaps
      PatternGeometry.cs    ALL grid<->metres maths, both directions
      BrickDefinition.cs    shape asset (colour deliberately excluded)
      ColourPalette.cs      colour -> display colour + name + material
      BrickPlacement.cs     one brick, min-corner anchored
      PatternAsset.cs       ordered steps + baseplate + Draft/Ready
      ValidationTypes.cs    levels, severities, issue kinds
      PatternValidator.cs   overlap / bounds / support / order
      PatternStatusGate.cs  Draft<->Ready with auto-demotion
      BrickViewFactory.cs   one brick-rendering path, shared
      PatternPreview.cs     non-AR preview component
    Sandbox/
      DuploSandboxModel.cs      live editable model, no AR/input concerns
      DuploSandboxController.cs AR anchoring + tap handling
      DuploSandboxHud.cs        touch-sized IMGUI controls
  Editor/           DuploMR.Editor.asmdef
    PatternEditorWindow.cs, PatternAssetEditor.cs, PatternPreviewEditor.cs,
    DuploSeedAssets.cs, DuploBrickMaterials.cs, DuploValidateAllPatterns.cs,
    PatternPreviewSceneBuilder.cs, DuploSandboxSceneBuilder.cs
  Tests/EditMode/   DuploMR.Tests.EditMode.asmdef   (103 tests)
```

**Load-bearing invariants.** Break these and things fail subtly rather than loudly:

- `PatternGeometry` is the **only** place lattice↔metres conversion happens. Both the
  preview and the AR sandbox call it. A second implementation would drift, and the
  difference would only show up in AR where it is hardest to diagnose.
- A placement's `(X, Z)` is its **minimum corner**, never its centre. A 90° rotation swaps
  width and depth holding that corner fixed.
- Grid maths uses the **16 mm pitch**; only mesh scale uses the **body** size
  (`pitch × n − 0.2 mm`). Clearance is charged once per part, not per stud, and it
  deliberately does **not** appear in the centre calculation — the two half-clearances
  cancel.
- Support means **at least one stud** beneath the footprint, so overhangs are legal.
- Overlap requires **both** a footprint and a layer-range intersection, so stacked bricks
  sharing a footprint do not collide.

---

## Environment and known blockers

- **Unity 6000.3.22f1**, URP. Project root is `C:\dev\duplo-mr\My project` (note the extra
  `\My project` — a Hub default that was never renamed).
- **MCP for Unity** (CoplayDev v10.1.2) over HTTP on `127.0.0.1:8080`. After any Unity
  restart the first MCP call fails with "Connection closed"; the retry succeeds. It's a
  handshake race, not a fault.
- **Android device build is BLOCKED** — no phone available, no ETA. Phase 1 tasks 15–17
  (device build, on-device acceptance, `phase-1-complete` tag) are all still open.
  Everything built so far is verified only in **XR Simulation**.
- **`gh` CLI is not installed** on this machine. Pushes go over HTTPS with cached creds.

### Two Editor behaviours that will waste your time if you don't know them

1. **Play mode does not tick while the Unity window lacks OS focus.** Frame count barely
   advances. Click into the Editor before trusting anything in Play mode. Cannot be forced
   via MCP.
2. **Never trigger a recompile while Play mode is active.** XR Simulation does not support
   it — every AR subsystem is torn down and you get a wall of "No active subsystem" errors
   that look like a config problem and aren't. Check `play_mode.is_playing` before calling
   `refresh_unity` or `execute_code`.

`CLAUDE.md` has the full list, including three editor-tooling gotchas (MaterialPropertyBlock
not serialising, asset loading vs `NewScene`, and the 0.3 m default camera near clip) that
each cost real debugging time.

---

## Suggested next steps

Nothing is half-finished; these are all clean starting points.

1. **Side-click behaviour is an open question.** Clicking a brick's side currently stacks
   on that brick. Placing *adjacent* instead (Minecraft-style) is a one-line change in
   `DuploSandboxController.TryEditModel`. Untested with a real user — pick whichever feels
   right.
2. **Save/load sandbox creations.** `DuploSandboxModel` holds a `List<BrickPlacement>` and
   `PatternAsset` already stores exactly that. Writing the model back to an asset is
   mostly plumbing, and would let sandbox builds be reopened in the pattern editor.
3. **Colour/shape picker UX.** Cycling through six colours with one button is tedious.
   A palette strip would be better.
4. **Device build**, the moment a phone is available. See the original guide's Section 9.
   Expect the first IL2CPP build to take 10–20 minutes.
5. **Occlusion** (ARCore Depth API) if virtual bricks sitting "in front of" real objects
   becomes annoying. Currently, and correctly, they always draw on top.

---

## Working agreements that produced this code

Worth keeping — they caught several real bugs:

- Run `DuploMR.Tests.EditMode` after any change to `Pattern/`. It is fast (<2 s) and has
  caught genuine regressions.
- Verify claims against Unity rather than assuming. Compilation is confirmed by checking
  `Library/ScriptAssemblies/DuploMR.*.dll` timestamps, not by hoping.
- Commit before anything structural, and keep commit messages explaining **why**, not what.
- Press Play and actually use the thing. Three of the most significant bugs in this project
  — the dead input path, the disappearing colours, and unstackable bricks — were all found
  by a human clicking around, and all three passed every automated check beforehand.
