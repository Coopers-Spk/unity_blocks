using UnityEngine;

/// <summary>
/// Renders a <see cref="PatternAsset"/> as scaled primitives in a plain, non-AR scene.
///
/// This exists to prove the stud-to-metre maths produces correctly sized and spaced
/// geometry before AR is involved (spec D1). It uses primitives rather than real brick
/// prefabs deliberately — those are Phase 4 work.
/// </summary>
public class PatternPreview : MonoBehaviour
{
    const string k_RootName = "PreviewBricks";
    static readonly int k_BaseColorId = Shader.PropertyToID("_BaseColor");

    [SerializeField] PatternAsset m_Pattern;
    [SerializeField] ColourPalette m_Palette;
    [SerializeField] bool m_ShowBaseplate = true;
    [SerializeField] float m_BaseplateThicknessMetres = 0.004f;

    public PatternAsset Pattern => m_Pattern;
    public ColourPalette Palette => m_Palette;

    /// <summary>
    /// Assigns the data this preview renders. Editor callers are responsible for wrapping
    /// this in Undo.RecordObject and marking the object dirty (spec D18).
    /// </summary>
    public void Configure(PatternAsset pattern, ColourPalette palette)
    {
        m_Pattern = pattern;
        m_Palette = palette;
    }

    /// <summary>Clears and regenerates the preview geometry.</summary>
    public void Rebuild()
    {
        Clear();

        if (m_Pattern == null)
        {
            Debug.LogWarning("[DuploMR] PatternPreview has no PatternAsset assigned.", this);
            return;
        }

        var root = new GameObject(k_RootName).transform;
        root.SetParent(transform, false);

        if (m_ShowBaseplate)
            BuildBaseplate(root);

        var block = new MaterialPropertyBlock();
        var skipped = 0;

        for (var i = 0; i < m_Pattern.StepCount; i++)
        {
            var placement = m_Pattern.Steps[i];

            if (!placement.HasDefinition)
            {
                // A dangling definition reference is reported, never thrown (spec D16).
                Debug.LogWarning($"[DuploMR] Step {i} has no BrickDefinition; skipped.", this);
                skipped++;
                continue;
            }

            var brick = CreateBox($"{i:D2}_{placement}", root);

            // Rotation is already baked into the footprint by MeshScale/MeshCentreLocal —
            // a rotated 2x4 becomes a 4x2 box. Rotating the transform as well would apply
            // the quarter turn twice. ToQuaternion becomes relevant in Phase 4, when real
            // brick meshes with studs replace these symmetric boxes.
            brick.transform.localPosition = PatternGeometry.MeshCentreLocal(placement);
            brick.transform.localRotation = Quaternion.identity;
            brick.transform.localScale = PatternGeometry.MeshScale(placement);

            var renderer = brick.GetComponent<MeshRenderer>();
            renderer.GetPropertyBlock(block);
            block.SetColor(k_BaseColorId, m_Palette != null
                ? m_Palette.DisplayColourOf(placement.Colour)
                : Color.magenta);
            renderer.SetPropertyBlock(block);
        }

        Debug.Log($"[DuploMR] Preview built: {m_Pattern.StepCount - skipped} brick(s)" +
                  (skipped > 0 ? $", {skipped} skipped" : "") +
                  $" on a {m_Pattern.BaseplateWidthStuds}x{m_Pattern.BaseplateDepthStuds} baseplate.", this);
    }

    /// <summary>Removes generated geometry, leaving this GameObject and its settings intact.</summary>
    public void Clear()
    {
        var existing = transform.Find(k_RootName);
        if (existing == null) return;

        if (Application.isPlaying) Destroy(existing.gameObject);
        else DestroyImmediate(existing.gameObject);
    }

    void BuildBaseplate(Transform root)
    {
        var width = m_Pattern.BaseplateWidthStuds * BrickConstants.StudPitchMetres;
        var depth = m_Pattern.BaseplateDepthStuds * BrickConstants.StudPitchMetres;

        var plate = CreateBox("Baseplate", root);
        plate.transform.localScale = new Vector3(width, m_BaseplateThicknessMetres, depth);

        // Sits directly under layer 0, spanning the full plate from the origin corner.
        plate.transform.localPosition = new Vector3(width * 0.5f,
                                                    -m_BaseplateThicknessMetres * 0.5f,
                                                    depth * 0.5f);

        var block = new MaterialPropertyBlock();
        var renderer = plate.GetComponent<MeshRenderer>();
        renderer.GetPropertyBlock(block);
        block.SetColor(k_BaseColorId, new Color(0.24f, 0.53f, 0.24f)); // Duplo baseplate green
        renderer.SetPropertyBlock(block);
    }

    static GameObject CreateBox(string name, Transform parent)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);

        // Preview geometry should never participate in physics or raycasts.
        var collider = box.GetComponent<Collider>();
        if (collider != null)
        {
            if (Application.isPlaying) Destroy(collider);
            else DestroyImmediate(collider);
        }

        return box;
    }
}
