using System.Collections;
using System.Numerics;
using Straylight.Framework.Elements.Input;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Samples;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Tests;

/// <summary>A view kept up to date through many changes is the same as one made new, whatever changed and in whatever order.</summary>
public sealed class ViewSweepTests
{
    private const string Page = """
        <Row class="page" class.lit="{IsLit}">
          <Scroll>
            <Column>
              <Text class="title" text="{Title}" visible="{Title}"/>
              <Each in="{Groups}">
                <Column class="group" class.open="{IsOpen}" enabled="{IsLit}">
                  <Text text="{^Title}: {Name}"/>
                  <Row class="cells" visible="{IsOpen}"><Each in="{Cells}"><Button class="cell" checked="{Name == Ale}" width="{Share}"><Text text="{Name}"/></Button></Each></Row>
                  <Show model="{Card}" view="Card.slview"/>
                </Column>
              </Each>
            </Column>
          </Scroll>
          <Pages in="{Groups}" shown="{Shown}"><Grid class="table"><Each in="{Cells}"><Text text="{Name}" color="{Color}"/><Box class="bar" width="{Share}"/></Each></Grid></Pages>
          <Show model="{Card}" view="Card.slview"/>
        </Row>
        """;

    private const string Card = """<Box class="card" opacity="{Share}"><Text text="{Name}"/><Slider value="{Share}"><Box part="fill"/><Box part="thumb"/></Slider></Box>""";

    private const string Style = """
        .page { gap: 10; }
        .page.lit Text { color: #FFFFFF; transition: 0.2s; }
        .page.lit .cell:checked { fill: #FF000080; glow: 0 2 6 #00FF00; }
        .group { padding: 4; line: 1 #FFFFFF40; transition: 0.1s; }
        .group.open { padding: 8 12; }
        .group.open .cell Text, .title { font-size: 30; }
        .group:disabled { opacity: 0.5; }
        .cells { layout: wrap; gap: 3; }
        .cell { padding: 2; clip: true; }
        .table { columns: fit fill; width: 200; }
        .bar { height: 4; fill: linear(90, #000000, #FFFFFF); min-width: 3; }
        .card { fill: #FFFFFF20; corners: round 4; margin: 5; }
        """;

    private const string Sample = """
        {
          "Title": "The Inn", "IsLit": true, "Shown": "Groups[0]",
          "Groups": [
            { "Name": "Bar", "IsOpen": true, "Cells": [ { "Name": "Ale", "Share": 0.4, "Color": "#ff8000" }, { "Name": "Bread", "Share": 0.7, "Color": "#80ff00" }, { "Name": "Salt", "Share": 0.1, "Color": "#0080ff" } ] },
            { "Name": "Cellar", "IsOpen": false, "Cells": [ { "Name": "Wine", "Share": 0.9, "Color": "#800080" } ] },
            { "Name": "Loft", "IsOpen": true, "Cells": [] },
          ],
        }
        """;

    private static readonly string[] Names = ["", "Ale", "A name that goes on for so long that it has to break", "Two\nlines"];

