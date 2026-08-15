using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Validates every pattern in the project on demand (spec D16). The EditMode suite runs
/// the same check automatically; this is the version you can invoke after editing a
/// BrickDefinition, without waiting for a test run.
/// </summary>
public static class DuploValidateAllPatterns
{
    [MenuItem("DuploMR/Validate All Patterns")]
    public static void ValidateAll()
    {
        var guids = AssetDatabase.FindAssets("t:PatternAsset");

        if (guids.Length == 0)
        {
            Debug.LogWarning("[DuploMR] No PatternAsset found in the project.");
            return;
        }

        var report = new StringBuilder($"[DuploMR] Validated {guids.Length} pattern(s):");
        var failures = 0;
        var promotable = 0;

        foreach (var guid in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var pattern = AssetDatabase.LoadAssetAtPath<PatternAsset>(path);

            if (pattern == null)
            {
                report.Append($"\n  {path}: FAILED TO LOAD");
                failures++;
                continue;
            }

            var level = PatternStatusGate.LevelFor(pattern.Status);
            var result = PatternValidator.Validate(pattern, level);

            if (!result.IsValid)
            {
                failures++;
                report.Append($"\n  {pattern.name} [{pattern.Status}] INVALID at {level} level");
                foreach (var issue in result.Issues)
                    report.Append($"\n      {issue}");

                continue;
            }

            report.Append($"\n  {pattern.name} [{pattern.Status}] ok at {level} level");

            // Surface drafts that would survive promotion, without promoting them —
            // D17 makes that a deliberate act, not a side effect of running a check.
            if (pattern.Status == PatternStatus.Draft &&
                PatternValidator.Validate(pattern, ValidationLevel.Runtime).IsValid)
            {
                promotable++;
                report.Append("  <- passes Runtime validation; ready to promote");
            }
        }

        if (promotable > 0)
            report.Append($"\n\n{promotable} draft(s) could be promoted to Ready " +
                          "(select the asset and use the Promote button).");

        if (failures > 0) Debug.LogError(report.ToString());
        else Debug.Log(report.ToString());
    }
}
