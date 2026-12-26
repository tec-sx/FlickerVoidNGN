using System;
using System.Collections.Generic;
using System.Globalization;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Elements.Styles;

namespace Straylight.Framework.Elements.Templates;

/// <summary>
/// Makes a view's file ready to be shown: puts the views it uses as elements in their places, finds whose model each value is read
/// from, and which rules can speak of each element. The build checks every view with this same code.
/// </summary>
public sealed class TemplateBuilder
{
    private const int MostTimedClasses = 24;

    private readonly ViewFiles _files;
    private readonly ViewTemplate _template;
    private readonly List<ComponentUse?> _uses = new List<ComponentUse?>();

    // The last, outward, whose file speaks of an element, as it is the outermost one of the components between.
    private readonly List<ComponentUse?> _outermost = new List<ComponentUse?>();
    private readonly Dictionary<string, ElementStates> _timedClasses = new Dictionary<string, ElementStates>(StringComparer.Ordinal);
    private readonly StyleBook? _book;

    private TemplateBuilder(ViewFiles files, string path)
    {
        _files = files;
        MarkupElement root = files.GetView(path);
        MarkupAttribute? model = root.Find("model");
        string? modelName = null;
        if (model != null && root.Name != "Show")
        {
            modelName = model.Value;
        }

        _template = new ViewTemplate(path, modelName);
        _template.Files.Add(path);
        _book = files.FindBook(path);
        TemplateScope view = new TemplateScope(TemplateScope.None, TemplateNode.None, null);
        _template.Scopes.Add(view);
        AddElement(root, TemplateNode.None, 0, null, null);
        for (int i = 0; i < _template.Nodes.Count; i++)
        {
            FindRules(_template.Nodes[i]);
        }
    }

    /// <summary>The view of a file; what is wrong in it or in a file it uses is thrown as a <see cref="MarkupException"/>.</summary>
    public static ViewTemplate Build(ViewFiles files, string path)
    {
        TemplateBuilder builder = new TemplateBuilder(files, path);
        return builder._template;
    }

    // An element of a file, with what the tag that uses it as a component adds to it.
    private void AddElement(MarkupElement element, int parent, int scope, ComponentUse? use, List<ReadAttribute>? added)
    {
        if (element.Name == "Slot")
        {
            AddSlot(element, parent, scope, use);
            return;
        }

        List<ReadAttribute> attributes = ReadAttributes(element, scope, use, parent == TemplateNode.None);
        ElementType type;
        StyleLayoutType layout;
        if (!ElementNames.TryFind(element.Name, out type, out layout))
        {
            AddComponent(element, parent, scope, use, attributes, added);
            return;
        }

        if (parent == TemplateNode.None && type == ElementType.Each)
        {
            throw new MarkupException(element, "a view is one element, and an Each can be none or many.");
        }

        TemplateNode node = new TemplateNode(_template.Nodes.Count, parent, type, layout, element);
        ComponentUse? outermost = use;
        while (outermost != null && ReferenceEquals(outermost.Root, element))
        {
            // The outermost element of a component is also what the tag that uses it says.
            node.Uses.Add(outermost.Element);
            element = outermost.Element;
            outermost = outermost.Outer;
        }

        _template.Nodes.Add(node);
        _uses.Add(use);
        _outermost.Add(outermost);
        SetAttributes(node, attributes);
        if (added != null)
        {
            SetAttributes(node, added);
        }

        CheckNeeded(node);
        int inner = scope;
        if (type == ElementType.Each || type == ElementType.Pages)
        {
            inner = _template.Scopes.Count;
            TemplateScope items = new TemplateScope(scope, node.Index, null);
            _template.Scopes.Add(items);
            node.ItemScope = inner;
        }

        List<MarkupElement> children = node.Element.Children;
        if (children.Count > 0 && !ElementNames.CanHold(type))
        {
            throw new MarkupException(children[0], "a " + node.Element.Name + " holds nothing; put both in a Box, a Row or a Column.");
        }

        for (int i = 0; i < children.Count; i++)
        {
            AddElement(children[i], node.Index, inner, use, null);
        }

        node.End = _template.Nodes.Count;
    }

