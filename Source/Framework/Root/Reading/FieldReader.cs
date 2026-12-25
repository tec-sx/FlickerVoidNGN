using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Scenes;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Reading;

/// <summary>
/// Reads the fields of one scene row or one part of a file, each with its default when left out, and tells a field of the wrong
/// kind, a number that is not finite and one outside its range, naming where it was: the scene, the entity and the kind, the file, or the rule.
/// </summary>
public readonly ref struct FieldReader
{
    /// <summary>The largest number a field holds, either way, so what is made from a few of them is a number still.</summary>
    public const float MostNumber = 1e9f;

    private static readonly string[] CompareNames = new string[] { "equal", "notEqual", "less", "lessOrEqual", "greater", "greaterOrEqual" };
    private static readonly string[] SubjectNames = new string[] { "target", "instigator" };

    private const int ThrowsRow = -2;

    /// <summary>The object read; a value that is not an object reads as every field left out.</summary>
    public readonly JsonElement Data;

    private readonly ComponentKind? _kind;
    private readonly SceneContext? _context;
    private readonly int _row;
    private readonly List<string>? _problems;
    private readonly AskedFields? _fields;
    private readonly string _where;

    private FieldReader(JsonElement data, ComponentKind? kind, SceneContext? context, int row, List<string>? problems, AskedFields? fields, string where)
    {
        Data = data;
        _kind = kind;
        _context = context;
        _row = row;
        _problems = problems;
        _fields = fields;
        _where = where;
    }

    /// <summary>A scene row of the kind, whose ranges (<see cref="ComponentKind.SetRange"/>) hold its numbers, told through the scene.</summary>
    public static FieldReader ForRow(JsonElement data, ComponentKind kind, SceneContext context, int row)
    {
        return new FieldReader(data, kind, context, row, null, context.Fields, kind.Name);
    }

    /// <summary>A part of a file, its problems added to the list after <paramref name="where"/>, such as the file's path.</summary>
    public static FieldReader ForFile(JsonElement data, string where, List<string> problems)
    {
        AskedFields fields = new AskedFields(data);
        fields.ProblemsBefore = problems.Count;
        return new FieldReader(data, null, null, -1, problems, fields, where);
    }

    /// <summary>
    /// A rule, a tree or a graph, named <paramref name="where"/>. The first wrong value throws a <see cref="JsonException"/> naming it
    /// and the field, so whoever reads the file it is in tells it and leaves it out.
    /// </summary>
    public static FieldReader ForRule(JsonElement data, string where)
    {
        AskedFields fields = new AskedFields(data);
        return new FieldReader(data, null, null, ThrowsRow, null, fields, where);
    }

    /// <summary>A rule with every field left out, to find which it takes: each one asked for is told to the form. Tells nothing.</summary>
    internal static FieldReader ForForm(JsonElement data, RuleForm form)
    {
        AskedFields fields = new AskedFields(data);
        fields.Form = form;
        return new FieldReader(data, null, null, -1, new List<string>(), fields, form.Kind);
    }

    /// <summary>Reads as the others do but tells nothing, for what is told where it is read again.</summary>
    public static FieldReader Silent(JsonElement data)
    {
        return new FieldReader(data, null, null, -1, null, null, string.Empty);
    }

    /// <summary>The object of a field, read the same way and told as part of this one (<c>light's shape</c>); a field that is not an object is told and reads as left out.</summary>
    public FieldReader Inside(ReadOnlySpan<byte> name)
    {
        JsonElement value;
        if (TryGet(name, out value) && value.ValueKind != JsonValueKind.Object)
        {
            TellValue(name, value, "not an object", "it is left out");
            value = default;
        }

        string where = _where + "'s " + Encoding.UTF8.GetString(name);
        return new FieldReader(value, null, _context, _row, _problems, _fields, where);
    }

    /// <summary>
    /// The same reader over another object, such as an item of a list, told under <paramref name="where"/>; one that is not an object is
    /// told and reads as every field left out.
    /// </summary>
    public FieldReader Over(JsonElement data, string where)
    {
        FieldReader over = new FieldReader(data, null, _context, _row, _problems, _fields, where);
        if (data.ValueKind != JsonValueKind.Object)
        {
            string found = Describe(data);
            over.TellWhole("is " + found + ", not an object, so it is left out.");
        }

        return over;
    }

    /// <summary>What problems are told under: the file, the rule or the kind, and the way to this object.</summary>
    public string Where
    {
        get
        {
            return _where;
        }
    }

    public bool IsObject
    {
        get
        {
            return Data.ValueKind == JsonValueKind.Object;
        }
    }

    /// <summary>The field's value, false when it is left out.</summary>
    public bool TryGet(ReadOnlySpan<byte> name, out JsonElement value)
    {
        value = default;
        if (Data.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        bool found = Data.TryGetProperty(name, out value);
        if (_fields is not null)
        {
            int row = Math.Max(_row, 0);
            if (found)
            {
                _fields.Add(row, value);
            }
            else
            {
                _fields.Open(row, Data);
            }
        }

        return found && value.ValueKind != JsonValueKind.Null;
    }

    /// <summary>
    /// Tells each field nothing asked for, such as a misspelled name, unless something was told as wrong and may have cut the reading
    /// short; called once a file or a rule is read, as the scene does for its rows. A name that starts with <c>$</c> is a note to
    /// people and is let be.
    /// </summary>
    public void TellUnread()
    {
        if (_fields is null || (_problems is not null && _problems.Count > _fields.ProblemsBefore))
        {
            return;
        }

        List<string> unread = new List<string>();
        _fields.FindUnread(0, unread);
        for (int i = 0; i < unread.Count; i++)
        {
            TellWhole("has a field '" + unread[i] + "' that nothing reads.");
        }
    }

    /// <summary>The field is a tool's own, such as where an editor drew a node, so it is not told as unread.</summary>
    public void Skip(ReadOnlySpan<byte> name)
    {
        JsonElement value;
        TryGet(name, out value);
    }

    /// <summary>The whole object through generated JSON code; a wrong value throws a <see cref="JsonException"/>.</summary>
    public T Read<T>(JsonTypeInfo<T> json) where T : class
    {
        if (_fields is not null)
        {
            _fields.Add(Math.Max(_row, 0), Data, json);
        }

        RuleForm? form = FindForm();
        if (form is not null)
        {
            Offer(form, json);
        }

        T? value = null;
        if (IsObject)
        {
            value = JsonFiles.Read(Data, json);
        }

        if (value is null)
        {
            throw new JsonException(_where + " is not an object.");
        }

        return value;
    }

    /// <summary>A list field's value; false when left out, and told when it is not a list.</summary>
    public bool TryGetList(ReadOnlySpan<byte> name, out JsonElement list)
    {
        if (!TryGet(name, out list))
        {
            return false;
        }

        if (list.ValueKind != JsonValueKind.Array)
        {
            TellValue(name, list, "not a list", "it is left out");
            list = default;
            return false;
        }

        return true;
    }

    /// <summary>The texts of a list field added to <paramref name="into"/>; an item that is not a text is told and left out.</summary>
    public void Texts(ReadOnlySpan<byte> name, List<string> into)
    {
        JsonElement list;
        if (!TryGetList(name, out list))
        {
            return;
        }

        foreach (JsonElement item in list.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                Tell(name, "has an item that is not a text, so the item is left out.");
                continue;
            }

            into.Add(item.GetString()!);
        }
    }

    /// <summary>The tags a list field names added to <paramref name="into"/>, each declared when new; empty names are left out.</summary>
    public void Tags(ReadOnlySpan<byte> name, TagRegistry tags, List<Tag> into)
    {
        List<string> names = new List<string>();
        Texts(name, names);
        for (int i = 0; i < names.Count; i++)
        {
            if (names[i].Length == 0)
            {
                continue;
            }

            if (!TagRegistry.IsName(names[i]))
            {
                Tell(name, "'" + names[i] + "' is not a tag name, words joined by single dots, so it is left out.");
                continue;
            }

            into.Add(tags.Declare(names[i]));
        }
    }

    /// <summary>A number, held inside the range the row's kind names for the field.</summary>
    public float Number(ReadOnlySpan<byte> name, float fallback)
    {
        double least = double.NegativeInfinity;
        double most = double.PositiveInfinity;
        if (_kind is not null)
        {
            _kind.TryGetRange(name, out least, out most);
        }

        return (float)ReadDouble(name, fallback, least, most, false);
    }

    /// <summary>A number held between <paramref name="least"/> and <paramref name="most"/>.</summary>
    public float Number(ReadOnlySpan<byte> name, float fallback, float least, float most)
    {
        return (float)ReadDouble(name, fallback, least, most, false);
    }

    public double Double(ReadOnlySpan<byte> name, double fallback)
    {
        return ReadDouble(name, fallback, double.NegativeInfinity, double.PositiveInfinity, true);
    }

    public double Double(ReadOnlySpan<byte> name, double fallback, double least, double most)
    {
        return ReadDouble(name, fallback, least, most, true);
    }

    /// <summary>A whole number, held inside the range the row's kind names for the field; one with a fraction is a wrong value.</summary>
    public int Int(ReadOnlySpan<byte> name, int fallback)
    {
        double least = double.NegativeInfinity;
        double most = double.PositiveInfinity;
        if (_kind is not null)
        {
            _kind.TryGetRange(name, out least, out most);
        }

        int lowest = (int)Math.Max(least, int.MinValue);
        int highest = (int)Math.Min(most, int.MaxValue);
        return Int(name, fallback, lowest, highest);
    }

    public int Int(ReadOnlySpan<byte> name, int fallback, int least, int most)
    {
        RuleForm? form = FindForm();
        if (form is not null)
        {
            form.AddNumber(Encoding.UTF8.GetString(name), fallback, least, most);
        }

        JsonElement value;
        if (!TryGet(name, out value))
        {
            return fallback;
        }

        int read;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out read))
        {
            TellValue(name, value, "not a whole number", fallback.ToString(CultureInfo.InvariantCulture) + " is used");
            return fallback;
        }

        if (read < least || read > most)
        {
            int held = Math.Clamp(read, least, most);
            TellRange(name, read, least, most, held);
            return held;
        }

        return read;
    }

    public bool Switch(ReadOnlySpan<byte> name, bool fallback)
    {
        RuleForm? form = FindForm();
        if (form is not null)
        {
            form.Add(Encoding.UTF8.GetString(name), fallback);
        }

        JsonElement value;
        if (!TryGet(name, out value))
        {
            return fallback;
        }

        if (value.ValueKind == JsonValueKind.True)
        {
            return true;
        }

        if (value.ValueKind == JsonValueKind.False)
        {
            return false;
        }

        string used = "false";
        if (fallback)
        {
            used = "true";
        }

        TellValue(name, value, "not true or false", used + " is used");
        return fallback;
    }

    public string Text(ReadOnlySpan<byte> name, string fallback)
    {
        string? read = Text(name);
        if (read is null)
        {
            return fallback;
        }

        return read;
    }

    /// <summary>A text; null when left out or of another kind.</summary>
    public string? Text(ReadOnlySpan<byte> name)
    {
        RuleForm? form = FindForm();
        if (form is not null)
        {
            form.Add(Encoding.UTF8.GetString(name), string.Empty);
        }

        JsonElement value;
        if (!TryGet(name, out value))
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            TellValue(name, value, "not a text", "it is left out");
            return null;
        }

        return value.GetString();
    }

    /// <summary>One of the words, as its place among them; the fallback when left out, and told when it is none of them.</summary>
    public int Word(ReadOnlySpan<byte> name, string[] words, int fallback)
    {
        string? text = Text(name);
        RuleForm? form = FindForm();
        if (form is not null)
        {
            form.AddWords(Encoding.UTF8.GetString(name), words, fallback);
        }

        if (text is null || text.Length == 0)
        {
            return fallback;
        }

        for (int i = 0; i < words.Length; i++)
        {
            if (string.Equals(words[i], text, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        string known = string.Join(", ", words);
        Tell(name, "'" + text + "' is none of " + known + ", so " + words[fallback] + " is used.");
        return fallback;
    }

    /// <summary>A text the player reads, with its key; empty when left out.</summary>
    public LocalizedText Localized(ReadOnlySpan<byte> name)
    {
        FieldReader part = Inside(name);
        return LocalizedText.Read(part);
    }

    /// <summary>The conditions of a field, none when left out, and their JSON for writing them back; none, and told, when they can't be read.</summary>
    public ConditionSet Conditions(ReadOnlySpan<byte> name, RuleTypes rules, out string? json)
    {
        json = null;
        JsonElement value;
        if (!TryGet(name, out value))
        {
            return ConditionSet.Empty;
        }

        json = JsonFiles.GetText(value);
        try
        {
            return rules.ReadConditions(value);
        }
        catch (Exception exception) when (RuleTypes.IsDataFault(exception))
        {
            Tell(name, "can't be read, so nothing is asked: " + exception.Message);
            return ConditionSet.Empty;
        }
    }

    /// <summary>The effects of a field, none when left out, and their JSON for writing them back; none, and told, when they can't be read.</summary>
    public EffectList Effects(ReadOnlySpan<byte> name, RuleTypes rules, out string? json)
    {
        json = null;
        JsonElement value;
        if (!TryGet(name, out value))
        {
            return EffectList.Empty;
        }

        json = JsonFiles.GetText(value);
        try
        {
            return rules.ReadEffects(value);
        }
        catch (Exception exception) when (RuleTypes.IsDataFault(exception))
        {
            Tell(name, "can't be read, so nothing is done: " + exception.Message);
            return EffectList.Empty;
        }
    }

    /// <summary>Which entity a rule is about, by its field <c>on</c>: the target or the instigator.</summary>
    public RuleSubjectType Subject(RuleSubjectType fallback)
    {
        return (RuleSubjectType)Word("on"u8, SubjectNames, (int)fallback);
    }

    /// <summary>How a rule compares, by its field <c>compare</c>.</summary>
    public CompareType Compare(CompareType fallback)
    {
        return (CompareType)Word("compare"u8, CompareNames, (int)fallback);
    }

    /// <summary>A tag by its name, which some module or file declared; none when left out, and told when nobody declared it.</summary>
    public Tag KnownTag(ReadOnlySpan<byte> name, TagRegistry tags)
    {
        string? text = Text(name);
        OfferTag(name);
        if (text is null || text.Length == 0)
        {
            return Rules.Tag.None;
        }

        Tag known;
        if (!tags.TryGet(text, out known))
        {
            Tell(name, "'" + text + "' was never declared.");
        }

        return known;
    }

    /// <summary>A tag by its name, declared when new; none when left out.</summary>
    public Tag Tag(ReadOnlySpan<byte> name, TagRegistry tags)
    {
        string? text = Text(name);
        OfferTag(name);
        if (text is null || text.Length == 0)
        {
            return Rules.Tag.None;
        }

        if (!TagRegistry.IsName(text))
        {
            Tell(name, "'" + text + "' is not a tag name, words joined by single dots.");
            return Rules.Tag.None;
        }

        return tags.Declare(text);
    }

    /// <summary>An entity's id written as its sixteen hex digits; none when left out, and told when it is not an id.</summary>
    public EntityId Id(ReadOnlySpan<byte> name)
    {
        string? text = Text(name);
        if (text is null || text.Length == 0)
        {
            return EntityId.None;
        }

        EntityId id;
        if (!EntityId.TryParse(text, out id))
        {
            Tell(name, "'" + text + "' is not an entity's id, so it names none.");
            return EntityId.None;
        }

        return id;
    }

    /// <summary>The entity a field names by its id, found in the scene; none when left out, and told when nothing loaded has it.</summary>
    public Entity Reference(ReadOnlySpan<byte> name, out bool missing)
    {
        missing = false;
        EntityId id = Id(name);
        if (id.IsNone || _context is null)
        {
            return Entities.Entity.None;
        }

        Entity found = _context.Resolve(_row, id);
        if (found.IsNone)
        {
            missing = true;
            Tell(name, "names " + id.ToString() + ", which is not loaded.");
        }

        return found;
    }

    /// <summary>The definition a field names by its tag; null, and told, when left out or not among the data read.</summary>
    public T? Definition<T>(ReadOnlySpan<byte> name, DefinitionLibrary definitions, TagRegistry tags) where T : Definition
    {
        string? text = Text(name);
        OfferTag(name);
        if (text is null || text.Length == 0)
        {
            Tell(name, "is left out.");
            return null;
        }

        Tag id;
        T? definition = null;
        if (!tags.TryGet(text, out id) || !definitions.TryGet<T>(id, out definition))
        {
            Tell(name, "'" + text + "' is not among the data read.");
            return null;
        }

        return definition;
    }

    /// <summary>
    /// The definition a rule names by its tag, found with the others once all the data is read, as rules are read before that. One that
    /// is no definition's of the kind is told then; an empty reference is told by whoever needs it.
    /// </summary>
    public DefinitionRef<T> Reference<T>(ReadOnlySpan<byte> name, DefinitionLibrary definitions, TagRegistry tags) where T : Definition
    {
        Tag id = Tag(name, tags);
        DefinitionRef<T> reference = new DefinitionRef<T>(id);
        definitions.AddPending(reference);
        return reference;
    }

    /// <summary>Three numbers in a list.</summary>
    public Vector3 Vector(ReadOnlySpan<byte> name, Vector3 fallback)
    {
        Span<float> numbers = stackalloc float[3];
        if (!Numbers(name, numbers))
        {
            return fallback;
        }

        return new Vector3(numbers[0], numbers[1], numbers[2]);
    }

    /// <summary>A rotation as four numbers, x, y, z and w, made a unit long; one of no length is told and gives the fallback.</summary>
    public Quaternion Rotation(ReadOnlySpan<byte> name, Quaternion fallback)
    {
        Span<float> numbers = stackalloc float[4];
        if (!Numbers(name, numbers))
        {
            return fallback;
        }

        Quaternion rotation = new Quaternion(numbers[0], numbers[1], numbers[2], numbers[3]);
        if (rotation.LengthSquared() < 1e-12f)
        {
            Tell(name, "has no length, so its default is used.");
            return fallback;
        }

        return Quaternion.Normalize(rotation);
    }

    /// <summary>
    /// A list of as many finite numbers as <paramref name="numbers"/> holds, each held inside the range the row's kind names for the
    /// field; false, and told, for anything else.
    /// </summary>
    public bool Numbers(ReadOnlySpan<byte> name, Span<float> numbers)
    {
        JsonElement value;
        if (!TryGet(name, out value))
        {
            return false;
        }

        if (!TryReadNumbers(value, numbers))
        {
            string expected = "not a list of " + numbers.Length.ToString(CultureInfo.InvariantCulture) + " finite numbers";
            TellValue(name, value, expected, "its default is used");
            return false;
        }

        double least;
        double most;
        if (_kind is null || !_kind.TryGetRange(name, out least, out most))
        {
            return true;
        }

        for (int i = 0; i < numbers.Length; i++)
        {
            float read = numbers[i];
            numbers[i] = (float)Math.Clamp(read, least, most);
            if (numbers[i] != read)
            {
                TellRange(name, read, least, most, numbers[i]);
            }
        }

        return true;
    }

    /// <summary>
    /// The numbers of a list of lists, each of so many, one after another, such as the places of an outline; null, and told, for anything
    /// else or another count, so that a kind can refuse its row whole and a save keeps it as it was written.
    /// </summary>
    public float[]? Lists(ReadOnlySpan<byte> name, int numbers, int least, int most)
    {
        JsonElement list;
        int count = 0;
        if (TryGetList(name, out list))
        {
            count = list.GetArrayLength();
        }

        if (count < least || count > most)
        {
            string found = count.ToString(CultureInfo.InvariantCulture);
            string range = least.ToString(CultureInfo.InvariantCulture) + " to " + most.ToString(CultureInfo.InvariantCulture);
            TellWhole("has " + found + " points and not " + range + ", so it is left out.");
            return null;
        }

        float[] read = new float[count * numbers];
        for (int i = 0; i < count; i++)
        {
            if (!TryReadNumbers(list[i], read.AsSpan(i * numbers, numbers)))
            {
                string which = i.ToString(CultureInfo.InvariantCulture);
                TellWhole("has a point " + which + " that is not " + numbers.ToString(CultureInfo.InvariantCulture) + " numbers, so it is left out.");
                return null;
            }
        }

        return read;
    }

    /// <summary>The numbers of a list value into the span, each finite; false for any other value.</summary>
    public static bool TryReadNumbers(JsonElement value, Span<float> numbers)
    {
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != numbers.Length)
        {
            return false;
        }

        int index = 0;
        foreach (JsonElement item in value.EnumerateArray())
        {
            if (!TryReadNumber(item, out numbers[index]))
            {
                return false;
            }

            index++;
        }

        return true;
    }

    /// <summary>A number value no larger than <see cref="MostNumber"/>; false for any other value.</summary>
    public static bool TryReadNumber(JsonElement value, out float number)
    {
        number = 0;
        double read;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out read) || !(Math.Abs(read) <= MostNumber))
        {
            return false;
        }

        number = (float)read;
        return true;
    }

    /// <summary>Tells a problem with the field that reading alone cannot see, such as a name no file has.</summary>
    public void Tell(ReadOnlySpan<byte> name, string text)
    {
        string field = Encoding.UTF8.GetString(name);
        if (_context is not null)
        {
            _context.Problem(_row, "its " + _where + "'s " + field + " " + text);
        }
        else if (_problems is not null)
        {
            _problems.Add(_where + ": " + field + " " + text);
        }
        else if (_row == ThrowsRow)
        {
            throw new JsonException(_where + "'s " + field + " " + text);
        }
    }

    /// <summary>Tells a problem with the whole object, such as naming nothing there is.</summary>
    public void TellWhole(string text)
    {
        if (_context is not null)
        {
            _context.Problem(_row, "its " + _where + " " + text);
        }
        else if (_problems is not null)
        {
            _problems.Add(_where + " " + text);
        }
        else if (_row == ThrowsRow)
        {
            throw new JsonException(_where + " " + text);
        }
    }

    // The form of a rule read to find its fields, for the rule's own object and no part of it.
    private RuleForm? FindForm()
    {
        if (_fields is null || _fields.Form is null || !ReferenceEquals(_where, _fields.Form.Kind))
        {
            return null;
        }

        return _fields.Form;
    }

    /// <summary>Tells the form of a value read by hand, such as a fact's, what it is when left out.</summary>
    internal void Offer(ReadOnlySpan<byte> name, JsonNode value)
    {
        RuleForm? form = FindForm();
        if (form is not null)
        {
            form.Add(Encoding.UTF8.GetString(name), value);
        }
    }

    private void OfferTag(ReadOnlySpan<byte> name)
    {
        RuleForm? form = FindForm();
        if (form is not null)
        {
            form.AddTag(Encoding.UTF8.GetString(name));
        }
    }

    // The fields generated JSON code reads, by the types of a rule's own: numbers, switches, texts and tags.
    private static void Offer(RuleForm form, JsonTypeInfo json)
    {
        for (int i = 0; i < json.Properties.Count; i++)
        {
            JsonPropertyInfo property = json.Properties[i];
            Type type = property.PropertyType;
            if (type == typeof(float) || type == typeof(int) || type == typeof(double))
            {
                form.AddNumber(property.Name, 0, double.NegativeInfinity, double.PositiveInfinity);
            }
            else if (type == typeof(bool))
            {
                form.Add(property.Name, false);
            }
            else if (type == typeof(string))
            {
                form.Add(property.Name, string.Empty);
            }
            else if (type == typeof(Tag))
            {
                form.AddTag(property.Name);
            }
        }
    }

    private double ReadDouble(ReadOnlySpan<byte> name, double fallback, double least, double most, bool wide)
    {
        RuleForm? form = FindForm();
        if (form is not null)
        {
            // As it is written: 0.3 and not 0.30000001192092896.
            double shown = Math.Round(fallback, 6);
            form.AddNumber(Encoding.UTF8.GetString(name), shown, least, most);
        }

        JsonElement value;
        if (!TryGet(name, out value))
        {
            return fallback;
        }

        double read;
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out read))
        {
            TellValue(name, value, "not a number", Used(fallback));
            return fallback;
        }

        double limit = MostNumber;
        if (wide)
        {
            limit = double.MaxValue;
        }

        if (!(Math.Abs(read) <= limit))
        {
            Tell(name, Format(read) + " is beyond what it holds, so " + Used(fallback) + ".");
            return fallback;
        }

        if (read < least || read > most)
        {
            double held = Math.Clamp(read, least, most);
            TellRange(name, read, least, most, held);
            return held;
        }

        return read;
    }

    private void TellValue(ReadOnlySpan<byte> name, JsonElement value, string expected, string used)
    {
        if (_context is null && _problems is null && _row != ThrowsRow)
        {
            return;
        }

        Tell(name, "is " + Describe(value) + ", " + expected + ", so " + used + ".");
    }

    private void TellRange(ReadOnlySpan<byte> name, double read, double least, double most, double held)
    {
        if (_context is null && _problems is null && _row != ThrowsRow)
        {
            return;
        }

        string range = "at least " + Format(least);
        if (least <= -float.MaxValue)
        {
            range = "at most " + Format(most);
        }
        else if (most < float.MaxValue)
        {
            range = "from " + Format(least) + " to " + Format(most);
        }

        Tell(name, Format(read) + " is outside what it takes (" + range + "), so " + Format(held) + " is used.");
    }

    // What stands in for a value that can't be read: its default, or nothing when the default is NaN, which callers use for "none".
    private static string Used(double fallback)
    {
        if (double.IsNaN(fallback))
        {
            return "it is left out";
        }

        return Format(fallback) + " is used";
    }

    private static string Describe(JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                return "a text";
            case JsonValueKind.Number:
                return "a number";
            case JsonValueKind.True:
            case JsonValueKind.False:
                return "true or false";
            case JsonValueKind.Array:
                return "a list";
            case JsonValueKind.Object:
                return "an object";
            default:
                return "nothing";
        }
    }

    private static string Format(double number)
    {
        return number.ToString("G7", CultureInfo.InvariantCulture);
    }
}
