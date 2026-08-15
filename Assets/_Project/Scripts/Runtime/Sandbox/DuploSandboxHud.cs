using UnityEngine;
using UnityEngine.XR.ARFoundation;

/// <summary>
/// IMGUI control panel for the sandbox. Deliberately touch-sized: this has to be usable
/// on a phone, not only with the Editor keyboard shortcuts.
/// </summary>
public class DuploSandboxHud : MonoBehaviour
{
    [SerializeField] DuploSandboxController m_Controller;
    [SerializeField] ARPlaneManager m_PlaneManager;

    GUIStyle m_Label;
    GUIStyle m_Button;

    void OnGUI()
    {
        EnsureStyles();

        var planes = 0;
        if (m_PlaneManager != null)
            foreach (var _ in m_PlaneManager.trackables) planes++;

        var subsystemUp = m_PlaneManager != null && m_PlaneManager.subsystem != null
                          && m_PlaneManager.subsystem.running;

        GUI.Label(new Rect(20, 20, 1200, 200),
            $"AR state : {ARSession.state}   planes {planes} ({(subsystemUp ? "running" : "DOWN")})\n" +
            $"Bricks   : {(m_Controller != null ? m_Controller.BrickCount : 0)}\n" +
            $"FPS      : {(1f / Time.smoothDeltaTime):F0}\n" +
            $"> {(m_Controller != null ? m_Controller.LastResult : "no controller")}",
            m_Label);

        if (m_Controller == null || !m_Controller.IsPlaced) return;

        var h = Mathf.Max(64f, Screen.height * 0.09f);
        var w = Mathf.Max(150f, Screen.width * 0.17f);
        var y = Screen.height - h - 24f;

        var shape = m_Controller.CurrentShape;
        var deleting = m_Controller.Mode == SandboxMode.Delete;

        // The mode changes what every tap does, so it gets colour rather than just a label.
        var previous = GUI.backgroundColor;
        GUI.backgroundColor = deleting ? new Color(0.85f, 0.30f, 0.28f) : new Color(0.30f, 0.65f, 0.35f);

        if (GUI.Button(new Rect(24, y, w, h), deleting ? "DELETE" : "BUILD", m_Button))
            m_Controller.ToggleMode();

        GUI.backgroundColor = previous;

        using (new GUIDisabled(deleting))
        {
            if (GUI.Button(new Rect(24 + (w + 12), y, w, h), shape != null ? shape.ShapeLabel : "-", m_Button))
                m_Controller.CycleShape();

            if (GUI.Button(new Rect(24 + (w + 12) * 2, y, w, h), m_Controller.CurrentColour.ToString(), m_Button))
                m_Controller.CycleColour();

            if (GUI.Button(new Rect(24 + (w + 12) * 3, y, w, h), $"{(int)m_Controller.CurrentRotation * 90}°", m_Button))
                m_Controller.CycleRotation();
        }

        if (GUI.Button(new Rect(24 + (w + 12) * 4, y, w, h), "Undo", m_Button))
            m_Controller.UndoLast();

        if (GUI.Button(new Rect(24 + (w + 12) * 5, y, w, h), "Reset", m_Button))
            m_Controller.ResetBaseplate();
    }

    /// <summary>Scoped GUI.enabled, since GUI.Button here uses explicit Rects rather than layout groups.</summary>
    readonly struct GUIDisabled : System.IDisposable
    {
        readonly bool m_Previous;

        public GUIDisabled(bool disabled)
        {
            m_Previous = GUI.enabled;
            GUI.enabled = m_Previous && !disabled;
        }

        public void Dispose() => GUI.enabled = m_Previous;
    }

    void EnsureStyles()
    {
        if (m_Label == null)
            m_Label = new GUIStyle(GUI.skin.label)
            {
                fontSize = 30,
                normal = { textColor = Color.white }
            };

        if (m_Button == null)
            m_Button = new GUIStyle(GUI.skin.button) { fontSize = 28 };
    }
}
