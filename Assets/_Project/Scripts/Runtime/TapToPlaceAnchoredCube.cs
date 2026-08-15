using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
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
    ARAnchorManager m_AnchorManager;
    ARPlaneManager m_PlaneManager;

    static readonly List<ARRaycastHit> s_Hits = new List<ARRaycastHit>();

    GameObject m_SpawnedCube;
    ARAnchor m_CurrentAnchor;

    /// <summary>
    /// Outcome of the most recent placement attempt. Surfaced by ARStatusHud so a
    /// failed tap is legible on-device without a logcat attached.
    /// </summary>
    public string LastResult { get; private set; } = "no taps yet";

    void Awake()
    {
        m_RaycastManager = GetComponent<ARRaycastManager>();
        m_AnchorManager = GetComponent<ARAnchorManager>();
        m_PlaneManager = GetComponent<ARPlaneManager>();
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
        if (finger.index != 0) return;                 // first finger only
        TryPlace(finger.screenPosition);
    }

#if UNITY_EDITOR
    void Update()
    {
        // XR Simulation runs on the desktop, where no Touchscreen device exists, so
        // EnhancedTouch never raises onFingerDown and the touch path above is dead in
        // the Editor. Mirror a left-click onto the same placement code so what we test
        // in simulation is what ships. Right-drag stays free for the sim fly-camera.
        var mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            TryPlace(mouse.position.ReadValue());
    }
#endif

    async void TryPlace(Vector2 screenPosition)
    {
        if (m_CubePrefab == null)
        {
            Report("no cube prefab assigned", warn: true);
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
                Report($"plane rejected (alignment {(plane == null ? "unknown" : plane.alignment.ToString())})");
                return;
            }
        }

        // Flatten the rotation: the cube should be world axis-aligned, not tilted by the raycast normal.
        var pose = new Pose(hit.pose.position, Quaternion.identity);

        var result = await m_AnchorManager.TryAddAnchorAsync(pose);
        if (!result.status.IsSuccess())
        {
            Report($"anchor creation failed: {result.status}", warn: true);
            return;
        }

        if (m_SpawnedCube != null) Destroy(m_SpawnedCube);
        if (m_CurrentAnchor != null) Destroy(m_CurrentAnchor.gameObject);

        m_CurrentAnchor = result.value;
        m_SpawnedCube = Instantiate(m_CubePrefab, m_CurrentAnchor.transform);
        m_SpawnedCube.transform.localPosition = new Vector3(0f, m_CubeHalfHeight, 0f);
        m_SpawnedCube.transform.localRotation = Quaternion.identity;

        Report($"cube anchored at {pose.position}");
    }

    void Report(string message, bool warn = false)
    {
        LastResult = message;
        if (warn) Debug.LogWarning($"[DuploMR] {message}");
        else Debug.Log($"[DuploMR] {message}");
    }
}