    private void AddComponent(MarkupElement element, int parent, int scope, ComponentUse? use, List<ReadAttribute> attributes, List<ReadAttribute>? added)
    {
        string? path = _files.FindView(element);
        if (path == null)
        {
            throw new MarkupException(element, "there is no element '" + element.Name + "', nor a view " + element.Name + ViewFiles.ViewExtension + ".");
        }

        ComponentUse? around = use;
        bool isInItself = path == _template.Path;
        while (around != null && !isInItself)
        {
            isInItself = around.Path == path;
            around = around.Outer;
        }

        if (isInItself)
        {
            throw new MarkupException(element, "'" + element.Name + "' lies in itself.");
        }

        MarkupElement root = _files.GetView(path);
        StyleBook? book = _files.FindBook(path);
        if (!_template.Files.Contains(path))
        {
            _template.Files.Add(path);
        }

        ComponentUse inner = new ComponentUse(element, path, root, book, scope, use);
        List<ReadAttribute> passed = new List<ReadAttribute>();
        Share(attributes, inner, passed);
        if (added != null)
        {
            Share(added, inner, passed);
        }

        AddElement(root, parent, scope, inner, passed);
    }

    // What a component's file asks for by {$name} it is given; the rest is said of its outermost element.
    private static void Share(List<ReadAttribute> attributes, ComponentUse use, List<ReadAttribute> passed)
    {
        for (int i = 0; i < attributes.Count; i++)
        {
            ReadAttribute attribute = attributes[i];
            if (use.Parameters.Contains(attribute.Name))
            {
                use.Arguments[attribute.Name] = attribute;
            }
            else
            {
                passed.Add(attribute);
            }
        }
    }

    // What the tag that uses the component holds, read from where it stands; what the slot itself holds when that is nothing.
    private void AddSlot(MarkupElement slot, int parent, int scope, ComponentUse? use)
    {
        if (use == null || parent == TemplateNode.None)
        {
            throw new MarkupException(slot, "a Slot stands inside a view that others use as an element.");
        }

        List<MarkupElement> given = use.Element.Children;
        for (int i = 0; i < given.Count; i++)
        {
            AddElement(given[i], parent, use.Scope, use.Outer, null);
        }

        if (given.Count > 0)
        {
            return;
        }

        for (int i = 0; i < slot.Children.Count; i++)
        {
            AddElement(slot.Children[i], parent, scope, use, null);
        }
    }

    private List<ReadAttribute> ReadAttributes(MarkupElement element, int scope, ComponentUse? use, bool isRoot)
    {
        List<ReadAttribute> attributes = new List<ReadAttribute>();
        bool isOutermost = isRoot || (use != null && ReferenceEquals(use.Root, element));
        StyleBook? book = _book;
        if (use != null)
        {
            book = use.Book;
        }

        for (int i = 0; i < element.Attributes.Count; i++)
        {
            MarkupAttribute attribute = element.Attributes[i];
            if (isOutermost && attribute.Name == "model" && element.Name != "Show")
            {
                continue;
            }

            List<BindingPart> written = BindingReader.Read(attribute);
            List<TemplatePart> parts = new List<TemplatePart>();
            bool isGiven = false;
            for (int part = 0; part < written.Count; part++)
            {
                isGiven |= written[part].Parameter != null;
                ReadPart(attribute, written[part], scope, use, parts);
            }

            // What is passed on whole is read with the variables of where it was written.
            StyleBook? writtenIn = book;
            ReadAttribute? argument;
            if (written.Count == 1 && isGiven && use != null && use.Arguments.TryGetValue(written[0].Parameter!, out argument))
            {
                writtenIn = argument.Book;
            }

            ReadAttribute read = new ReadAttribute(attribute, parts.ToArray(), writtenIn, isGiven);
            attributes.Add(read);
        }

        return attributes;
    }

