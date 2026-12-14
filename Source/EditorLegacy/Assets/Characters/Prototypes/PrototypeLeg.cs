namespace FlickerVoid.EditorLegacy.Assets.Characters.Prototypes;

/// <summary>A leg of a prototype body as the gait moves it: its two bones, the joint they reach with, what touches the ground, and when in the cycle it lands.</summary>
internal sealed record PrototypeLeg(int Top, int Middle, int End, int Contact, float Phase);
