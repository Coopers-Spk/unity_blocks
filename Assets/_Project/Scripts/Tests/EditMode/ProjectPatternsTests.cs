using NUnit.Framework;
using UnityEditor;

/// <summary>
/// Validates every PatternAsset actually committed to the project (spec D16).
///
/// This is what turns BrickDefinition drift into a failing test rather than a discipline
/// problem: edit a definition from 2x4 to 2x6 and every pattern that no longer fits
/// reports here, by name, on the next run. No one has to remember to re-check anything.
/// </summary>
public class ProjectPatternsTests
{
    [Test]
    public void EveryPatternInProject_IsValidAtItsOwnStatusLevel()
    {
        var guids = AssetDatabase.FindAssets("t:PatternAsset");

        Assert.Greater(guids.Length, 0,
            "No PatternAsset found. Run 'DuploMR/Create Seed Assets' — if this suite can " +
            "pass with zero patterns it is not actually guarding anything.");

        foreach (var guid in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var pattern = AssetDatabase.LoadAssetAtPath<PatternAsset>(path);

            Assert.IsNotNull(pattern, $"{path} failed to load as a PatternAsset.");

            // Drafts are held to Authoring level, Ready patterns to Runtime level, so
            // work in progress does not turn the suite red.
            var level = PatternStatusGate.LevelFor(pattern.Status);
            var result = PatternValidator.Validate(pattern, level);

            Assert.IsTrue(result.IsValid, $"{path}\n{result.Summarise()}");
        }
    }

    [Test]
    public void EveryPatternInProject_HasACurrentSchemaVersion()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:PatternAsset"))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var pattern = AssetDatabase.LoadAssetAtPath<PatternAsset>(path);

            Assert.LessOrEqual(pattern.SchemaVersion, PatternAsset.CurrentSchemaVersion,
                $"{path} claims a schema newer than this code understands.");
        }
    }

    [Test]
    public void EveryBrickDefinitionInProject_HasPositiveDimensions()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:BrickDefinition"))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var definition = AssetDatabase.LoadAssetAtPath<BrickDefinition>(path);

            Assert.Greater(definition.WidthStuds, 0, path);
            Assert.Greater(definition.DepthStuds, 0, path);
            Assert.Greater(definition.HeightLayers, 0, path);
        }
    }

    [Test]
    public void ColourPalette_CoversEveryColourWithAMaterial()
    {
        var guids = AssetDatabase.FindAssets("t:ColourPalette");
        Assert.Greater(guids.Length, 0, "No ColourPalette in the project.");

        foreach (var guid in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var palette = AssetDatabase.LoadAssetAtPath<ColourPalette>(path);

            // Without materials, previews look right until the scene reloads and then
            // silently lose every colour.
            Assert.IsTrue(palette.HasCompleteMaterials,
                $"{path} is missing brick materials. Run 'DuploMR/Create Brick Materials'.");
        }
    }
}
