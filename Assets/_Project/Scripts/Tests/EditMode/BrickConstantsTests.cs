using System;
using NUnit.Framework;

public class BrickConstantsTests
{
    const float Tol = 1e-6f;

    [Test]
    public void BodyMetres_TwoStuds_MatchesTheQuotedDuploFigure()
    {
        // The one measurement quoted in CLAUDE.md: a 2x2 Duplo footprint is 31.8 mm.
        // If this fails, the pitch/clearance model is wrong at its root.
        Assert.That(BrickConstants.BodyMetres(2), Is.EqualTo(0.0318f).Within(Tol));
    }

    [TestCase(1, 0.0158f)]
    [TestCase(2, 0.0318f)]
    [TestCase(4, 0.0638f)]
    [TestCase(6, 0.0958f)]
    public void BodyMetres_KnownEdgeLengths(int studs, float expected)
    {
        Assert.That(BrickConstants.BodyMetres(studs), Is.EqualTo(expected).Within(Tol));
    }

    [Test]
    public void BodyMetres_ClearanceIsSubtractive_NotProportional()
    {
        // A 4-stud edge is NOT two 2-stud edges laid end to end: clearance is charged
        // once per part, not once per pair of studs. 63.8 mm vs 63.6 mm.
        var fourStuds = BrickConstants.BodyMetres(4);
        var twoTwoStuds = 2f * BrickConstants.BodyMetres(2);

        Assert.That(fourStuds, Is.Not.EqualTo(twoTwoStuds).Within(Tol));
        Assert.That(fourStuds - twoTwoStuds,
                    Is.EqualTo(BrickConstants.ClearanceMetres).Within(Tol),
                    "the difference should be exactly one clearance");
    }

    [Test]
    public void BodyMetres_IsAlwaysShorterThanNominalPitch()
    {
        for (var studs = 1; studs <= 8; studs++)
        {
            var nominal = studs * BrickConstants.StudPitchMetres;
            Assert.That(BrickConstants.BodyMetres(studs), Is.LessThan(nominal),
                        $"a {studs}-stud body must fit inside its nominal footprint");
        }
    }

    [Test]
    public void BodyHeightMetres_HasNoClearance()
    {
        // Bricks stack flush: studs seat inside the tubes of the brick above, so the
        // vertical axis carries no relief, unlike X and Z.
        Assert.That(BrickConstants.BodyHeightMetres(1),
                    Is.EqualTo(BrickConstants.LayerPitchMetres).Within(Tol));
        Assert.That(BrickConstants.BodyHeightMetres(3),
                    Is.EqualTo(3f * BrickConstants.LayerPitchMetres).Within(Tol));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void BodyMetres_RejectsNonPositiveEdges(int studs)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BrickConstants.BodyMetres(studs));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void BodyHeightMetres_RejectsNonPositiveHeights(int layers)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BrickConstants.BodyHeightMetres(layers));
    }
}