    private void ReadPart(MarkupAttribute attribute, BindingPart written, int scope, ComponentUse? use, List<TemplatePart> parts)
    {
        if (!written.IsBinding)
        {
            TemplatePart words = new TemplatePart(written.Words!);
            parts.Add(words);
            return;
        }

        if (written.Parameter == null)
        {
            int from = GetOuterScope(attribute, scope, written.Outward);
            TemplatePart read = ReadNames(from, null, written, written.Test);
            parts.Add(read);
            return;
        }

        if (use == null)
        {
            throw new MarkupException(attribute, "'{$" + written.Parameter + "}' is given by what uses the view as an element; this one is shown by itself.");
        }

        ReadAttribute? argument;
        if (!use.Arguments.TryGetValue(written.Parameter, out argument))
        {
            // What is not given is nothing: an empty text, and not so when asked.
            TemplatePart nothing = new TemplatePart(string.Empty);
            if (written.Test != BindingTestType.None)
            {
                nothing = AskWords(attribute, written, string.Empty);
            }

            parts.Add(nothing);
            return;
        }

        TemplatePart[] given = argument.Parts;
        if (written.Names.Length == 0 && written.Test == BindingTestType.None && written.Format == null)
        {
            parts.AddRange(given);
            return;
        }

        if (!argument.IsBound)
        {
            TemplatePart asked = AskWords(attribute, written, argument.Words);
            parts.Add(asked);
            return;
        }

        if (given.Length != 1)
        {
            throw new MarkupException(attribute, "'{$" + written.Parameter + "}' is given as several pieces, and nothing can be asked of them together.");
        }

        TemplatePart one = given[0];
        BindingTestType test = Join(attribute, one.Test, written.Test);
        TemplatePart joined = ReadNames(one.Scope, one.Property, written, test);
        parts.Add(joined);
    }

    // What is asked of words is known now.
    private static TemplatePart AskWords(MarkupAttribute attribute, BindingPart written, string words)
    {
        if (written.Names.Length > 0)
        {
            throw new MarkupException(attribute, "'{$" + written.Parameter + "}' is given as words, which have no '" + written.Names[0] + "'.");
        }

        bool isGiven = words.Length > 0 && words != "false" && words != "0";
        bool holds;
        switch (written.Test)
        {
            case BindingTestType.IsEmpty:
                holds = !isGiven;
                break;
            case BindingTestType.IsGiven:
                holds = isGiven;
                break;
            case BindingTestType.IsEqual:
                holds = words == written.Compared;
                break;
            case BindingTestType.IsOther:
                holds = words != written.Compared;
                break;
            default:
                return new TemplatePart(words);
        }

        return new TemplatePart(Say(holds));
    }

    private static string Say(bool holds)
    {
        if (holds)
        {
            return "true";
        }

        return "false";
    }

    // A question asked of the answer to another.
    private static BindingTestType Join(MarkupAttribute attribute, BindingTestType first, BindingTestType second)
    {
        if (first == BindingTestType.None)
        {
            return second;
        }

        if (second == BindingTestType.None || second == BindingTestType.IsGiven)
        {
            return first;
        }

        if (second != BindingTestType.IsEmpty)
        {
            throw new MarkupException(attribute, "the value is already a yes or a no, and is compared with something else.");
        }

        switch (first)
        {
            case BindingTestType.IsEmpty:
                return BindingTestType.IsGiven;
            case BindingTestType.IsGiven:
                return BindingTestType.IsEmpty;
            case BindingTestType.IsEqual:
                return BindingTestType.IsOther;
            default:
                return BindingTestType.IsEqual;
        }
    }

    private TemplatePart ReadNames(int scope, string? property, BindingPart written, BindingTestType test)
    {
        string? last = property;
        for (int i = 0; i < written.Names.Length; i++)
        {
            if (last != null)
            {
                scope = GetInnerScope(scope, last);
            }

            last = written.Names[i];
        }

        return new TemplatePart(scope, last, test, written.Compared, written.Format);
    }

    private int GetOuterScope(MarkupAttribute attribute, int scope, int outward)
    {
        for (int i = 0; i < outward; i++)
        {
            int parent = _template.Scopes[scope].Parent;
            if (parent == TemplateScope.None)
            {
                throw new MarkupException(attribute, "a '^' goes out of an Each to what lies around it, and there is no Each here.");
            }

            scope = parent;
        }

        return scope;
    }

    private int GetInnerScope(int scope, string property)
    {
        for (int i = scope + 1; i < _template.Scopes.Count; i++)
        {
            TemplateScope known = _template.Scopes[i];
            if (known.Parent == scope && known.Property == property)
            {
                return i;
            }
        }

        TemplateScope inner = new TemplateScope(scope, TemplateNode.None, property);
        _template.Scopes.Add(inner);
        return _template.Scopes.Count - 1;
    }

    private void SetAttributes(TemplateNode node, List<ReadAttribute> attributes)
    {
        for (int i = 0; i < attributes.Count; i++)
        {
            SetAttribute(node, attributes[i]);
        }
    }

