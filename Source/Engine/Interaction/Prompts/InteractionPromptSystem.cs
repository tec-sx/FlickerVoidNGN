using System.Numerics;

using Arch.Core;

using FlickerVoid.Engine.Interaction.Interactables;
using FlickerVoid.Engine.Interaction.Interactors;
using FlickerVoid.Engine.Rendering.Cameras;
using FlickerVoid.Engine.Rendering.Extraction;
using FlickerVoid.Engine.Runtime.Data;
using FlickerVoid.Engine.Runtime.Entities;
using FlickerVoid.Engine.Runtime.Events;
using FlickerVoid.Engine.Runtime.Services;

namespace FlickerVoid.Engine.Interaction.Prompts;

/// <summary>
/// Keeps each <see cref="InteractionPrompt"/>'s <see cref="ActivePrompt"/> up with its interactor, as the Unreal UI component fed its
/// widget: the focus and its indicator by type, the offers (none for an interactable that hides them), the mode's overlay, the
/// interaction's progress and how it ended; and finds where on the screen the focus indicator goes.
/// </summary>
public sealed class InteractionPromptSystem
{
    private readonly World _world;
    private readonly EventBus _events;
    private readonly IServiceRegistry _services;
    private readonly InteractionSystem _interaction;

    public InteractionPromptSystem(World world, EventBus events, EntityLifecycle lifecycle, IServiceRegistry services, InteractionSystem interaction)
    {
        _world = world;
        _events = events;
        _services = services;
        _interaction = interaction;
        ArrayRegistry.Add<ActivePrompt>();
        lifecycle.OnActivate((Entity entity, ref InteractionPrompt prompt) => Activate(entity, prompt));
        lifecycle.OnDeactivate((Entity entity, ref InteractionPrompt _) => Deactivate(entity));
        events.Handle((in FocusChangedEvent changed) => HandleFocus(changed.Interactor, changed.Target));
        events.Handle((in OffersChangedEvent changed) => HandleOffers(changed.Interactor));
        events.Handle((in InteractorModeChangedEvent changed) => HandleMode(changed.Interactor));
        events.Handle((in InteractionProgressEvent progress) => HandleProgress(progress));
        events.Handle((in InteractionEndedEvent ended) => HandleEnded(ended));
    }

    public ActivePrompt? GetPrompt(Entity interactor)
    {
        if (!_world.IsAlive(interactor) || !_world.TryGet(interactor, out ActivePrompt? prompt))
        {
            return null;
        }

        return prompt;
    }

    /// <summary>
    /// Where the interactor's focus indicator goes on a screen of the size, in pixels from its top left, seen through the live camera;
    /// false without a focus or a camera, or when the point is behind the camera.
    /// </summary>
    public bool TryGetIndicatorPosition(Entity interactor, int width, int height, out Vector2 position)
    {
        position = Vector2.Zero;
        Entity focus = _interaction.GetFocus(interactor);
        if (focus == Entity.Null || ActiveCamera.Find(_world) is not RenderCamera camera)
        {
            return false;
        }

        Vector3 point = _interaction.GetFocusPoint(focus);
        CameraView view = CameraView.Create(camera.Camera, camera.Transform, width, height);
        Vector4 clip = Vector4.Transform(new Vector4(point, 1), view.ViewProjection);
        if (clip.W <= 0)
        {
            return false;
        }

        float x = ((clip.X / clip.W) + 1) * 0.5f * width;
        float y = (1 - (clip.Y / clip.W)) * 0.5f * height;
        position = new Vector2(x, y);
        return true;
    }

    private void Activate(Entity entity, InteractionPrompt prompt)
    {
        ActivePrompt active = new() { Settings = Load(prompt.Settings) };
        _world.Add(entity, active);
        HandleFocus(entity, _interaction.GetFocus(entity));
        HandleMode(entity);
    }

    private void Deactivate(Entity entity)
    {
        if (_world.Has<ActivePrompt>(entity))
        {
            _world.Remove<ActivePrompt>(entity);
        }
    }

    private InteractionUiSettings Load(string path)
    {
        if (path.Length == 0 || _services.GetService<DataAssets>() is not { } data)
        {
            return new InteractionUiSettings();
        }

        try
        {
            return data.Load<InteractionUiSettings>(path);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException)
        {
            return new InteractionUiSettings();
        }
    }

    private void HandleFocus(Entity interactor, Entity target)
    {
        if (GetPrompt(interactor) is not { } prompt)
        {
            return;
        }

        prompt.Focus = target;
        prompt.IndicatorType = default;
        if (target != Entity.Null && _world.TryGet(target, out ActiveInteractable active))
        {
            prompt.IndicatorType = active.Definition.Type;
        }

        prompt.Indicator = prompt.Settings.ResolveIndicator(prompt.IndicatorType);
        if (target == Entity.Null)
        {
            prompt.Offers = [];
        }

        _events.Send(new PromptChangedEvent(interactor));
    }

    private void HandleOffers(Entity interactor)
    {
        if (GetPrompt(interactor) is not { } prompt)
        {
            return;
        }

        IReadOnlyList<OfferView> offers = _interaction.GetOffers(interactor);
        Entity focus = _interaction.GetFocus(interactor);
        if (focus != Entity.Null && _world.TryGet(focus, out ActiveInteractable active) && !active.Definition.ShowOffers)
        {
            offers = [];
        }

        prompt.Offers = offers;
        _events.Send(new PromptChangedEvent(interactor));
    }

    private void HandleMode(Entity interactor)
    {
        if (GetPrompt(interactor) is not { } prompt)
        {
            return;
        }

        string overlay = _interaction.GetDetection(interactor)?.Overlay ?? string.Empty;
        if (overlay == prompt.Overlay)
        {
            return;
        }

        prompt.Overlay = overlay;
        _events.Send(new PromptChangedEvent(interactor));
    }

    private void HandleProgress(in InteractionProgressEvent progress)
    {
        if (GetPrompt(progress.Interactor) is not { } prompt)
        {
            return;
        }

        prompt.Action = progress.Action;
        prompt.Progress = progress.Progress;
        _events.Send(new PromptChangedEvent(progress.Interactor));
    }

    private void HandleEnded(in InteractionEndedEvent ended)
    {
        if (GetPrompt(ended.Interactor) is not { } prompt)
        {
            return;
        }

        prompt.Action = default;
        prompt.Progress = 0;
        prompt.EndedAction = ended.Action;
        prompt.EndedWell = ended.Succeeded;
        _events.Send(new PromptChangedEvent(ended.Interactor));
    }
}
