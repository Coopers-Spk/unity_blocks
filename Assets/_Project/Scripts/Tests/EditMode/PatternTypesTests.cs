using System;
using NUnit.Framework;
using UnityEngine;

public class PatternTypesTests
{
    const float Tol = 1e-6f;

    BrickDefinition m_TwoByFour;
    BrickDefinition m_TwoByTwo;

    [SetUp]
    public void SetUp()
    {
        m_TwoByFour = BrickDefinition.Create(2, 4);
        m_TwoByTwo = BrickDefinition.Create(2, 2);
    }

    [TearDown]
    public void TearDown()
    {
        // CreateInstance objects are not garbage collected like plain C# objects.
        UnityEngine.Object.DestroyImmediate(m_TwoByFour);
        UnityEngine.Object.DestroyImmediate(m_TwoByTwo);
    }

    // ---- BrickDefinition ------------------------------------------------------

    [Test]
    public void BrickDefinition_Create_StoresDimensions()
    {
        Assert.AreEqual(2, m_TwoByFour.WidthStuds);
        Assert.AreEqual(4, m_TwoByFour.DepthStuds);
        Assert.AreEqual(1, m_TwoByFour.HeightLayers);
        Assert.AreEqual("2x4", m_TwoByFour.ShapeLabel);
    }

    [Test]
    public void BrickDefinition_Create_ClampsDegenerateDimensions()
    {
        // A zero-width brick would make BodyMetres throw deep inside geometry code.
        var degenerate = BrickDefinition.Create(0, -3, 0);
        try
        {
            Assert.AreEqual(1, degenerate.WidthStuds);
            Assert.AreEqual(1, degenerate.DepthStuds);
            Assert.AreEqual(1, degenerate.HeightLayers);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(degenerate);
        }
    }

    // ---- ColourPalette --------------------------------------------------------

    [Test]
    public void ColourPalette_DefaultEntries_CoverEveryEnumValue()
    {
        var palette = ScriptableObject.CreateInstance<ColourPalette>();
        try
        {
            foreach (BrickColour colour in Enum.GetValues(typeof(BrickColour)))
                Assert.IsTrue(palette.TryGet(colour, out _), $"{colour} missing from default palette");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(palette);
        }
    }

    [Test]
    public void ColourPalette_DisplayNameFallsBackToEnumName()
    {
        var palette = ScriptableObject.CreateInstance<ColourPalette>();
        try
        {
            Assert.AreEqual("Red", palette.DisplayNameOf(BrickColour.Red));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(palette);
        }
    }

    // ---- BrickPlacement -------------------------------------------------------

    [Test]
    public void BrickPlacement_HasDefinition_IsFalseWhenNull()
    {
        var orphan = new BrickPlacement(null, 0, 0, 0);
        Assert.IsFalse(orphan.HasDefinition);
    }

    [Test]
    public void BrickPlacement_MutatorsReturnCopies()
    {
        var original = new BrickPlacement(m_TwoByFour, 1, 2, 0, Rot90.Deg0, BrickColour.Blue);
        var moved = original.MovedTo(5, 6, 1);
        var rotated = original.Rotated(Rot90.Deg90);

        Assert.AreEqual(1, original.X, "original must be unchanged");
        Assert.AreEqual(Rot90.Deg0, original.Rotation);
        Assert.AreEqual(5, moved.X);
        Assert.AreEqual(Rot90.Deg90, rotated.Rotation);
        Assert.AreEqual(BrickColour.Blue, moved.Colour, "colour carries through");
    }

    // ---- PatternAsset ---------------------------------------------------------

    [Test]
    public void PatternAsset_Create_HasSaneDefaults()
    {
        var pattern = PatternAsset.Create();
        try
        {
            Assert.AreEqual(PatternAsset.CurrentSchemaVersion, pattern.SchemaVersion);
            Assert.AreEqual(PatternStatus.Draft, pattern.Status, "new patterns start as drafts");
            Assert.AreEqual(8, pattern.BaseplateWidthStuds);
            Assert.AreEqual(0, pattern.StepCount);
            Assert.IsNotNull(pattern.Steps, "Steps must never be null");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(pattern);
        }
    }

