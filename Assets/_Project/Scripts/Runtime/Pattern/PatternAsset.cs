using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Whether a pattern is still being worked on or is certified buildable (spec D17).
/// Phase 3 must refuse to load anything that is not <see cref="Ready"/>.
/// </summary>
public enum PatternStatus
{
    Draft = 0,
    Ready = 1
}

/// <summary>
/// A multi-brick Duplo build. Step order is list order (spec D7) — the sequence encodes
/// teaching order, not geometry, so it is authored rather than derived.
/// </summary>
[CreateAssetMenu(fileName = "PAT_NewPattern", menuName = "DuploMR/Pattern")]
public class PatternAsset : ScriptableObject
{
    /// <summary>
    /// Bump when the MEANING of existing fields changes, not when fields are added —
    /// adding serialized fields is already backward compatible (spec D20).
    /// </summary>
    public const int CurrentSchemaVersion = 1;

    [SerializeField] int m_SchemaVersion = CurrentSchemaVersion;
    [SerializeField] string m_DisplayName = "New Pattern";
    [SerializeField] int m_BaseplateWidthStuds = 8;
    [SerializeField] int m_BaseplateDepthStuds = 8;
    [SerializeField] PatternStatus m_Status = PatternStatus.Draft;
    [SerializeField] BrickPlacement[] m_Steps = new BrickPlacement[0];

    public int SchemaVersion => m_SchemaVersion;
    public string DisplayName => m_DisplayName;
    public int BaseplateWidthStuds => m_BaseplateWidthStuds;
    public int BaseplateDepthStuds => m_BaseplateDepthStuds;
    public PatternStatus Status => m_Status;

    public IReadOnlyList<BrickPlacement> Steps => m_Steps ?? System.Array.Empty<BrickPlacement>();
    public int StepCount => m_Steps?.Length ?? 0;

    /// <summary>True when the cell lies on the baseplate. Bounds are half-open: [0, width).</summary>
    public bool ContainsCell(int x, int z)
        => x >= 0 && z >= 0 && x < m_BaseplateWidthStuds && z < m_BaseplateDepthStuds;

    /// <summary>
    /// Creates an in-memory pattern. Used by the authoring tooling and by tests, both of
    /// which need one without an .asset on disk.
    /// </summary>
    public static PatternAsset Create(int baseplateWidthStuds = 8, int baseplateDepthStuds = 8,
                                      string displayName = "New Pattern")
    {
        var pattern = CreateInstance<PatternAsset>();
        pattern.m_BaseplateWidthStuds = Mathf.Max(1, baseplateWidthStuds);
        pattern.m_BaseplateDepthStuds = Mathf.Max(1, baseplateDepthStuds);
        pattern.m_DisplayName = displayName;
        pattern.name = displayName;
        return pattern;
    }

    /// <summary>
    /// Replaces the step list wholesale. Callers in editor code are responsible for
    /// wrapping this in Undo.RecordObject and marking the asset dirty (spec D18).
    /// </summary>
    public void SetSteps(IEnumerable<BrickPlacement> steps)
    {
        m_Steps = steps == null ? new BrickPlacement[0] : new List<BrickPlacement>(steps).ToArray();
    }

    /// <summary>
    /// Sets the status directly. The authoring layer is responsible for refusing a
    /// promotion to Ready that fails Runtime-level validation, and for auto-demoting on
    /// an invalidating edit (spec D17) — this is the raw setter those paths use.
    /// </summary>
    public void SetStatus(PatternStatus status) => m_Status = status;

    void OnValidate()
    {
        m_BaseplateWidthStuds = Mathf.Max(1, m_BaseplateWidthStuds);
        m_BaseplateDepthStuds = Mathf.Max(1, m_BaseplateDepthStuds);
    }
}
