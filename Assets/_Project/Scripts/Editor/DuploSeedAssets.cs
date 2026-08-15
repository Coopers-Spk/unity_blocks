using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Creates the starting set of pattern data assets: brick shapes, the colour palette,
/// and one sample pattern. Idempotent-ish — every asset goes through
/// GenerateUniqueAssetPath, so re-running produces new files rather than overwriting
/// existing work.
/// </summary>
public static class DuploSeedAssets
{
    const string k_DataRoot = "Assets/_Project/Data";
    const string k_BricksFolder = k_DataRoot + "/Bricks";
    const string k_PatternsFolder = k_DataRoot + "/Patterns";

    [MenuItem("DuploMR/Create Seed Assets")]
    public static void CreateSeedAssets()
    {
        EnsureFolder(k_DataRoot);
        EnsureFolder(k_BricksFolder);
        EnsureFolder(k_PatternsFolder);

        var shapes = new (int w, int d)[] { (1, 2), (2, 2), (2, 4), (2, 6) };
        var definitions = new Dictionary<string, BrickDefinition>();

        foreach (var (w, d) in shapes)
        {
            var definition = BrickDefinition.Create(w, d);
            var path = AssetDatabase.GenerateUniqueAssetPath($"{k_BricksFolder}/BD_{w}x{d}.asset");
            AssetDatabase.CreateAsset(definition, path);
            definitions[$"{w}x{d}"] = definition;
        }

        var palette = ScriptableObject.CreateInstance<ColourPalette>();
        AssetDatabase.CreateAsset(palette,
            AssetDatabase.GenerateUniqueAssetPath($"{k_DataRoot}/PAL_Duplo.asset"));

        CreateSamplePattern(definitions);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[DuploMR] Seed assets created under {k_DataRoot}: " +
                  $"{shapes.Length} brick definitions, 1 colour palette, 1 sample pattern.");
    }

    static void CreateSamplePattern(IReadOnlyDictionary<string, BrickDefinition> definitions)
    {
        var pattern = PatternAsset.Create(8, 8, "Sample Stack");

        // Deliberately exercises every interesting case: side-by-side bricks on layer 0,
        // two rotated bricks bridging both of them on layer 1, and a capstone on layer 2.
        // All within an 8x8 plate, all supported, no overlaps.
        pattern.SetSteps(new[]
        {
            new BrickPlacement(definitions["2x4"], 2, 2, 0, Rot90.Deg0,  BrickColour.Red),
            new BrickPlacement(definitions["2x4"], 4, 2, 0, Rot90.Deg0,  BrickColour.Blue),
            new BrickPlacement(definitions["2x4"], 2, 2, 1, Rot90.Deg90, BrickColour.Yellow),
            new BrickPlacement(definitions["2x4"], 2, 4, 1, Rot90.Deg90, BrickColour.Green),
            new BrickPlacement(definitions["2x2"], 3, 3, 2, Rot90.Deg0,  BrickColour.White)
        });

        var path = AssetDatabase.GenerateUniqueAssetPath($"{k_PatternsFolder}/PAT_SampleStack.asset");
        AssetDatabase.CreateAsset(pattern, path);
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
        var leaf = Path.GetFileName(path);

        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            EnsureFolder(parent);

        AssetDatabase.CreateFolder(parent, leaf);
    }
}
