# Duplo MR — Phase 2 Execution Spec (Pattern Data Model & Authoring Tooling)

## Overview

Execution runbook for Phase 2 of the Duplo MR build guide: the data model that describes a
multi-brick Duplo build, the editor tooling to author one, and a non-AR preview that renders a
pattern as real geometry so the whole phase is verifiable at a desk.

This spec was produced by the same pre-execution interview process as the Phase 1 spec, and it
captures decisions that narrow or extend the original guide's Section 12 pointer ("pattern data
model and authoring tooling — a lot of repetitive ScriptableObject and editor-window code") given
the *actual* state of the project at interview time (2026-08-15).

**`capturedAtCommit`**: `5247405` (branch `master`, `C:\dev\duplo-mr\My project`)

**Why now:** the Android device is unavailable with no ETA (see Phase 1 spec, D14), which blocks
Phase 1 tasks 15–17 and the phone-dependent half of the guide's Section 10 acceptance criteria.
Phase 2 is the largest body of genuinely desk-only work in the project, so it is the correct thing
to advance during the gap.

## Starting State (as found, before any Phase 2 work)

Verified by direct inspection at `5247405`, not assumed:

- **No assembly definitions exist anywhere in `Assets/`.** All runtime code compiles into the
  predefined `Assembly-CSharp`. This is a hard blocker for unit testing — asmdef assemblies cannot
  reference `Assembly-CSharp`; the dependency only runs the other direction. See D9.
- `com.unity.test-framework` 1.6.0 is installed. Test Runner is available the moment D9 lands.
- **No Newtonsoft.** Only `com.unity.modules.jsonserialize` (`JsonUtility`), which has no
  `Dictionary` support, no polymorphism, no null handling and no top-level arrays.
- `Assets/_Project/Data/` and `Assets/_Project/Scripts/Editor/` exist and are **empty** —
  scaffolded in Phase 1, never used.
- Physical Duplo constants (16 mm stud pitch, 19.2 mm brick height, 31.8 mm 2×2 footprint) exist
  **only as prose in `CLAUDE.md`**. Nothing in code references them; there is no `BrickConstants`.
- `.gitattributes` already routes `*.asset` through `unityyamlmerge`, so ScriptableObject assets
  are merge-configured.
- UI Toolkit (`com.unity.modules.uielements`) is available. The project's only existing UI is
  IMGUI (`ARStatusHud`).
- Phase 1 runtime code (`TapToPlaceAnchoredCube.cs`, `ARStatusHud.cs`) has **zero coupling** to any
  pattern concept. Phase 2 is greenfield inside an existing project — nothing to refactor except
  the assembly structure itself.
- Phase 1 is verified end-to-end in XR Simulation (raycast → alignment filter → anchor →
  parent-and-offset, no anchor leak on repeat taps). Device build is unverified and blocked.

## Goals

- A ScriptableObject data model that can describe a multi-brick Duplo build exactly, in integer
  stud coordinates, with no float drift and no ambiguity about orientation or origin.
- A custom editor window that makes authoring a pattern fast and makes physically impossible
  patterns hard to create in the first place.
- A validator with two severity levels, callable both from the editor tooling and from tests.
- An EditMode test suite covering grid maths, footprint rotation, overlap, bounds, support and
  order realizability — so correctness is *proven at the desk*, not eyeballed.
- A non-AR preview that renders a pattern as scaled primitives in a plain scene, proving the
  stud→metre conversion produces correctly sized and spaced geometry before AR is involved.
- Coordinate conventions pinned precisely enough that Phase 3's two-tap baseplate calibration has
  an unambiguous target.

## Non-Goals

- Any AR runtime behaviour. No ghost bricks in AR, no baseplate anchoring, no session flow — that
  is Phase 3 onward.
- Final brick prefabs, materials, or the six-colour prefab-variant wiring. That is explicitly
  Phase 4; Phase 2's preview uses scaled primitives (as `P_GreyCube` does).
- Any user-facing UI. The guide defers all of it to Phase 5; Phase 2 ships editor tooling only.
- Text import/export of patterns in any format, and therefore any pattern sharing story (D5).
- Non-rectangular Duplo elements — arches, slopes, wheels, figures (D2).
- Half-height pieces and any sub-brick vertical granularity (D3).
- Unblocking or working around the device gate. Phase 1 tasks 15–17 remain open and untouched.

