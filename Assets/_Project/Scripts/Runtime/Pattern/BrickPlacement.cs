using System;
using UnityEngine;

/// <summary>
/// One brick placed on the baseplate. Position is baseplate-local and integral
/// (spec D3): X/Z in 16 mm studs, Layer in whole 19.2 mm bricks.
///
/// (X, Z) is the MINIMUM corner, never the centre, and a quarter turn swaps width and
/// depth while holding that corner fixed (spec D15). Phase 3's two-tap calibration
/// depends on this convention, so it must not drift.
/// </summary>
[Serializable]
public struct BrickPlacement
{
    [SerializeField] BrickDefinition m_Definition;
    [SerializeField] int m_X;
    [SerializeField] int m_Z;
    [SerializeField] int m_Layer;
    [SerializeField] Rot90 m_Rotation;
    [SerializeField] BrickColour m_Colour;

    public BrickPlacement(BrickDefinition definition, int x, int z, int layer,
                          Rot90 rotation = Rot90.Deg0, BrickColour colour = BrickColour.Red)
    {
        m_Definition = definition;
        m_X = x;
        m_Z = z;
        m_Layer = layer;
        m_Rotation = rotation;
        m_Colour = colour;
    }

    public BrickDefinition Definition => m_Definition;
    public int X => m_X;
    public int Z => m_Z;
    public int Layer => m_Layer;
    public Rot90 Rotation => m_Rotation;
    public BrickColour Colour => m_Colour;

    /// <summary>
    /// False when the referenced definition has been deleted. Callers must check this
    /// rather than assume — a dangling reference is a reportable validation error, not
    /// an exception (spec D16).
    /// </summary>
    public bool HasDefinition => m_Definition != null;

    /// <summary>Returns a copy moved to a new grid position, leaving this one unchanged.</summary>
    public BrickPlacement MovedTo(int x, int z, int layer)
        => new BrickPlacement(m_Definition, x, z, layer, m_Rotation, m_Colour);

    /// <summary>Returns a copy at a new rotation, leaving this one unchanged.</summary>
    public BrickPlacement Rotated(Rot90 rotation)
        => new BrickPlacement(m_Definition, m_X, m_Z, m_Layer, rotation, m_Colour);

    public override string ToString()
        => $"{(HasDefinition ? m_Definition.ShapeLabel : "<missing>")} {m_Colour} " +
           $"@ ({m_X},{m_Z}) L{m_Layer} {m_Rotation}";
}
