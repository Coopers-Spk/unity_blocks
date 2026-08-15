using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Generates one shared URP Lit material per brick colour and writes them into the
/// ColourPalette.
///
/// This is not cosmetic tidying. A MaterialPropertyBlock is runtime-only renderer state
/// and is never serialised, so edit-time tinting vanishes the moment the scene reloads —
/// which is exactly what entering Play mode does. Shared material assets are what make
/// preview colours persist.
/// </summary>
public static class DuploBrickMaterials
{
    const string k_MaterialsFolder = "Assets/_Project/Art/Materials";
    const string k_PalettePath = "Assets/_Project/Data/PAL_Duplo.asset";

    static readonly int k_BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly Color k_BaseplateGreen = new Color(0.24f, 0.53f, 0.24f);

    [MenuItem("DuploMR/Create Brick Materials")]
    public static void CreateBrickMaterials()
    {
        var palette = AssetDatabase.LoadAssetAtPath<ColourPalette>(k_PalettePath);
        if (palette == null)
        {
            Debug.LogError($"[DuploMR] No colour palette at {k_PalettePath}. " +
                           "Run 'DuploMR/Create Seed Assets' first.");
            return;
        }

        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            Debug.LogError("[DuploMR] URP Lit shader not found. Is the project still on URP?");
            return;
        }

        var entries = palette.Entries;
        var updated = new ColourPalette.Entry[entries.Count];
        var created = 0;

        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];

            if (entry.BrickMaterial == null)
            {
                entry.BrickMaterial = CreateMaterial(shader, $"M_Brick_{entry.Colour}", entry.DisplayColour);
                created++;
            }
            else
            {
                // Keep an existing material but resync its colour to the palette, so the
                // palette stays the single source of truth for what a colour looks like.
                entry.BrickMaterial.SetColor(k_BaseColorId, entry.DisplayColour);
                EditorUtility.SetDirty(entry.BrickMaterial);
            }

            updated[i] = entry;
        }

        // Private serialized array, so write it through SerializedObject rather than
        // widening access purely for tooling. Safe here: the palette is a persisted asset,
        // not a component created in this same frame.
        var so = new SerializedObject(palette);
        var array = so.FindProperty("m_Entries");
        array.arraySize = updated.Length;

        for (var i = 0; i < updated.Length; i++)
        {
            var element = array.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("Colour").enumValueIndex = (int)updated[i].Colour;
            element.FindPropertyRelative("DisplayColour").colorValue = updated[i].DisplayColour;
            element.FindPropertyRelative("DisplayName").stringValue = updated[i].DisplayName;
            element.FindPropertyRelative("BrickMaterial").objectReferenceValue = updated[i].BrickMaterial;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(palette);

        EnsureBaseplateMaterial(shader);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        var verified = AssetDatabase.LoadAssetAtPath<ColourPalette>(k_PalettePath);
        Debug.Log($"[DuploMR] Brick materials: {created} created, {entries.Count - created} resynced. " +
                  $"Palette complete: {verified.HasCompleteMaterials}.");
    }

    static void EnsureBaseplateMaterial(Shader shader)
    {
        const string path = k_MaterialsFolder + "/M_Baseplate.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;

        CreateMaterial(shader, "M_Baseplate", k_BaseplateGreen);
    }

    static Material CreateMaterial(Shader shader, string name, Color colour)
    {
        var material = new Material(shader) { name = name };
        material.SetColor(k_BaseColorId, colour);

        // Duplo is glossy plastic, but a little roughness reads better than a mirror.
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.35f);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);

        var path = AssetDatabase.GenerateUniqueAssetPath($"{k_MaterialsFolder}/{name}.mat");
        AssetDatabase.CreateAsset(material, path);

        return AssetDatabase.LoadAssetAtPath<Material>(path);
    }
}
