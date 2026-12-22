using System;
using System.Numerics;
using System.Reflection;
using Straylight.Engine.Managers.Graphics.Rendering.Lens;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;
using Straylight.Engine.Managers.Graphics.Rendering.Post;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering.Lights;

/// <summary>
/// A mood is whole while every one of its numbers is finite, and copies every one of its fields: both are asked of each field by
/// reflection, so a field added later without its line in <see cref="LightingMood.IsWhole"/> or <see cref="LightingMood.CopyFrom"/> fails here.
/// </summary>
public sealed class LightingMoodTests
{
    [Fact]
    public void TheDefaultMoodIsWhole()
    {
        LightingMood mood = new LightingMood();

        mood.IsWhole().Should().BeTrue();
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void AnyNumberThatIsNotFiniteMakesItNotWhole(float odd)
    {
        FieldInfo[] fields = typeof(LightingMood).GetFields(BindingFlags.Public | BindingFlags.Instance);
        int numbers = 0;
        foreach (FieldInfo field in fields)
        {
            LightingMood mood = new LightingMood();
            if (field.FieldType == typeof(float))
            {
                field.SetValue(mood, odd);
            }
            else if (field.FieldType == typeof(Vector3))
            {
                field.SetValue(mood, new Vector3(1, odd, 1));
            }
            else
            {
                continue;
            }

            numbers++;
            mood.IsWhole().Should().BeFalse(field.Name + " is not finite");
        }

        numbers.Should().BeGreaterThan(70, "the mood's numbers are fields");
    }

    [Fact]
    public void ASunOrAMoonWithoutADirectionMakesItNotWhole()
    {
        LightingMood noSun = new LightingMood();
        noSun.SunDirection = Vector3.Zero;
        LightingMood noMoon = new LightingMood();
        noMoon.MoonDirection = Vector3.Zero;
        LightingMood calm = new LightingMood();
        calm.FogWind = Vector3.Zero;

        noSun.IsWhole().Should().BeFalse();
        noMoon.IsWhole().Should().BeFalse();
        calm.IsWhole().Should().BeTrue("fog may stand in no wind");
    }

    [Fact]
    public void CopiesEveryField()
    {
        FieldInfo[] fields = typeof(LightingMood).GetFields(BindingFlags.Public | BindingFlags.Instance);
        LightingMood source = new LightingMood();
        int seed = 1;
        foreach (FieldInfo field in fields)
        {
            seed++;
            if (field.FieldType == typeof(float))
            {
                field.SetValue(source, seed * 0.37f);
            }
            else if (field.FieldType == typeof(Vector3))
            {
                field.SetValue(source, new Vector3(seed, seed * 2, seed * 3));
            }
            else if (field.FieldType == typeof(TextureHandle))
            {
                TextureHandle texture = (TextureHandle)field.GetValue(source)!;
                field.SetValue(source, texture);
            }
            else if (field.FieldType == typeof(LensFlare))
            {
                field.SetValue(source, new LensFlare());
            }
            else if (field.FieldType == typeof(Tonemapper))
            {
                field.SetValue(source, Tonemapper.None);
            }
            else
            {
                throw new InvalidOperationException("The test knows no value for " + field.Name + ".");
            }
        }

        LightingMood copy = new LightingMood();
        copy.CopyFrom(source);

        foreach (FieldInfo field in fields)
        {
            object? copied = field.GetValue(copy);
            object? given = field.GetValue(source);
            copied.Should().Be(given, field.Name + " is copied");
        }
    }
}