## Technical Design

### Physical constants

One static class, referenced by everything. No magic numbers anywhere else.

```csharp
public static class BrickConstants
{
    public const float StudPitchMetres  = 0.016f;   // 16 mm  — XZ lattice spacing
    public const float LayerPitchMetres = 0.0192f;  // 19.2 mm — Y lattice spacing
    public const float ClearanceMetres  = 0.0002f;  // 0.2 mm total, per part, per axis

    /// Physical body length of an n-stud edge. Real Duplo carries a fixed total
    /// clearance independent of length, so this is subtractive, not proportional.
    public static float BodyMetres(int studs) => studs * StudPitchMetres - ClearanceMetres;
}
```

**The pitch/body distinction is load-bearing** (D13). A 2×2 body is 31.8 mm, not 32 mm — real Duplo
carries 0.1 mm relief per side. Grid maths uses the **pitch**; only preview meshes use the **body**.
Conflating them accumulates error linearly and lands ~3 mm out across a 16-stud plate.

Vertically there is no clearance: bricks stack flush at the full 19.2 mm pitch, because studs seat
inside the tubes of the brick above. Body height therefore equals layer pitch.

### Coordinate system

Baseplate-local, integer, non-negative (D3, D15).

```
  Z
  ^
7 | .  .  .  .  .  .  .  .
6 | .  .  .  .  .  .  .  .
5 | .  .  .  .  .  .  .  .
4 | .  .  .  .  .  .  .  .
3 | .  ## ##  .  .  .  .  .
2 | .  ## ##  .  .  .  .  .
1 | .  ## ##  .  .  .  .  .
0 | .  ## ##  .  .  .  .  .
  +------------------------> X
    0  1  2  3  4  5  6  7

2x4 at (X=1, Z=0), Rot 0    occupies X:[1,3)  Z:[0,4)
same brick,        Rot 90   occupies X:[1,5)  Z:[0,2)

(width 2 along +X, depth 4 along +Z at Rot 0; the quarter turn swaps them
 to 4 along +X and 2 along +Z, with the minimum corner (1,0) held fixed.)
```

- Stud `(0,0)` is one physical corner of the baseplate. `+X` and `+Z` run along the two edges away
  from it, matching Unity's left-handed convention so no axis flip is needed anywhere.
- A placement's `(X, Z)` is its **minimum corner**, never its centre.
- Rotation is a quarter-turn enum. Rotating 90° **swaps width and depth while holding the minimum
  corner fixed**. This keeps every coordinate a non-negative integer.
- `Layer` counts whole bricks upward from the baseplate surface; layer 0 rests on the plate.

Local position of a brick's minimum corner:

```csharp
localMinCorner = new Vector3(x * StudPitchMetres,
                             layer * LayerPitchMetres,
                             z * StudPitchMetres);
```

**Unity mesh pivots are centred**, so the preview must offset by half the *body* extent on X and Z
and half the layer pitch on Y. This half-offset is the single most likely off-by-one in the phase
and is called out as a required test case.

### Data model

```csharp
public enum Rot90        { Deg0, Deg90, Deg180, Deg270 }
public enum BrickColour  { Red, Blue, Yellow, Green, White, Black }
public enum PatternStatus{ Draft, Ready }

// Asset. One per physical brick shape. The single source of truth for footprint.
public class BrickDefinition : ScriptableObject
{
    [SerializeField] int m_WidthStuds;   // along +X at Rot90.Deg0
    [SerializeField] int m_DepthStuds;   // along +Z at Rot90.Deg0
    [SerializeField] int m_HeightLayers; // whole bricks; 1 for a standard brick
}

// Asset. Maps the colour enum to something renderable and something nameable.
public class ColourPalette : ScriptableObject
{
    [SerializeField] ColourEntry[] m_Entries; // { BrickColour, Color, string DisplayName }
}

[Serializable]
public struct BrickPlacement
{
    [SerializeField] BrickDefinition m_Definition;
    [SerializeField] int             m_X, m_Z;      // studs, minimum corner
    [SerializeField] int             m_Layer;       // whole bricks
    [SerializeField] Rot90           m_Rotation;
    [SerializeField] BrickColour     m_Colour;
}

// Asset. The pattern itself; step order is list order.
public class PatternAsset : ScriptableObject
{
    [SerializeField] int              m_SchemaVersion = 1;
    [SerializeField] int              m_BaseplateWidthStuds  = 8;
    [SerializeField] int              m_BaseplateDepthStuds  = 8;
    [SerializeField] PatternStatus    m_Status = PatternStatus.Draft;
    [SerializeField] BrickPlacement[] m_Steps;
}
```

