# Duplo MR — Phase 1 Execution Spec (Android/ARCore, MCP-assisted)

## Current Status (Handoff — read this first)

**As of commit `c8dd354`, 2026-08-15.** This session is ending (fresh context window
starting); a new session should resume from here. Everything below is committed to git
at `C:\dev\duplo-mr\My project` — nothing is sitting uncommitted.

**Project location:** `C:\dev\duplo-mr\My project` (note the actual root has the extra
`\My project` segment — see D15). MCP bridge is connected and verified working (http
transport, instance `My project@c65078003c09e0e4`). Unity Editor is currently in **Edit
mode** (Play mode was stopped before handoff).

**Tasks 1–13 are fully complete and committed** (commits `1cdd576`..`c0581d2`): Editor
install, project creation, git init, MCP bridge, folder scaffolding, CLAUDE.md, AR
Foundation/ARCore packages, XR Plug-in Management + Player Settings, the ARSandbox
scene with the full AR rig, the plane-visual and grey-cube prefabs, and both scripts
(TapToPlaceAnchoredCube.cs, ARStatusHud.cs) wired up with all references verified.

**Task 14 (Test in XR Simulation) is in progress, not yet complete.** Three real bugs
were found and fixed along the way (D20, D21, D22/D23 — see Decisions Log): XR loader
auto-init flags, a missing URP `ARBackgroundRendererFeature`, and two operational
gotchas (script recompilation during Play mode breaks XR Simulation; Play mode doesn't
tick without Editor window focus). After all fixes, a screenshot confirmed the
simulated room renders correctly and `ARSession.state = SessionTracking` with zero
subsystem errors. **What's NOT yet confirmed:** the user was asked to navigate
(WASD + right-mouse-look) to find the floor and tap it to spawn the grey cube, to prove
plane detection and the tap-to-place script work end-to-end — that response was never
received before this handoff.

**Immediate next step for the new session:** ask the user whether they tried
navigating/tapping and what happened (plane detected? cube spawned? console errors?).
Read `mcpforunity://editor/state` and `mcpforunity://instances` first to confirm the
bridge is still connected (it may need `set_active_instance` or a fresh check after any
gap). Do not repeat D20–D23's diagnostic work — those fixes are committed and durable.

**Remaining tasks after 14:** 15 (build and deploy to phone — phone was reported ready
but not yet verified via `adb devices`, D14), 16 (acceptance criteria walkthrough,
human-only), 17 (tag `phase-1-complete`). The in-session task tracker (TaskCreate/
TaskUpdate) does NOT persist across sessions — recreate tasks 14-17 status from this
paragraph if useful, don't assume the new session can read the old task list.

## Overview

Execution runbook for Phase 1 of the Duplo MR build guide: a grey cube that you tap to place on a
detected table surface, stays anchored to that surface as you walk around, and runs from an APK on
an Android phone via ARCore. This spec captures the decisions made in the pre-execution interview
that override or narrow the original guide's assumptions, given the *actual* state of the machine
and project directory at interview time (2026-08-14), not the guide's assumed starting state.

**`capturedAtCommit`**: null (no git repo exists yet at interview time).

## Starting State (as found, before any Phase 1 work)

- Unity Hub has only `6000.5.8f1` installed (a Tech Stream release, not the 6.3 LTS the guide
  targets). No 6.3 LTS install exists on the machine.
- Existing project at `C:\Users\bvock\OneDrive\Desktop\Coding\unity` uses Built-in render pipeline
  (not URP), was not created from the Universal 3D template, and its `Assets/` folder is empty.
- `Packages/manifest.json` in that project has only `com.coplaydev.unity-mcp` (pinned to `#main`,
  resolved v10.1.2) and Unity built-in modules — no AR Foundation, ARCore XR Plugin, Input System,
  or URP.
- The MCP for Unity client registration churned during prior setup: registered to Claude Code over
  HTTP, unregistered, then ended up on Claude Desktop over stdio. Live connection state to the
  actual Claude Code session was unconfirmed at interview time.
