using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

/// <summary>
/// Builds the AR sandbox scene by copying the known-good ARSandbox rig and swapping the
/// Phase 1 tap-to-place demo for the sandbox controller.
///
/// Copying rather than reconstructing is deliberate: the AR rig in ARSandbox.unity is
/// verified working, and it took three separate fixes (D20 XR auto-init flags, D21 the
/// URP background renderer feature, plus the input path) to get there. Rebuilding it from
/// scratch would risk losing one of those silently.
/// </summary>
public static class DuploSandboxSceneBuilder
{
    const string k_SourceScene = "Assets/_Project/Scenes/ARSandbox.unity";
    const string k_TargetScene = "Assets/_Project/Scenes/DuploSandbox.unity";
    const string k_PrefabPath = "Assets/_Project/Prefabs/P_SandboxModel.prefab";
    const string k_PalettePath = "Assets/_Project/Data/PAL_Duplo.asset";
    const string k_BaseplateMat = "Assets/_Project/Art/Materials/M_Baseplate.mat";

    [MenuItem("DuploMR/Create Sandbox Scene")]
    public static void CreateSandboxScene()
    {
        if (!File.Exists(k_SourceScene))
        {
            Debug.LogError($"[DuploMR] {k_SourceScene} not found.");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var prefab = EnsureModelPrefab();
        if (prefab == null) return;

        if (File.Exists(k_TargetScene)) AssetDatabase.DeleteAsset(k_TargetScene);
        if (!AssetDatabase.CopyAsset(k_SourceScene, k_TargetScene))
        {
            Debug.LogError("[DuploMR] Failed to copy the AR rig scene.");
            return;
        }

        AssetDatabase.Refresh();
        var scene = EditorSceneManager.OpenScene(k_TargetScene, OpenSceneMode.Single);

        // Load assets AFTER the scene switch — a scene change unloads unused assets and
        // would leave these as fake-null references (see CLAUDE.md).
        var palette = AssetDatabase.LoadAssetAtPath<ColourPalette>(k_PalettePath);
        var modelPrefab = AssetDatabase.LoadAssetAtPath<DuploSandboxModel>(k_PrefabPath);

        var origin = Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
        if (origin == null)
        {
            Debug.LogError("[DuploMR] No XR Origin in the copied scene.");
            return;
        }

        // Retire the Phase 1 demo rather than deleting it, so its proof stays inspectable.
        var oldTap = origin.GetComponent<TapToPlaceAnchoredCube>();
        if (oldTap != null) oldTap.enabled = false;

        var oldHud = origin.GetComponent<ARStatusHud>();
        if (oldHud != null) oldHud.enabled = false;

        var controller = origin.gameObject.GetComponent<DuploSandboxController>()
                         ?? origin.gameObject.AddComponent<DuploSandboxController>();

        var hud = origin.gameObject.GetComponent<DuploSandboxHud>()
                  ?? origin.gameObject.AddComponent<DuploSandboxHud>();

        WireController(controller, modelPrefab, palette);
        WireHud(hud, controller, origin.GetComponent<ARPlaneManager>());

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, k_TargetScene);

        Debug.Log($"[DuploMR] Sandbox scene created at {k_TargetScene}. " +
                  "Press Play, tap a surface to anchor the baseplate, then tap to build.");
    }

    static DuploSandboxModel EnsureModelPrefab()
    {
        var existing = AssetDatabase.LoadAssetAtPath<DuploSandboxModel>(k_PrefabPath);
        if (existing != null) return existing;

        var palette = AssetDatabase.LoadAssetAtPath<ColourPalette>(k_PalettePath);
        var baseplateMat = AssetDatabase.LoadAssetAtPath<Material>(k_BaseplateMat);

        if (palette == null)
        {
            Debug.LogError("[DuploMR] No colour palette. Run 'DuploMR/Create Seed Assets' " +
                           "and 'DuploMR/Create Brick Materials' first.");
            return null;
        }

        var go = new GameObject("SandboxModel");
        var model = go.AddComponent<DuploSandboxModel>();

        var so = new SerializedObject(model);
        so.FindProperty("m_Palette").objectReferenceValue = palette;
        so.FindProperty("m_BaseplateMaterial").objectReferenceValue = baseplateMat;
        so.ApplyModifiedPropertiesWithoutUndo();

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, k_PrefabPath);
        Object.DestroyImmediate(go);

        return prefab != null ? prefab.GetComponent<DuploSandboxModel>() : null;
    }

    static void WireController(DuploSandboxController controller, DuploSandboxModel modelPrefab,
                               ColourPalette palette)
    {
        var so = new SerializedObject(controller);
        so.FindProperty("m_ModelPrefab").objectReferenceValue = modelPrefab;
        so.FindProperty("m_Palette").objectReferenceValue = palette;

        var shapes = so.FindProperty("m_Shapes");
        var guids = AssetDatabase.FindAssets("t:BrickDefinition");
        shapes.arraySize = guids.Length;

        for (var i = 0; i < guids.Length; i++)
        {
            var path = AssetDatabase.GUIDToAssetPath(guids[i]);
            shapes.GetArrayElementAtIndex(i).objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<BrickDefinition>(path);
        }

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void WireHud(DuploSandboxHud hud, DuploSandboxController controller,
                        ARPlaneManager planeManager)
    {
        var so = new SerializedObject(hud);
        so.FindProperty("m_Controller").objectReferenceValue = controller;
        so.FindProperty("m_PlaneManager").objectReferenceValue = planeManager;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