`ColourEntry.DisplayName` exists so Phase 5's UI can render "Red" as text alongside the swatch.
Six colours used as the sole "find this brick" signal, including red and green, is a real
colour-blindness hazard for a guide aimed partly at children — carrying the name in data now costs
nothing and leaves that door open.

### Shared geometry converter

One static class converts lattice coordinates to metres and computes occupancy (D21):

```csharp
public static class PatternGeometry
{
    public static Vector2Int FootprintAfterRotation(BrickDefinition d, Rot90 r);
    public static RectInt    OccupiedCells(in BrickPlacement p);
    public static Vector3    MinCornerLocal(in BrickPlacement p);
    public static Vector3    MeshCentreLocal(in BrickPlacement p); // applies the half-offsets
}
```

Both the Phase 2 preview and Phase 3's AR renderer call this. Writing the conversion twice
guarantees they drift; the drift would appear as a small constant offset in AR and be very hard to
attribute.

### Validation model

Two levels, one code path (D8, D17):

| Rule | Authoring level | Runtime level |
|---|---|---|
| Overlaps another brick | **error** | **error** |
| Extends past baseplate bounds | **error** | **error** |
| `BrickDefinition` is null/deleted | **error** | **error** |
| Brick has no support beneath it | warning | **error** |
| Step ordered before its support exists | warning | **error** |

- **Support rule** (D14): a brick is supported if **at least one stud** beneath its footprint is
  occupied by a brick in a lower layer, or if it sits on layer 0. Requiring *full* support would
  reject legitimate overhangs — a 2×6 bridging two towers is valid Duplo.
- **Overlap** is integer rectangle intersection within a layer. No epsilon anywhere.
- The grid painter **refuses** error-level placements at click time and **permits** warning-level
  ones, showing them in a warnings panel.
- `PatternValidator.Validate(pattern, level)` is a pure function with no editor dependencies, so
  tests call it directly.

### Draft / Ready status

- Painter saves `Draft` patterns freely.
- Flipping to `Ready` runs Runtime-level validation and refuses if it fails.
- Any edit that breaks Runtime validity **auto-demotes to `Draft`** and logs why, so the flag
  cannot silently lie.
- Phase 3 must refuse to load anything not `Ready`.

### Authoring window

IMGUI `EditorWindow` (D10), per-layer top-down grid painter:

- Layer stepper, with the layer below drawn ghosted for alignment.
- Colour and shape palettes; `R` rotates the pending placement.
- Click places, alt-click erases.
- Live step count and warnings panel.
- Every mutation wrapped in `Undo.RecordObject` + `EditorUtility.SetDirty` (D18). An authoring tool
  without undo, clicked hundreds of times, loses work silently.
- Validation results are **cached and invalidated on edit**, never recomputed per repaint (D19).
  IMGUI repaints continuously; an O(n²) check on the repaint path would make the window sluggish
  for no reason.

### Preview

A plain (non-AR) scene plus an editor command that instantiates the pattern as scaled primitives
under a single root, using `PatternGeometry` and `ColourPalette`. Verifies visually that brick
sizes, spacing, stacking and rotation are right — the things unit tests confirm numerically but
which are much faster to sanity-check by eye.

## Testing Strategy

EditMode only; nothing here needs Play mode, a device, or AR.

- `BrickConstants` — `BodyMetres` for 1/2/4/6 studs; the 0.2 mm clearance is subtractive not
  proportional.
- `PatternGeometry` — footprint swap for each `Rot90` value; min-corner invariance under rotation;
  **the mesh-centre half-offset on all three axes**; round-trip lattice→metres for a spread of
  coordinates.
