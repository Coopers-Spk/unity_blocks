using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

/// <summary>
/// What a tap on the model does. Build and Delete must be separate modes rather than one
/// gesture: a brick hides the baseplate beneath it, so if tapping a brick deleted it there
/// would be no way left to stack on top of that brick at all.
/// </summary>
public enum SandboxMode
{
    Build,
    Delete
}

/// <summary>
/// AR Duplo sandbox. First tap anchors a baseplate to a detected horizontal surface;
/// after that, taps add bricks to it and tapping an existing brick removes it.
///
/// The anchoring half is Phase 1's proven pattern (raycast to a HorizontalUp plane,
/// TryAddAnchorAsync, parent to the anchor). The building half reuses Phase 2 wholesale:
/// PatternGeometry for the grid maths and PatternValidator for what may be placed.
/// </summary>
[RequireComponent(typeof(ARRaycastManager))]
[RequireComponent(typeof(ARAnchorManager))]
[RequireComponent(typeof(ARPlaneManager))]
public class DuploSandboxController : MonoBehaviour
{
    [SerializeField] DuploSandboxModel m_ModelPrefab;
    [SerializeField] ColourPalette m_Palette;
    [SerializeField] PatternAsset m_StartingPattern;
    [SerializeField] List<BrickDefinition> m_Shapes = new List<BrickDefinition>();
    [SerializeField] bool m_HorizontalUpOnly = true;

    ARRaycastManager m_RaycastManager;
    ARAnchorManager m_AnchorManager;
    ARPlaneManager m_PlaneManager;
    Camera m_Camera;

    static readonly List<ARRaycastHit> s_Hits = new List<ARRaycastHit>();

    ARAnchor m_Anchor;
    DuploSandboxModel m_Model;

    int m_ShapeIndex;
    int m_ColourIndex;
    Rot90 m_Rotation = Rot90.Deg0;
    SandboxMode m_Mode = SandboxMode.Build;

    public SandboxMode Mode => m_Mode;
    public bool IsPlaced => m_Model != null;
    public string LastResult { get; private set; } = "tap a surface to place the baseplate";
    public int BrickCount => m_Model != null ? m_Model.BrickCount : 0;

    public BrickDefinition CurrentShape
        => m_Shapes.Count > 0 ? m_Shapes[Mathf.Clamp(m_ShapeIndex, 0, m_Shapes.Count - 1)] : null;

    public BrickColour CurrentColour => (BrickColour)m_ColourIndex;
    public Rot90 CurrentRotation => m_Rotation;

    void Awake()
    {
        m_RaycastManager = GetComponent<ARRaycastManager>();
        m_AnchorManager = GetComponent<ARAnchorManager>();
        m_PlaneManager = GetComponent<ARPlaneManager>();
        m_Camera = Camera.main;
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

    void OnFingerDown(Finger finger)
    {
        if (finger.index != 0) return;
        HandleTap(finger.screenPosition);
    }

#if UNITY_EDITOR
    void Update()
    {
        // XR Simulation runs on the desktop, where there is no Touchscreen device, so the
        // EnhancedTouch path above never fires. Same reasoning as Phase 1's
        // TapToPlaceAnchoredCube - do not "clean this up".
        var mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            HandleTap(mouse.position.ReadValue());

        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.rKey.wasPressedThisFrame) CycleRotation();
        if (keyboard.tabKey.wasPressedThisFrame) CycleShape();
        if (keyboard.cKey.wasPressedThisFrame) CycleColour();
        if (keyboard.zKey.wasPressedThisFrame) UndoLast();
        if (keyboard.xKey.wasPressedThisFrame) ToggleMode();
    }
#endif

    // ---- input ----------------------------------------------------------------

    public void HandleTap(Vector2 screenPosition)
    {
        if (!IsPlaced) TryPlaceBaseplate(screenPosition);
        else TryEditModel(screenPosition);
    }

    public void CycleShape()
    {
        if (m_Shapes.Count == 0) return;
        m_ShapeIndex = (m_ShapeIndex + 1) % m_Shapes.Count;
        Report($"shape {CurrentShape.ShapeLabel}");
    }

    public void CycleColour()
    {
        m_ColourIndex = (m_ColourIndex + 1) % System.Enum.GetValues(typeof(BrickColour)).Length;
        Report($"colour {CurrentColour}");
    }

    public void CycleRotation()
    {
        m_Rotation = (Rot90)(((int)m_Rotation + 1) % 4);
        Report($"rotation {m_Rotation}");
    }

    public void ToggleMode()
    {
        m_Mode = m_Mode == SandboxMode.Build ? SandboxMode.Delete : SandboxMode.Build;
        Report(m_Mode == SandboxMode.Build
            ? "build mode — tap to place, tap a brick to stack on it"
            : "delete mode — tap a brick to remove it");
    }

    public void UndoLast()
    {
        if (m_Model == null) return;
        Report(m_Model.TryRemoveLast() ? "removed last brick" : "nothing to remove");
    }

