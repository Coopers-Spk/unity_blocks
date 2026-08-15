# Phase 1 Milestone — Tap-to-Place Anchored Cube (Duplo MR)

**Milestone:** A grey cube that you tap to place on a detected table surface, stays anchored to that surface as you walk around, and runs from an APK on an Android phone.

**Estimated time:** 3–5 hours from a cold machine; 1–2 hours if Unity and the Android SDK are already installed. MCP saves maybe 30–45 minutes of clicking on this phase, and considerably more from Phase 2 onward.

**Why this milestone:** it proves out the four things every later phase depends on — plane detection, screen-to-world raycasting, spatial anchoring, and the Android build pipeline. Nothing in Phases 2–9 works if any of these four is flaky.

## How to read this document

Every step is tagged:

| Tag | Meaning |
|---|---|
| 🔧 MANUAL | You must do this yourself. Licensing, installers, OS-level GUI, physical device pairing, or Editor restarts — MCP cannot reach these. |
| 🤖 MCP | Delegate to Claude over the Unity MCP bridge. A suggested prompt is provided. |
| 👁️ VERIFY | A check you should perform yourself with your own eyes, regardless of who did the work. |

The honest scope of Unity MCP: it is a competent pair of hands inside a running Editor. It creates and wires GameObjects, writes and reads C# files, reads the console, inspects component values, and can trigger some Editor actions. It is not an installer, a licence manager, an Android SDK, or a phone. It also cannot see through your phone's camera, so the final acceptance test in Section 13 is irreducibly manual.

## 0. Version decisions (lock these before you start)

| Component | Version | Notes |
|---|---|---|
| Unity Editor | 6.3 LTS (6000.3.x) | Current LTS, supported to Dec 2027. Unity 6.7 LTS lands late 2026 — don't chase it mid-project. |
| Render pipeline | URP | Required later for ghost/fresnel shaders and Quest performance. Do not start in Built-in. |
| AR Foundation | 6.3.x | Must match the Editor's minor line. |
| Google ARCore XR Plugin | 6.3.x | Exact same version number as AR Foundation. Mismatched versions are the #1 cause of "it builds but the camera is black". |
| Input System | 1.x (latest for 6.3) | AR Foundation 6 depends on it via TrackedPoseDriver. |
| MCP bridge | MCP for Unity (CoplayDev) v10.x | Free, MIT. Unity's official MCP server is the alternative — see Section 2. |
| Scripting backend | IL2CPP, ARM64 only | Play Store requirement and the only config worth testing. |

> **Sticky note rule:** AR Foundation, ARCore XR Plugin, and (later) the OpenXR Meta plugin must always share the same major.minor version. Tell your agent this once, in `CLAUDE.md` — see Section 3.4 — and it will stop suggesting mismatched versions.

## 1. Prerequisites

### 1.1 🔧 MANUAL — Phone

- An ARCore-supported Android device. Current list: developers.google.com/ar/devices. Practically: most Pixel, Samsung S/A-series, and mid-to-high-end Android phones from 2019 onward.
- Android 7.0 (API 24) or newer.
- Google Play Services for AR installed from the Play Store.

### 1.2 🔧 MANUAL — Enable developer mode on the phone

1. Settings → About phone → tap **Build number** seven times.
2. Settings → System → Developer options → enable **USB debugging**.
3. Also enable **Install via USB** if present (common on Xiaomi/Oppo/Vivo).
4. Connect via USB, choose File Transfer / MTP mode, accept the "Allow USB debugging?" prompt.

### 1.3 🔧 MANUAL — Desktop

- ~15 GB free disk for Editor + Android SDK/NDK, plus project space.
- Short project path with no spaces (`C:\dev\duplo-mr`). Deep paths still break IL2CPP builds.
- Node.js (for `npx`) and/or Python 3.11+ with `uv` — depending on which MCP server you choose in Section 2.
- Claude Code or Claude Desktop installed. This is the client that will hold the MCP connection. Web chat cannot reach a localhost MCP server.

