using UnityEngine;

/// <summary>
/// Enforces the Draft/Ready contract (spec D17). The point is that the flag cannot lie:
/// promotion is refused unless the pattern passes Runtime validation, and any edit that
/// breaks Runtime validity demotes it back to Draft.
///
/// Kept separate from <see cref="PatternAsset.SetStatus"/> so the raw setter stays
/// available to deserialisation and tooling while every deliberate transition goes
/// through the check.
/// </summary>
public static class PatternStatusGate
{
    /// <summary>
    /// Promotes to Ready if the pattern passes Runtime validation. Returns false and
    /// leaves the status untouched otherwise.
    /// </summary>
    public static bool TryPromoteToReady(PatternAsset pattern, out ValidationResult result)
    {
        result = PatternValidator.Validate(pattern, ValidationLevel.Runtime);

        if (pattern == null || !result.IsValid) return false;

        pattern.SetStatus(PatternStatus.Ready);
        return true;
    }

    /// <summary>
    /// Demotes a Ready pattern back to Draft when it no longer passes Runtime validation.
    /// Call after any edit. Returns true when a demotion actually happened.
    ///
    /// A Draft pattern is left alone — Draft is already the permissive state, so there is
    /// nothing to demote it to.
    /// </summary>
    public static bool DemoteIfInvalid(PatternAsset pattern, out ValidationResult result)
    {
        result = PatternValidator.Validate(pattern, ValidationLevel.Runtime);

        if (pattern == null) return false;
        if (pattern.Status != PatternStatus.Ready) return false;
        if (result.IsValid) return false;

        pattern.SetStatus(PatternStatus.Draft);

        Debug.LogWarning($"[DuploMR] '{pattern.DisplayName}' demoted to Draft — it no longer " +
                         $"passes Runtime validation. {result.FirstError}", pattern);

        return true;
    }

    /// <summary>
    /// The level a pattern should be judged at, given its status. This is the rule the
    /// project-wide validation test uses so drafts do not fail the suite (spec D16/D17).
    /// </summary>
    public static ValidationLevel LevelFor(PatternStatus status)
        => status == PatternStatus.Ready ? ValidationLevel.Runtime : ValidationLevel.Authoring;
}
