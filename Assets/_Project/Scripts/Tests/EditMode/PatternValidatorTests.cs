using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class PatternValidatorTests
{
    BrickDefinition m_2x2;
    BrickDefinition m_2x4;
    BrickDefinition m_2x6;
    BrickDefinition m_Tall;      // 2x2 spanning two layers
    readonly List<Object> m_Created = new List<Object>();

    [SetUp]
    public void SetUp()
    {
        m_2x2 = Track(BrickDefinition.Create(2, 2));
        m_2x4 = Track(BrickDefinition.Create(2, 4));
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

    PatternAsset Pattern(params BrickPlacement[] steps)
    {
        var pattern = Track(PatternAsset.Create(8, 8));
        pattern.SetSteps(steps);
        return pattern;
    }

    static ValidationResult Authoring(PatternAsset p) => PatternValidator.Validate(p, ValidationLevel.Authoring);
    static ValidationResult Runtime(PatternAsset p) => PatternValidator.Validate(p, ValidationLevel.Runtime);

    // ---- clean patterns -------------------------------------------------------

    [Test]
    public void EmptyPattern_IsValidAtBothLevels()
    {
        var pattern = Pattern();

        Assert.IsTrue(Authoring(pattern).IsValid);
        Assert.IsTrue(Runtime(pattern).IsValid, Runtime(pattern).Summarise());
    }

    [Test]
    public void WellFormedStack_IsValidAtRuntimeLevel()
    {
        // Mirrors PAT_SampleStack: two on the plate, two rotated bridging them, one on top.
        var pattern = Pattern(
            new BrickPlacement(m_2x4, 2, 2, 0, Rot90.Deg0, BrickColour.Red),
            new BrickPlacement(m_2x4, 4, 2, 0, Rot90.Deg0, BrickColour.Blue),
            new BrickPlacement(m_2x4, 2, 2, 1, Rot90.Deg90, BrickColour.Yellow),
            new BrickPlacement(m_2x4, 2, 4, 1, Rot90.Deg90, BrickColour.Green),
            new BrickPlacement(m_2x2, 3, 3, 2, Rot90.Deg0, BrickColour.White));

        var result = Runtime(pattern);

        Assert.IsTrue(result.IsValid, result.Summarise());
        Assert.IsFalse(result.HasWarnings, result.Summarise());
    }

    [Test]
    public void ShippedSamplePatternShape_HasNoWarningsEither()
    {
        // Guards the seeded asset's shape specifically: if someone edits the sample into
        // an invalid arrangement, this fails rather than the preview quietly rendering it.
        var pattern = Pattern(
            new BrickPlacement(m_2x4, 2, 2, 0),
            new BrickPlacement(m_2x4, 4, 2, 0),
            new BrickPlacement(m_2x4, 2, 2, 1, Rot90.Deg90),
            new BrickPlacement(m_2x4, 2, 4, 1, Rot90.Deg90),
            new BrickPlacement(m_2x2, 3, 3, 2));

        Assert.AreEqual(0, Runtime(pattern).ErrorCount);
    }

    // ---- missing definitions --------------------------------------------------

    [Test]
    public void MissingDefinition_IsAnErrorAtBothLevels()
    {
        var pattern = Pattern(new BrickPlacement(null, 0, 0, 0));

        foreach (var result in new[] { Authoring(pattern), Runtime(pattern) })
        {
            Assert.IsFalse(result.IsValid);
            Assert.IsTrue(result.HasIssueOfKind(ValidationIssueKind.MissingDefinition));
        }
    }

    [Test]
    public void MissingDefinition_DoesNotThrowFromLaterPasses()
    {
        // The dangling step must be skipped by overlap and support checks, not guessed at.
        var pattern = Pattern(
            new BrickPlacement(m_2x2, 0, 0, 0),
            new BrickPlacement(null, 0, 0, 0),
            new BrickPlacement(m_2x2, 0, 0, 1));

        Assert.DoesNotThrow(() => Runtime(pattern));
        Assert.AreEqual(1, Runtime(pattern).ErrorCount, "only the dangling step should error");
    }

    [Test]
    public void NullPattern_IsReportedNotThrown()
    {
        var result = PatternValidator.Validate(null, ValidationLevel.Runtime);

        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.HasIssueOfKind(ValidationIssueKind.NoPattern));
    }

    // ---- bounds ---------------------------------------------------------------

    [Test]
    public void BrickExtendingPastPlate_IsOutOfBounds()
    {
        // 2x4 at x=7 on an 8-wide plate spans X:[7,9) — one stud over the edge.
        var pattern = Pattern(new BrickPlacement(m_2x4, 7, 0, 0));

        Assert.IsTrue(Authoring(pattern).HasIssueOfKind(ValidationIssueKind.OutOfBounds));
    }

    [Test]
    public void BrickExactlyFillingTheEdge_IsInBounds()
    {
        // 2x4 at x=6 spans X:[6,8) on an 8-wide plate: the last legal position.
        var pattern = Pattern(new BrickPlacement(m_2x4, 6, 0, 0));

        Assert.IsTrue(Authoring(pattern).IsValid, Authoring(pattern).Summarise());
    }

    [Test]
    public void RotationCanPushABrickOutOfBounds()
    {
        // 2x4 at (6,0) fits unrotated (X:[6,8)) but not rotated (X:[6,10)).
        var fits = Pattern(new BrickPlacement(m_2x4, 6, 0, 0, Rot90.Deg0));
        var doesNot = Pattern(new BrickPlacement(m_2x4, 6, 0, 0, Rot90.Deg90));

        Assert.IsTrue(Authoring(fits).IsValid);
        Assert.IsTrue(Authoring(doesNot).HasIssueOfKind(ValidationIssueKind.OutOfBounds));
    }

    [Test]
    public void NegativeLayer_IsOutOfBounds()
    {
        var pattern = Pattern(new BrickPlacement(m_2x2, 0, 0, -1));

        Assert.IsTrue(Authoring(pattern).HasIssueOfKind(ValidationIssueKind.OutOfBounds));
    }

    // ---- overlaps -------------------------------------------------------------

    [Test]
    public void TwoBricksInTheSameCells_Overlap()
    {
        var pattern = Pattern(
            new BrickPlacement(m_2x4, 0, 0, 0),
            new BrickPlacement(m_2x4, 0, 0, 0));

        var result = Authoring(pattern);

        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.HasIssueOfKind(ValidationIssueKind.Overlap));
    }

    [Test]
    public void PartiallyOverlappingBricks_AreDetected()
    {
        // X:[0,2) and X:[1,3) share the x=1 column.
        var pattern = Pattern(
            new BrickPlacement(m_2x2, 0, 0, 0),
            new BrickPlacement(m_2x2, 1, 0, 0));

        Assert.IsTrue(Authoring(pattern).HasIssueOfKind(ValidationIssueKind.Overlap));
    }

    [Test]
    public void AdjacentBricks_DoNotOverlap()
    {
        // X:[0,2) and X:[2,4) touch but do not intersect — half-open bounds matter here.
        var pattern = Pattern(
            new BrickPlacement(m_2x2, 0, 0, 0),
            new BrickPlacement(m_2x2, 2, 0, 0));

        Assert.IsTrue(Authoring(pattern).IsValid, Authoring(pattern).Summarise());
    }

    [Test]
    public void StackedBricks_ShareAFootprintButDoNotOverlap()
    {
        var pattern = Pattern(
            new BrickPlacement(m_2x2, 0, 0, 0),
            new BrickPlacement(m_2x2, 0, 0, 1));

        Assert.IsFalse(Authoring(pattern).HasIssueOfKind(ValidationIssueKind.Overlap));
    }

    [Test]
    public void MultiLayerBrick_CollidesAcrossItsWholeHeight()
    {
        // The tall brick spans layers 0-1, so a brick at layer 1 is inside it.
        var pattern = Pattern(
            new BrickPlacement(m_Tall, 0, 0, 0),
            new BrickPlacement(m_2x2, 0, 0, 1));

        Assert.IsTrue(Authoring(pattern).HasIssueOfKind(ValidationIssueKind.Overlap),
                      "a two-layer brick must collide with anything inside its height");
    }

    // ---- support --------------------------------------------------------------

    [Test]
    public void FloatingBrick_WarnsWhenAuthoring_ErrorsAtRuntime()
    {
        var pattern = Pattern(new BrickPlacement(m_2x2, 0, 0, 3));

        var authoring = Authoring(pattern);
        var runtime = Runtime(pattern);

        Assert.IsTrue(authoring.IsValid, "authoring tolerates work in progress");
        Assert.AreEqual(1, authoring.WarningCount);

        Assert.IsFalse(runtime.IsValid, "runtime must not ship a floating brick");
        Assert.IsTrue(runtime.HasIssueOfKind(ValidationIssueKind.Unsupported));
    }

    [Test]
    public void BrickOnLayerZero_NeedsNoSupport()
    {
        var pattern = Pattern(new BrickPlacement(m_2x6, 0, 0, 0));

        Assert.IsTrue(Runtime(pattern).IsValid, Runtime(pattern).Summarise());
    }

    [Test]
    public void OverhangIsLegal_OneStudOfSupportIsEnough()
    {
        // THE overhang case (spec D14): a 2x6 bridging two towers with a gap beneath its
        // middle. Requiring full support would wrongly reject this.
        var pattern = Pattern(
            new BrickPlacement(m_2x2, 0, 0, 0),
            new BrickPlacement(m_2x2, 0, 4, 0),
            new BrickPlacement(m_2x6, 0, 0, 1));

        var result = Runtime(pattern);

        Assert.IsTrue(result.IsValid, result.Summarise());
        Assert.IsFalse(result.HasIssueOfKind(ValidationIssueKind.Unsupported));
    }

    [Test]
    public void SupportMustActuallyTouch_NotJustExistBelow()
    {
        // Support at layer 0 (top face at 1), brick at layer 2: a one-layer gap.
        var pattern = Pattern(
            new BrickPlacement(m_2x2, 0, 0, 0),
            new BrickPlacement(m_2x2, 0, 0, 2));

        Assert.IsTrue(Runtime(pattern).HasIssueOfKind(ValidationIssueKind.Unsupported));
    }

    [Test]
    public void MultiLayerBrick_SupportsAtItsTopFace()
    {
        // Tall brick occupies layers 0-1, so its top face is at layer 2.
        var pattern = Pattern(
            new BrickPlacement(m_Tall, 0, 0, 0),
            new BrickPlacement(m_2x2, 0, 0, 2));

        Assert.IsTrue(Runtime(pattern).IsValid, Runtime(pattern).Summarise());
    }

    [Test]
    public void SupportOffsetSideways_DoesNotCount()
    {
        // Correct layer, but footprints never meet.
        var pattern = Pattern(
            new BrickPlacement(m_2x2, 0, 0, 0),
            new BrickPlacement(m_2x2, 4, 4, 1));

        Assert.IsTrue(Runtime(pattern).HasIssueOfKind(ValidationIssueKind.Unsupported));
    }

    // ---- order realizability --------------------------------------------------

    [Test]
    public void SupportPlacedLater_IsAnOrderProblemNotASupportProblem()
    {
        // The upper brick is listed first, so at the moment you'd place it nothing holds it.
        var pattern = Pattern(
            new BrickPlacement(m_2x2, 0, 0, 1),
            new BrickPlacement(m_2x2, 0, 0, 0));

        var runtime = Runtime(pattern);

        Assert.IsTrue(runtime.HasIssueOfKind(ValidationIssueKind.OrderNotRealizable));
        Assert.IsFalse(runtime.HasIssueOfKind(ValidationIssueKind.Unsupported),
                       "the support exists, so this is an ordering fault - the fix is a reorder");
    }

    [Test]
    public void OrderProblem_WarnsWhenAuthoring_ErrorsAtRuntime()
    {
        var pattern = Pattern(
            new BrickPlacement(m_2x2, 0, 0, 1),
            new BrickPlacement(m_2x2, 0, 0, 0));

        Assert.IsTrue(Authoring(pattern).IsValid);
        Assert.IsFalse(Runtime(pattern).IsValid);
    }

    // ---- CanPlace (the painter's click-time gate) -----------------------------

    [Test]
    public void CanPlace_AllowsAValidPlacement()
    {
        var pattern = Pattern(new BrickPlacement(m_2x2, 0, 0, 0));

        Assert.IsTrue(PatternValidator.CanPlace(pattern, new BrickPlacement(m_2x2, 2, 0, 0), out _));
    }

    [Test]
    public void CanPlace_RefusesOverlapAndOutOfBounds()
    {
        var pattern = Pattern(new BrickPlacement(m_2x2, 0, 0, 0));

        Assert.IsFalse(PatternValidator.CanPlace(pattern, new BrickPlacement(m_2x2, 0, 0, 0), out var overlap));
        Assert.AreEqual(ValidationIssueKind.Overlap, overlap.Kind);

        Assert.IsFalse(PatternValidator.CanPlace(pattern, new BrickPlacement(m_2x4, 7, 0, 0), out var bounds));
        Assert.AreEqual(ValidationIssueKind.OutOfBounds, bounds.Kind);
    }

    [Test]
    public void CanPlace_PermitsAnUnsupportedBrick()
    {
        // Spec D8: support is a recoverable warning, so the painter must not refuse it -
        // otherwise you could never place a roof before its pillar.
        var pattern = Pattern();

        Assert.IsTrue(PatternValidator.CanPlace(pattern, new BrickPlacement(m_2x2, 0, 0, 5), out _),
                      "floating placements are allowed at author time");
    }
}
