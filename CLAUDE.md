# DuploMR — Agent Context

## What this is
An interactive mixed-reality Duplo **sandbox**. You anchor a virtual green baseplate to a
real surface and build with virtual bricks on it — placing, stacking, rotating and
deleting them. Android/ARCore first; Meta Quest 3 via OpenXR later.

**Direction change, 2026-08-15 — read this before the older docs.** This began as a build
*guide* (ghosted targets showing where to place REAL bricks, stepping through a pattern).
The owner deliberately changed it to a sandbox. `docs/00-original-phase1-guide.md` and both
specs in `docs/` still describe the guide; treat their **data-model** decisions as
authoritative and their **product framing** as superseded. The Phase 2 data model carried
over intact and is if anything a better fit for a sandbox.

See `HANDOFF.md` for current state, how to run it, and what to do next.

## Hard constraints
- Unity 6.3 LTS (6000.3.x), URP. Never suggest Built-in Render Pipeline.
- AR Foundation, ARCore XR Plugin, and OpenXR Meta plugin MUST always share the
  same major.minor version (currently 6.3.x). Never mix.
- AR Foundation 6.6.1 (this project's version): the "AR Session" menu item DOES attach
  an ARInputManager component to the AR Session GameObject — confirmed live via
  reflection, not obsolete. An earlier draft of this doc claimed AR Foundation 6 removed
  it entirely; that was wrong for this version. Leave it as Unity's own scaffolding
  creates it. Camera pose still comes from TrackedPoseDriver (Input System) on the Main
  Camera; ignore tutorial patterns from AR Foundation 4 or 5 regardless.
- Target: ARM64 only, IL2CPP, min API 25 (24 is obsolete in this Unity 6.3 LTS Android
  module's SDK; PlayerSettings clamps it automatically).
- Never use localStorage-style persistence patterns; anchors are the source of truth
  for spatial state.

## Physical units (real Duplo)
- Stud pitch: 16 mm (0.016 m)
- Brick height: 19.2 mm (0.0192 m)
- A 2x2 Duplo brick footprint: 31.8 x 31.8 mm
Always work in metres in Unity. Never hard-code centimetres.

## Code conventions
- Serialized private fields prefixed `m_`, `[SerializeField]`.
- Prefabs `P_Name`, materials `M_Name`, scenes PascalCase.
- ScriptableObjects: brick shapes `BD_2x4`, palettes `PAL_Name`, patterns `PAT_Name`.
- Runtime scripts in Assets/_Project/Scripts/Runtime, editor tooling in .../Editor,
  EditMode tests in .../Tests/EditMode.
- Prefer composition over inheritance. No singletons except the session controller.
- Assembly definitions: `DuploMR.Runtime`, `DuploMR.Editor`, `DuploMR.Tests.EditMode`.
  Runtime code MUST stay inside an asmdef — asmdefs cannot reference the predefined
  Assembly-CSharp, so anything that lands there becomes permanently untestable.

## Data model invariants (breaking these fails silently, not loudly)
- `PatternGeometry` is the ONLY place lattice<->metres conversion happens, in both
  directions. The preview and the AR sandbox both call it. A second implementation would
  drift, and the difference would surface only in AR, where it is hardest to attribute.
- A placement's `(X, Z)` is its MINIMUM corner, never its centre. A 90-degree rotation
  swaps width and depth while holding that corner fixed.
- Grid maths uses the 16 mm PITCH; only mesh scale uses the BODY size (`n x pitch - 0.2mm`).
  Clearance is charged once per part, never per stud, and deliberately does NOT appear in
  the centre calculation — the two half-clearances cancel exactly.
- Support means AT LEAST ONE stud beneath the footprint, so overhangs are legal.
- Overlap requires BOTH a footprint and a layer-range intersection, so stacked bricks
  sharing a footprint do not collide.
- Run `DuploMR.Tests.EditMode` (103 tests, under 2 s) after any change under `Pattern/`.

## Workflow rules
- Do not modify the scene while the Editor is in Play mode.
- After any scene or script change, read the Unity console and report errors before
  claiming success.
- Do not install or upgrade packages without asking first.
- NEVER call execute_code (or anything else that triggers script recompilation) while
  Play mode is active. XR Simulation explicitly does not support recompilation while
  playing — it silently tears down every AR subsystem (session/plane/camera/raycast/
  anchor) for that play session, producing a wall of "No active XRSubsystem" errors
  that look like a config problem but aren't. If you need to inspect state during Play
  mode, use only read-only calls (read_console, resource reads, manage_camera
  screenshot). Stop and restart Play mode after any code-touching diagnostic step.
- Play mode does not tick reliably (Time.frameCount barely advances) while the Unity
  Editor window lacks OS-level focus. This can't be fixed via MCP tool calls — ask the
  user to click into the Editor window before relying on live Play-mode behavior.

## XR Simulation testing notes
- Navigation uses the Scene-view fly-camera scheme: **hold right mouse button** to look,
  and WASD only moves *while right mouse is held*. Shift boosts speed. Right-drag alone
  rotates but does not move. Tell the user this explicitly — "WASD + right-mouse-look"
  reads as two independent controls and it is not.
- Input: `EnhancedTouch.Touch.onFingerDown` fires ONLY for a real Touchscreen device.
  The desktop Editor has none, so any touch-only input path is dead code in simulation.
  TapToPlaceAnchoredCube therefore carries a `#if UNITY_EDITOR` mouse left-click path
  into the same TryPlace() method. Do not "clean this up" — it is what makes the tap
  testable before a device build. Note `TouchSimulation.Enable()` is NOT a safe
  substitute here: it disables the Mouse device, which breaks the sim fly-camera.

## Expected AR behaviour that looks like a bug (do not chase these)
- **Planes extend under/through furniture.** AR planes are grown as convex-ish boundary
  polygons; neither ARCore nor XR Simulation carves holes around objects sitting on a
  surface. A floor plane spreading beneath a table is correct, on device as in sim.
- **Plane visuals draw ON TOP of objects in the camera image.** The camera feed (real or
  simulated) is composited by ARBackgroundRendererFeature as a depth-less full-screen
  texture, so nothing *in the image* can occlude scene geometry drawn afterwards. The
  plane quad painting over the table is by construction, not a ZTest/ZWrite bug
  (M_PlaneVisual is a normal URP Unlit transparent, queue 3000, ZWrite off, ZTest
  LEqual). Real occlusion needs the ARCore Depth API — deferred past Phase 1.
- Multiple stacked horizontal planes are normal: a tabletop/shelf registers as its own
  trackable floating above the floor plane, at that surface's real height.
- **`Call to StopSubsystems without an initialized manager` in a NON-AR scene is expected
  and harmless.** D20 enabled XR auto-init for Standalone so XR Simulation works, so XR
  starts up in every scene, finds no AR rig in scenes like PatternPreview.unity, and
  complains on the way out via `XRManagerSettings.OnDisable`. It is not related to
  whatever else you were debugging in that scene.

## Editor tooling gotchas (each cost real time once)
- **MaterialPropertyBlock is never serialised.** It is runtime-only renderer state, so
  edit-time tinting looks perfect and then vanishes the instant the scene reloads —
  entering Play mode being the usual trigger. Anything whose colour must persist needs a
  shared Material asset. See `DuploMR/Create Brick Materials`.
- **Load assets AFTER `EditorSceneManager.NewScene`, never before.** Switching scenes
  unloads unused assets, and a ScriptableObject referenced only by a local variable
  counts as unused. It gets destroyed, leaving a fake-null reference that still passes a
  null guard taken before the switch, so the failure appears far from its cause.
- **Camera near clip defaults to 0.3 m.** A Duplo build is ~0.13 m across, so the default
  near plane sits beyond the entire model and renders an empty view. Any close-up camera
  in this project needs it set to ~0.01.

## Known follow-ups (do not forget)
- The plane-detection visual (ARPlaneManager's Plane Prefab) is currently an MCP-built
  placeholder: a Plane primitive + semi-transparent unlit URP material. It is NOT the
  arfoundation-samples "AR Feathered Plane" prefab and is NOT a shader-compatible
  drop-in replacement for it (that one uses a feathering/edge-falloff shader graph with
  different material properties). If swapping in the real sample prefab later, expect
  to rebuild the material assignment, not just replace the prefab reference.
- The Android package name (`com.duplomr.dev`) and product name (`DuploMR`) are
  PLACEHOLDERS. They must be replaced with real values before any real distribution
  (Play Store upload, signed build shared outside this machine, etc.). Do not let this
  placeholder identity leak into a real release.
- URP requires an explicit `ARBackgroundRendererFeature` on every UniversalRendererData
  asset that a camera with ARCameraBackground uses, or the AR camera feed silently never
  composites (flat color instead) even though ARSession/ARCameraManager/
  ARCameraBackground all report fully healthy/running. This is NOT mentioned in the
  original build guide. Already added to both `PC_Renderer.asset` (Editor/Simulation)
  and `Mobile_Renderer.asset` (Android build) — if either renderer is ever recreated or
  replaced, redo this step (Window > Graphics/Renderer inspector, or
  manage_graphics feature_add "ARBackgroundRendererFeature").
- `XRManagerSettings.automaticLoading` / `.automaticRunning` (the actual "Initialize XR
  on Startup" behavior) are separate flags from `XRGeneralSettings.InitManagerOnStart`
  and default to false even when a loader is assigned. Both must be true for AR to
  auto-start. Already fixed for Standalone and Android build target groups; if XR
  Plug-in Management settings are ever reset or recreated, re-check both flags.
