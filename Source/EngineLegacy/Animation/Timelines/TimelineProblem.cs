namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>
/// Something in a timeline that can't work as it stands, which compiling it tells without refusing it: the sentence, and the lane
/// and clip (in the file's order) it is about, -1 for the timeline as a whole.
/// </summary>
public sealed record TimelineProblem(string Text, int Lane = -1, int Clip = -1);
