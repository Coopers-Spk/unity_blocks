using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds a plain, non-AR scene that renders a pattern as real geometry. Repeatable, so
/// the preview scene can be regenerated rather than hand-maintained.
/// </summary>
public static class PatternPreviewSceneBuilder
{
    const string k_ScenePath = "Assets/_Project/Scenes/PatternPreview.unity";
    const string k_PatternPath = "Assets/_Project/Data/Patterns/PAT_SampleStack.asset";
    const string k_PalettePath = "Assets/_Project/Data/PAL_Duplo.asset";

    [MenuItem("DuploMR/Create Preview Scene")]
    public static void CreatePreviewScene()
    {
        // Create the scene BEFORE loading the assets. Switching scenes triggers an unload
        // of unused assets, and a ScriptableObject referenced only by a local variable is
        // "unused" by that test — it gets destroyed, leaving a fake-null reference that
        // still passes a null guard taken before the switch.
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects,
                                                NewSceneMode.Single);

        var pattern = AssetDatabase.LoadAssetAtPath<PatternAsset>(k_PatternPath);
        var palette = AssetDatabase.LoadAssetAtPath<ColourPalette>(k_PalettePath);

        if (pattern == null || palette == null)
        {
            Debug.LogError("[DuploMR] Run 'DuploMR/Create Seed Assets' first — " +
                           "the sample pattern or colour palette is missing.");
            return;
        }

        var host = new GameObject("Pattern Preview");
        var preview = host.AddComponent<PatternPreview>();

        // Assign through the component's own API. A SerializedObject write against a
        // component added in this same frame does not reliably persist, which silently
        // produced an empty preview the first time this ran.
        var baseplateMaterial = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/_Project/Art/Materials/M_Baseplate.mat");

        preview.Configure(pattern, palette, baseplateMaterial);
        EditorUtility.SetDirty(preview);

        if (!palette.HasCompleteMaterials)
            Debug.LogWarning("[DuploMR] Palette has no materials — preview colours will not " +
                             "survive Play mode. Run 'DuploMR/Create Brick Materials'.");

        if (preview.Pattern == null || preview.Palette == null)
        {
            Debug.LogError("[DuploMR] Preview configuration did not stick; aborting before save.");
            return;
        }

        preview.Rebuild();

        FrameCamera(pattern);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, k_ScenePath);

        Debug.Log($"[DuploMR] Preview scene created at {k_ScenePath}.");
    }

    static void FrameCamera(PatternAsset pattern)
    {
        var camera = Object.FindFirstObjectByType<Camera>();
        if (camera == null) return;

        var width = pattern.BaseplateWidthStuds * BrickConstants.StudPitchMetres;
        var depth = pattern.BaseplateDepthStuds * BrickConstants.StudPitchMetres;
        var centre = new Vector3(width * 0.5f, 0.025f, depth * 0.5f);

        // A Duplo build is a few centimetres across, so the DEFAULT 0.3 m near clip plane
        // would sit well beyond the model and render nothing at all. This is the single
        // most likely reason a correct preview appears empty.
        camera.nearClipPlane = 0.01f;
        camera.farClipPlane = 10f;

        var distance = Mathf.Max(width, depth) * 2.2f;
        camera.transform.position = centre + new Vector3(distance, distance * 0.8f, -distance);
        camera.transform.LookAt(centre);
    }
}
