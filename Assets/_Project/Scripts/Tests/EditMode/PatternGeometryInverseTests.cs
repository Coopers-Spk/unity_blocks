using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Covers the world-to-grid direction, which the AR sandbox depends on: an imprecise
/// finger tap has to land on the stud the user meant.
/// </summary>
public class PatternGeometryInverseTests
{
    const float Pitch = BrickConstants.StudPitchMetres;

    [Test]
    public void LocalToCell_RoundTripsFromMinCorner()
    {
        for (var x = 0; x < 8; x++)
        for (var z = 0; z < 8; z++)
        {
            var local = PatternGeometry.MinCornerLocal(x, z, 0);
            Assert.AreEqual(new Vector2Int(x, z), PatternGeometry.LocalToCell(local),
                            $"round trip failed at ({x},{z})");
        }
    }

    [Test]
    public void LocalToCell_AnyPointInsideAStudMapsToThatStud()
    {
        // The whole square belongs to the stud - not just the half nearest its centre.
        // A rounding implementation passes the centre case and fails these.
        Assert.AreEqual(new Vector2Int(3, 2), PatternGeometry.LocalToCell(
            new Vector3(3 * Pitch + 0.0001f, 0f, 2 * Pitch + 0.0001f)), "just inside min corner");

        Assert.AreEqual(new Vector2Int(3, 2), PatternGeometry.LocalToCell(
            new Vector3(3 * Pitch + Pitch * 0.5f, 0f, 2 * Pitch + Pitch * 0.5f)), "centre");

        Assert.AreEqual(new Vector2Int(3, 2), PatternGeometry.LocalToCell(
            new Vector3(4 * Pitch - 0.0001f, 0f, 3 * Pitch - 0.0001f)), "just inside max corner");
    }

    [Test]
    public void LocalToCell_BoundaryBelongsToTheHigherCell()
    {
        // Half-open cells, consistent with OccupiedCells using half-open rectangles.
        Assert.AreEqual(new Vector2Int(4, 0), PatternGeometry.LocalToCell(new Vector3(4 * Pitch, 0f, 0f)));
    }

    [Test]
    public void LocalToCell_GoesNegativeOffThePlate()
    {
        // Must not clamp silently - the caller needs to know the tap missed, so that
        // out-of-bounds is a decision rather than an accident.
        Assert.AreEqual(new Vector2Int(-1, -1), PatternGeometry.LocalToCell(
            new Vector3(-0.001f, 0f, -0.001f)));
    }

    [Test]
    public void LocalToLayer_MatchesTheLayerLattice()
    {
        Assert.AreEqual(0, PatternGeometry.LocalToLayer(0f));
        Assert.AreEqual(0, PatternGeometry.LocalToLayer(BrickConstants.LayerPitchMetres * 0.99f));
        Assert.AreEqual(1, PatternGeometry.LocalToLayer(BrickConstants.LayerPitchMetres));
        Assert.AreEqual(3, PatternGeometry.LocalToLayer(BrickConstants.LayerPitchMetres * 3.5f));
    }

    [Test]
    public void ClampCellForFootprint_KeepsABrickOnThePlate()
    {
        // Tapping the far edge with a 2x4 should place it just inside, not refuse.
        var clamped = PatternGeometry.ClampCellForFootprint(
            new Vector2Int(7, 7), new Vector2Int(2, 4), 8, 8);

        Assert.AreEqual(new Vector2Int(6, 4), clamped);
    }

    [Test]
    public void ClampCellForFootprint_LeavesInteriorCellsAlone()
    {
        var cell = new Vector2Int(2, 3);
        Assert.AreEqual(cell, PatternGeometry.ClampCellForFootprint(cell, new Vector2Int(2, 2), 8, 8));
    }

    [Test]
    public void ClampCellForFootprint_HandlesABrickLargerThanThePlate()
    {
        // Degenerate but must not produce a negative cell.
        var clamped = PatternGeometry.ClampCellForFootprint(
            new Vector2Int(3, 3), new Vector2Int(10, 10), 8, 8);

        Assert.AreEqual(new Vector2Int(0, 0), clamped);
    }

    [Test]
    public void ClampedTapNearAnEdge_ProducesAPlaceableBrick()
    {
        // Ties the two halves together: a tap at the corner, clamped, must actually pass
        // the validator rather than merely being in range.
        var definition = BrickDefinition.Create(2, 4);
        var pattern = PatternAsset.Create(8, 8);

        try
        {
            var footprint = PatternGeometry.FootprintAfterRotation(definition, Rot90.Deg0);
            var cell = PatternGeometry.ClampCellForFootprint(new Vector2Int(7, 7), footprint, 8, 8);
            var candidate = new BrickPlacement(definition, cell.x, cell.y, 0);

            Assert.IsTrue(PatternValidator.CanPlace(pattern, candidate, out var issue), issue.Message);
        }
        finally
        {
            Object.DestroyImmediate(definition);
            Object.DestroyImmediate(pattern);
        }
    }
}