    private void SetAttribute(TemplateNode node, ReadAttribute attribute)
    {
        string name = attribute.Name;
        if (name == "class")
        {
            string classes = GetWords(attribute, "a class that comes and goes is written class.off=\"{IsOff}\".");
            string[] names = classes.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            node.Classes.AddRange(names);
            return;
        }

        if (name.StartsWith("class.", StringComparison.Ordinal))
        {
            SetTimedClass(node, attribute, name.Substring(6));
            return;
        }

        ElementAttributeType type = ElementNames.FindAttribute(name, node.Type);
        if (type != ElementAttributeType.None)
        {
            SetOwn(node, type, attribute);
            return;
        }

        StylePropertyType property = StyleProperties.Find(name);
        if (property == StylePropertyType.None || node.Type == ElementType.Each)
        {
            throw new MarkupException(attribute.Place, "a " + node.Element.Name + " has no '" + name + "'.");
        }

        if (attribute.IsBound)
        {
            CheckSingle(attribute);
            TemplateBinding binding = new TemplateBinding(node.Index, ElementAttributeType.Style, property, ElementStates.None, attribute.Parts, attribute.Place);
            node.BoundStyles.Add(binding);
            Add(binding);
            return;
        }

        string words = attribute.Words;
        if (StyleProperties.IsSwitch(property))
        {
            words = Say(attribute.IsTrue);
        }
        else if (attribute.IsGiven && words.Length == 0)
        {
            return;
        }

        MarkupAttribute place = attribute.Place;
        StyleDeclaration declaration = new StyleDeclaration(place.Path, name, words, place.Line, place.Column);
        StyleBook book = attribute.Book ?? _files.GetTheme();
        StyleValue[] values = new StyleValue[1];
        values[0] = book.Read(declaration);
        List<StyleDeclaration> declarations = new List<StyleDeclaration>();
        declarations.Add(declaration);
        StyleStep step = new StyleStep(values, declarations, Array.Empty<StyleNeed>(), null);
        node.Steps.Add(step);
    }

    private void SetTimedClass(TemplateNode node, ReadAttribute attribute, string name)
    {
        CheckSingle(attribute);
        if (!attribute.IsBound)
        {
            if (attribute.IsTrue)
            {
                node.Classes.Add(name);
            }

            return;
        }

        ElementStates worn;
        if (!_timedClasses.TryGetValue(name, out worn))
        {
            if (_timedClasses.Count == MostTimedClasses)
            {
                throw new MarkupException(attribute.Place, "a view has at most " + MostTimedClasses.ToString(CultureInfo.InvariantCulture) + " classes that come and go.");
            }

            worn = (ElementStates)((uint)ElementStates.FirstClass << _timedClasses.Count);
            _timedClasses.Add(name, worn);
        }

        node.TimedClasses[name] = worn;
        TemplateBinding binding = new TemplateBinding(node.Index, ElementAttributeType.Class, StylePropertyType.None, worn, attribute.Parts, attribute.Place);
        Add(binding);
    }

    private void SetPart(TemplateNode node, ReadAttribute attribute)
    {
        int whole = node.Parent;
        while (whole != TemplateNode.None && !HasParts(_template.Nodes[whole].Type))
        {
            if (_template.Nodes[whole].Type == ElementType.Each)
            {
                throw new MarkupException(attribute.Place, "a part is there once, not for each item of a list.");
            }

            whole = _template.Nodes[whole].Parent;
        }

        if (whole == TemplateNode.None)
        {
            throw new MarkupException(attribute.Place, "a part lies in a Slider, a Scroll or a Field.");
        }

        ElementType type = _template.Nodes[whole].Type;
        string word = GetWords(attribute, "'part' stays as the file writes it.");
        ElementPartType part = ElementNames.FindPart(word, type);
        if (part == ElementPartType.None && type == ElementType.Slider)
        {
            throw new MarkupException(attribute.Place, "a Slider's part is its track, fill, thumb, less or more.");
        }

        if (part == ElementPartType.None && type == ElementType.Field)
        {
            throw new MarkupException(attribute.Place, "a Field's part is its words, its caret or its fill.");
        }

        if (part == ElementPartType.None)
        {
            throw new MarkupException(attribute.Place, "a Scroll's part is its bar or, in that, its thumb.");
        }

        if (part == ElementPartType.Bar && node.Parent != whole)
        {
            throw new MarkupException(attribute.Place, "a bar stands in its Scroll itself, beside what is scrolled.");
        }

        if (type == ElementType.Field && node.Parent != whole)
        {
            throw new MarkupException(attribute.Place, "a Field's part stands in its Field itself.");
        }

        if (part == ElementPartType.Words && node.Type != ElementType.Text)
        {
            throw new MarkupException(attribute.Place, "a Field's words are a Text.");
        }

        node.Part = part;
        node.PartOf = whole;
    }

