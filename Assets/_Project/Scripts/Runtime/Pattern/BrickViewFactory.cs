using UnityEngine;

/// <summary>
/// Builds the visual GameObject for a single brick. Shared by the editor preview and the
/// AR sandbox so both render identically — the same reasoning as PatternGeometry being a
/// single conversion: two implementations would drift and the difference would only show
/// up in AR, where it is hardest to diagnose.
/// </summary>
public static class BrickViewFactory
{
    static readonly int k_BaseColorId = Shader.PropertyToID("_BaseColor");

    /// <summary>
    /// Creates a brick view under <paramref name="parent"/>, positioned in baseplate-local
    /// space. <paramref name="withCollider"/> should be true only where the brick must be
    /// hit-testable — the editor preview has no need and colliders there would interfere
    /// with AR raycasts if the prefab were ever reused.
    /// </summary>
    public static GameObject Create(in BrickPlacement placement, Transform parent,
                                    ColourPalette palette, bool withCollider, string name = null)
    {
        if (!placement.HasDefinition) return null;

        var brick = GameObject.CreatePrimitive(PrimitiveType.Cube);
        brick.name = name ?? placement.ToString();
        brick.transform.SetParent(parent, false);

        // Rotation is baked into the footprint by MeshScale/MeshCentreLocal — a rotated
        // 2x4 becomes a 4x2 box — so the transform stays unrotated. Rotating here too
        // would apply the quarter turn twice.
        brick.transform.localPosition = PatternGeometry.MeshCentreLocal(placement);
        brick.transform.localRotation = Quaternion.identity;
        brick.transform.localScale = PatternGeometry.MeshScale(placement);

        SetCollider(brick, withCollider);
        ApplyColour(brick.GetComponent<MeshRenderer>(), placement.Colour, palette);

        return brick;
    }

    /// <summary>Tints a renderer for a colour, preferring the palette's shared material.</summary>
    public static void ApplyColour(MeshRenderer renderer, BrickColour colour, ColourPalette palette,
                                   float alpha = 1f)
    {
        if (renderer == null) return;

        var material = palette != null ? palette.MaterialOf(colour) : null;

        if (material != null && alpha >= 1f)
        {
            // Shared material: survives scene reloads, and costs no extra draw call.
            renderer.sharedMaterial = material;
            return;
        }

        if (material != null) renderer.sharedMaterial = material;

        // A property block is fine for transient tinting (ghosts, highlights) because it
        // is rebuilt every time the view is built. It must never be the ONLY source of a
        // colour that has to persist — see M_Brick_* materials.
        var block = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block);

        var tint = palette != null ? palette.DisplayColourOf(colour) : Color.magenta;
        tint.a = alpha;
        block.SetColor(k_BaseColorId, tint);

        renderer.SetPropertyBlock(block);
    }

    public static void SetCollider(GameObject go, bool enabled)
    {
        var collider = go.GetComponent<Collider>();
        if (collider == null) return;

        if (enabled)
        {
            collider.enabled = true;
            return;
        }

        if (Application.isPlaying) Object.Destroy(collider);
        else Object.DestroyImmediate(collider);
    }

    /// <summary>Destroys children safely in either edit or play mode.</summary>
    public static void DestroySafe(GameObject go)
    {
        if (go == null) return;

        if (Application.isPlaying) Object.Destroy(go);
        else Object.DestroyImmediate(go);
    }
}
