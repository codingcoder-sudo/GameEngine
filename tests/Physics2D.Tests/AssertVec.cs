using Physics2D.Math;
using Xunit;

namespace Physics2D.Tests;

/// <summary>Component-wise Vec2 comparison with a decimal-place tolerance.</summary>
public static class AssertVec
{
    public static void Equal(Vec2 expected, Vec2 actual, int precision = 4)
    {
        Assert.Equal(expected.X, actual.X, precision);
        Assert.Equal(expected.Y, actual.Y, precision);
    }
}