    public void ResetBaseplate()
    {
        if (m_Model != null) Destroy(m_Model.gameObject);
        if (m_Anchor != null) Destroy(m_Anchor.gameObject);

        m_Model = null;
        m_Anchor = null;
        Report("tap a surface to place the baseplate");
    }

    // ---- placing the baseplate ------------------------------------------------

    async void TryPlaceBaseplate(Vector2 screenPosition)
    {
        if (m_ModelPrefab == null)
        {
            Report("no sandbox model prefab assigned", warn: true);
            return;
        }

        if (m_RaycastManager.subsystem == null || !m_RaycastManager.subsystem.running)
        {
            Report("raycast subsystem not running", warn: true);
            return;
        }

        if (!m_RaycastManager.Raycast(screenPosition, s_Hits, TrackableType.PlaneWithinPolygon))
        {
            Report("no plane under tap");
            return;
        }

        var hit = s_Hits[0];

        if (m_HorizontalUpOnly)
        {
            var plane = m_PlaneManager.GetPlane(hit.trackableId);
            if (plane == null || plane.alignment != PlaneAlignment.HorizontalUp)
            {
                Report("that surface is not horizontal");
                return;
            }
        }

        // Face the baseplate's +Z away from the camera, so the grid is oriented sensibly
        // from where the user is standing rather than along an arbitrary world axis.
        var yaw = m_Camera != null
            ? Quaternion.Euler(0f, m_Camera.transform.eulerAngles.y, 0f)
            : Quaternion.identity;

        var pose = new Pose(hit.pose.position, yaw);
        var result = await m_AnchorManager.TryAddAnchorAsync(pose);

        if (!result.status.IsSuccess())
        {
            Report($"anchor creation failed: {result.status}", warn: true);
            return;
        }

        m_Anchor = result.value;
        m_Model = Instantiate(m_ModelPrefab, m_Anchor.transform);

        // Centre the plate on the tap rather than starting its corner there, which would
        // put the model off to one side of where the user pointed.
        var halfWidth = m_Model.BaseplateWidthStuds * BrickConstants.StudPitchMetres * 0.5f;
        var halfDepth = m_Model.BaseplateDepthStuds * BrickConstants.StudPitchMetres * 0.5f;
        m_Model.transform.localPosition = new Vector3(-halfWidth, 0f, -halfDepth);

        if (m_StartingPattern != null) m_Model.LoadPattern(m_StartingPattern);

        Report($"baseplate anchored — tap it to add bricks ({m_Model.BrickCount} loaded)");
    }

    // ---- editing the model ----------------------------------------------------

    void TryEditModel(Vector2 screenPosition)
    {
        if (m_Camera == null) m_Camera = Camera.main;
        if (m_Camera == null) return;

        var ray = m_Camera.ScreenPointToRay(screenPosition);

        // Physics raycast against the baseplate and brick colliders, NOT an AR raycast:
        // once the model is anchored, the user is pointing at virtual geometry.
        if (!Physics.Raycast(ray, out var hit, 20f))
        {
            Report("tap the baseplate");
            return;
        }

        if (!hit.collider.transform.IsChildOf(m_Model.transform))
        {
            Report("tap the baseplate");
            return;
        }

        if (m_Mode == SandboxMode.Delete)
        {
            Report(m_Model.TryRemoveByView(hit.collider.gameObject)
                ? $"removed brick ({m_Model.BrickCount} left)"
                : "tap a brick to delete it");
            return;
        }

        var shape = CurrentShape;
        if (shape == null)
        {
            Report("no brick shapes assigned", warn: true);
            return;
        }

        // Sample slightly INSIDE the surface that was hit. On a top face this changes
        // nothing; on a side face it pulls the sample into the brick's own column, so
        // clicking the side of a brick stacks on that brick rather than placing beside it.
        var samplePoint = hit.point - hit.normal * (BrickConstants.StudPitchMetres * 0.25f);

        if (!m_Model.TryResolveTarget(samplePoint, shape, m_Rotation, 0, out var placement))
        {
            Report("could not resolve a grid cell");
            return;
        }

        // Stack onto whatever already occupies the footprint, so tapping an existing
        // brick builds upward instead of being refused as an overlap.
        var footprint = PatternGeometry.FootprintAfterRotation(shape, m_Rotation);
        var layer = m_Model.TopLayerAt(new Vector2Int(placement.X, placement.Z), footprint);

        placement = new BrickPlacement(shape, placement.X, placement.Z, layer,
                                       m_Rotation, CurrentColour);

        Report(m_Model.TryAdd(placement, out var reason)
            ? $"placed {shape.ShapeLabel} {CurrentColour} at ({placement.X},{placement.Z}) L{layer}"
            : reason);
    }

    void Report(string message, bool warn = false)
    {
        LastResult = message;
        if (warn) Debug.LogWarning($"[DuploMR] {message}");
        else Debug.Log($"[DuploMR] {message}");
    }
}
