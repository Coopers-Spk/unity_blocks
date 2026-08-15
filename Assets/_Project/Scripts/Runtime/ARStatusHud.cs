using UnityEngine;
using UnityEngine.XR.ARFoundation;

public class ARStatusHud : MonoBehaviour
{
    [SerializeField] ARPlaneManager m_PlaneManager;
    [SerializeField] ARAnchorManager m_AnchorManager;
    [SerializeField] TapToPlaceAnchoredCube m_Placer;

    GUIStyle m_Style;

    void OnGUI()
    {
        if (m_Style == null)
        {
            m_Style = new GUIStyle(GUI.skin.label)
            {
                fontSize = 34,
                normal = { textColor = Color.white }
            };
        }

        int planes = 0;
        if (m_PlaneManager != null)
            foreach (var _ in m_PlaneManager.trackables) planes++;

        int anchors = 0;
        if (m_AnchorManager != null)
            foreach (var _ in m_AnchorManager.trackables) anchors++;

        // Subsystem state is the difference between "no planes yet" and "AR never
        // started" — the two look identical from a plane count alone.
        var raycastReady = m_PlaneManager != null && m_PlaneManager.subsystem != null
            && m_PlaneManager.subsystem.running;

        GUI.Label(new Rect(24, 24, 1200, 260),
            $"AR state : {ARSession.state}\n" +
            $"Planes   : {planes}   (subsystem {(raycastReady ? "running" : "DOWN")})\n" +
            $"Anchors  : {anchors}\n" +
            $"FPS      : {(1f / Time.smoothDeltaTime):F0}\n" +
            $"Last tap : {(m_Placer != null ? m_Placer.LastResult : "n/a")}",
            m_Style);
    }
}
