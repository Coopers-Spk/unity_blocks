# DuploMR — Agent Context

## What this is
A mixed-reality Duplo build guide. Users see a highlighted physical brick and a
ghosted target position on a green Duplo baseplate, stepping through a pattern.
Android/ARCore first; Meta Quest 3 via OpenXR later.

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
- Runtime scripts in Assets/_Project/Scripts/Runtime, editor tooling in .../Editor.
- Prefer composition over inheritance. No singletons except the session controller.

## Workflow rules
- Do not modify the scene while the Editor is in Play mode.
- After any scene or script change, read the Unity console and report errors before
  claiming success.
- Do not install or upgrade packages without asking first.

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
