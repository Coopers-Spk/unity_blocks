using UnityEngine;

/// <summary>
/// One physical brick shape. The single source of truth for a footprint (spec D16) —
/// placements reference this rather than caching its dimensions, so a definition and
/// the patterns using it can never disagree.
///
/// Colour is deliberately NOT here (spec D4): it is orthogonal to shape, so the asset
/// count stays shapes + colours rather than shapes x colours.
/// </summary>
[CreateAssetMenu(fileName = "BD_NewBrick", menuName = "DuploMR/Brick Definition")]
public class BrickDefinition : ScriptableObject
{
    [SerializeField] int m_WidthStuds = 2;
    [SerializeField] int m_DepthStuds = 2;
    [SerializeField] int m_HeightLayers = 1;

    /// <summary>Extent along +X at <see cref="Rot90.Deg0"/>, in studs.</summary>
    public int WidthStuds => m_WidthStuds;

    /// <summary>Extent along +Z at <see cref="Rot90.Deg0"/>, in studs.</summary>
    public int DepthStuds => m_DepthStuds;

    /// <summary>Height in whole brick layers. 1 for a standard brick.</summary>
    public int HeightLayers => m_HeightLayers;

    /// <summary>Human-readable shape, e.g. "2x4".</summary>
    public string ShapeLabel => $"{m_WidthStuds}x{m_DepthStuds}";

    /// <summary>
    /// Creates an in-memory definition. Used by the authoring tooling when seeding
    /// shape assets, and by tests — both need to build one without an .asset on disk.
    /// </summary>
    public static BrickDefinition Create(int widthStuds, int depthStuds, int heightLayers = 1)
    {
        var definition = CreateInstance<BrickDefinition>();
        definition.m_WidthStuds = Mathf.Max(1, widthStuds);
        definition.m_DepthStuds = Mathf.Max(1, depthStuds);
        definition.m_HeightLayers = Mathf.Max(1, heightLayers);
        definition.name = definition.ShapeLabel;
        return definition;
    }

    void OnValidate()
    {
        // A zero- or negative-dimension brick is meaningless and would make BodyMetres
        // throw deep inside geometry code. Clamp at the point of authoring instead.
        m_WidthStuds = Mathf.Max(1, m_WidthStuds);
        m_DepthStuds = Mathf.Max(1, m_DepthStuds);
        m_HeightLayers = Mathf.Max(1, m_HeightLayers);
    }
}
