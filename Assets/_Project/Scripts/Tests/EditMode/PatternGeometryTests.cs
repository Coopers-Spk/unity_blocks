using System;
using NUnit.Framework;
using UnityEngine;

public class PatternGeometryTests
{
    const float Tol = 1e-6f;

    // ---- footprint / rotation -------------------------------------------------

    [TestCase(Rot90.Deg0, 2, 4)]
    [TestCase(Rot90.Deg90, 4, 2)]
    [TestCase(Rot90.Deg180, 2, 4)]
    [TestCase(Rot90.Deg270, 4, 2)]
    public void FootprintAfterRotation_SwapsOnQuarterTurns(Rot90 rotation, int expectedX, int expectedZ)
    {
        Assert.AreEqual(new Vector2Int(expectedX, expectedZ),
                        PatternGeometry.FootprintAfterRotation(2, 4, rotation));
    }

    [Test]
    public void FootprintAfterRotation_SquareBrickIsRotationInvariant()
    {
        foreach (Rot90 rotation in Enum.GetValues(typeof(Rot90)))
            Assert.AreEqual(new Vector2Int(2, 2),
                            PatternGeometry.FootprintAfterRotation(2, 2, rotation));
    }

    // ---- occupancy ------------------------------------------------------------

    [Test]
    public void OccupiedCells_AnchorsAtMinimumCorner()
    {
        // A 2x4 at (1,0) unrotated spans X:[1,3) and Z:[0,4).
        var cells = PatternGeometry.OccupiedCells(1, 0, 2, 4, Rot90.Deg0);

        Assert.AreEqual(1, cells.xMin);
        Assert.AreEqual(3, cells.xMax);
        Assert.AreEqual(0, cells.yMin);
        Assert.AreEqual(4, cells.yMax);
    }

    [Test]
    public void OccupiedCells_RotationHoldsMinimumCornerFixed()
    {
        var flat = PatternGeometry.OccupiedCells(1, 0, 2, 4, Rot90.Deg0);
        var rotated = PatternGeometry.OccupiedCells(1, 0, 2, 4, Rot90.Deg90);

        Assert.AreEqual(flat.min, rotated.min,
                        "rotation must pivot about the minimum corner, not the centre");
        Assert.AreEqual(5, rotated.xMax);
        Assert.AreEqual(2, rotated.yMax);
    }

    [Test]
    public void OccupiedCells_AreaIsPreservedUnderRotation()
    {
        foreach (Rot90 rotation in Enum.GetValues(typeof(Rot90)))
        {
            var cells = PatternGeometry.OccupiedCells(3, 5, 2, 6, rotation);
            Assert.AreEqual(12, cells.width * cells.height,
                            $"a 2x6 covers 12 studs at {rotation}");
        }
    }

    [Test]
    public void OccupiedCells_AllCoordinatesStayNonNegative()
    {
        // The min-corner convention exists so array indexing and bounds checks are direct.
        var cells = PatternGeometry.OccupiedCells(0, 0, 2, 4, Rot90.Deg270);

        Assert.GreaterOrEqual(cells.xMin, 0);
        Assert.GreaterOrEqual(cells.yMin, 0);
    }

    // ---- lattice to metres ----------------------------------------------------

    [Test]
    public void MinCornerLocal_IsExactLatticeMultiple()
    {
        var p = PatternGeometry.MinCornerLocal(3, 5, 2);

        Assert.That(p.x, Is.EqualTo(3 * BrickConstants.StudPitchMetres).Within(Tol));
        Assert.That(p.y, Is.EqualTo(2 * BrickConstants.LayerPitchMetres).Within(Tol));
        Assert.That(p.z, Is.EqualTo(5 * BrickConstants.StudPitchMetres).Within(Tol));
    }

    [Test]
    public void MinCornerLocal_OriginMapsToZero()
    {
        var p = PatternGeometry.MinCornerLocal(0, 0, 0);

        Assert.That(p.x, Is.EqualTo(0f).Within(Tol));
        Assert.That(p.y, Is.EqualTo(0f).Within(Tol));
        Assert.That(p.z, Is.EqualTo(0f).Within(Tol));
    }

    [Test]
    public void MeshCentreLocal_IsHalfTheFootprintFromTheMinimumCorner()
    {
        // 2x4 at (1,0) on layer 0: centre is 1 stud along X, 2 studs along Z,
        // and half a layer up.
        var c = PatternGeometry.MeshCentreLocal(1, 0, 0, 2, 4, 1, Rot90.Deg0);

        Assert.That(c.x, Is.EqualTo(2f * BrickConstants.StudPitchMetres).Within(Tol));
        Assert.That(c.y, Is.EqualTo(0.5f * BrickConstants.LayerPitchMetres).Within(Tol));
        Assert.That(c.z, Is.EqualTo(2f * BrickConstants.StudPitchMetres).Within(Tol));
    }

