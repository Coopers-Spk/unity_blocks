using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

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

    async void OnFingerDown(Finger finger)
    {
        if (finger.index != 0) return;
        if (m_CubePrefab == null) return;

        if (!m_RaycastManager.Raycast(finger.screenPosition, s_Hits, TrackableType.PlaneWithinPolygon))
            return;

        var hit = s_Hits[0];

        if (m_HorizontalUpOnly)
        {
            var plane = m_PlaneManager.GetPlane(hit.trackableId);
            if (plane == null || plane.alignment != PlaneAlignment.HorizontalUp)
                return;
        }

        // Flatten the rotation: the cube should be world axis-aligned, not tilted by the raycast normal.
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
