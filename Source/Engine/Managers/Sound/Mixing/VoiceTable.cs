namespace Straylight.Engine.Managers.Sound.Mixing;

/// <summary>
/// The playing voices, one array per field, for the sound thread only. Rows 0 to <see cref="Active"/> - 1 are playing, so the mixing
/// loop walks one row of them and tests no flag; a voice that ends takes the last row into its place. <see cref="RowOfSlot"/> finds a
/// voice's row from its slot without a search.
/// </summary>
internal sealed unsafe class VoiceTable
{
    public const int Capacity = SoundManager.MaxVoices;

    /// <summary>Rows 0 to Active - 1 are playing.</summary>
    public int Active;

    /// <summary>The row of each slot; -1 for a slot that plays nothing.</summary>
    public readonly int[] RowOfSlot = new int[Capacity];

    public readonly int[] Slot = new int[Capacity];
    public readonly AudioBusType[] Bus = new AudioBusType[Capacity];
    public readonly float[] Left = new float[Capacity];
    public readonly float[] Right = new float[Capacity];
    public readonly float[] TargetLeft = new float[Capacity];
    public readonly float[] TargetRight = new float[Capacity];
    public readonly float[] Cutoff = new float[Capacity];
    public readonly float[] TargetCutoff = new float[Capacity];
    public readonly float[] FilterLeft = new float[Capacity];
    public readonly float[] FilterRight = new float[Capacity];

    /// <summary>A clip voice's samples, which the mixer reads itself; null for a source voice.</summary>
    public readonly float*[] Samples = new float*[Capacity];
    public readonly int[] Channels = new int[Capacity];
    public readonly int[] Frames = new int[Capacity];

    /// <summary>Where in the clip the voice is, in the clip's frames; whole numbers at the clip's own pitch and rate.</summary>
    public readonly double[] Position = new double[Capacity];

    /// <summary>The clip's frames one mixer frame moves on: its pitch times its rate over the mixer's.</summary>
    public readonly double[] Step = new double[Capacity];
    public readonly double[] TargetStep = new double[Capacity];
    public readonly bool[] Loops = new bool[Capacity];

    /// <summary>A source voice's source, called once a block; null for a clip voice.</summary>
    public readonly ISoundSource?[] Source = new ISoundSource?[Capacity];

    /// <summary>The frames a source voice that started late has still to be passed on by before it sounds.</summary>
    public readonly long[] SkipLeft = new long[Capacity];
    public readonly bool[] Spatial = new bool[Capacity];
    public readonly long[] Start = new long[Capacity];
    public readonly long[] FadeLeft = new long[Capacity];
    public readonly long[] FadeTotal = new long[Capacity];
    public readonly long[] FadeInDone = new long[Capacity];
    public readonly long[] FadeInTotal = new long[Capacity];

    /// <summary>The frame a stop was put on; -1 for none.</summary>
    public readonly long[] StopAt = new long[Capacity];
    public readonly long[] StopFade = new long[Capacity];

    public VoiceTable()
    {
        for (int slot = 0; slot < Capacity; slot++)
        {
            RowOfSlot[slot] = -1;
        }
    }

    /// <summary>A row at the end of the playing ones for the slot; its fields are the caller's to set.</summary>
    public int Add(int slot)
    {
        int row = Active;
        Active = row + 1;
        Slot[row] = slot;
        RowOfSlot[slot] = row;
        return row;
    }

    /// <summary>Ends the row's voice: the last playing row moves into its place.</summary>
    public void RemoveAt(int row)
    {
        int last = Active - 1;
        RowOfSlot[Slot[row]] = -1;
        if (row != last)
        {
            int moved = Slot[last];
            Slot[row] = moved;
            RowOfSlot[moved] = row;
            Bus[row] = Bus[last];
            Left[row] = Left[last];
            Right[row] = Right[last];
            TargetLeft[row] = TargetLeft[last];
            TargetRight[row] = TargetRight[last];
            Cutoff[row] = Cutoff[last];
            TargetCutoff[row] = TargetCutoff[last];
            FilterLeft[row] = FilterLeft[last];
            FilterRight[row] = FilterRight[last];
            Samples[row] = Samples[last];
            Channels[row] = Channels[last];
            Frames[row] = Frames[last];
            Position[row] = Position[last];
            Step[row] = Step[last];
            TargetStep[row] = TargetStep[last];
            Loops[row] = Loops[last];
            Source[row] = Source[last];
            SkipLeft[row] = SkipLeft[last];
            Spatial[row] = Spatial[last];
            Start[row] = Start[last];
            FadeLeft[row] = FadeLeft[last];
            FadeTotal[row] = FadeTotal[last];
            FadeInDone[row] = FadeInDone[last];
            FadeInTotal[row] = FadeInTotal[last];
            StopAt[row] = StopAt[last];
            StopFade[row] = StopFade[last];
        }

        Source[last] = null;
        Samples[last] = null;
        Active = last;
    }
}