    [Test]
    public void MeshCentreLocal_ExcludesClearance()
    {
        // Relief is equal on both sides, so the half-clearances cancel and the centre
        // lands exactly on the nominal midpoint. If someone "helpfully" adds
        // ClearanceMetres / 2 here, this test is what catches it.
        var c = PatternGeometry.MeshCentreLocal(0, 0, 0, 2, 2, 1, Rot90.Deg0);

        Assert.That(c.x, Is.EqualTo(BrickConstants.StudPitchMetres).Within(Tol));
        Assert.That(c.z, Is.EqualTo(BrickConstants.StudPitchMetres).Within(Tol));
    }

    [Test]
    public void MeshCentreLocal_StacksByExactlyOneLayerPitch()
    {
        var lower = PatternGeometry.MeshCentreLocal(0, 0, 0, 2, 2, 1, Rot90.Deg0);
        var upper = PatternGeometry.MeshCentreLocal(0, 0, 1, 2, 2, 1, Rot90.Deg0);

        Assert.That(upper.y - lower.y, Is.EqualTo(BrickConstants.LayerPitchMetres).Within(Tol));
    }

    // ---- mesh scale -----------------------------------------------------------

    [Test]
    public void MeshScale_UsesBodySizeHorizontallyAndPitchVertically()
    {
        var s = PatternGeometry.MeshScale(2, 4, 1, Rot90.Deg0);

        Assert.That(s.x, Is.EqualTo(0.0318f).Within(Tol), "2 studs of body");
        Assert.That(s.y, Is.EqualTo(0.0192f).Within(Tol), "full layer pitch, no clearance");
        Assert.That(s.z, Is.EqualTo(0.0638f).Within(Tol), "4 studs of body");
    }

    [Test]
    public void MeshScale_SwapsWithRotation()
    {
        var flat = PatternGeometry.MeshScale(2, 4, 1, Rot90.Deg0);
        var rotated = PatternGeometry.MeshScale(2, 4, 1, Rot90.Deg90);

        Assert.That(rotated.x, Is.EqualTo(flat.z).Within(Tol));
        Assert.That(rotated.z, Is.EqualTo(flat.x).Within(Tol));
        Assert.That(rotated.y, Is.EqualTo(flat.y).Within(Tol));
    }

    // ---- the integration check that catches a pitch/body mix-up ---------------

    [Test]
    public void AdjacentBricks_AreSeparatedByExactlyOneClearance()
    {
        // Two 2x2 bricks side by side at x=0 and x=2. Their bodies must not overlap,
        // and the gap between them must be exactly one clearance. This is the assertion
        // that catches conflating pitch with body size — an error that would otherwise
        // compound linearly across a build and only show up as drift in AR.
        var left = PatternGeometry.MeshCentreLocal(0, 0, 0, 2, 2, 1, Rot90.Deg0);
        var right = PatternGeometry.MeshCentreLocal(2, 0, 0, 2, 2, 1, Rot90.Deg0);
        var halfWidth = BrickConstants.BodyMetres(2) * 0.5f;

        var gap = (right.x - halfWidth) - (left.x + halfWidth);

        Assert.That(gap, Is.EqualTo(BrickConstants.ClearanceMetres).Within(Tol));
        Assert.That(gap, Is.GreaterThan(0f), "adjacent brick bodies must never intersect");
    }

    [Test]
    public void SixteenStudSpan_DoesNotAccumulateClearanceError()
    {
        // Eight 2x2 bricks in a row must end exactly 16 studs from the origin.
        // Charging clearance per brick instead of per part would land ~1.6 mm short.
        var lastCentre = PatternGeometry.MeshCentreLocal(14, 0, 0, 2, 2, 1, Rot90.Deg0);
        var expected = 15f * BrickConstants.StudPitchMetres;

        Assert.That(lastCentre.x, Is.EqualTo(expected).Within(Tol));
    }

    // ---- rotation to quaternion ----------------------------------------------

    [TestCase(Rot90.Deg0, 0f)]
    [TestCase(Rot90.Deg90, 90f)]
    [TestCase(Rot90.Deg180, 180f)]
    [TestCase(Rot90.Deg270, 270f)]
    public void ToQuaternion_MatchesEulerY(Rot90 rotation, float expectedY)
    {
        var q = PatternGeometry.ToQuaternion(rotation);

        Assert.That(Quaternion.Angle(q, Quaternion.Euler(0f, expectedY, 0f)),
                    Is.LessThan(0.001f));
    }
}
