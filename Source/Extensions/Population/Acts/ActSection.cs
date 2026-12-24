using System;
using System.Numerics;
using Straylight.Extensions.Acts.Files;
using Straylight.Extensions.Acts.Placing;
using Straylight.Framework;
using Straylight.Framework.Animation.Timelines;
using Straylight.Framework.Entities;
using Straylight.Framework.Saves;

namespace Straylight.Extensions.Acts;

/// <summary>What a save keeps of the acts that take place: who is in each, where everybody stands and how far its part has played.</summary>
internal sealed class ActSection : SaveSection
{
    private readonly Game _game;
    private readonly ActTable _acts;
    private readonly ActLibrary _library;

    public ActSection(Game game, ActTable acts, ActLibrary library)
    {
        _game = game;
        _acts = acts;
        _library = library;
    }

    public override string Name
    {
        get
        {
            return "acts";
        }
    }

    public override int Version
    {
        get
        {
            return 1;
        }
    }

    public override void Write(SaveWriter writer)
    {
        int count = 0;
        ReadOnlySpan<ActRun> runs = _acts.Runs;
        for (int i = 0; i < runs.Length; i++)
        {
            if (runs[i].Id != 0)
            {
                count++;
            }
        }

        writer.Write(count);
        for (int i = 0; i < runs.Length; i++)
        {
            if (runs[i].Id != 0)
            {
                int block = writer.BeginBlock();
                Write(writer, runs[i]);
                writer.EndBlock(block);
            }
        }
    }

    public override void Read(ref SaveReader reader, int version)
    {
        _acts.Clear();
        int count = reader.ReadCount(1);
        for (int i = 0; i < count; i++)
        {
            SaveReader block = reader.ReadBlock();
            Read(ref block);
        }
    }

    public override void Reset()
    {
        _acts.Clear();
    }

    private void Write(SaveWriter writer, ActRun run)
    {
        writer.Write(run.File.Path);
        writer.Write(run.Version.Name);
        writer.Write((int)run.State);
        writer.Write(run.IsEnding);
        writer.Write(run.IsUsed);
        writer.Write(run.Waited);
        float time = 0;
        TimelinePlay? play = _game.Animation.Timelines.Find(run.Cast[0]);
        if (play is not null && ReferenceEquals(play.Timeline, run.Playing))
        {
            time = play.Time;
        }

        writer.Write(time);
        Write(writer, run.Layout.Spot);
        writer.Write(run.Layout.Yaw);
        writer.Write(run.Layout.Turned);
        writer.Write(run.File.Roles.Length);
        for (int role = 0; role < run.File.Roles.Length; role++)
        {
            EntityId who = EntityId.None;
            if (!run.Cast[role].IsNone)
            {
                who = _game.Names.GetId(run.Cast[role]);
            }

            writer.Write(run.File.Roles[role].Name);
            writer.Write(who);
            writer.Write((int)run.Parts[role]);
            Write(writer, run.Layout.GetOffset(role));
            writer.Write(run.Layout.GetFacing(role) - run.Layout.Yaw);
        }

        writer.Write(run.Version.Meets.Length);
        for (int meet = 0; meet < run.Version.Meets.Length; meet++)
        {
            Write(writer, run.Layout.GetMeet(meet));
        }
    }

    private void Read(ref SaveReader reader)
    {
        string path = reader.ReadText();
        string name = reader.ReadText();
        ActFile? file = _library.Find(path);
        ActRun? run = _acts.FindFree();
        if (file is null || run is null || file.FindVersion(name) < 0)
        {
            return;
        }

        run.File = file;
        run.Version = file.Versions[file.FindVersion(name)];
        run.State = (ActStateType)Math.Clamp(reader.ReadInt(), (int)ActStateType.Approach, (int)ActStateType.Leave);
        run.IsEnding = reader.ReadBool();
        run.IsUsed = reader.ReadBool();
        run.Waited = reader.ReadNumber();
        float time = reader.ReadNumber();
        run.Layout.Spot = ReadVector(ref reader);
        run.Layout.Yaw = reader.ReadNumber();
        run.Layout.Turned = reader.ReadNumber();
        Array.Clear(run.Cast);
        Array.Clear(run.Parts);
        int roles = reader.ReadCount(1);
        for (int i = 0; i < roles; i++)
        {
            int role = file.FindRole(reader.ReadText());
            Entity who = _game.Names.Find(reader.ReadId());
            ActPartType part = (ActPartType)reader.ReadInt();
            Vector3 offset = ReadVector(ref reader);
            float facing = reader.ReadNumber();
            if (role >= 0)
            {
                run.Cast[role] = who;
                run.Parts[role] = part;
                run.Layout.SetMark(role, offset, facing);
            }
        }

        int meets = reader.ReadCount(1);
        for (int meet = 0; meet < meets && meet < ActLayout.MostMeets; meet++)
        {
            run.Layout.SetMeetAt(meet, ReadVector(ref reader));
        }

        bool isWhole = run.State != ActStateType.Hold || run.Version.Hold is not null;
        isWhole &= run.State != ActStateType.Leave || run.Version.Leave is not null;
        for (int role = 0; role < file.People; role++)
        {
            isWhole &= !run.Cast[role].IsNone || file.Roles[role].IsOptional || file.Roles[role].Leave != ActLeaveType.Stop;
        }

        if (isWhole)
        {
            _acts.Resume(run, time);
        }
    }

    private static void Write(SaveWriter writer, Vector3 value)
    {
        writer.Write(value.X);
        writer.Write(value.Y);
        writer.Write(value.Z);
    }

    private static Vector3 ReadVector(ref SaveReader reader)
    {
        float x = reader.ReadNumber();
        float y = reader.ReadNumber();
        float z = reader.ReadNumber();
        return new Vector3(x, y, z);
    }
}
