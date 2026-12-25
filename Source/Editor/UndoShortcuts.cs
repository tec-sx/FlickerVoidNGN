using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

using Straylight.Editor.Core.Undo;
using Straylight.Editor.Inspector;

namespace Straylight.Editor;

/// <summary>
/// Gives a window or a docked editor undo and redo over the history of the document it shows: Ctrl+Z undoes, Ctrl+Y and Ctrl+Shift+Z redo, and a
/// number box dragged in it is recorded as one step.
/// </summary>
public static class UndoShortcuts
{
    public static void Attach(Control window, Func<UndoHistory?> findHistory)
    {
        UndoHistory? dragged = null;
        window.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel | RoutingStrategies.Bubble);
        window.AddHandler(DragNumberBox.DragStartedEvent, (_, _) =>
        {
            dragged = findHistory();
            dragged?.BeginGroup("Drag value");
        });
        window.AddHandler(DragNumberBox.DragCompletedEvent, (_, _) =>
        {
            dragged?.EndGroup();
            dragged = null;
        });
        window.AddHandler(DragNumberBox.DragCancelledEvent, CancelDrag);

        void OnKeyDown(object? sender, KeyEventArgs args)
        {
            // A committed number still has keyboard focus, but the edit belongs to the document, not the text buffer.
            DragNumberBox? number = args.Source as DragNumberBox;
            if (args.Route == RoutingStrategies.Tunnel)
            {
                if (number is null || number.IsScrubbing || number.HasPendingText)
                {
                    return;
                }
            }
            else if (args.Source is TextBox)
            {
                return;
            }

            HandleKeyDown(args, findHistory);
        }

        void CancelDrag(object? sender, RoutedEventArgs args)
        {
            dragged?.CancelGroup();
            dragged = null;
        }
    }

    private static void HandleKeyDown(KeyEventArgs e, Func<UndoHistory?> findHistory)
    {
        if (e.Handled || !e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            return;
        }

        bool shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        bool undo = e.Key == Key.Z && !shift;
        bool redo = e.Key == Key.Y || (e.Key == Key.Z && shift);
        if (!undo && !redo)
        {
            return;
        }

        UndoHistory? history = findHistory();
        if (history is null)
        {
            return;
        }

        if (undo)
        {
            history.Undo();
        }
        else
        {
            history.Redo();
        }

        e.Handled = true;
    }
}
