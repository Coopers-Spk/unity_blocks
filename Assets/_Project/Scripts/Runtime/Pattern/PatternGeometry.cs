using UnityEngine;

/// <summary>
/// Converts baseplate-local lattice coordinates (integer studs and layers) into metres,
/// and computes grid occupancy. This is the single conversion used by both the Phase 2
/// preview and, later, the AR renderer — implementing it twice would let the two drift,
/// which surfaces in AR as a small constant offset that is very hard to attribute.
///
/// Conventions (spec D15): stud (0,0) is a physical baseplate corner; +X and +Z run along
/// the edges away from it; a placement's (x, z) is its MINIMUM corner, never its centre;
/// and a 90 degree rotation swaps width and depth while holding that corner fixed.
/// </summary>
public static class PatternGeometry
{
    /// <summary>Footprint in studs after rotation. Quarter turns swap width and depth.</summary>
    public static Vector2Int FootprintAfterRotation(int widthStuds, int depthStuds, Rot90 rotation)
    {
        return rotation == Rot90.Deg90 || rotation == Rot90.Deg270
            ? new Vector2Int(depthStuds, widthStuds)
            : new Vector2Int(widthStuds, depthStuds);
    }

    /// <summary>
    /// Grid cells occupied within a single layer, anchored at the minimum corner.
    /// Overlap testing between two of these is plain integer rectangle intersection —
    /// no epsilon is involved anywhere.
    /// </summary>
    public static RectInt OccupiedCells(int x, int z, int widthStuds, int depthStuds, Rot90 rotation)
    {
        var footprint = FootprintAfterRotation(widthStuds, depthStuds, rotation);
        return new RectInt(x, z, footprint.x, footprint.y);
    }

    /// <summary>Baseplate-local position of the placement's minimum corner, in metres.</summary>
    public static Vector3 MinCornerLocal(int x, int z, int layer)
    {
        return new Vector3(x * BrickConstants.StudPitchMetres,
                           layer * BrickConstants.LayerPitchMetres,
                           z * BrickConstants.StudPitchMetres);
    }

    /// <summary>
    /// Baseplate-local position of the brick's CENTRE, in metres — what a centre-pivoted
    /// Unity mesh needs.
    ///
    /// Note that clearance does not appear in this calculation. A part is moulded with
    /// equal relief on both sides, so the two half-clearances cancel and the centre lands
    /// exactly on the midpoint of the nominal cell range. Clearance affects mesh SCALE
    /// only; adding it here would push every brick half a clearance off-grid.
    /// </summary>
    public static Vector3 MeshCentreLocal(int x, int z, int layer,
                                          int widthStuds, int depthStuds, int heightLayers,
                                          Rot90 rotation)
    {
        var footprint = FootprintAfterRotation(widthStuds, depthStuds, rotation);

        return new Vector3((x + footprint.x * 0.5f) * BrickConstants.StudPitchMetres,
                           (layer + heightLayers * 0.5f) * BrickConstants.LayerPitchMetres,
                           (z + footprint.y * 0.5f) * BrickConstants.StudPitchMetres);
    }

    /// <summary>
    /// Local scale for a unit-cube mesh representing this brick, in metres. This is the
    /// one place body size is used rather than pitch.
    /// </summary>
    public static Vector3 MeshScale(int widthStuds, int depthStuds, int heightLayers, Rot90 rotation)
    {
        var footprint = FootprintAfterRotation(widthStuds, depthStuds, rotation);

        return new Vector3(BrickConstants.BodyMetres(footprint.x),
                           BrickConstants.BodyHeightMetres(heightLayers),
                           BrickConstants.BodyMetres(footprint.y));
    }

    /// <summary>Local rotation for a placement.</summary>
    public static Quaternion ToQuaternion(Rot90 rotation)
    {
        return Quaternion.Euler(0f, (int)rotation * 90f, 0f);
    }
}
