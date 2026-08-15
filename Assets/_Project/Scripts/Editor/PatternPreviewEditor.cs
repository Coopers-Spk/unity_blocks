using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(PatternPreview))]
public class PatternPreviewEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        var preview = (PatternPreview)target;

        EditorGUILayout.Space();

        using (new EditorGUI.DisabledScope(preview.Pattern == null))
        {
            if (GUILayout.Button("Rebuild Preview", GUILayout.Height(28)))
            {
                Undo.RegisterFullObjectHierarchyUndo(preview.gameObject, "Rebuild Pattern Preview");
                preview.Rebuild();
            }
        }

        if (GUILayout.Button("Clear"))
        {
            Undo.RegisterFullObjectHierarchyUndo(preview.gameObject, "Clear Pattern Preview");
            preview.Clear();
        }

        if (preview.Pattern == null)
            EditorGUILayout.HelpBox("Assign a PatternAsset to build a preview.", MessageType.Info);
        else
            EditorGUILayout.HelpBox(
                $"{preview.Pattern.DisplayName} — {preview.Pattern.StepCount} step(s), " +
                $"{preview.Pattern.BaseplateWidthStuds}x{preview.Pattern.BaseplateDepthStuds} baseplate, " +
                $"status {preview.Pattern.Status}.", MessageType.None);
    }
}
