using System;

/// <summary>
/// Physical constants for real Duplo, in metres. Single source of truth — no other
/// file should contain a raw brick dimension.
/// </summary>
public static class BrickConstants
{
    /// <summary>Centre-to-centre stud spacing on the XZ lattice. 16 mm.</summary>
    public const float StudPitchMetres = 0.016f;

    /// <summary>Vertical spacing between brick layers. 19.2 mm.</summary>
    public const float LayerPitchMetres = 0.0192f;

    /// <summary>
    /// Total moulding relief along one horizontal axis of a part — 0.1 mm per side.
    /// Charged once per part regardless of its length, which is why <see cref="BodyMetres"/>
    /// subtracts this rather than scaling it.
    /// </summary>
    public const float ClearanceMetres = 0.0002f;

    /// <summary>
    /// Physical body length of an edge spanning <paramref name="studs"/> studs.
    /// A 2-stud edge measures 31.8 mm, not 32 mm.
    /// </summary>
    public static float BodyMetres(int studs)
    {
        if (studs < 1)
            throw new ArgumentOutOfRangeException(nameof(studs), studs,
                "A brick edge spans at least one stud.");

        return studs * StudPitchMetres - ClearanceMetres;
    }

    /// <summary>
    /// Physical body height of <paramref name="layers"/> stacked bricks. Unlike the
    /// horizontal axes there is no clearance here: studs seat inside the tubes of the
    /// brick above, so bricks stack flush at the full layer pitch.
    /// </summary>
    public static float BodyHeightMetres(int layers)
    {
        if (layers < 1)
            throw new ArgumentOutOfRangeException(nameof(layers), layers,
                "A brick is at least one layer tall.");

        return layers * LayerPitchMetres;
    }
}