    private static bool HasParts(ElementType type)
    {
        return type == ElementType.Slider || type == ElementType.Scroll || type == ElementType.Field;
    }

    private void SetOwn(TemplateNode node, ElementAttributeType type, ReadAttribute attribute)
    {
        if (type == ElementAttributeType.Part)
        {
            SetPart(node, attribute);
            return;
        }

        bool needsModel = type == ElementAttributeType.Press
            || type == ElementAttributeType.Accept
            || type == ElementAttributeType.Focused
            || type == ElementAttributeType.Chosen
            || type == ElementAttributeType.In
            || type == ElementAttributeType.Model
            || type == ElementAttributeType.Shown
            || type == ElementAttributeType.Scene;
        bool isSwitch = type == ElementAttributeType.Checked
            || type == ElementAttributeType.Enabled
            || type == ElementAttributeType.Focusable
            || type == ElementAttributeType.First
            || type == ElementAttributeType.HoldsFocus;
        bool isFixed = type == ElementAttributeType.Id || type == ElementAttributeType.View;
        Remove(node, type);
        if (!attribute.IsBound)
        {
            if (needsModel && attribute.Words.Length > 0)
            {
                throw new MarkupException(attribute.Place, "'" + attribute.Name + "' takes what the view model has, such as {" + Capital(attribute.Words) + "}.");
            }

            string words = attribute.Words;
            TemplatePart[] parts = attribute.Parts;
            if (isSwitch)
            {
                words = Say(attribute.IsTrue);
                parts = new TemplatePart[1];
                parts[0] = new TemplatePart(words);
            }

            TemplateAttribute own = new TemplateAttribute(type, words, parts, attribute.Place);
            node.Attributes.Add(own);
            return;
        }

        if (isFixed)
        {
            throw new MarkupException(attribute.Place, "'" + attribute.Name + "' stays as the file writes it.");
        }

        if (type != ElementAttributeType.Text)
        {
            CheckSingle(attribute);
        }

        TemplateBinding binding = new TemplateBinding(node.Index, type, StylePropertyType.None, ElementStates.None, attribute.Parts, attribute.Place);
        Add(binding);
    }

    // What a component's own file said of it, once the tag that uses it says otherwise.
    private void Remove(TemplateNode node, ElementAttributeType type)
    {
        for (int i = node.Attributes.Count - 1; i >= 0; i--)
        {
            if (node.Attributes[i].Attribute == type)
            {
                node.Attributes.RemoveAt(i);
            }
        }

        for (int scope = 0; scope < _template.Scopes.Count; scope++)
        {
            List<TemplateBinding> bindings = _template.Scopes[scope].Bindings;
            for (int i = bindings.Count - 1; i >= 0; i--)
            {
                if (bindings[i].Node == node.Index && bindings[i].Attribute == type)
                {
                    bindings.RemoveAt(i);
                }
            }
        }
    }

    private void Add(TemplateBinding binding)
    {
        for (int i = 0; i < binding.Parts.Length; i++)
        {
            if (binding.Parts[i].Words != null)
            {
                continue;
            }

            List<TemplateBinding> bindings = _template.Scopes[binding.Parts[i].Scope].Bindings;
            if (!bindings.Contains(binding))
            {
                bindings.Add(binding);
            }
        }
    }

    private void CheckNeeded(TemplateNode node)
    {
        if (node.Type == ElementType.Each || node.Type == ElementType.Pages)
        {
            for (int scope = 0; scope < _template.Scopes.Count; scope++)
            {
                List<TemplateBinding> bindings = _template.Scopes[scope].Bindings;
                for (int i = 0; i < bindings.Count; i++)
                {
                    if (bindings[i].Node == node.Index && bindings[i].Attribute == ElementAttributeType.In)
                    {
                        return;
                    }
                }
            }

            throw new MarkupException(node.Element, "'" + node.Element.Name + "' names no list: in=\"{Items}\".");
        }
    }

