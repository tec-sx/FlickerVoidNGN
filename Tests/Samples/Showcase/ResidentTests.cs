using System.Numerics;
using Straylight.Extensions.Architect;
using Straylight.Extensions.Architect.Elevators;
using Straylight.Framework;
using Straylight.Framework.Entities;

namespace Straylight.Samples.Showcase.Tests;

public sealed class ResidentTests : IDisposable
{
    private readonly LevelTestsBuilder _builder = new LevelTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void TheHousesPeopleGoThroughAllItsStoreysByThemselvesAndTakeTheLift()
    {
        Game game = _builder.Build("House", false);
        LevelTestsBuilder.RunUntilSettled(game);
        BuildingTable buildings = game.Modules.Get<ArchitectExtension>().Buildings;
        string[] names = new string[] { "Anna", "Bela", "Cora" };
        Entity[] people = new Entity[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            people[i] = Find(game, names[i]);
        }

        bool[,] seen = new bool[names.Length, 3];
        int rides = 0;
        bool rode = false;
        for (int second = 0; second < 240; second++)
        {
            LevelTestsBuilder.Run(game, 60);
            bool riding = false;
            for (int i = 0; i < people.Length; i++)
            {
                Vector3 feet = game.Navigation.Movers.GetGround(people[i]);
                int storey;
                Entity house = buildings.FindInside(feet, Entity.None, -1, out storey);
                if (!house.IsNone)
                {
                    seen[i, storey] = true;
                }

                for (int e = 0; e < buildings.Elevators.Count; e++)
                {
                    riding |= buildings.Elevators[e].IsRiding(people[i]);
                }
            }

            if (riding && !rode)
            {
                rides++;
            }

            rode = riding;
        }

        for (int i = 0; i < names.Length; i++)
        {
            for (int storey = 0; storey < 3; storey++)
            {
                seen[i, storey].Should().BeTrue("{0} has a place on storey {1}", names[i], storey);
            }
        }

        rides.Should().BeGreaterThan(0);
        _builder.Told.Should().BeEmpty();
    }

    private static Entity Find(Game game, string name)
    {
        ReadOnlySpan<Entity> movers = game.Navigation.Movers.Entities;
        for (int i = 0; i < movers.Length; i++)
        {
            if (game.Names.GetName(movers[i]) == name)
            {
                return movers[i];
            }
        }

        return Entity.None;
    }
}
