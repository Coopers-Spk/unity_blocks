using UnityEditor;
using UnityEngine;

/// <summary>
/// Inspector for a pattern: live validation at both levels, plus the Draft/Ready
/// transitions (spec D17). Promotion is refused rather than merely warned about, and both
/// transitions go through Undo so the status cannot be changed unrecoverably (spec D18).
/// </summary>
[CustomEditor(typeof(PatternAsset))]
public class PatternAssetEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        var pattern = (PatternAsset)target;

        EditorGUILayout.Space();

        if (GUILayout.Button("Open in Pattern Editor", GUILayout.Height(26)))
            PatternEditorWindow.Open(pattern);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Validation", EditorStyles.boldLabel);

        var authoring = PatternValidator.Validate(pattern, ValidationLevel.Authoring);
        var runtime = PatternValidator.Validate(pattern, ValidationLevel.Runtime);

        DrawResult("Authoring", authoring);
        DrawResult("Runtime", runtime);

        EditorGUILayout.Space();

        if (pattern.Status == PatternStatus.Draft)
        {
            using (new EditorGUI.DisabledScope(!runtime.IsValid))
            {
                if (GUILayout.Button("Promote to Ready", GUILayout.Height(26)))
                {
                    Undo.RecordObject(pattern, "Promote Pattern to Ready");

                    if (PatternStatusGate.TryPromoteToReady(pattern, out var result))
                    {
                        EditorUtility.SetDirty(pattern);
                        AssetDatabase.SaveAssets();
                        Debug.Log($"[DuploMR] '{pattern.DisplayName}' promoted to Ready.", pattern);
                    }
                    else
                    {
                        Debug.LogWarning($"[DuploMR] Promotion refused. {result.FirstError}", pattern);
                    }
                }
            }

            if (!runtime.IsValid)
                EditorGUILayout.HelpBox(
                    "Cannot promote until every Runtime-level issue is resolved. Phase 3 will " +
                    "refuse to load a pattern that is not Ready.", MessageType.Info);
        }
        else
        {
            if (GUILayout.Button("Revert to Draft", GUILayout.Height(26)))
            {
                Undo.RecordObject(pattern, "Revert Pattern to Draft");
                pattern.SetStatus(PatternStatus.Draft);
                EditorUtility.SetDirty(pattern);
                AssetDatabase.SaveAssets();
            }

            // Catches the case where the asset was edited outside this inspector.
            if (!runtime.IsValid)
                EditorGUILayout.HelpBox(
                    "This pattern is marked Ready but no longer passes Runtime validation. " +
                    "It will be demoted on the next edit through the tooling.", MessageType.Warning);
        }
    }

    static void DrawResult(string label, ValidationResult result)
    {
        var type = !result.IsValid ? MessageType.Error
                 : result.HasWarnings ? MessageType.Warning
                 : MessageType.Info;

        var summary = result.Issues.Count == 0
            ? $"{label}: valid."
            : $"{label}: {result.ErrorCount} error(s), {result.WarningCount} warning(s)";

        EditorGUILayout.HelpBox(summary, type);

        if (result.Issues.Count == 0) return;

        EditorGUI.indentLevel++;
        for (var i = 0; i < result.Issues.Count; i++)
            EditorGUILayout.LabelField(result.Issues[i].ToString(), EditorStyles.miniLabel);
        EditorGUI.indentLevel--;
    }
}
