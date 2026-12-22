using System.Text.Json;
using Straylight.Framework;
using Straylight.Framework.Events;
using Straylight.Framework.Flow;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Dialogue;

/// <summary>
/// The dialogue kit, a module a game lists: the data <c>speaker</c> (<c>.slspeaker</c> files); the scene kind <c>dialogue</c>; the
/// flow nodes <c>line</c> and <c>choice</c> a conversation's graph is made of; the effect <c>talk</c> and the condition
/// <c>inConversation</c>; and the event list of <see cref="DialogueEvent"/>. The interface shows the conversation from
/// <see cref="Conversations"/>; this kit draws nothing.
/// </summary>
public sealed class DialogueKit : GameModule
{
    public const string SpeakerExtension = ".slspeaker";
    public const string DialogueContext = "Input.Context.Dialogue";
    public const string AcceptAction = "Input.Accept";
    public const string BackAction = "Input.Back";

    public static readonly string[] ChooseActions = new string[] { "Input.Choice.1", "Input.Choice.2", "Input.Choice.3" };

    private DialogueJson? _json;
    private Conversations? _conversations;
    private DialogueSystem? _system;

    public override string Name
    {
        get
        {
            return "Dialogue";
        }
    }

    public Conversations Conversations
    {
        get
        {
            return _conversations!;
        }
    }

    public override void Load(Game game)
    {
        _json = new DialogueJson(game.Rules.CreateJsonOptions());
        game.Definitions.RegisterKind("speaker", _json.SpeakerDefinition, SpeakerExtension);
        game.Tags.Declare("Speaker");
        game.Tags.Declare(DialogueContext);
        game.Tags.Declare(AcceptAction);
        game.Tags.Declare(BackAction);
        for (int i = 0; i < ChooseActions.Length; i++)
        {
            game.Tags.Declare(ChooseActions[i]);
        }

        DialogueKind kind = new DialogueKind(game.Definitions, game.Tags, game.Flow);
        game.Components.Register(kind);
        EventList<DialogueEvent> events = game.Events.Declare<DialogueEvent>(this);
        _conversations = new Conversations(game, kind, events);
        game.Flow.Nodes.Register("line", ReadLine);
        game.Flow.Nodes.Register("choice", ReadChoice, ChoiceNode.Outputs);
        game.Flow.Nodes.SetStart("line", "{ \"text\": { \"key\": \"\", \"text\": \"\" }, \"seconds\": 0 }");
        game.Flow.Nodes.SetStart("choice", "{ \"options\": [ { \"text\": { \"key\": \"\", \"text\": \"\" }, \"conditions\": [], \"effects\": [] } ] }");
        game.Rules.RegisterEffect("talk", ReadTalk);
        game.Rules.RegisterCondition("inConversation", ReadInConversation);
        _system = new DialogueSystem(_conversations, game.Input, game.Tags);
        game.Frame.Add(FramePhaseType.Logic, _system, DialogueSystem.Order);
    }

    public override void Unload(Game game)
    {
        if (_system is not null)
        {
            game.Frame.Remove(_system);
        }
    }

    private FlowNode ReadLine(JsonElement data)
    {
        LineNode? node = data.Deserialize(_json!.LineNode);
        if (node is null)
        {
            throw new JsonException("A line node holds nothing.");
        }

        node.Conversations = _conversations;
        return node;
    }

    private FlowNode ReadChoice(JsonElement data)
    {
        ChoiceNode? node = data.Deserialize(_json!.ChoiceNode);
        if (node is null)
        {
            throw new JsonException("A choice node holds nothing.");
        }

        node.Conversations = _conversations;
        return node;
    }

    private Effect ReadTalk(JsonElement data)
    {
        return new TalkEffect(_conversations!);
    }

    private Condition ReadInConversation(JsonElement data)
    {
        InConversationCondition condition = new InConversationCondition(_conversations!);
        JsonElement value;
        if (data.TryGetProperty("withTarget"u8, out value) && value.ValueKind == JsonValueKind.True)
        {
            condition.WithTarget = true;
        }

        return condition;
    }
}
