using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Interaction.Interactors;

/// <summary>Sent each step an interaction is under way: how far its gesture has come, from 0 to 1, such as a hold's fill.</summary>
public readonly record struct InteractionProgressEvent(Entity Interactor, Entity Target, Tag Action, float Progress);
