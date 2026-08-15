using System.Collections.Generic;
using System.Text;

/// <summary>
/// How strictly to judge a pattern (spec D17). Authoring tolerates work-in-progress
/// states; Runtime does not, because Phase 3 would otherwise instruct someone to place a
/// brick in mid-air.
/// </summary>
public enum ValidationLevel
{
    Authoring,
    Runtime
}

public enum ValidationSeverity
{
    Warning,
    Error
}

public enum ValidationIssueKind
{
    /// <summary>The referenced BrickDefinition is null or has been deleted.</summary>
    MissingDefinition,

    /// <summary>The brick extends past the baseplate, or sits below layer 0.</summary>
    OutOfBounds,

    /// <summary>Two bricks occupy the same space.</summary>
    Overlap,

    /// <summary>Nothing beneath the brick holds it up.</summary>
    Unsupported,

    /// <summary>The brick's support exists, but is placed later in the build sequence.</summary>
    OrderNotRealizable,

    /// <summary>The pattern reference itself was null.</summary>
    NoPattern
}

public struct ValidationIssue
{
    public ValidationIssueKind Kind;
    public ValidationSeverity Severity;

    /// <summary>Index of the offending step, or -1 when the issue is pattern-wide.</summary>
    public int StepIndex;

    /// <summary>The other step involved (overlaps), or -1.</summary>
    public int OtherStepIndex;

    public string Message;

    public override string ToString()
        => StepIndex >= 0 ? $"[{Severity}] step {StepIndex}: {Message}" : $"[{Severity}] {Message}";
}

/// <summary>
/// Outcome of a validation pass. <see cref="IsValid"/> means "no errors at the level this
/// was run at" — a pattern can be valid for authoring and invalid for runtime.
/// </summary>
public class ValidationResult
{
    readonly List<ValidationIssue> m_Issues;

    public ValidationResult(List<ValidationIssue> issues, ValidationLevel level)
    {
        m_Issues = issues ?? new List<ValidationIssue>();
        Level = level;
    }

    public ValidationLevel Level { get; }
    public IReadOnlyList<ValidationIssue> Issues => m_Issues;

    public bool IsValid
    {
        get
        {
            for (var i = 0; i < m_Issues.Count; i++)
                if (m_Issues[i].Severity == ValidationSeverity.Error) return false;

            return true;
        }
    }

    public int ErrorCount => Count(ValidationSeverity.Error);
    public int WarningCount => Count(ValidationSeverity.Warning);
    public bool HasWarnings => WarningCount > 0;

    /// <summary>First error message, or null when there are none. Useful in assertion output.</summary>
    public string FirstError
    {
        get
        {
            for (var i = 0; i < m_Issues.Count; i++)
                if (m_Issues[i].Severity == ValidationSeverity.Error) return m_Issues[i].ToString();

            return null;
        }
    }

    public bool HasIssueOfKind(ValidationIssueKind kind)
    {
        for (var i = 0; i < m_Issues.Count; i++)
            if (m_Issues[i].Kind == kind) return true;

        return false;
    }

    public string Summarise()
    {
        if (m_Issues.Count == 0) return $"{Level}: valid, no issues.";

        var sb = new StringBuilder();
        sb.Append($"{Level}: {ErrorCount} error(s), {WarningCount} warning(s)");
        for (var i = 0; i < m_Issues.Count; i++)
            sb.Append('\n').Append("  ").Append(m_Issues[i]);

        return sb.ToString();
    }

    int Count(ValidationSeverity severity)
    {
        var n = 0;
        for (var i = 0; i < m_Issues.Count; i++)
            if (m_Issues[i].Severity == severity) n++;

        return n;
    }
}
