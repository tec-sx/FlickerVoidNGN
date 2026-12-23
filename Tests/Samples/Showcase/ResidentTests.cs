using System.Numerics;
using Straylight.Extensions.Architect;
using Straylight.Extensions.Architect.Elevators;
using Straylight.Extensions.Props;
using Straylight.Extensions.Props.Seats;
using Straylight.Framework;
using Straylight.Framework.Animation.Animators;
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

    [Theory]
    [InlineData("Tavern", 6)]
    [InlineData("House", 5)]
    public void WhoSitsHasTheirHipsOnTheSeatAndTheirFeetOnTheGroundWhateverTheirSize(string level, int count)
    {
        Game game = _builder.Build(level, false);
        LevelTestsBuilder.Run(game, 90);
        PropSeats seats = game.Modules.Get<PropsExtension>().Props.Seats;
        AnimatorTable animators = game.Animation.Animators;

        seats.Sitters.Length.Should().Be(count);
        foreach (Entity who in seats.Sitters)
        {
            string name = game.Names.GetName(who);
            float size = game.Transforms.GetLocal(who).Scale.Y;
            Entity prop;
            int seat;
            seats.TryFindSeatOf(who, out prop, out seat);
            Vector3 place;
            Quaternion turn;
            game.Modules.Get<PropsExtension>().Props.GetPlace(prop, seat, out place, out turn);
            Vector3 hip;
            Vector3 foot;
            Vector3 hand;
            animators.TryGetJoint(who, "thigh_l", out hip, out _).Should().BeTrue();
            animators.TryGetJoint(who, "foot_l", out foot, out _);
            animators.TryGetJoint(who, "hand_l", out hand, out _);
            float over = hip.Y - place.Y;
            over.Should().BeInRange(0.05f * size, 0.13f * size, "{0} sits on the seat", name);
            Vector3 back = Vector3.Transform(hip - place, Quaternion.Conjugate(turn));
            back.Z.Should().BeApproximately(0.13f * size, 0.03f, "{0} leans on the back of it", name);
            float floor = game.Transforms.GetWorldPosition(prop).Y;
            float ankle = foot.Y - floor;
            ankle.Should().BeGreaterThan(0.05f * size, "{0} has no foot in the floor", name);
            if (size > 0.9f)
            {
                ankle.Should().BeLessThan(0.1f * size, "{0} has the feet on the floor", name);
            }

            (hand.Y - hip.Y).Should().BeInRange(0, 0.3f, "{0} has the hands on the knees", name);
        }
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
