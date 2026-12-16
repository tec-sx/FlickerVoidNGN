using System.Numerics;

using Straylight.Editor.Assets.Characters.Prototypes;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Editor.Assets.Tests.Characters.Prototypes;

/// <summary>Builds prototype bodies from the body extensions' skeletons as they are copied beside the tests, and measures their poses.</summary>
internal sealed class PrototypeTestsBuilder
{
    private readonly CharacterPrototype _settings = new();

    public PrototypeTestsBuilder Humanoid(PrototypeGender gender = PrototypeGender.Male, float height = 1.8f, float weight = 75)
    {
        _settings.Kind = PrototypeKind.Humanoid;
        _settings.Gender = gender;
        _settings.Height = height;
        _settings.Weight = weight;
        return this;
    }

    public PrototypeTestsBuilder Quadruped(float size = 1, float height = 0.6f, bool tail = true, int segments = 6)
    {
        _settings.Kind = PrototypeKind.Quadruped;
        _settings.Size = size;
        _settings.Height = height;
        _settings.Tail = tail;
        _settings.TailSegments = segments;
        return this;
    }

    public PrototypeTestsBuilder Volant(float size = 1, float wingSpan = 2, int legs = 2)
    {
        _settings.Kind = PrototypeKind.Volant;
        _settings.Size = size;
        _settings.WingSpan = wingSpan;
        _settings.Legs = legs;
        return this;
    }

    public PrototypeBody Build()
    {
        string skeleton = PrototypeCharacter.GetSkeleton(_settings.Kind);
        string path = Path.Combine(AppContext.BaseDirectory, "Content", skeleton);
        using FileStream stream = File.OpenRead(path);
        SkeletonFile file = SkeletonFile.Read(stream, skeleton);
        return PrototypeBody.Build(_settings, file);
    }

    /// <summary>The joint's place in the model in a frame of a take.</summary>
    public static Vector3 GetModelPosition(PrototypeBody body, JointTransform[] frame, int joint)
    {
        JointTransform model = frame[joint];
        for (int parent = body.Parents[joint]; parent >= 0; parent = body.Parents[parent])
        {
            model = JointTransform.Combine(frame[parent], model);
        }

        return model.Translation;
    }
}