- `PatternValidator` — overlap detection within and across layers; bounds at every edge and corner;
  support satisfied by one stud (overhang accepted); support unsatisfied (floating brick rejected);
  order realizability; null definition handled as an error rather than an exception.
- `PatternStatus` — flip-to-Ready refused on invalid; auto-demotion on invalidating edit.
- **`AllPatternsInProject_AreValid`** — enumerates every `PatternAsset` via
  `AssetDatabase.FindAssets("t:PatternAsset")` and validates each at the level its status implies
  (`Ready`→Runtime, `Draft`→Authoring). This is what converts D16's definition-drift risk into a
  failing test rather than a discipline problem.

## Decisions Log

| ID | Topic | Decision | Rationale | Source | Date |
|---|---|---|---|---|---|
| D1 | Phase 2 scope boundary | Data model + authoring tooling + a non-AR scene preview. Larger than the guide's Section 12 wording. | Device is blocked with no ETA, so the phase must be fully desk-verifiable. The preview is a small fraction of the effort and closes the "is the data model actually right?" loop, de-risking Phase 4's prefab work in advance. | Interview | 2026-08-15 |
| D2 | Brick vocabulary | Rectangular boxes only — no arches, slopes, wheels or figures. | User confirmed the physical set is basic rectangular bricks. Keeps footprint to two integers and overlap to integer rectangle intersection. `BrickDefinition` being an asset means non-box parts are an additive change later, not a migration. | Interview | 2026-08-15 |
| D3 | Coordinate representation | Baseplate-local integer lattice: XZ in 16 mm studs, Y in whole 19.2 mm bricks. | Exact, no float drift, trivial validation, compact YAML diffs, and it matches the physical truth that Duplo snaps. Explicitly rules out half-height pieces; that migration is a one-line multiply-all-Y-by-2 while few patterns exist. World-space was never a candidate — Phase 3 parents everything to one baseplate anchor. | Interview | 2026-08-15 |
| D4 | Colour model | `BrickColour` enum (six values) + `ColourPalette` ScriptableObject mapping to display colour and name. Colour stays orthogonal to shape. | An arbitrary RGB cannot be matched to a brick in a box; the enum is what makes "find the red 2×4" expressible as data. Orthogonality keeps asset count at shapes + colours rather than shapes × colours (8×6 = 48 assets under the fused alternative). | Interview | 2026-08-15 |
| D5 | Serialization | ScriptableObject only. No JSON import or export in Phase 2. | The `.asset` is already text (Force Text) and already merge-configured via `.gitattributes`, so readable diffs come free. Avoids all untrusted-input surface. Data model still avoids anything that would preclude an importer later. | Interview | 2026-08-15 |
| D6 | Authoring UX | Custom IMGUI `EditorWindow`: per-layer top-down grid painter with the layer below ghosted. | Self-contained, requires no brick prefabs (which are Phase 4 work), and makes invalid states hard to author in the first place. Scene-authoring-plus-bake was rejected because it creates a second source of truth that drifts from the asset, and the snapping maths has to be written either way. | Interview | 2026-08-15 |
| D7 | Build order | Authored order (defaults to placement order, freely reorderable), validated for physical realizability. | Order encodes pedagogy, not geometry. Auto-derivation is physically valid by construction but produces sequences that hop between opposite corners of the model because they share a layer. | Interview | 2026-08-15 |
| D8 | Validation severity | Tiered: refuse impossible placements (overlap, out of bounds) at click time; warn on recoverable ones (unsupported, bad order) and allow saving. | The two classes of problem genuinely differ — one is never valid, the other is a normal work-in-progress state. Refusing everything invalid would block placing a roof brick before its pillar, which fights how people build. | Interview | 2026-08-15 |
| D9 | Assembly structure | Full asmdef refactor now: `DuploMR.Runtime`, `DuploMR.Editor`, `DuploMR.Tests.EditMode`. Both Phase 1 scripts move into Runtime. | **Hard constraint, not preference:** asmdef assemblies cannot reference `Assembly-CSharp`, so unit testing the data model is impossible until runtime code lives in an asmdef. With exactly two runtime scripts this is the cheapest the move will ever be. Script GUIDs live in `.meta` files and don't change, so scene references survive. | Interview | 2026-08-15 |
| D10 | Editor window UI technology | IMGUI, not UI Toolkit. | The grid is a custom-drawn canvas either way, and immediate mode suits it directly. Matches the project's existing `ARStatusHud`. Agent call, not user-directed; cheap to revisit if the window grows chrome-heavy. | Interview | 2026-08-15 |
| D11 | Baseplate dimensions | Per-pattern serialized field, default 8×8 studs. Not a global constant. | Real Duplo baseplates vary; hard-coding a size would strand any pattern authored for a different plate. Agent call. | Interview | 2026-08-15 |
| D12 | Test location | `Assets/_Project/Scripts/Tests/EditMode/`. | Keeps tests inside the `_Project` tree with the code they test, consistent with the Phase 1 folder scheme. Agent call. | Interview | 2026-08-15 |
| D13 | Stud pitch vs body size | Grid maths uses the 16 mm **pitch**; preview meshes use the **body** size from `BodyMetres(n) = n × pitch − 0.2 mm`. | 2×16 = 32 mm but a real 2×2 body is 31.8 mm — LEGO/Duplo carry ~0.1 mm relief per side, a fixed total independent of part length. Conflating the two accumulates error linearly, reaching ~3 mm across a 16-stud plate. Agent call. | Interview | 2026-08-15 |
| D14 | Support rule definition | A brick is supported if **at least one stud** beneath its footprint is occupied, or it sits on layer 0. | Requiring full support would reject legitimate overhangs — a 2×6 bridging two towers is valid Duplo. Agent call. | Interview | 2026-08-15 |
| D15 | Origin, axes, rotation pivot | Stud (0,0) at one physical baseplate corner; +X/+Z along the edges away from it; placement `(X,Z)` is the **minimum corner**; 90° rotation swaps width/depth holding the minimum corner fixed. | Nothing had pinned these, and Phase 3's two-tap calibration will hard-code an assumption about each. A disagreement between authoring and calibration renders every pattern mirrored or rotated 90° on the table — cheap to fix now, very expensive to debug in AR. Keeps all coordinates non-negative integers, so array indexing and bounds checks are direct. Centre-anchored rotation was rejected: odd-dimension bricks would have half-stud centres, reintroducing the fractional coordinates D3 exists to eliminate. | Red Team | 2026-08-15 |
| D16 | `BrickDefinition` drift and deletion | `BrickDefinition` remains the single source of truth. Validator treats a null definition as a reportable error, not an exception. A project-wide "Validate All Patterns" command exists, and an EditMode test calls it across every `PatternAsset`. | Editing a definition (2×4 → 2×6) silently invalidates every pattern referencing it, with nothing to trigger revalidation. Caching the footprint into each placement was rejected — it creates a second source of truth for the same fact, which is the original problem in disguise. The test approach turns drift into a red build automatically, requiring no discipline. | Red Team | 2026-08-15 |
| D17 | Buildable-vs-WIP gate | Two validation levels (Authoring, Runtime) plus a `PatternStatus` enum (Draft, Ready). Flipping to Ready runs Runtime validation; an invalidating edit auto-demotes to Draft with a log line. Phase 3 must refuse anything not Ready. | D8 permits saving past warnings, but Phase 3 would then instruct someone to place a brick in mid-air — the most expensive possible place to discover the problem. The status flag also gives D16's project-wide test an unambiguous rule for which standard to hold each pattern to. | Red Team | 2026-08-15 |
| D18 | Undo and asset dirtying | Every window mutation wrapped in `Undo.RecordObject` + `EditorUtility.SetDirty`. | An authoring tool clicked hundreds of times per session, with no undo and no dirty flag, loses work silently and may not persist at all. Three lines per mutation with no tradeoff — asserted rather than asked. | Red Team | 2026-08-15 |
| D19 | Validation performance | Validation results cached and invalidated on edit; never recomputed on the IMGUI repaint path. | IMGUI repaints continuously; an O(n²) overlap check per repaint would make the window sluggish for no benefit. Asserted rather than asked. | Red Team | 2026-08-15 |
| D20 | Schema versioning | `m_SchemaVersion` int on `PatternAsset`, initialised to 1. | Adding SO fields is safe, but changing semantics (e.g. the half-layer migration D3 contemplates) strands existing assets with no way to detect which version they were authored against. Cheap insurance. Asserted rather than asked. | Red Team | 2026-08-15 |
| D21 | Shared geometry converter | One `PatternGeometry` static in Runtime, called by both the Phase 2 preview and Phase 3's AR renderer. | Writing the stud→metre conversion twice guarantees drift, which would surface as a small constant offset in AR and be very hard to attribute. Asserted rather than asked. | Red Team | 2026-08-15 |