    [Test]
    public void PatternAsset_ContainsCell_UsesHalfOpenBounds()
    {
        var pattern = PatternAsset.Create(8, 8);
        try
        {
            Assert.IsTrue(pattern.ContainsCell(0, 0), "origin corner is on the plate");
            Assert.IsTrue(pattern.ContainsCell(7, 7), "last valid stud");
            Assert.IsFalse(pattern.ContainsCell(8, 0), "width is exclusive");
            Assert.IsFalse(pattern.ContainsCell(0, 8), "depth is exclusive");
            Assert.IsFalse(pattern.ContainsCell(-1, 0), "no negative coordinates");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(pattern);
        }
    }

    [Test]
    public void PatternAsset_SetSteps_RoundTrips()
    {
        var pattern = PatternAsset.Create();
        try
        {
            pattern.SetSteps(new[]
            {
                new BrickPlacement(m_TwoByTwo, 0, 0, 0),
                new BrickPlacement(m_TwoByFour, 2, 0, 0, Rot90.Deg90)
            });

            Assert.AreEqual(2, pattern.StepCount);
            Assert.AreEqual(Rot90.Deg90, pattern.Steps[1].Rotation);

            pattern.SetSteps(null);
            Assert.AreEqual(0, pattern.StepCount, "null clears rather than throwing");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(pattern);
        }
    }

    // ---- asset-typed geometry layer ------------------------------------------

    [Test]
    public void Geometry_PlacementOverload_AgreesWithPrimitiveOverload()
    {
        var placement = new BrickPlacement(m_TwoByFour, 1, 0, 0, Rot90.Deg90);

        var viaPlacement = PatternGeometry.OccupiedCells(placement);
        var viaPrimitives = PatternGeometry.OccupiedCells(1, 0, 2, 4, Rot90.Deg90);

        Assert.AreEqual(viaPrimitives, viaPlacement);
        Assert.AreEqual(1, viaPlacement.xMin);
        Assert.AreEqual(5, viaPlacement.xMax);
        Assert.AreEqual(2, viaPlacement.yMax);
    }

    [Test]
    public void Geometry_MeshCentreOverload_AgreesWithPrimitiveOverload()
    {
        var placement = new BrickPlacement(m_TwoByFour, 1, 0, 2);

        var viaPlacement = PatternGeometry.MeshCentreLocal(placement);
        var viaPrimitives = PatternGeometry.MeshCentreLocal(1, 0, 2, 2, 4, 1, Rot90.Deg0);

        Assert.That(viaPlacement.x, Is.EqualTo(viaPrimitives.x).Within(Tol));
        Assert.That(viaPlacement.y, Is.EqualTo(viaPrimitives.y).Within(Tol));
        Assert.That(viaPlacement.z, Is.EqualTo(viaPrimitives.z).Within(Tol));
    }

    [Test]
    public void Geometry_TopLayer_IsWhereARestingBrickWouldSit()
    {
        var placement = new BrickPlacement(m_TwoByTwo, 0, 0, 3);
        Assert.AreEqual(4, PatternGeometry.TopLayer(placement));
    }

    [Test]
    public void Geometry_MissingDefinition_ThrowsExplicitly()
    {
        // Callers must check HasDefinition first. If they don't, the failure should be a
        // clear message rather than a NullReferenceException from inside the maths.
        var orphan = new BrickPlacement(null, 0, 0, 0);

        var ex = Assert.Throws<InvalidOperationException>(
            () => PatternGeometry.OccupiedCells(orphan));
        Assert.That(ex.Message, Does.Contain("HasDefinition"));
    }
}
