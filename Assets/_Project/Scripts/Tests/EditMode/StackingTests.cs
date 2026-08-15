using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Covers the sandbox's auto-stacking: where a brick lands when dropped onto a column
/// that already has bricks in it.
/// </summary>
public class StackingTests
{
    BrickDefinition m_2x2;
    BrickDefinition m_2x6;
    BrickDefinition m_Tall;
    readonly List<Object> m_Created = new List<Object>();

    [SetUp]
    public void SetUp()
    {
        m_2x2 = Track(BrickDefinition.Create(2, 2));
        m_2x6 = Track(BrickDefinition.Create(2, 6));
        m_Tall = Track(BrickDefinition.Create(2, 2, 2));
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var o in m_Created)
            if (o != null) Object.DestroyImmediate(o);

        m_Created.Clear();
    }

    T Track<T>(T o) where T : Object { m_Created.Add(o); return o; }

    static RectInt Target(int x, int z, int w, int d) => new RectInt(x, z, w, d);

    [Test]
    public void EmptyGround_StacksAtLayerZero()
    {
        Assert.AreEqual(0, PatternGeometry.TopLayerCovering(
            new List<BrickPlacement>(), Target(0, 0, 2, 2)));
    }

    [Test]
    public void NullList_IsTreatedAsEmpty()
    {
        Assert.AreEqual(0, PatternGeometry.TopLayerCovering(null, Target(0, 0, 2, 2)));
    }

    [Test]
    public void OneBrickBelow_StacksOnTopOfIt()
    {
        var placements = new List<BrickPlacement> { new BrickPlacement(m_2x2, 0, 0, 0) };

        Assert.AreEqual(1, PatternGeometry.TopLayerCovering(placements, Target(0, 0, 2, 2)));
    }

    [Test]
    public void NonOverlappingBrick_DoesNotRaiseTheStack()
    {
        var placements = new List<BrickPlacement> { new BrickPlacement(m_2x2, 4, 4, 0) };

        Assert.AreEqual(0, PatternGeometry.TopLayerCovering(placements, Target(0, 0, 2, 2)));
    }

    [Test]
    public void TallBrick_StacksAboveItsFullHeight()
    {
        // A two-layer brick at layer 0 occupies layers 0 and 1, so the next brick goes at 2.
        var placements = new List<BrickPlacement> { new BrickPlacement(m_Tall, 0, 0, 0) };

        Assert.AreEqual(2, PatternGeometry.TopLayerCovering(placements, Target(0, 0, 2, 2)));
    }

    [Test]
    public void WideBrickSpanningUnevenStacks_ClearsTheTallest()
    {
        // A 2x6 laid across a 3-high tower and a 1-high brick must clear the tower,
        // otherwise it would intersect it. Taking the first overlap found instead of the
        // maximum is the natural wrong implementation, and this is what catches it.
        var placements = new List<BrickPlacement>
        {
            new BrickPlacement(m_2x2, 0, 0, 0),
            new BrickPlacement(m_2x2, 0, 0, 1),
            new BrickPlacement(m_2x2, 0, 0, 2),
            new BrickPlacement(m_2x2, 0, 4, 0)
        };

        Assert.AreEqual(3, PatternGeometry.TopLayerCovering(placements, Target(0, 0, 2, 6)));
    }

    [Test]
    public void OrderOfPlacementsDoesNotMatter()
    {
        var ascending = new List<BrickPlacement>
        {
            new BrickPlacement(m_2x2, 0, 0, 0),
            new BrickPlacement(m_2x2, 0, 0, 1)
        };

        var descending = new List<BrickPlacement>
        {
            new BrickPlacement(m_2x2, 0, 0, 1),
            new BrickPlacement(m_2x2, 0, 0, 0)
        };

        Assert.AreEqual(PatternGeometry.TopLayerCovering(ascending, Target(0, 0, 2, 2)),
                        PatternGeometry.TopLayerCovering(descending, Target(0, 0, 2, 2)));
    }

    [Test]
    public void DanglingDefinition_IsSkippedNotThrown()
    {
        var placements = new List<BrickPlacement>
        {
            new BrickPlacement(null, 0, 0, 0),
            new BrickPlacement(m_2x2, 0, 0, 0)
        };

        Assert.DoesNotThrow(() => PatternGeometry.TopLayerCovering(placements, Target(0, 0, 2, 2)));
        Assert.AreEqual(1, PatternGeometry.TopLayerCovering(placements, Target(0, 0, 2, 2)));
    }

    [Test]
    public void StackedResultIsAlwaysPlaceable()
    {
        // The point of auto-stacking: the layer it returns must actually pass validation,
        // otherwise every second tap would be refused as an overlap.
        var pattern = Track(PatternAsset.Create(8, 8));
        var placements = new List<BrickPlacement>();

        for (var i = 0; i < 5; i++)
        {
            var layer = PatternGeometry.TopLayerCovering(placements, Target(0, 0, 2, 2));
            var candidate = new BrickPlacement(m_2x2, 0, 0, layer);

            pattern.SetSteps(placements);
            Assert.IsTrue(PatternValidator.CanPlace(pattern, candidate, out var issue),
                          $"tap {i} refused: {issue.Message}");

            placements.Add(candidate);
        }

        Assert.AreEqual(5, placements.Count, "five taps should build a five-high tower");
    }

    [Test]
    public void SideBySideTaps_StayOnTheGround()
    {
        var placements = new List<BrickPlacement>();

        for (var x = 0; x < 4; x += 2)
        {
            var layer = PatternGeometry.TopLayerCovering(placements, Target(x, 0, 2, 2));
            Assert.AreEqual(0, layer, "adjacent columns must not stack on each other");
            placements.Add(new BrickPlacement(m_2x2, x, 0, layer));
        }
    }
}