## Security Considerations

No hard-block security concerns apply. Phase 2 is local editor tooling with no network access, no
user PII, no credentials, and — by D5 — no deserialization of external input at all. The attack
surface is essentially nil, and deliberately so.

Two low-severity items to handle in passing:

- **Asset path construction.** The authoring window will create `PatternAsset` files from a
  user-supplied name. Route this through `AssetDatabase.GenerateUniqueAssetPath` and sanitise
  path separators rather than concatenating the raw name, so a name containing `../` cannot write
  outside the intended folder. Local-only and low impact, but free to get right.
- **Deferred, not solved.** If pattern import is ever added (explicitly out of scope per D5),
  imported patterns become untrusted input. With `JsonUtility` that is fairly contained; if it
  ever pulls in Newtonsoft, `TypeNameHandling` must not be enabled — that combination is a known
  remote-code-execution vector. Flagged here so the decision is made deliberately rather than
  inherited.

## Dependency Graph & Implementation Order

```
1. Asmdef refactor (D9) ── HARD BLOCKER for everything below
   ├── DuploMR.Runtime.asmdef  (+ ARFoundation, CoreUtils, InputSystem refs)
   ├── DuploMR.Editor.asmdef   (-> Runtime)
   ├── DuploMR.Tests.EditMode.asmdef (-> Runtime, nunit, TestRunner)
   ├── Move TapToPlaceAnchoredCube.cs + ARStatusHud.cs into Runtime
   └── VERIFY: ARSandbox scene still plays in XR Simulation, references intact
        │        (commit first; Editor must be focused — Phase 1 D23)
        │
2. BrickConstants + PatternGeometry (D13, D15, D21) + their unit tests
        │   pure maths, no Unity assets needed — first thing that can go green
        │
3. BrickDefinition + ColourPalette assets (D2, D4) + seed instances
        │   (2x2, 2x4, 2x6, 1x2 shapes; six colours)
        │
4. BrickPlacement + PatternAsset (D3, D11, D20)
        │
5. PatternValidator, both levels (D8, D14, D17) + unit tests
        │   depends on 2 (geometry) and 4 (types)
        │
6. PatternStatus flip/auto-demote logic (D17) + tests
        │
7. Grid painter EditorWindow (D6, D10, D18, D19)
        │   depends on 3, 4, 5 — needs shapes to paint and rules to enforce
        │
8. "Validate All Patterns" command + AllPatternsInProject_AreValid test (D16)
        │   depends on 5, 6
        │
9. Non-AR preview renderer + preview scene (D1)
        │   depends on 2, 3, 4 — independent of 7, can run in parallel
        │
10. Author one real reference pattern end-to-end, flip it to Ready
        │   the true acceptance test: does the tooling actually work in anger?
        │
11. Commit + tag phase-2-complete
```

**Step 1 is the only risky step** and it touches the one scene that is currently verified working.
Commit before starting it, and re-verify XR Simulation immediately after — with the Editor window
focused, per Phase 1's D23. Everything from step 2 onward is additive and independently testable.

Steps 2–6 and 9 are pure desk work with no Editor-GUI dependency, making them the best candidates
for MCP-driven implementation. Step 7 is the largest single piece and the one the guide correctly
identified as where an agent's repetitive editor-window code pays off most.

Phase 1 tasks 15 (device build), 16 (phone-dependent acceptance criteria) and 17 (`phase-1-complete`
tag) remain open and blocked throughout. Nothing in this spec depends on them, and nothing in it
unblocks them.
