using System;
using System.Collections.Generic;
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

    // ---- inverse: pointing at the baseplate -----------------------------------

    /// <summary>
    /// Baseplate-local position to the stud cell containing it. The inverse of
    /// <see cref="MinCornerLocal"/>, used to turn an AR raycast hit into a grid cell.
    ///
    /// Floor, not round: a point anywhere inside a stud's square belongs to that stud.
    /// Rounding would snap to the nearest stud CENTRE and put half of every cell in the
    /// wrong bucket.
    /// </summary>
    public static Vector2Int LocalToCell(Vector3 localPosition)
        => new Vector2Int(Mathf.FloorToInt(localPosition.x / BrickConstants.StudPitchMetres),
                          Mathf.FloorToInt(localPosition.z / BrickConstants.StudPitchMetres));

    /// <summary>
    /// Layer containing a baseplate-local height. Floors for the same reason as
    /// <see cref="LocalToCell"/>.
    /// </summary>
    public static int LocalToLayer(float localY)
        => Mathf.FloorToInt(localY / BrickConstants.LayerPitchMetres);

    /// <summary>
    /// Adjusts a cell so a brick placed there sits fully on the plate. Without this,
    /// tapping near an edge with a 2x4 selected would always be refused rather than
    /// placing the brick just inside the boundary, which is the obvious intent.
    /// </summary>
    public static Vector2Int ClampCellForFootprint(Vector2Int cell, Vector2Int footprint,
                                                   int plateWidthStuds, int plateDepthStuds)
        => new Vector2Int(Mathf.Clamp(cell.x, 0, Mathf.Max(0, plateWidthStuds - footprint.x)),
                          Mathf.Clamp(cell.y, 0, Mathf.Max(0, plateDepthStuds - footprint.y)));

    /// <summary>
    /// The layer a new brick with this footprint would rest on, given what is already
    /// placed: the highest top face among bricks whose footprint it overlaps, or 0 for
    /// clear ground.
    ///
    /// Takes the MAXIMUM across every overlapping brick, not the first found — a wide
    /// brick spanning a tall stack and a short one must sit on top of the tall one, or it
    /// would intersect it.
    /// </summary>
    public static int TopLayerCovering(IReadOnlyList<BrickPlacement> placements, RectInt target)
    {
        var top = 0;
        if (placements == null) return top;

        for (var i = 0; i < placements.Count; i++)
        {
            var placement = placements[i];
            if (!placement.HasDefinition) continue;

            var cells = OccupiedCells(placement);

            var overlaps = cells.xMin < target.xMax && target.xMin < cells.xMax &&
                           cells.yMin < target.yMax && target.yMin < cells.yMax;

            if (!overlaps) continue;

            top = Mathf.Max(top, TopLayer(placement));
        }

        return top;
    }

    // ---- asset-typed convenience layer ---------------------------------------
    // Thin wrappers over the primitive overloads above. The maths deliberately lives in
    // the primitive versions so tests need no ScriptableObject lifecycle.

    public static Vector2Int FootprintAfterRotation(BrickDefinition definition, Rot90 rotation)
    {
        if (definition == null) throw new ArgumentNullException(nameof(definition));
        return FootprintAfterRotation(definition.WidthStuds, definition.DepthStuds, rotation);
    }

    public static RectInt OccupiedCells(in BrickPlacement placement)
    {
        var definition = RequireDefinition(placement);
        return OccupiedCells(placement.X, placement.Z,
                             definition.WidthStuds, definition.DepthStuds, placement.Rotation);
    }

    public static Vector3 MinCornerLocal(in BrickPlacement placement)
        => MinCornerLocal(placement.X, placement.Z, placement.Layer);

    public static Vector3 MeshCentreLocal(in BrickPlacement placement)
    {
        var definition = RequireDefinition(placement);
        return MeshCentreLocal(placement.X, placement.Z, placement.Layer,
                               definition.WidthStuds, definition.DepthStuds,
                               definition.HeightLayers, placement.Rotation);
    }

    public static Vector3 MeshScale(in BrickPlacement placement)
    {
        var definition = RequireDefinition(placement);
        return MeshScale(definition.WidthStuds, definition.DepthStuds,
                         definition.HeightLayers, placement.Rotation);
    }

    /// <summary>Layer index immediately above this placement — where a brick resting on it would sit.</summary>
    public static int TopLayer(in BrickPlacement placement)
        => placement.Layer + RequireDefinition(placement).HeightLayers;

    static BrickDefinition RequireDefinition(in BrickPlacement placement)
    {
        if (!placement.HasDefinition)
            throw new InvalidOperationException(
                "BrickPlacement has no BrickDefinition. Check HasDefinition first — a dangling " +
                "reference is a validation error to report, not an exception to propagate.");

        return placement.Definition;
    }
}
