# DuploMR

An interactive mixed-reality Duplo sandbox for Android/ARCore, built in Unity 6.

Point your phone at a table, tap to anchor a virtual green baseplate to it, and build with
virtual Duplo bricks — placing, stacking, rotating and deleting them on a real stud grid at
true physical scale.

> **Status:** working end-to-end in Unity's **XR Simulation**. The on-device Android build
> is not yet verified — no test hardware has been available. See `HANDOFF.md`.

## Getting started

1. Open in **Unity 6000.3.22f1** (URP; AR Foundation and Google ARCore XR Plugin both 6.6.1)
2. Open `Assets/_Project/Scenes/DuploSandbox.unity`
3. Press **Play**, then click into the Game view — *Play mode does not tick while the Unity
   window lacks OS focus*
4. Hold **right mouse + WASD** to fly until planes appear on a floor or table
5. **Left-click a plane** to anchor the baseplate, then click to build

| Control | Key |
|---|---|
| Build / Delete mode | `X` |
| Cycle brick shape | `Tab` |
| Cycle colour | `C` |
| Rotate 90° | `R` |
| Remove last brick | `Z` |

On-screen buttons cover all of the above, so it works on a touchscreen too.

If the project has just been cloned, run `DuploMR → Create Seed Assets` and then
`DuploMR → Create Brick Materials` to generate the brick shapes, colour palette and
materials.

## What's in here

| | |
|---|---|
| **AR sandbox** | anchor a baseplate to a detected surface and build on it |
| **Pattern editor** | per-layer 2D grid painter with live 3D preview (`DuploMR → Pattern Editor`) |
| **Validator** | overlap, bounds, support and build-order checks at two strictness levels |
| **103 EditMode tests** | grid maths, validation, stacking — run in under 2 seconds |

## Physical accuracy

Everything is modelled in real Duplo dimensions and worked in metres:

- Stud pitch **16 mm**, brick height **19.2 mm**
- Part clearance **0.2 mm** total per axis, charged once per part rather than per stud —
  which is why a 2×2 body measures 31.8 mm and not 32 mm

Positions live on an integer stud lattice rather than in floats, so overlap tests are exact
rectangle intersections with no epsilon anywhere.

## Documentation

- **`HANDOFF.md`** — current state, how to run everything, suggested next steps
- **`CLAUDE.md`** — agent context: constraints, conventions, and hard-won Unity gotchas
- **`docs/`** — the original build guide and the two design specs, including full decision
  logs with rationale

Note that the original guide and specs describe an earlier direction for this project (a
*build guide* that instructed you where to place real bricks). The data-model decisions in
them remain authoritative; the product framing does not. `HANDOFF.md` explains which is
which.

## Licence

None specified. All rights reserved by the repository owner.
