using UnityEngine;
using UnityEngine.XR.ARFoundation;

public class ARStatusHud : MonoBehaviour
{
    [SerializeField] ARPlaneManager m_PlaneManager;
    [SerializeField] ARAnchorManager m_AnchorManager;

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