    private static void CheckSingle(ReadAttribute attribute)
    {
        if (attribute.IsBound && attribute.Parts.Length > 1)
        {
            throw new MarkupException(attribute.Place, "'" + attribute.Name + "' takes one value; only a text is put together from several.");
        }
    }

    private static string GetWords(ReadAttribute attribute, string otherwise)
    {
        if (attribute.IsBound)
        {
            throw new MarkupException(attribute.Place, otherwise);
        }

        return attribute.Words;
    }

    private static string Capital(string words)
    {
        char first = char.ToUpperInvariant(words[0]);
        string rest = words.Substring(1);
        return first + rest;
    }

    // The theme speaks first, then the style of the file that makes the element, then, of a component's outermost one, that of the file that
    // uses it, outward, and the tag itself last.
    private void FindRules(TemplateNode node)
    {
        List<StyleStep> own = new List<StyleStep>(node.Steps);
        node.Steps.Clear();
        StyleBook theme = _files.GetTheme();
        AddRules(node, theme, null, true);
        ComponentUse? use = _uses[node.Index];
        while (use != null)
        {
            if (use.Book != null)
            {
                AddRules(node, use.Book, use, false);
            }

            if (use == _outermost[node.Index])
            {
                break;
            }

            use = use.Outer;
        }

        if (use == null && _book != null)
        {
            AddRules(node, _book, null, false);
        }

        node.Steps.AddRange(own);
    }

    private void AddRules(TemplateNode node, StyleBook book, ComponentUse? use, bool isEverywhere)
    {
        if (node.Type == ElementType.Each)
        {
            return;
        }

        List<StyleNeed> needs = new List<StyleNeed>();
        for (int i = 0; i < book.Rules.Count; i++)
        {
            StyleRule rule = book.Rules[i];
            Match(node, node, rule, rule.Way.Length - 1, book.Values[i], use, isEverywhere, needs);
        }
    }

    // Follows a rule's way outward from an element, taking every way that fits, as each may hold at another time.
    private void Match(TemplateNode node, TemplateNode at, StyleRule rule, int step, StyleValue[] values, ComponentUse? use, bool isEverywhere, List<StyleNeed> needs)
    {
        ElementStates states;
        if (!Fits(at, rule.Way[step], out states))
        {
            return;
        }

        int before = needs.Count;
        if (states != ElementStates.None)
        {
            StyleNeed need = new StyleNeed(at.Index, states);
            needs.Add(need);
        }

        if (step == 0)
        {
            StyleStep found = new StyleStep(values, rule.Declarations, needs.ToArray(), rule);
            node.Steps.Add(found);
            Watch(node, needs);
        }
        else
        {
            int parent = at.Parent;
            while (parent != TemplateNode.None)
            {
                if (isEverywhere || IsOf(parent, use))
                {
                    Match(node, _template.Nodes[parent], rule, step - 1, values, use, isEverywhere, needs);
                }

                parent = _template.Nodes[parent].Parent;
            }
        }

        needs.RemoveRange(before, needs.Count - before);
    }

    private void Watch(TemplateNode node, List<StyleNeed> needs)
    {
        for (int i = 0; i < needs.Count; i++)
        {
            TemplateNode asked = _template.Nodes[needs[i].Node];
            asked.Watched |= needs[i].States;
            if (asked != node)
            {
                asked.IsWatchedFromInside = true;
            }
        }
    }

    // Whether the file of a component, or of the view for none, makes an element or uses the component whose outermost one it is.
    private bool IsOf(int node, ComponentUse? file)
    {
        ComponentUse? use = _uses[node];
        while (use != file && use != _outermost[node])
        {
            use = use!.Outer;
        }

        return use == file;
    }

    private static bool Fits(TemplateNode node, StylePart part, out ElementStates states)
    {
        states = part.States;
        if (part.Element != null && !node.IsCalled(part.Element))
        {
            return false;
        }

        for (int i = 0; i < part.Classes.Count; i++)
        {
            string name = part.Classes[i];
            if (node.Classes.Contains(name))
            {
                continue;
            }

            ElementStates worn;
            if (!node.TimedClasses.TryGetValue(name, out worn))
            {
                return false;
            }

            states |= worn;
        }

        return true;
    }
}
