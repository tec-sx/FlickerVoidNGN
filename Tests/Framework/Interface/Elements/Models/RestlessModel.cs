using Straylight.Framework.Elements.Models;

namespace Straylight.Framework.Elements.Tests.Models;

/// <summary>A model that says it changed each time it is read, as one that fills itself in a getter does.</summary>
public sealed class RestlessModel : ViewModel
{
    private static readonly ViewModelType s_type = new RestlessType();

    public override ViewModelType ModelType => s_type;

    public int Count { get; private set; }

    private sealed class RestlessType() : ViewModelType("Restless", [new ViewProperty("Count", ViewValueType.Number, false)])
    {
        public override void Read(ViewModel model, int property, ref ViewValue value)
        {
            RestlessModel read = (RestlessModel)model;
            read.Count++;
            read.Changed();
            value.Set((double)read.Count);
        }

        public override void Write(ViewModel model, int property, in ViewValue value)
        {
        }

        public override void Run(ViewModel model, int method, object? item)
        {
        }
    }
}