### 1.4 🔧 MANUAL — Install Unity Hub and the Editor

1. Install Unity Hub from unity.com/download, sign in, activate a licence (Personal is fine).
2. Hub → Installs → Install Editor → 6.3 LTS.
3. On **Add modules**, tick:
   - ✅ Android Build Support
   - ✅ OpenJDK
   - ✅ Android SDK & NDK Tools
   - ❌ Skip iOS, WebGL, Linux — addable later via Hub → Installs → gear → Add modules.
4. Wait it out (~20–40 min).

### 1.5 🔧 MANUAL — Create the project

1. Hub → Projects → New project.
2. Editor version 6.3 LTS. Template **Universal 3D** (this is URP). Not "3D (Built-In)".
3. Name `DuploMR`. Location: short path, not inside OneDrive / Dropbox / Google Drive — cloud sync corrupts Unity `Library/` folders.
4. Turn off "Connect to Unity Cloud" (unless you're taking the official Unity MCP route in Section 2, Option B, which requires it).
5. Create.

### 1.6 👁️ VERIFY — SDK/NDK wiring

Edit → Preferences → External Tools: all three "Installed with Unity" checkboxes ticked, paths populated. If any path is blank, untick and re-tick, or re-run the module install.

## 2. Install the Unity MCP bridge

Do this now, before the AR packages, so the agent can help with everything downstream.

### Option A (recommended) — MCP for Unity, CoplayDev

#### 2A.1 🔧 MANUAL — Install the Unity package

In Unity: Window → Package Manager → + → Add package from git URL:

```
https://github.com/CoplayDev/unity-mcp.git?path=/MCPForUnity#v10.0.0
```

Pin to a tag rather than `#main` so a mid-project upstream change can't break your setup. Alternatively, via OpenUPM:

```
openupm add com.coplaydev.unity-mcp
```

#### 2A.2 🔧 MANUAL — Configure the client

In Unity: Window → MCP for Unity → Configure All Detected Clients. It writes the MCP server entry into your Claude Code / Claude Desktop config for you.

If auto-detection misses your client, add it by hand. For Claude Code:

```
claude mcp add --scope user unity -- npx -y unity-mcp-server
```

Then restart Claude Code so it picks up the connection.

#### 2A.3 👁️ VERIFY

- The MCP for Unity window in Unity shows a green indicator. If red, click **Start Server**.
- Default port is 8080. If something else owns it, change the port in the MCP for Unity window and update the client config to match.
- The server binds to 127.0.0.1 only — it is not reachable from other machines. Good.

### Option B — Unity's official MCP Server

Requires Unity 6+, the AI Assistant package (`com.unity.ai.assistant`), a project connected to Unity Cloud, and an active trial or subscription to Unity's AI tools beta.

1. Edit → Project Settings → AI → Unity MCP. Confirm **Unity Bridge** shows Running (green). If Stopped, click Start.
2. Expand Integrations, pick your client (Claude Code and Claude Desktop are both listed), click Configure.
3. If your client isn't auto-configurable, point it at the relay binary manually with `--mcp` as an argument. The relay installs to `~/.unity/relay/` on Editor start:
   - macOS (Apple Silicon): `~/.unity/relay/relay_mac_arm64.app/Contents/MacOS/relay_mac_arm64`
   - macOS (Intel): `~/.unity/relay/relay_mac_x64.app/Contents/MacOS/relay_mac_x64`
   - Windows: `%USERPROFILE%\.unity\relay\relay_win.exe`
   - Linux: `~/.unity/relay/relay_linux`
4. On first connect, Unity shows a Pending Connection. Go back to Project Settings → AI → Unity MCP, review the client details, click Accept. Approved clients reconnect automatically thereafter.

Unity's AI tools are in open beta — behaviour and availability can change without notice. That's a real consideration for a project you want to still build in six months.

### 2.3 🤖 MCP — Smoke test the connection

> Prompt: "Read the Unity console and summarise any warnings or errors. Then list the GameObjects in the currently open scene."

If you get a real answer rather than an apology, you're connected.

### 2.4 Rules of engagement (read this once, follow it forever)

- **Commit before you delegate.** Every 🤖 MCP step below should start from a clean working tree. An agent that mangles a scene is trivial to recover from with `git checkout`; without a commit it isn't.
- **Exit Play mode first.** Scene manipulation and prefab editing generally fail or misbehave while the Editor is playing.
- **One Unity instance.** If you have several projects open, the bridge may attach to the wrong one. Close the others, or explicitly set the active project path.
- **Review the diff.** Treat agent scene edits like a colleague's pull request: `git diff` before you commit.
- **Name things precisely in prompts.** MCP resolves GameObjects by name. "The origin thing" fails; "XR Origin (Mobile AR)" succeeds. Ask it to list the hierarchy first if you're unsure.

## 3. Project scaffolding

### 3.1 🔧 MANUAL — Editor housekeeping

Edit → Project Settings → Editor

- Version Control → Mode: **Visible Meta Files**
- Asset Serialization → Mode: **Force Text**

Both are essential for Git diffs and merges. Do them before anything accumulates.

### 3.2 🤖 MCP — Folder structure

> Prompt: "In the Unity project, create this folder structure under Assets/: `_Project/Art/Materials`, `_Project/Art/Models`, `_Project/Art/Shaders`, `_Project/Prefabs`, `_Project/Scenes`, `_Project/Scripts/Runtime`, `_Project/Scripts/Editor`, `_Project/Settings`, `_Project/Data`. Then move the URP settings assets Unity generated at project creation into `_Project/Settings`."

The leading underscore keeps your code sorted above imported packages. Unity fixes the URP asset references automatically when the agent moves them through the AssetDatabase.

### 3.3 🔧 MANUAL — Git setup

```
git init
git lfs install
```

`.gitignore` — use the official Unity one (github.com/github/gitignore/blob/main/Unity.gitignore). Must exclude `Library/`, `Temp/`, `Obj/`, `Build/`, `Builds/`, `Logs/`, `UserSettings/`, `*.csproj`, `*.sln`.

`.gitattributes` in the project root:

```
* text=auto

# Unity YAML — enable smart merge
*.unity   merge=unityyamlmerge eol=lf
*.prefab  merge=unityyamlmerge eol=lf
*.asset   merge=unityyamlmerge eol=lf
*.mat     merge=unityyamlmerge eol=lf
*.anim    merge=unityyamlmerge eol=lf

# Binary assets via LFS
*.fbx     filter=lfs diff=lfs merge=lfs -text
*.png     filter=lfs diff=lfs merge=lfs -text
*.jpg     filter=lfs diff=lfs merge=lfs -text
*.psd     filter=lfs diff=lfs merge=lfs -text
*.wav     filter=lfs diff=lfs merge=lfs -text
*.mp3     filter=lfs diff=lfs merge=lfs -text
```

```
git add .
git commit -m "Phase 1.0: URP project + MCP bridge, Unity 6.3 LTS"
```

### 3.4 🔧 MANUAL — Write CLAUDE.md (the highest-leverage 15 minutes in this phase)

Drop this in the project root. It is the standing context every agent session inherits, and it is what stops you re-explaining the version-matching rule every single time.

```markdown
# DuploMR — Agent Context

## What this is
A mixed-reality Duplo build guide. Users see a highlighted physical brick and a
ghosted target position on a green Duplo baseplate, stepping through a pattern.
Android/ARCore first; Meta Quest 3 via OpenXR later.

## Hard constraints
- Unity 6.3 LTS (6000.3.x), URP. Never suggest Built-in Render Pipeline.
- AR Foundation, ARCore XR Plugin, and OpenXR Meta plugin MUST always share the
  same major.minor version (currently 6.3.x). Never mix.
- AR Foundation 6 has NO ARInputManager component. It was removed. Camera pose
  comes from TrackedPoseDriver (Input System) on the Main Camera. Ignore any
  tutorial pattern from AR Foundation 4 or 5.
- Target: ARM64 only, IL2CPP, min API 24.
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
```

That last workflow rule matters more than it looks. An agent that reads the console after every change catches its own compile errors instead of handing you a broken project.

## 4. Install the AR packages

### 4.1 🔧 MANUAL — Package installation

Package installs are one of the places to keep the agent out. Version resolution failures leave the project in a state that's easier to avoid than to unpick.

Window → Package Manager → Unity Registry, install in this order:

1. AR Foundation (6.3.x)
2. Google ARCore XR Plugin (6.3.x)
3. Input System (pulled in as a dependency; if Unity prompts "restart for the new input backend?", click Yes)

Or, for team reproducibility, close Unity and edit `Packages/manifest.json` directly:

```json
"com.unity.xr.arfoundation": "6.3.0",
"com.unity.xr.arcore": "6.3.0",
"com.unity.inputsystem": "1.14.0",
```

Substitute the actual current patch versions from Package Manager — but keep `arfoundation` and `arcore` identical.

### 4.2 🔧 MANUAL — Import the AR Foundation samples

Clone github.com/Unity-Technologies/arfoundation-samples on the branch matching AR Foundation 6.3, and copy in the AR Feathered Plane prefab and its shader. It's far better looking than anything you'd knock up in ten minutes and makes plane detection legible while debugging.

### 4.3 🤖 MCP — Verify the install landed cleanly

> Prompt: "Read Packages/manifest.json and confirm that com.unity.xr.arfoundation and com.unity.xr.arcore are the same version. Then read the Unity console and report any package resolution errors."

```
git commit -am "Phase 1.1: AR Foundation 6.3 + ARCore plugin"
```

## 5. 🔧 MANUAL — XR Plug-in Management and Player Settings

These live in Editor GUI panels. Some MCP servers can read build settings and a few can write them, but the failure mode of a silently wrong Player Setting is a 20-minute IL2CPP build that produces a black screen. Do these by hand, once, carefully.

### 5.1 Platform switch

File → Build Profiles → Android → Switch Platform. Takes a few minutes to re-import.

### 5.2 XR Plug-in Management

Edit → Project Settings → XR Plug-in Management → Android tab (robot icon) → ✅ Google ARCore. Leave **Initialize XR on Startup** ticked.

Project Settings → XR Plug-in Management → ARCore

- **Requirement:** Required — app installs only on ARCore-capable devices. Use Optional only if you later want a non-AR fallback.
- **Depth:** Optional for Phase 1.

### 5.3 Player Settings → Android

**Other Settings → Identification**

| Setting | Value |
|---|---|
| Package Name | `com.yourname.duplomr` (unique, reverse-DNS, lowercase) |
| Minimum API Level | Android 7.0 (API 24) |
| Target API Level | Automatic (highest installed) |

**Other Settings → Configuration**

| Setting | Value | Why |
|---|---|---|
| Scripting Backend | IL2CPP | Mono won't produce ARM64 |
| API Compatibility | .NET Standard 2.1 | Default is fine |
| Target Architectures | ✅ ARM64 only | ARMv7 doubles build time for devices you don't care about |
| Active Input Handling | Input System Package (New) | Set to Both only if a sample needs legacy input |
| Internet Access | Require | Harmless, saves a later manifest edit |

**Other Settings → Rendering**

| Setting | Value | Why |
|---|---|---|
| Auto Graphics API | ❌ Unticked | You must control the order explicitly |
| Graphics APIs | OpenGLES3 first; Vulkan optional second | AR Foundation 6 supports Vulkan on ARCore, but OpenGLES3 is the path of least resistance for a first build. Black camera feed on first run? Remove Vulkan and rebuild. |
| Multithreaded Rendering | ✅ Ticked | Fine on AR Foundation 6; guides telling you to disable it are out of date |
| Color Space | Linear | URP default; do not switch to Gamma |

**Quality:** for Android, default level Medium or lower, reduce shadow distance. AR is already spending a lot of the frame budget on camera background and CPU tracking.

**Publishing:** leave the keystore alone. Unity signs debug builds with a temporary key.

```
git commit -am "Phase 1.2: Android player + XR plug-in settings"
```

## 6. 🤖 MCP — Scene setup

This is where the bridge genuinely earns its place. Building the AR rig by hand is ten minutes of menu navigation and drag-and-drop; here it's one prompt and a review.

### 6.1 Create the scene and rig

> Prompt: "Create a new scene at Assets/_Project/Scenes/ARSandbox.unity and open it. Delete the default Main Camera. Add an AR Session GameObject (GameObject → XR → AR Session) and an XR Origin (Mobile AR) (GameObject → XR → XR Origin (Mobile AR)). Then add ARPlaneManager, ARRaycastManager, and ARAnchorManager components to the XR Origin GameObject. Set the ARPlaneManager detection mode to Horizontal only. Save the scene and add it to the build settings scene list at index 0. Then read the console and report any errors."

### 6.2 👁️ VERIFY the hierarchy yourself

```
AR Session                     [ARSession]
XR Origin (Mobile AR)          [XROrigin, ARPlaneManager, ARRaycastManager, ARAnchorManager]
└── Camera Offset
    └── Main Camera            [Camera, ARCameraManager, ARCameraBackground, TrackedPoseDriver]
```

Check by hand:

- Main Camera Clear Flags = Solid Color, black, alpha 0. ARCameraBackground draws the feed.
- XROrigin's Camera and Camera Floor Offset Object fields are populated.
- There is no ARInputManager — it was removed in AR Foundation 6. If the agent added one, delete it and correct CLAUDE.md.
- ARPlaneManager detection mode is Horizontal (vertical planes are noise for this project).

### 6.3 🤖 MCP — Plane prefab

> Prompt: "Assign the AR Feathered Plane prefab from the imported samples to the ARPlaneManager's Plane Prefab field on XR Origin (Mobile AR)."

If you skipped the samples: ask it to build a placeholder — a Plane primitive with ARPlane, ARPlaneMeshVisualizer, MeshFilter, MeshRenderer, and a semi-transparent unlit URP material.

### 6.4 🤖 MCP — Grey cube prefab

> Prompt: "Create a URP Lit material at Assets/_Project/Art/Materials/M_GreyDebug.mat with base colour hex 9A9A9A and smoothness 0.2. Create a cube GameObject scaled to (0.05, 0.05, 0.05), assign that material, remove its BoxCollider, save it as a prefab at Assets/_Project/Prefabs/P_GreyCube.prefab, then delete the instance from the scene."

5 cm is roughly a Duplo brick footprint, so it reads at the right physical size on the table. The collider is removed deliberately — it will interfere with raycasts later.

## 7. 🤖 MCP — The scripts

Give the agent the spec, then read what it produces. The reference implementations below are what you should end up with; use them to check its work rather than pasting them in blind.

### 7.1 TapToPlaceAnchoredCube.cs

> Prompt: "Create Assets/_Project/Scripts/Runtime/TapToPlaceAnchoredCube.cs. It requires ARRaycastManager, ARAnchorManager, and ARPlaneManager on the same GameObject. On a first-finger touch down (Input System EnhancedTouch), raycast the screen position against TrackableType.PlaneWithinPolygon. If the hit plane's alignment is not HorizontalUp, ignore it. Otherwise create an anchor at the hit position with identity rotation using ARAnchorManager.TryAddAnchorAsync, destroy any previously spawned cube and anchor, then instantiate the cube prefab as a child of the new anchor with a local Y offset of half the cube height. Log failures. Follow the conventions in CLAUDE.md."

Expected result:

```csharp
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

/// <summary>
/// Phase 1 sandbox: tap a detected horizontal plane to spawn a grey cube
/// parented to a real spatial anchor. Proves plane detection, raycasting,
/// and anchor persistence in one script.
/// </summary>
[RequireComponent(typeof(ARRaycastManager))]
[RequireComponent(typeof(ARAnchorManager))]
[RequireComponent(typeof(ARPlaneManager))]
public class TapToPlaceAnchoredCube : MonoBehaviour
{
    [SerializeField] GameObject m_CubePrefab;
    [SerializeField] bool m_HorizontalUpOnly = true;
    [SerializeField] float m_CubeHalfHeight = 0.025f;

    ARRaycastManager m_RaycastManager;
    ARAnchorManager  m_AnchorManager;
    ARPlaneManager   m_PlaneManager;

    static readonly List<ARRaycastHit> s_Hits = new List<ARRaycastHit>();

    GameObject m_SpawnedCube;
    ARAnchor   m_CurrentAnchor;

    void Awake()
    {
        m_RaycastManager = GetComponent<ARRaycastManager>();
        m_AnchorManager  = GetComponent<ARAnchorManager>();
        m_PlaneManager   = GetComponent<ARPlaneManager>();
    }

    void OnEnable()
    {
        EnhancedTouchSupport.Enable();
        Touch.onFingerDown += OnFingerDown;
    }

    void OnDisable()
    {
        Touch.onFingerDown -= OnFingerDown;
        EnhancedTouchSupport.Disable();
    }

    async void OnFingerDown(Finger finger)
    {
        if (finger.index != 0) return;                 // first finger only
        if (m_CubePrefab == null) return;

        if (!m_RaycastManager.Raycast(finger.screenPosition, s_Hits,
                                      TrackableType.PlaneWithinPolygon))
            return;

        var hit = s_Hits[0];

        if (m_HorizontalUpOnly)
        {
            var plane = m_PlaneManager.GetPlane(hit.trackableId);
            if (plane == null || plane.alignment != PlaneAlignment.HorizontalUp)
                return;
        }

        // Flatten the rotation: we want the cube axis-aligned to the world,
        // not tilted by the raycast normal.
        var pose = new Pose(hit.pose.position, Quaternion.identity);
        var result = await m_AnchorManager.TryAddAnchorAsync(pose);

        if (!result.status.IsSuccess())
        {
            Debug.LogWarning($"[DuploMR] Anchor creation failed: {result.status}");
            return;
        }

        if (m_SpawnedCube != null) Destroy(m_SpawnedCube);
        if (m_CurrentAnchor != null) Destroy(m_CurrentAnchor.gameObject);

        m_CurrentAnchor = result.value;
        m_SpawnedCube = Instantiate(m_CubePrefab, m_CurrentAnchor.transform);
        m_SpawnedCube.transform.localPosition = new Vector3(0f, m_CubeHalfHeight, 0f);
        m_SpawnedCube.transform.localRotation = Quaternion.identity;

        Debug.Log($"[DuploMR] Cube anchored at {pose.position}");
    }
}
```

**API note:** `TryAddAnchorAsync` returns an awaitable `Result<ARAnchor>` with `.status` and `.value`. If your package version doesn't expose it, fall back to the synchronous `ARAnchorManager.AttachAnchor(plane, pose)`. Worth checking with:

> Prompt: "Check which anchor-creation APIs are available on ARAnchorManager in the installed AR Foundation version, and confirm the script compiles. Read the console and report."

### 7.2 ARStatusHud.cs — on-screen debug readout

> Prompt: "Create Assets/_Project/Scripts/Runtime/ARStatusHud.cs, an IMGUI debug overlay showing ARSession.state, the count of tracked planes, the count of anchors, and current FPS, at font size 34 in white in the top-left."

```csharp
using UnityEngine;
using UnityEngine.XR.ARFoundation;

public class ARStatusHud : MonoBehaviour
{
    [SerializeField] ARPlaneManager m_PlaneManager;
    [SerializeField] ARAnchorManager m_AnchorManager;

    GUIStyle m_Style;

    void OnGUI()
    {
        m_Style ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 34,
            normal = { textColor = Color.white }
        };

        int planes = 0;
        foreach (var _ in m_PlaneManager.trackables) planes++;

        int anchors = 0;
        foreach (var _ in m_AnchorManager.trackables) anchors++;

        GUI.Label(new Rect(24, 24, 900, 200),
            $"AR state : {ARSession.state}\n" +
            $"Planes   : {planes}\n" +
            $"Anchors  : {anchors}\n" +
            $"FPS      : {(1f / Time.smoothDeltaTime):F0}",
            m_Style);
    }
}
```

Ten minutes here saves hours of blind device debugging in every later phase. IMGUI is fine for a debug HUD — everything user-facing from Phase 5 onward will be world-space UI.

### 7.3 🤖 MCP — Wire the components

> Prompt: "Add TapToPlaceAnchoredCube and ARStatusHud to the XR Origin (Mobile AR) GameObject. Assign P_GreyCube to the Cube Prefab field, and assign the ARPlaneManager and ARAnchorManager on the same GameObject to the HUD's serialized fields. Then read the console."

### 7.4 👁️ VERIFY

Open the Inspector on XR Origin. No `None (Game Object)` fields. Unassigned serialized references are the most common thing an agent leaves behind, because a null reference compiles perfectly happily and only fails at runtime.

```
git commit -am "Phase 1.3: tap-to-place anchored cube + debug HUD"
```

## 8. Test in the Editor first (XR Simulation)

Do not go straight to device. AR Foundation 6 ships XR Simulation, which fakes plane detection against a virtual room so you can iterate at Editor speed.

### 8.1 🔧 MANUAL

1. Project Settings → XR Plug-in Management → XR Simulation — ensure it's available.
2. Window → XR → AR Foundation → XR Environment. Pick DefaultSimulationEnvironment or a living-room prefab.
3. Press Play. Navigate with WASD + right-mouse-look (rebindable under XR Simulation Preferences).
4. Planes should appear on tables and floors. Click a plane — the grey cube should spawn.

### 8.2 🤖 MCP — Debug loop (exit Play mode first)

> Prompt: "Read the Unity console. If there are errors related to the AR scripts, identify the responsible script, read it, propose a fix, apply it, then read the console again to confirm."

This closes the read-error → edit-script → re-read loop without you copy-pasting anything, which is the single biggest day-to-day win of having the bridge in place.

If it works in simulation, the logic is right — any device failure is a build/config issue, not a code issue. That separation is the whole point of this step.

```
git commit -am "Phase 1.4: verified in XR Simulation"
```

## 9. 🔧 MANUAL — Build and deploy to the phone

MCP can trigger builds on some servers, but for the first Android build do it yourself so you see every warning.

1. Connect the phone, unlock it, accept the debugging prompt.
2. File → Build Profiles → Android. Under **Run Device**, refresh and select your phone. If absent:

   ```
   adb devices
   ```

   (`adb` is at `<Unity install>/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/`.) `unauthorized` means you haven't accepted the on-phone prompt.
3. Tick **Development Build** and **Script Debugging** for this first build.
4. Build And Run. Output folder outside `Assets/` — use `Builds/`, already gitignored.
5. First IL2CPP build is slow: 10–20 minutes is normal. Later builds are much faster.

### 9.1 Watch the device log

```
adb logcat -s Unity:V DEBUG:V AndroidRuntime:E
```

Your `[DuploMR]` logs and any native crashes appear here.

### 9.2 🤖 MCP — Triage

Paste failing logcat output into your agent session. With the bridge attached it can cross-reference against the actual scene and scripts rather than guessing from the stack trace alone.

## 10. 👁️ VERIFY — Acceptance criteria

Phase 1 is done when all of these are true. None of these can be delegated — they require a human, a phone, and a table.

- [ ] App launches without a crash and shows the live camera feed (not black, not frozen).
- [ ] `ARSession.state` reads `SessionTracking` in the HUD within ~5 seconds of pointing at a textured surface.
- [ ] Moving the phone slowly over a table produces at least one horizontal plane, visualised.
- [ ] Tapping the plane spawns exactly one grey cube sitting on the surface, not floating or sunk.
- [ ] Walking a full circle around the table and returning leaves the cube in the same physical spot, within a couple of centimetres.
- [ ] The cube does not jitter noticeably when you hold the phone still.
- [ ] Anchor count in the HUD is 1, not climbing with every tap.
- [ ] Frame rate is ≥ 30 fps, ideally 60.
- [ ] The whole thing runs from a fresh `git clone` + open in Unity, with no manual setup beyond opening the scene.

That last one matters most if anyone else will touch this repo.

## 11. Troubleshooting reference

| Symptom | Likely cause | Fix |
|---|---|---|
| Black screen, no camera | Vulkan in the graphics API list, or Auto Graphics API on | Untick Auto Graphics API, leave OpenGLES3 only, rebuild |
| Black screen, no camera | Missing camera permission | Inspect `Temp/StagingArea/AndroidManifest.xml` after a build |
| App installs then instantly closes | ARCore "Required" on an unsupported device | Check the device against Google's supported list |
| Failed to resolve packages | AR Foundation / ARCore version mismatch | Force both to the same version in `manifest.json`, delete `Library/`, reopen |
| No planes ever detected | Featureless surface (plain white table, glass, glossy) | Test on wood grain or a patterned surface; add a tea towel |
| Planes detected but taps do nothing | ARRaycastManager missing, or legacy-only input handling | Verify the component; set Active Input Handling to Input System Package or Both |
| Cube drifts several cm | Anchor not actually used, or poor tracking conditions | Confirm the cube's parent is the ARAnchor transform; test in brighter, more textured conditions |
| Cube half-buried in the table | Pivot at centre, no offset | Confirm `m_CubeHalfHeight` matches half the cube's scale |
| Gradle / SDK errors | Editor's bundled SDK not selected | Preferences → External Tools → re-tick all three "Installed with Unity" boxes |
| DllNotFoundException on launch | Architecture mismatch | Target Architectures: ARM64 only |

### MCP-specific issues

| Symptom | Fix |
|---|---|
| Red indicator in the MCP window | Click Start Server. Check nothing else owns port 8080. |
| Client shows no Unity tools | Restart the client after starting the Unity server — order matters. |
| Agent edits the wrong project | Close other Unity instances, or set the active instance by project path. |
| Scene operations fail silently | You're in Play mode. Exit it. |
| "GameObject not found" | Ask the agent to list the scene hierarchy first, then reference the exact name. |
| Agent claims success but nothing changed | Ask it to read the console and re-read the scene hierarchy to confirm. Don't take "done" at face value. |
| Connection blocked | The server binds to loopback only; check the local firewall isn't blocking 127.0.0.1. |

## 12. What to hand forward to Phase 2

Committed by the end of Phase 1:

- Unity 6.3 LTS URP project on Android with AR Foundation 6.3 + ARCore 6.3
- A working MCP bridge and a `CLAUDE.md` the agent actually reads
- `ARSandbox.unity` with a working AR rig, plane/raycast/anchor managers
- `TapToPlaceAnchoredCube.cs` and `ARStatusHud.cs`
- `P_GreyCube.prefab` and `M_GreyDebug.mat`
- `.gitignore` / `.gitattributes` that make the repo cloneable
- A tag: `git tag phase-1-complete`

Two things carry directly into later phases:

1. The raycast-onto-plane pattern becomes the two-point baseplate calibration in Phase 3. You're already 80% there — capture two taps instead of one and derive origin + yaw from them.
2. The anchor pattern becomes the baseplate anchor. Every ghost brick will be a child of that single anchor, so the whole build sits in one rigid coordinate frame.

Where MCP pays off most from here: Phase 2 (pattern data model and authoring tooling — a lot of repetitive ScriptableObject and editor-window code), Phase 4 (prefab variants and material wiring for six brick colours), and Phase 5 (world-space UI assembly, which is the most tedious drag-and-drop work in the whole project).

Deliberately deferred: the Quest 3 build target (Phase 1b), light estimation, occlusion, plane-visual polish, and any UI beyond the debug HUD.