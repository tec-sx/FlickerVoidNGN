using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;
using Straylight.Framework.Presentation.Direction.Moods;

namespace Straylight.Framework.Presentation.Direction.Tests.Moods;

public sealed class MoodValuesTests
{
    [Fact]
    public void EveryFieldOfTheEnginesMoodHasAValueOfItsNameStartingSmall()
    {
        FieldInfo[] fields = typeof(LightingMood).GetFields(BindingFlags.Public | BindingFlags.Instance);
        List<string> missing = new List<string>();
        for (int i = 0; i < fields.Length; i++)
        {
            string name = char.ToLowerInvariant(fields[i].Name[0]) + fields[i].Name.Substring(1);
            if (MoodValues.Find(name) < 0)
            {
                missing.Add(name);
            }
        }

        missing.Should().BeEmpty();
        MoodValues.Count.Should().Be(fields.Length);
    }

    [Fact]
    public void EachValueIsWrittenIntoTheFieldOfItsNameAndNoOther()
    {
        for (int value = 0; value < MoodValues.Count; value++)
        {
            int width = MoodValues.GetWidth(value);
            if (width == 0)
            {
                continue;
            }

            MoodSample sample = MoodSample.CreateDefaults();
            LightingMood before = new LightingMood();
            MoodValues.Write(sample, before);
            if (width == 1)
            {
                sample.SetNumber(value, 123.5f);
            }
            else
            {
                sample.SetVector(value, new Vector3(0.25f, 0.5f, 0.75f));
            }

            LightingMood after = new LightingMood();
            MoodValues.Write(sample, after);
            string name = MoodValues.GetName(value);
            FieldInfo field = typeof(LightingMood).GetField(char.ToUpperInvariant(name[0]) + name.Substring(1))!;
            List<string> changed = Changed(before, after);
            changed.Should().Equal(new string[] { field.Name }, "the value " + name + " is written into its field alone");
            if (width == 1)
            {
                ((float)field.GetValue(after)!).Should().Be(123.5f);
            }
            else
            {
                ((Vector3)field.GetValue(after)!).Should().Be(new Vector3(0.25f, 0.5f, 0.75f));
            }
        }
    }

    [Fact]
    public void TheEnginesDefaultsReadAndWrittenBackAreTheSame()
    {
        MoodSample sample = MoodSample.CreateDefaults();
        LightingMood written = new LightingMood();
        written.Ambient = 99;

        MoodValues.Write(sample, written);

        Changed(new LightingMood(), written).Should().BeEmpty();
    }

    [Fact]
    public void ValuesTheLensOwnsAreTheFinishOfThePicture()
    {
        MoodValues.GetOwner(MoodValues.Find("bloom")).Should().Be(MoodOwnerType.Lens);
        MoodValues.GetOwner(MoodValues.Find("tonemapper")).Should().Be(MoodOwnerType.Lens);
        MoodValues.GetOwner(MoodValues.Find("depthNearAmount")).Should().Be(MoodOwnerType.Lens);
        MoodValues.GetOwner(MoodValues.Find("canvasTint")).Should().Be(MoodOwnerType.Lens);
        MoodValues.GetOwner(MoodValues.Find("exposure")).Should().Be(MoodOwnerType.World);
        MoodValues.GetOwner(MoodValues.Find("sunColor")).Should().Be(MoodOwnerType.World);
        MoodValues.GetKind(MoodValues.Find("fogWind")).Should().Be(MoodValueKindType.Direction);
        MoodValues.Find("noSuchValue").Should().Be(-1);
    }

    private static List<string> Changed(LightingMood before, LightingMood after)
    {
        List<string> changed = new List<string>();
        FieldInfo[] fields = typeof(LightingMood).GetFields(BindingFlags.Public | BindingFlags.Instance);
        for (int i = 0; i < fields.Length; i++)
        {
            object? a = fields[i].GetValue(before);
            object? b = fields[i].GetValue(after);
            if (!Equals(a, b))
            {
                changed.Add(fields[i].Name);
            }
        }

        return changed;
    }
}
