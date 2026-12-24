using System.Numerics;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Painting.Shapes;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Elements.Tests.Models;

/// <summary>A model whose properties are what a test puts in it, as the build would have written its type.</summary>
public sealed class TestModel : ViewModel
{
    private readonly Dictionary<string, object?> _values = new Dictionary<string, object?>();
    private readonly string _name;
    private ViewModelType? _type;

    public TestModel(string name = "Test")
    {
        _name = name;
    }

    public override ViewModelType ModelType => _type ??= new TestModelType(_name, _values);

    /// <summary>How often a property was read.</summary>
    public int Reads { get; private set; }

    public object? this[string property]
    {
        get => _values[property];
        set
        {
            _values[property] = value;
            Changed();
        }
    }

    public TestModel With(string property, object? value)
    {
        this[property] = value;
        return this;
    }

    /// <summary>Changes a property without saying so, as what a key stands for does in another language.</summary>
    public void SetSilently(string property, object? value) => _values[property] = value;

    private sealed class TestModelType(string name, Dictionary<string, object?> values) : ViewModelType(name, values.Select(Describe).ToArray())
    {
        public override void Read(ViewModel model, int property, ref ViewValue value)
        {
            TestModel read = (TestModel)model;
            read.Reads++;
            switch (read._values[Properties[property].Name])
            {
                case null: value.Clear(); break;
                case bool yes: value.Set(yes); break;
                case int number: value.Set((double)number); break;
                case float number: value.Set((double)number); break;
                case Enum choice: value.SetChoice(Convert.ToInt64(choice)); break;
                case string text: value.Set(text); break;
                case LocalizedText text: value.Set(text); break;
                case Vector2 point: value.Set(point); break;
                case PaintColor color: value.Set(color); break;
                case ViewModel inner: value.Set(inner); break;
                case IReadOnlyList<ViewModel> list: value.SetList(list); break;
                case IReadOnlyList<string> list: value.SetList(list); break;
                case object other: value.SetObject(other); break;
            }
        }

        public override void Write(ViewModel model, int property, in ViewValue value)
        {
            object? written = value.Type switch
            {
                ViewValueType.Number => (float)value.Number,
                ViewValueType.Point => new Vector2((float)value.Number, value.Second),
                ViewValueType.Switch => value.Number != 0,
                _ => value.Object,
            };
            ((TestModel)model)[Properties[property].Name] = written;
        }

        public override void Run(ViewModel model, int method, object? item)
        {
            object? run = ((TestModel)model)._values[Properties[method].Name];
            if (run is Action<object?> taking)
            {
                taking(item);
            }
            else
            {
                ((Action)run!)();
            }
        }

        private static ViewProperty Describe(KeyValuePair<string, object?> value)
        {
            if (value.Value is Enum choice)
            {
                Type type = choice.GetType();
                return new ViewProperty(value.Key, true, Enum.GetNames(type), Enum.GetValues(type).Cast<object>().Select(Convert.ToInt64).ToArray());
            }

            return new ViewProperty(value.Key, value.Value is Action or Action<object?> ? ViewValueType.Action : ViewValueType.Object, true);
        }
    }
}
