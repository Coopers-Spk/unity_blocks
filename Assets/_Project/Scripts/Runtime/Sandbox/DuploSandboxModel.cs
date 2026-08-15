using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The live, editable brick model in the sandbox, and the views that show it.
///
/// Deliberately kept free of AR and input concerns so it can be unit tested: it knows how
/// to add, remove and render bricks in baseplate-local space, and nothing about how the
/// user pointed at them.
/// </summary>
public class DuploSandboxModel : MonoBehaviour
{
    [SerializeField] ColourPalette m_Palette;
    [SerializeField] Material m_BaseplateMaterial;
    [SerializeField] int m_BaseplateWidthStuds = 8;
    [SerializeField] int m_BaseplateDepthStuds = 8;
    [SerializeField] float m_BaseplateThicknessMetres = 0.004f;

    readonly List<BrickPlacement> m_Placements = new List<BrickPlacement>();
    readonly List<GameObject> m_Views = new List<GameObject>();

    Transform m_BrickRoot;
    GameObject m_Baseplate;
    PatternAsset m_Scratch;

    public ColourPalette Palette => m_Palette;
    public int BaseplateWidthStuds => m_BaseplateWidthStuds;
    public int BaseplateDepthStuds => m_BaseplateDepthStuds;
    public int BrickCount => m_Placements.Count;
    public IReadOnlyList<BrickPlacement> Placements => m_Placements;

    void Awake()
    {
        // A throwaway PatternAsset lets the sandbox reuse PatternValidator unchanged
        // rather than duplicating overlap and bounds logic that is already tested.
        m_Scratch = PatternAsset.Create(m_BaseplateWidthStuds, m_BaseplateDepthStuds, "Sandbox");
        EnsureRoots();
    }

    void OnDestroy()
    {
        if (m_Scratch != null) Destroy(m_Scratch);
    }

    void EnsureRoots()
    {
        if (m_BrickRoot != null) return;

        m_BrickRoot = new GameObject("Bricks").transform;
        m_BrickRoot.SetParent(transform, false);

        BuildBaseplate();
    }

    void BuildBaseplate()
    {
        var width = m_BaseplateWidthStuds * BrickConstants.StudPitchMetres;
        var depth = m_BaseplateDepthStuds * BrickConstants.StudPitchMetres;

        m_Baseplate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        m_Baseplate.name = "Baseplate";
        m_Baseplate.transform.SetParent(transform, false);
        m_Baseplate.transform.localScale = new Vector3(width, m_BaseplateThicknessMetres, depth);
        m_Baseplate.transform.localPosition = new Vector3(width * 0.5f,
                                                          -m_BaseplateThicknessMetres * 0.5f,
                                                          depth * 0.5f);

        // The baseplate KEEPS its collider: it is the surface taps are cast against.
        var renderer = m_Baseplate.GetComponent<MeshRenderer>();

        if (m_BaseplateMaterial != null) renderer.sharedMaterial = m_BaseplateMaterial;
        else
        {
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetColor(Shader.PropertyToID("_BaseColor"), new Color(0.24f, 0.53f, 0.24f));
            renderer.SetPropertyBlock(block);
        }
    }

    // ---- editing --------------------------------------------------------------

    /// <summary>
    /// Adds a brick if the placement is legal. Returns false with a reason otherwise —
    /// reuses PatternValidator.CanPlace, so the sandbox enforces exactly the same overlap
    /// and bounds rules the editor does.
    /// </summary>
    public bool TryAdd(in BrickPlacement placement, out string reason)
    {
        reason = null;
        SyncScratch();

        if (!PatternValidator.CanPlace(m_Scratch, placement, out var issue))
        {
            reason = issue.Message;
            return false;
        }

        m_Placements.Add(placement);
        m_Views.Add(BrickViewFactory.Create(placement, m_BrickRoot, m_Palette,
                                            withCollider: true, $"{m_Placements.Count - 1:D2}"));
        return true;
    }

    /// <summary>Removes the brick whose view is <paramref name="view"/>, if any.</summary>
    public bool TryRemoveByView(GameObject view)
    {
        var index = m_Views.IndexOf(view);
        if (index < 0) return false;

        RemoveAt(index);
        return true;
    }

    /// <summary>Removes the most recently added brick.</summary>
    public bool TryRemoveLast()
    {
        if (m_Placements.Count == 0) return false;

        RemoveAt(m_Placements.Count - 1);
        return true;
    }

    public void Clear()
    {
        for (var i = m_Views.Count - 1; i >= 0; i--) BrickViewFactory.DestroySafe(m_Views[i]);

        m_Views.Clear();
        m_Placements.Clear();
    }

    /// <summary>Replaces the model with a stored pattern, so an authored build can be loaded and then modified.</summary>
    public void LoadPattern(PatternAsset pattern)
    {
        Clear();
        if (pattern == null) return;

        m_BaseplateWidthStuds = pattern.BaseplateWidthStuds;
        m_BaseplateDepthStuds = pattern.BaseplateDepthStuds;

        for (var i = 0; i < pattern.StepCount; i++)
        {
            var placement = pattern.Steps[i];
            if (!placement.HasDefinition) continue;

            m_Placements.Add(placement);
            m_Views.Add(BrickViewFactory.Create(placement, m_BrickRoot, m_Palette,
                                                withCollider: true, $"{i:D2}"));
        }
    }

    void RemoveAt(int index)
    {
        BrickViewFactory.DestroySafe(m_Views[index]);
        m_Views.RemoveAt(index);
        m_Placements.RemoveAt(index);
    }

    void SyncScratch()
    {
        m_Scratch.SetSteps(m_Placements);
    }

    // ---- queries --------------------------------------------------------------

    /// <summary>
    /// Converts a world point on or above the baseplate into the cell and layer a brick
    /// should occupy, clamped so a footprint near the edge still lands on the plate.
    /// </summary>
    public bool TryResolveTarget(Vector3 worldPoint, BrickDefinition definition, Rot90 rotation,
                                 int layer, out BrickPlacement placement)
    {
        placement = default;
        if (definition == null) return false;

        var local = transform.InverseTransformPoint(worldPoint);
        var cell = PatternGeometry.LocalToCell(local);
        var footprint = PatternGeometry.FootprintAfterRotation(definition, rotation);

        cell = PatternGeometry.ClampCellForFootprint(cell, footprint,
                                                     m_BaseplateWidthStuds, m_BaseplateDepthStuds);

        placement = new BrickPlacement(definition, cell.x, cell.y, Mathf.Max(0, layer), rotation,
                                       BrickColour.Red);
        return true;
    }

    /// <summary>
    /// Layer a brick should land on if dropped at this cell — the top of the tallest brick
    /// already covering it. Lets a tap stack naturally instead of demanding a layer be
    /// chosen up front.
    /// </summary>
    public int TopLayerAt(Vector2Int cell, Vector2Int footprint)
    {
        var target = new RectInt(cell.x, cell.y, footprint.x, footprint.y);
        var top = 0;

        for (var i = 0; i < m_Placements.Count; i++)
        {
            var cells = PatternGeometry.OccupiedCells(m_Placements[i]);

            var overlaps = cells.xMin < target.xMax && target.xMin < cells.xMax &&
                           cells.yMin < target.yMax && target.yMin < cells.yMax;

            if (!overlaps) continue;

            top = Mathf.Max(top, PatternGeometry.TopLayer(m_Placements[i]));
        }

        return top;
    }
}