    private readonly ViewScreenTestsBuilder _builder = new ViewScreenTestsBuilder();

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void AViewKeptUpToDateIsTheSameAsOneMadeNew(int seed)
    {
        Random random = new Random(seed);
        SampleModel model = Build();
        List<SampleModel> all = Reach(model);
        List<string> changes = [];
        for (int turn = 0; turn < 60; turn++)
        {
            for (int change = random.Next(1, 5); change > 0; change--)
            {
                changes.Add(Change(random, all[random.Next(all.Count)], all));
                _builder.Update(random.Next(3) * 0.05f);
            }

            ViewScreen fresh = new ViewScreen(_builder.Library);
            fresh.Resize(new Vector2(1000, 500), 1);
            fresh.Show("Page.slview", model, 0);
            Settle(fresh);
            Settle(_builder.Screen);

            Describe(_builder.Screen.List).Should().Equal(Describe(fresh.List), "of " + string.Join(", ", changes.TakeLast(6)));
        }

        _builder.Library.Problems.Messages.Should().BeEmpty();
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public void AViewThatWasPlayedWithIsTheSameLaidOutAnew(int seed)
    {
        Random random = new Random(seed);
        SampleModel model = Build();
        List<SampleModel> all = Reach(model);
        ViewScreen screen = _builder.Screen;
        for (int turn = 0; turn < 60; turn++)
        {
            Change(random, all[random.Next(all.Count)], all);
            screen.MovePointer(new Vector2(random.Next(1000), random.Next(500)));
            screen.TurnWheel(random.Next(-2, 3));
            screen.PressPointer();
            screen.Update(0.03f);
            screen.MovePointer(new Vector2(random.Next(1000), random.Next(500)));
            screen.ReleasePointer();
            screen.Step((FocusDirectionType)random.Next(4));
            screen.Accept();
            Settle(screen);
            string[] kept = Describe(screen.List);

            screen.Resize(new Vector2(700, 300), 1.5f);
            screen.Refresh();
            screen.Update(0);
            screen.Resize(new Vector2(1000, 500), 1);
            screen.Refresh();
            Settle(screen);

            Describe(screen.List).Should().Equal(kept);
        }
    }

    private SampleModel Build()
    {
        _builder.With("Card.slview", Card).With("Page.slsample", Sample).WithStyle(Style).Build(Page);
        SampleModel model = new SampleReader(_builder.Library).Read("Page.slview")!;
        _builder.Library.Problems.Messages.Should().BeEmpty();
        _builder.Screen.Close(_builder.View);
        _builder.Show(model);
        return model;
    }

    private static void Settle(ViewScreen screen)
    {
        for (int i = 0; i < 20; i++)
        {
            screen.Update(0.5f);
        }
    }

    private static List<SampleModel> Reach(SampleModel root)
    {
        List<SampleModel> all = [root];
        for (int i = 0; i < all.Count; i++)
        {
            foreach (ViewValue value in all[i].Values)
            {
                foreach (SampleModel found in (value.Object as IEnumerable)?.OfType<SampleModel>() ?? [])
                {
                    if (!all.Contains(found))
                    {
                        all.Add(found);
                    }
                }
            }
        }

        return all;
    }

    private static string Change(Random random, SampleModel model, List<SampleModel> all)
    {
        int property = random.Next(model.Values.Length);
        string name = model.ModelType.Properties[property].Name;
        ViewValue value = default;
        switch (name)
        {
            case "IsLit" or "IsOpen":
                value.Set(!model.Get(property).IsGiven);
                break;
            case "Share":
                value.Set(random.Next(6) * 0.25);
                break;
            case "Title" or "Name":
                value.Set(Names[random.Next(Names.Length)]);
                break;
            case "Color":
                value.Set(new PaintColor((byte)random.Next(256), 0, 0, 255));
                break;
            case "Card" or "Shown":
                value.Set(random.Next(4) == 0 ? null : all[random.Next(all.Count)]);
                break;
            case "Cells":
                value.SetList(all.Skip(1).Where(_ => random.Next(3) == 0).OrderBy(_ => random.Next()).ToList<ViewModel>());
                break;
            default:
                value.SetList(all.Skip(1).Take(3).Where(_ => random.Next(3) != 0).OrderBy(_ => random.Next()).ToList<ViewModel>());
                break;
        }

        model.Set(property, value);
        return name;
    }

    // Each shape with what its group, its fill and its clips say, wherever in their tables those lie.
    private static string[] Describe(PaintList list)
    {
        string[] lines = new string[list.ShapeCount];
        for (int i = 0; i < lines.Length; i++)
        {
            ShapeRecord shape = list.Shapes[i];
            GroupRecord group = list.Groups[(int)(shape.Kind >> ShapeRecord.GroupShift)];
            string fill = shape.Fill.ToString("x");
            if ((shape.Kind & ShapeRecord.EntryBit) != 0)
            {
                FillRecord entry = list.Fills[(int)shape.Fill];
                fill = $"{entry.Way:0.0} {entry.Color0:x} {entry.Color1:x} {entry.Stops:0.0}";
            }

            string clips = "";
            for (uint clip = group.Clip & ((1 << GroupRecord.WarpShift) - 1); clip != 0; clip = list.Clips[(int)clip - 1].Next)
            {
                ClipRecord record = list.Clips[(int)clip - 1];
                clips += $" in {record.ToBox.Translation:0.0} {record.Half:0.0} {record.Corners:x}";
            }

            lines[i] = $"{shape.Place:0.0} {shape.Kind & 0xffff} {fill} {shape.Line:x} {shape.Outline} {shape.Corners:x} {shape.LineWidths:x} at {group.Place.Translation:0.0} {group.Opacity:0.00}{clips}";
        }

        return lines;
    }
}
