using System;
using System.Numerics;

using AwesomeAssertions;

using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Services.Tests.Mathematics;

/// <summary>The one check of the Engine's doors: a number, a vector, a matrix or a row of numbers is finite or it is not.</summary>
public sealed class FiniteTests
{
    [Theory]
    [InlineData(0f, true)]
    [InlineData(-3.5f, true)]
    [InlineData(float.MaxValue, true)]
    [InlineData(float.Epsilon, true)]
    [InlineData(float.NaN, false)]
    [InlineData(float.PositiveInfinity, false)]
    [InlineData(float.NegativeInfinity, false)]
    public void TellsANumber(float value, bool finite)
    {
        Finite.Is(value).Should().Be(finite);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void TellsAVectorByEveryPart(float odd)
    {
        Finite.Is(new Vector2(1, 2)).Should().BeTrue();
        Finite.Is(new Vector2(odd, 2)).Should().BeFalse();
        Finite.Is(new Vector2(1, odd)).Should().BeFalse();
        Finite.Is(new Vector3(1, 2, 3)).Should().BeTrue();
        Finite.Is(new Vector3(odd, 2, 3)).Should().BeFalse();
        Finite.Is(new Vector3(1, odd, 3)).Should().BeFalse();
        Finite.Is(new Vector3(1, 2, odd)).Should().BeFalse();
        Finite.Is(new Vector4(1, 2, 3, 4)).Should().BeTrue();
        Finite.Is(new Vector4(odd, 2, 3, 4)).Should().BeFalse();
        Finite.Is(new Vector4(1, 2, 3, odd)).Should().BeFalse();
        Finite.Is(new Quaternion(0, 0, 0, 1)).Should().BeTrue();
        Finite.Is(new Quaternion(0, odd, 0, 1)).Should().BeFalse();
        Finite.Is(new Quaternion(0, 0, 0, odd)).Should().BeFalse();
    }

    [Fact]
    public void KeepsTheLargestNumbersFinite()
    {
        // Three of the largest numbers sum to infinity, which a check by their sum would refuse.
        Vector3 far = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        Matrix4x4 large = Matrix4x4.Identity;
        large.M11 = float.MaxValue;
        large.M22 = float.MaxValue;
        large.M44 = -float.MaxValue;
        float[] samples = new float[64];
        Array.Fill(samples, float.MaxValue);

        Finite.Is(far).Should().BeTrue();
        Finite.Is(large).Should().BeTrue();
        Finite.Is(samples).Should().BeTrue();
    }

    [Fact]
    public void TellsAMatrixByEveryCell()
    {
        Finite.Is(Matrix4x4.Identity).Should().BeTrue();
        for (int cell = 0; cell < 16; cell++)
        {
            Matrix4x4 matrix = Matrix4x4.CreateTranslation(1, 2, 3);
            matrix[cell / 4, cell % 4] = float.NaN;
            Finite.Is(matrix).Should().BeFalse("cell " + cell + " is not a number");
            matrix[cell / 4, cell % 4] = float.NegativeInfinity;
            Finite.Is(matrix).Should().BeFalse("cell " + cell + " is infinite");
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(33)]
    [InlineData(512)]
    public void TellsARowOfNumbersWhereverTheOddOneIs(int length)
    {
        float[] numbers = new float[length];
        for (int index = 0; index < length; index++)
        {
            numbers[index] = index - 3.5f;
        }

        Finite.Is(numbers).Should().BeTrue();
        for (int index = 0; index < length; index++)
        {
            float kept = numbers[index];
            numbers[index] = float.NaN;
            Finite.Is(numbers).Should().BeFalse("number " + index + " of " + length + " is not a number");
            numbers[index] = float.PositiveInfinity;
            Finite.Is(numbers).Should().BeFalse("number " + index + " of " + length + " is infinite");
            numbers[index] = kept;
        }
    }

    [Fact]
    public void TellsARowOfVectors()
    {
        Vector4[] joints = new Vector4[6];
        ReadOnlySpan<Vector4> whole = joints;
        Finite.Is(whole).Should().BeTrue();
        joints[5].Z = float.NaN;
        Finite.Is(whole).Should().BeFalse();
    }
}
