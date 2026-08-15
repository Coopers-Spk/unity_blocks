using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Checks a pattern against the rules in spec D8/D14/D17. Pure functions with no editor
/// dependencies, so tests call them directly.
///
/// Severity depends on the level (spec D17):
///
///   rule                     Authoring   Runtime
///   missing definition       error       error
///   out of bounds            error       error
///   overlap                  error       error
///   unsupported brick        warning     error
///   order not realizable     warning     error
/// </summary>
public static class PatternValidator
{
    public static ValidationResult Validate(PatternAsset pattern, ValidationLevel level)
    {
        var issues = new List<ValidationIssue>();

        if (pattern == null)
        {
            issues.Add(new ValidationIssue
            {
                Kind = ValidationIssueKind.NoPattern,
                Severity = ValidationSeverity.Error,
                StepIndex = -1,
                OtherStepIndex = -1,
                Message = "Pattern is null."
            });

            return new ValidationResult(issues, level);
        }

        var steps = pattern.Steps;

        ValidateStructure(pattern, steps, issues);
        ValidateOverlaps(steps, issues);
        ValidateSupportAndOrder(steps, issues, level);

        return new ValidationResult(issues, level);
    }

    /// <summary>
    /// Click-time check for the grid painter (spec D8): may this placement be added at all?
    /// Covers only the "physically impossible" tier — missing definition, out of bounds,
    /// overlap. Support and ordering are recoverable states the painter allows.
    /// </summary>
    public static bool CanPlace(PatternAsset pattern, in BrickPlacement candidate,
                                out ValidationIssue issue)
    {
        issue = default;

        if (pattern == null)
        {
            issue = Issue(ValidationIssueKind.NoPattern, ValidationSeverity.Error, -1, -1,
                          "Pattern is null.");
            return false;
        }

        if (!candidate.HasDefinition)
        {
            issue = Issue(ValidationIssueKind.MissingDefinition, ValidationSeverity.Error, -1, -1,
                          "Placement has no BrickDefinition.");
            return false;
        }

        if (candidate.Layer < 0)
        {
            issue = Issue(ValidationIssueKind.OutOfBounds, ValidationSeverity.Error, -1, -1,
                          $"Layer {candidate.Layer} is below the baseplate.");
            return false;
        }

        var cells = PatternGeometry.OccupiedCells(candidate);

        if (!InBounds(pattern, cells))
        {
            issue = Issue(ValidationIssueKind.OutOfBounds, ValidationSeverity.Error, -1, -1,
                          $"{Describe(cells)} extends past the " +
                          $"{pattern.BaseplateWidthStuds}x{pattern.BaseplateDepthStuds} baseplate.");
            return false;
        }

        var steps = pattern.Steps;

        for (var i = 0; i < steps.Count; i++)
        {
            var existing = steps[i];
            if (!existing.HasDefinition) continue;

            if (!Collides(candidate, existing)) continue;

            issue = Issue(ValidationIssueKind.Overlap, ValidationSeverity.Error, -1, i,
                          $"Overlaps step {i} ({existing}).");
            return false;
        }

        return true;
    }

    // ---- individual passes ----------------------------------------------------

    static void ValidateStructure(PatternAsset pattern, IReadOnlyList<BrickPlacement> steps,
                                  List<ValidationIssue> issues)
    {
        for (var i = 0; i < steps.Count; i++)
        {
            var placement = steps[i];

            if (!placement.HasDefinition)
            {
                // Reported, never thrown (spec D16). Geometry for this step is unknowable,
                // so every later pass skips it rather than guessing.
                issues.Add(Issue(ValidationIssueKind.MissingDefinition, ValidationSeverity.Error,
                                 i, -1, "BrickDefinition is missing or has been deleted."));
                continue;
            }

            if (placement.Layer < 0)
            {
                issues.Add(Issue(ValidationIssueKind.OutOfBounds, ValidationSeverity.Error, i, -1,
                                 $"Layer {placement.Layer} is below the baseplate."));
                continue;
            }

            var cells = PatternGeometry.OccupiedCells(placement);

            if (!InBounds(pattern, cells))
                issues.Add(Issue(ValidationIssueKind.OutOfBounds, ValidationSeverity.Error, i, -1,
                                 $"{Describe(cells)} extends past the " +
                                 $"{pattern.BaseplateWidthStuds}x{pattern.BaseplateDepthStuds} baseplate."));
        }
    }