- No XR Plug-in Management config, defaulted Player Settings (no package name, Mono not IL2CPP,
  legacy Input Manager, no explicit Graphics API order; ARM64-only already matches the guide; min
  SDK 26 vs guide's floor of 24 — stricter, not a conflict).
- No git repo, no `.gitignore`/`.gitattributes`, no `CLAUDE.md`, no `Builds/`, no `.apk`.
- `.claude/settings.local.json` shows evidence of prior manual MCP-connectivity troubleshooting
  (port 8080 checks, Claude Desktop config inspection).

## Goals

- Produce a working Phase 1 milestone (tap-to-place anchored cube on ARCore, running on-device)
  matching the guide's acceptance criteria (guide Section 10), on a clean Unity 6.3 LTS / URP
  project at `C:\dev\duplo-mr`.
- Do this with the agent driving as much of the MCP-eligible work as it can verify actually landed,
  while keeping the user in the loop specifically on the highest-blast-radius settings.

## Non-Goals

- Migrating or reusing anything from the old `C:\Users\bvock\OneDrive\Desktop\Coding\unity` project
  (it's abandoned in place, not deleted, since `Assets/` was already empty — nothing is lost).
- Setting up a git remote, CI, or Play Store distribution identity (package name is a placeholder;
  see D6).
- Quest 3 / OpenXR target, light estimation, occlusion, or any UI beyond the debug HUD (explicitly
  deferred by the original guide to later phases).

## Decisions Log

| ID | Topic | Decision | Rationale | Source | Date |
|---|---|---|---|---|---|
| D1 | Unity version & render pipeline | Install Unity 6.3 LTS fresh via Hub; create a new project from the Universal 3D (URP) template, abandoning the 6000.5.8f1 Built-in-RP project | 6000.5.8f1 is a Tech Stream release (support ends at next release, not Dec 2027 like 6.3 LTS); Assets/ was empty so nothing is lost by starting over | Interview | 2026-08-14 |
| D2 | Project location | New project at `C:\dev\duplo-mr` | Old project lived inside OneDrive, which the guide explicitly warns can corrupt Unity's Library/ folder during IL2CPP builds via sync | Interview | 2026-08-14 |
| D3 | MCP bridge target | Fresh install of MCP for Unity (CoplayDev), pinned to a specific release tag (not `#main`), with client registration run specifically against the Claude Code session in use | Prior install's registration churned to Claude Desktop/stdio instead of Claude Code; tag pinning avoids silent upstream drift | Interview | 2026-08-14 |
| D4 | Device readiness | User states phone is ARCore-capable, dev mode + USB debugging already enabled, Google Play Services for AR installed | User confirmation; not independently verified until the adb gate in D10 runs | Interview | 2026-08-14 |
| D5 | Git/repo setup | Local git repo only: `git init` + `git lfs install` + official Unity `.gitignore` + `.gitattributes` (unityyamlmerge + LFS filters) + commits at each guide milestone | User wants version control now but no remote yet | Interview | 2026-08-14 |
| D6 | App identity | Placeholder package `com.duplomr.dev`, product name `DuploMR`; must be replaced before any real distribution | User hasn't decided final branding/package identity yet ("will do so as you develop game") | Interview | 2026-08-14 |
| D7 | Plane visual prefab | Use an MCP-built placeholder (Plane primitive + semi-transparent unlit URP material) instead of cloning `arfoundation-samples` for the polished AR Feathered Plane prefab | Avoids pulling a large sample repo for one prefab; swappable later | Interview | 2026-08-14 |
| D8 | Automation scope (general) | Agent attempts MCP automation even on guide-marked-🔧MANUAL steps when reasonably confident, verifies by reading state back, and hands off to the user only on failure or genuine uncertainty | User: "Anything you're not sure of you can get me to do... Try it and if it doesn't work pass it to me" | Interview | 2026-08-14 |
| D9 | Player Settings / XR Plug-in Management mode | Narrower than D8: for these specific settings (package name, IL2CPP, ARM64, Graphics API order, Active Input Handling, ARCore requirement), the agent proposes exact values, gets a quick user confirm, then applies via MCP and reads back | Red-team finding: read-back confirms intent, not IL2CPP build success; these are the guide's highest-blast-radius settings (a wrong value here only surfaces after a ~20min blind build) | Red Team | 2026-08-14 |
| D10 | Standing safeguards | Adopted as execution rules with no further discussion: (a) confirm AR Foundation/ARCore XR Plugin minor-version parity before installing; (b) do a live round-trip MCP call to verify the bridge before trusting it for automation; (c) verify device connectivity via `adb devices` as an early gate, before investing in scene work; (d) treat Editor install, project creation, and MCP registration as three separate go/no-go checkpoints; (e) commit before any MCP-driven settings/package edit, not just at guide milestones; (f) confirm the pinned CoplayDev tag claims Unity 6.3 LTS support before pinning to it, falling back to `#main` only if no tag claims support; (g) confirm port 8080 is free before first MCP connection attempt; (h) add a CLAUDE.md note flagging the placeholder plane visual (D7) and placeholder package name (D6) as follow-up items | Red-team pass identified these as low-controversy safety checks addressing failure modes already observed once (MCP registration churn) or explicitly warned about by the guide (silent Player Settings failures) | Red Team | 2026-08-14 |
| D11 | MCP bridge version pin (resolves D10f) | Pin to CoplayDev tag `v10.1.2` (latest), not `#main` | No release note explicitly claims "Unity 6.3 LTS" support, but v10.1.2 already ran cleanly on Unity 6000.5.8f1 (a newer 6.x line) in the old project per the session log — stronger evidence than a docs mention. Fall back to `#main` only if v10.1.2 fails to load/connect on 6.3 LTS. | Interview | 2026-08-14 |
| D12 | Device connectivity gate (resolves D10c) | `adb devices` check deferred until after task 2 (Unity 6.3 LTS install), not run during pre-flight — no `adb` binary exists anywhere on the machine yet since Android Build Support was never installed for either Unity version | Discovered during pre-flight: can't check what doesn't exist yet; the SDK/platform-tools only arrive with the 6.3 LTS Android module install | Interview | 2026-08-14 |
| D13 | Keystore hygiene (resolves D10h security note) | Draft `.gitignore` appends explicit `*.keystore`/`*.jks`/`*.pfx` rules on top of the official Unity template, which doesn't cover signing files | Verified by grepping the fetched official template — it genuinely omits these; cheap to add now before any signing work happens | Interview | 2026-08-14 |
| D14 | Device connectivity gate outcome (D12/D10c) | `adb devices` showed no connected device even though the phone was reported ready; user chose to skip the gate and continue without the phone | Phone not currently plugged in / USB-debugging authorization not yet accepted for this machine's new adb key; not worth blocking Editor/scene/script work on it | Interview | 2026-08-14 |
| D15 | Actual project root (amends D2) | Real project root is `C:\dev\duplo-mr\My project\`, not `C:\dev\duplo-mr\` — Hub's Name field was left as the default "My project" while Location was set to C:\dev\duplo-mr. Confirmed via ProjectVersion.txt (6000.3.22f1) and GraphicsSettings.asset/manifest.json (URP 17.3.0 active) that the project itself is correct otherwise. All subsequent git/MCP/build work targets this actual path, not the originally-intended one. | User chose not to interrupt the open Editor session to move files; low-risk to leave as-is since it's just a path, not a config error | Interview | 2026-08-14 |
| D16 | MCP bridge session-scope fix (resolves D10b/finding #6) | Root cause of "0 instances" found: Claude Code scopes mcpServers per project directory; this session's cwd (old OneDrive project) had a stale `stdio`/`uvx mcp-for-unityserver` entry left from earlier troubleshooting, while the new project's directory entry was already correctly configured (`http://127.0.0.1:8080/mcp`, confirmed live via the in-Editor MCP window: green "Session Active", Claude Code client "Configured"). Fixed by rewriting this session's own project entry in `~/.claude.json` to the same `http://127.0.0.1:8080/mcp` config, requiring a Claude Code restart to take effect. Not a Windows Smart App Control/WDAC issue as initially theorized by a secondary analysis — a separate, real console error about a code-integrity block may still exist and should be checked once reconnected, but it does not explain the instance-count-0 symptom, which has a complete mundane explanation. | Verified directly by reading (not guessing) the exact mcpServers entries under both project keys in ~/.claude.json | Interview | 2026-08-14 |
| D17 | Burst/WDAC warning (informational, non-blocking) | Post-restart round-trip check (`read_console`) confirmed the bridge is live (1 Unity instance, http transport, no errors) but surfaced one warning: Windows Smart App Control/WDAC is blocking Burst's cached JIT compiler DLL (`Library\BurstCache\JIT\...dll`); Unity self-recovers by recompiling on next compile. Not fixed — noted as a known non-fatal issue, since it doesn't block Phase 1's grey-cube milestone and fixing it would mean changing a Windows OS-level security policy, which is out of scope. | Confirmed the secondary "code integrity policy" theory from the Claude Desktop screenshot analysis was correct about a real, separate issue — just not the cause of the connection problem (D16 was) | Interview | 2026-08-14 |
| D18 | AR package version parity (resolves D10a) | AR Foundation and ARCore XR Plugin both resolve to registry version 6.6.1 — exact minor-version parity confirmed via `manage_packages` search before installing. Guide's "6.3.x" figure was an approximation; these packages version independently of the Editor release number. Proceeding to install both at 6.6.1. | Direct registry query, not assumption | Interview | 2026-08-14 |
| D19 | Min API level clamp (amends D9 values) | Requested min API 24 (`AndroidApiLevel24`) was silently clamped to API 25 by `PlayerSettings.Android.minSdkVersion`'s setter, because `AndroidApiLevel24` is marked obsolete in Unity 6.3 LTS's Android module — the toolchain's supported floor moved up since the guide was written. Accepted as-is (not re-applied), since API 25 is still within the guide's own device floor ("Android 7.0/API 24 or newer") and the practical device-support difference is negligible. | Caught by reading the value back after applying (D9's read-back verification working as intended) | Interview | 2026-08-14 |
| D20 | XR loader auto-init bug (found during XR Simulation test) | The XR Plug-in Management setup (task 10) had assigned the ARCore/Simulation loaders and set `XRGeneralSettings.InitManagerOnStart = true`, but the actual runtime auto-init flags — `XRManagerSettings.automaticLoading` and `.automaticRunning` — were still false for both Standalone and Android build target groups. This is a separate pair of flags from `InitManagerOnStart` (which the "Initialize XR on Startup" checkbox in the guide conflates); with them false, no XR subsystem starts automatically on Play/launch. First Play-mode test showed `ARCameraManager.subsystem == null` and a flat-color background instead of a camera feed, which is exactly the guide's "black screen" failure mode, just from an undocumented root cause. Fixed by explicitly setting both flags true for Standalone (needed for Editor XR Simulation testing) and Android (needed for the real device build later, since this would have silently reproduced the same failure there) | Discovered via ARCameraManager.subsystem inspection after a first Play-mode screenshot showed a flat yellow background instead of a camera feed; not caught by the earlier XR Plug-in Management readback because that only checked `InitManagerOnStart`, not the manager's own auto-run flags | Interview | 2026-08-14 |
| D21 | Missing AR Background Renderer Feature (URP) | After fixing D20, the AR session/camera subsystems were confirmed running (`permissionGranted=true`, `subsystem.running=true`, correct material assigned) but the Game View still rendered flat yellow instead of the simulated room — user independently confirmed the same on their own screen. Root cause: URP requires an explicit `ARBackgroundRendererFeature` added to each `UniversalRendererData` asset, or `ARCameraBackground` silently never composites even when fully "enabled" and "running" — a well-known AR Foundation+URP gotcha not mentioned anywhere in the original guide (which predates or assumes Built-in RP screenshots). Both `PC_Renderer.asset` (active in Editor, used for XR Simulation testing) and `Mobile_Renderer.asset` (used by the Android build, via the Mobile quality level) had `m_RendererFeatures: []`. Fixed by adding `ARBackgroundRendererFeature` to both via `manage_graphics`. Confirmed fixed: post-fix screenshot shows the actual simulated room geometry rendering correctly. | Root-caused via a full read-only sweep of ARCameraManager/ARCameraBackground component state (all green) that ruled out subsystem-level causes, then cross-checked `m_RendererFeatures` on the active renderer asset directly | Interview | 2026-08-14 |
| D22 | Script recompilation breaks XR Simulation mid-session | Discovered that any `execute_code` call (or other action triggering script recompilation) while in Play mode causes "XR Simulation does not support script recompilation while playing" and tears down all AR subsystems for that play session (session/plane/camera/raycast/anchor all report "No active subsystem"). Standing rule going forward: never call `execute_code` (or install packages / edit scripts) while Play mode is active during XR Simulation testing — use only read-only tool calls (screenshots, `read_console`, resource reads) once Play mode has started, and fully stop/restart Play mode after any code-touching diagnostic step. | Directly observed: first Play-mode test after D20's fix still failed with "No active subsystem" errors for every AR subsystem, traced to the several `execute_code` diagnostic calls issued while already in Play mode; the errors disappeared entirely once a fresh Play session avoided `execute_code` | Interview | 2026-08-14 |
| D23 | Play Mode frame throttling when Editor window unfocused | `Time.frameCount` stayed at 2 for over 45 real seconds while the Unity Editor window lacked OS-level focus (`editor_state.editor.is_focused=false`), even after `EditorApplication.QueuePlayerLoopUpdate()`/`SceneView.RepaintAll()` calls — Play Mode does not tick reliably without focus, and this can't be forced via MCP tool calls. Resolved by asking the user to click into the Editor window; frame count immediately jumped into the thousands. Standing note: future Play-mode testing needs the user to keep the window focused, not just launch Play remotely. | Confirmed by direct comparison of `Time.frameCount` before/after the user brought the window into focus | Interview | 2026-08-14 |

## Security Considerations

No hard-block security concerns apply (local dev tooling, loopback-only MCP bridge, no user PII or
secrets in scope). Two low-severity items carried into D10(h): confirm the official Unity
`.gitignore` covers future Android keystore/signing files (`*.keystore`, `*.jks`) before any real
signing work happens, and keep the placeholder package name (D6) visibly flagged so it can't be
accidentally used for a real Play Store upload.

## Dependency Graph & Implementation Order

```
1. Pre-flight checks
   ├── 1a. Confirm port 8080 free (D10g)
   ├── 1b. adb devices — confirm phone visible (D4 gate, D10c)
   └── 1c. Confirm CoplayDev tag claims 6.3 LTS support before pinning (D10f)
        │
2. Install Unity 6.3 LTS via Hub  ── checkpoint 1 (D10d) ── manual/CLI, D1
        │
3. Create project at C:\dev\duplo-mr, Universal 3D template ── checkpoint 2 (D10d) ── manual, D1+D2
        │
4. git init + git lfs install + .gitignore + .gitattributes + first commit ── D5
        │
5. Install & register MCP for Unity (tag-pinned) targeting Claude Code
   └── live round-trip verification ── checkpoint 3 (D10b, D10d) ── D3
        │
6. Editor housekeeping (Visible Meta Files, Force Text) ── manual
        │
7. Folder scaffolding (Assets/_Project/...) ── MCP
        │
8. Write CLAUDE.md (hard constraints + D7/D6 follow-up notes, D10h) ── MCP, commit after (D10e)
        │
9. Confirm AR Foundation / ARCore XR Plugin version parity (D10a), then install
   AR Foundation + ARCore XR Plugin + Input System ── attempt via MCP per D8,
   commit before (D10e), verify manifest.json parity after
        │
10. XR Plug-in Management (enable ARCore, Android) + Player Settings
    (package name, IL2CPP, ARM64, Graphics API order, Active Input Handling,
    Color Space) ── propose values → confirm → apply via MCP → read back (D9),
    commit before (D10e)
        │
11. Scene setup: AR Session + XR Origin (Mobile AR) rig with
    ARPlaneManager/ARRaycastManager/ARAnchorManager ── MCP
        │
12. Plane placeholder visual (D7) + P_GreyCube prefab + M_GreyDebug material ── MCP
        │
13. Scripts: TapToPlaceAnchoredCube.cs, ARStatusHud.cs; wire onto XR Origin ── MCP
        │
14. XR Simulation testing in-Editor (fake plane detection, no device needed)
        │
15. Device build & deploy: Development Build + Script Debugging on,
    Build And Run, monitor adb logcat for [DuploMR] tags
        │
16. Acceptance criteria walkthrough (guide Section 10) ── human-only, manual
        │
17. git tag phase-1-complete
```

Steps 1–5 are hard blockers for everything after (no Editor, no project, no MCP bridge = nothing
else can proceed). Steps 6–13 can mostly be attempted via MCP per D8/D9. Steps 14–17 are
sequential and the last two are irreducibly manual per the original guide.
