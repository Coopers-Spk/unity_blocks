using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class PatternStatusGateTests
{
    BrickDefinition m_2x2;
    readonly List<Object> m_Created = new List<Object>();

    [SetUp]
    public void SetUp() => m_2x2 = Track(BrickDefinition.Create(2, 2));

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

    [Test]
    public void Promote_SucceedsOnARuntimeValidPattern()
    {
        var pattern = Pattern(
            new BrickPlacement(m_2x2, 0, 0, 0),
            new BrickPlacement(m_2x2, 0, 0, 1));

        Assert.IsTrue(PatternStatusGate.TryPromoteToReady(pattern, out var result), result.Summarise());
        Assert.AreEqual(PatternStatus.Ready, pattern.Status);
    }

    [Test]
    public void Promote_IsRefusedWhenABrickFloats()
    {
        var pattern = Pattern(new BrickPlacement(m_2x2, 0, 0, 4));

        Assert.IsFalse(PatternStatusGate.TryPromoteToReady(pattern, out var result));
        Assert.AreEqual(PatternStatus.Draft, pattern.Status, "status must be left untouched");
        Assert.IsTrue(result.HasIssueOfKind(ValidationIssueKind.Unsupported));
    }

    [Test]
    public void Promote_IsRefusedOnBadOrderEvenThoughAuthoringWouldAllowIt()
    {
        var pattern = Pattern(
            new BrickPlacement(m_2x2, 0, 0, 1),
            new BrickPlacement(m_2x2, 0, 0, 0));

        Assert.IsTrue(PatternValidator.Validate(pattern, ValidationLevel.Authoring).IsValid);
        Assert.IsFalse(PatternStatusGate.TryPromoteToReady(pattern, out _));
    }

    [Test]
    public void InvalidatingEdit_DemotesAReadyPattern()
    {
        var pattern = Pattern(
            new BrickPlacement(m_2x2, 0, 0, 0),
            new BrickPlacement(m_2x2, 0, 0, 1));

        Assert.IsTrue(PatternStatusGate.TryPromoteToReady(pattern, out _));

        // Remove the supporting brick, leaving the upper one floating.
        pattern.SetSteps(new[] { new BrickPlacement(m_2x2, 0, 0, 1) });

        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("demoted to Draft"));

        Assert.IsTrue(PatternStatusGate.DemoteIfInvalid(pattern, out _));
        Assert.AreEqual(PatternStatus.Draft, pattern.Status, "the Ready flag must not be able to lie");
    }

    [Test]
    public void ValidEdit_LeavesAReadyPatternAlone()
    {
        var pattern = Pattern(new BrickPlacement(m_2x2, 0, 0, 0));

        Assert.IsTrue(PatternStatusGate.TryPromoteToReady(pattern, out _));

        pattern.SetSteps(new[]
        {
            new BrickPlacement(m_2x2, 0, 0, 0),
            new BrickPlacement(m_2x2, 2, 0, 0)
        });

        Assert.IsFalse(PatternStatusGate.DemoteIfInvalid(pattern, out _));
        Assert.AreEqual(PatternStatus.Ready, pattern.Status);
    }

    [Test]
    public void DraftPattern_IsNeverDemoted()
    {
        var pattern = Pattern(new BrickPlacement(m_2x2, 0, 0, 4)); // floating, but a draft

        Assert.IsFalse(PatternStatusGate.DemoteIfInvalid(pattern, out _),
                       "Draft is already the permissive state; there is nothing to demote to");
        Assert.AreEqual(PatternStatus.Draft, pattern.Status);
    }

    [Test]
    public void LevelFor_MatchesTheProjectWideTestRule()
    {
        Assert.AreEqual(ValidationLevel.Runtime, PatternStatusGate.LevelFor(PatternStatus.Ready));
        Assert.AreEqual(ValidationLevel.Authoring, PatternStatusGate.LevelFor(PatternStatus.Draft));
    }
}