    static void ValidateOverlaps(IReadOnlyList<BrickPlacement> steps, List<ValidationIssue> issues)
    {
        for (var i = 0; i < steps.Count; i++)
        {
            if (!steps[i].HasDefinition) continue;

            for (var j = i + 1; j < steps.Count; j++)
            {
                if (!steps[j].HasDefinition) continue;
                if (!Collides(steps[i], steps[j])) continue;

                issues.Add(Issue(ValidationIssueKind.Overlap, ValidationSeverity.Error, j, i,
                                 $"Overlaps step {i} ({steps[i]})."));
            }
        }
    }

    static void ValidateSupportAndOrder(IReadOnlyList<BrickPlacement> steps,
                                        List<ValidationIssue> issues, ValidationLevel level)
    {
        var severity = level == ValidationLevel.Runtime
            ? ValidationSeverity.Error
            : ValidationSeverity.Warning;

        for (var i = 0; i < steps.Count; i++)
        {
            var placement = steps[i];

            if (!placement.HasDefinition) continue;
            if (placement.Layer <= 0) continue; // resting on the baseplate

            var supportedAtAll = false;
            var supportedInTime = false;

            for (var j = 0; j < steps.Count; j++)
            {
                if (j == i) continue;
                if (!steps[j].HasDefinition) continue;
                if (!Supports(steps[j], placement)) continue;

                supportedAtAll = true;
                if (j < i) { supportedInTime = true; break; }
            }

            if (!supportedAtAll)
            {
                issues.Add(Issue(ValidationIssueKind.Unsupported, severity, i, -1,
                                 $"Nothing supports this brick at layer {placement.Layer}."));
            }
            else if (!supportedInTime)
            {
                // Distinct from Unsupported because the fix is different: reorder the
                // steps rather than add a brick.
                issues.Add(Issue(ValidationIssueKind.OrderNotRealizable, severity, i, -1,
                                 "Support for this brick is not placed until a later step."));
            }
        }
    }

    // ---- geometry predicates --------------------------------------------------

    /// <summary>
    /// True when two placements occupy overlapping space. Requires BOTH a footprint
    /// overlap and a layer-range overlap — bricks stacked directly on top of one another
    /// share a footprint but do not collide.
    /// </summary>
    static bool Collides(in BrickPlacement a, in BrickPlacement b)
        => LayerRangesOverlap(a, b) &&
           CellsOverlap(PatternGeometry.OccupiedCells(a), PatternGeometry.OccupiedCells(b));

    /// <summary>
    /// True when <paramref name="lower"/> holds up <paramref name="upper"/>: its top face
    /// meets the upper brick's layer, and their footprints share at least one stud.
    ///
    /// Note "at least one stud" (spec D14). Requiring full support would reject legitimate
    /// overhangs — a 2x6 bridging two towers is valid Duplo.
    /// </summary>
    static bool Supports(in BrickPlacement lower, in BrickPlacement upper)
        => PatternGeometry.TopLayer(lower) == upper.Layer &&
           CellsOverlap(PatternGeometry.OccupiedCells(lower), PatternGeometry.OccupiedCells(upper));

    static bool LayerRangesOverlap(in BrickPlacement a, in BrickPlacement b)
        => a.Layer < PatternGeometry.TopLayer(b) && b.Layer < PatternGeometry.TopLayer(a);

    /// <summary>Half-open rectangle intersection. Written out rather than using RectInt.Overlaps so the semantics are explicit and testable.</summary>
    static bool CellsOverlap(RectInt a, RectInt b)
        => a.xMin < b.xMax && b.xMin < a.xMax &&
           a.yMin < b.yMax && b.yMin < a.yMax;

    static bool InBounds(PatternAsset pattern, RectInt cells)
        => cells.xMin >= 0 && cells.yMin >= 0 &&
           cells.xMax <= pattern.BaseplateWidthStuds &&
           cells.yMax <= pattern.BaseplateDepthStuds;

    static string Describe(RectInt cells)
        => $"Footprint X:[{cells.xMin},{cells.xMax}) Z:[{cells.yMin},{cells.yMax})";

    static ValidationIssue Issue(ValidationIssueKind kind, ValidationSeverity severity,
                                 int stepIndex, int otherStepIndex, string message)
        => new ValidationIssue
        {
            Kind = kind,
            Severity = severity,
            StepIndex = stepIndex,
            OtherStepIndex = otherStepIndex,
            Message = message
        };
}
