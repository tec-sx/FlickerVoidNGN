namespace FlickerVoid.EditorLegacy.Assets.Clips;

/// <summary>A joint's error lane in the Compression dock: its largest error and its error at every frame, in metres.</summary>
public sealed record ClipJointError(string Name, float Largest, float[] Errors)
{
    public string LargestText => ClipCompressionViewModel.FormatMillimetres(Largest);
}
