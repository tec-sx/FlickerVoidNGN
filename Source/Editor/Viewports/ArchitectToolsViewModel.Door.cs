using System;
using System.Globalization;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Architect;
using Straylight.Extensions.Presentation.Architect.Plans;

namespace Straylight.Editor.Viewports;

/// <summary>
/// The opening's kind and place actions, its door's leaves, handle, frame and window, and the cut, as the old building creator's
/// Opening, Place, Leaf, Handle, Frame and window and Cut sections had them; the same rows edit a placed opening and the next one.
/// </summary>
public sealed partial class ArchitectToolsViewModel
{
    public const int DoorKind = 0;
    public const int DoorwayKind = 1;
    public const int WindowKind = 2;

    private const float NewLeafWindow = 0.4f;
    private double _frameWidth = 0.08;

    /// <summary>The widest frame the Tool tab sets, in metres.</summary>
    public const float MaxFrame = 0.3f;

    /// <summary>Window, door or doorway, in the order of the opening buttons.</summary>
    public int KindSegment
    {
        get
        {
            return KindIndex == WindowKind ? 0 : KindIndex + 1;
        }
        set
        {
            if (value >= 0 && value <= 2)
            {
                KindIndex = value == 0 ? WindowKind : value - 1;
            }
        }
    }

    public int KindIndex
    {
        get
        {
            PlanOpening? opening = GetOpening();
            if (opening is null)
            {
                return DoorwayKind;
            }

            return GetKind(opening);
        }
        set
        {
            PlanOpening? opening = GetOpening();
            if (opening is null || _refreshing || value < 0 || value > WindowKind || value == GetKind(opening))
            {
                return;
            }

            if (value == WindowKind && opening.Anchor == OpeningAnchorType.Bottom)
            {
                opening.Anchor = OpeningAnchorType.Free;
                opening.Lift = 0.9f;
                opening.Height = 1.2f;
            }
            else if (value != WindowKind && GetKind(opening) == WindowKind)
            {
                opening.Anchor = OpeningAnchorType.Bottom;
                opening.Lift = 0;
                opening.Height = 2.1f;
            }

            opening.Door = null;
            opening.Window = value == WindowKind;
            opening.Glass = value == WindowKind;
            if (value == DoorKind)
            {
                opening.Door = new PlanDoor();
            }

            opening.HasLook = true;
            ApplyOpening("Set the opening's kind");
        }
    }

    /// <summary>Whether the opening's place along its wall shows: a placed one's; the next one goes where the wall is clicked.</summary>
    public bool ShowsAlong
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            return mode is not null && !mode.EditsDraft && mode.SelectedOpening is not null;
        }
    }

    public bool ShowsDoor
    {
        get { return GetDoor() is not null; }
    }

    public bool ShowsWindowGlass
    {
        get
        {
            PlanOpening? opening = GetOpening();
            return opening is not null && GetKind(opening) == WindowKind;
        }
    }

    public bool ShowsDoorway
    {
        get { return ShowsOpening && KindIndex == DoorwayKind; }
    }

    public bool HasFrame
    {
        get { return FrameWidth > 0.001f; }
        set
        {
            if (_refreshing || value == HasFrame)
            {
                return;
            }

            if (!value)
            {
                _frameWidth = FrameWidth;
            }

            FrameWidth = value ? _frameWidth : 0;
        }
    }

    public bool ShowsFrameWidth
    {
        get { return !ShowsDoorway || HasFrame; }
    }

    public string OpeningDimensions
    {
        get
        {
            PlanOpening? opening = GetOpening();
            if (opening is null)
            {
                return string.Empty;
            }

            return Metres(opening.Width) + " × " + Metres(opening.Height) + " m";
        }
    }

    public string FrameTitle
    {
        get
        {
            if (ShowsDoor)
            {
                return "Frame and door";
            }

            return ShowsWindowGlass ? "Frame and window" : "Frame";
        }
    }

    public string FrameSummary
    {
        get
        {
            PlanDoor? door = GetDoor();
            if (door is not null)
            {
                string count = door.HasTwoLeaves ? "Double" : "Single";
                string motion = door.Motion == DoorMotionType.Slide ? "Slide" : door.Angle.ToString("0.###", CultureInfo.InvariantCulture) + "°";
                return count + " · " + motion;
            }

            if (ShowsWindowGlass)
            {
                return WindowGlass ? "Glass on" : "No glass";
            }

            return HasFrame ? "Framed" : "Unframed";
        }
    }

    public bool ShowsCut
    {
        get { return ShowsAlong || ShowsDoor; }
    }

    public string PlacementSummary
    {
        get
        {
            OpeningAnchorType anchor = (OpeningAnchorType)AnchorIndex;
            return anchor.ToString();
        }
    }

    public string HandleSummary
    {
        get
        {
            PlanDoor? door = GetDoor();
            if (door is null)
            {
                return string.Empty;
            }

            if (!ShowsHandleHeight)
            {
                return Metres(door.HandleInset) + " inset";
            }

            return Metres(door.HandleHeight) + " high";
        }
    }

    public bool ShowsHandleHeight
    {
        get
        {
            PlanDoor? door = GetDoor();
            if (door is null || door.HasTwoLeaves)
            {
                return true;
            }

            return IsSwing ? door.Hinge != DoorHingeType.Top : door.Slide != DoorSlideType.Up;
        }
    }

    public string LeafWindowSummary
    {
        get
        {
            PlanDoor? door = GetDoor();
            if (door is null || !HasLeafWindow)
            {
                return "None";
            }

            return Metres(door.WindowWidth) + " × " + Metres(door.WindowHeight) + " m";
        }
    }

    public string CutSummary
    {
        get
        {
            if (ShowsAlong)
            {
                return IsMisfit ? "Does not fit" : "Fits its wall";
            }

            return Metres((float)DoorMargin) + " margin";
        }
    }

    /// <summary>Single or double.</summary>
    public int LeavesIndex
    {
        get
        {
            PlanDoor? door = GetDoor();
            if (door is not null && door.HasTwoLeaves)
            {
                return 1;
            }

            return 0;
        }
        set
        {
            PlanDoor? door = GetDoor();
            if (door is not null && !_refreshing && value >= 0 && value <= 1 && value != LeavesIndex)
            {
                door.Double = value == 1;
                EnsureLeafCount(door);
                ApplyOpening("Set the door's leaves");
            }
        }
    }

    /// <summary>Swing or slide.</summary>
    public int MotionIndex
    {
        get
        {
            PlanDoor? door = GetDoor();
            if (door is null)
            {
                return 0;
            }

            return (int)door.Motion;
        }
        set
        {
            PlanDoor? door = GetDoor();
            if (door is not null && !_refreshing && value >= 0 && value <= (int)DoorMotionType.Slide && value != MotionIndex)
            {
                door.Double = door.HasTwoLeaves;
                door.Motion = (DoorMotionType)value;
                EnsureLeafCount(door);
                ApplyOpening("Set how the door moves");
            }
        }
    }

    public bool IsSwing
    {
        get
        {
            PlanDoor? door = GetDoor();
            return door is not null && door.Motion == DoorMotionType.Swing;
        }
    }

    public bool ShowsHinge
    {
        get
        {
            PlanDoor? door = GetDoor();
            return door is not null && door.Motion == DoorMotionType.Swing && !door.HasTwoLeaves;
        }
    }

    public bool ShowsSlide
    {
        get
        {
            PlanDoor? door = GetDoor();
            return door is not null && door.Motion == DoorMotionType.Slide && !door.HasTwoLeaves;
        }
    }

    /// <summary>Left, right or top, seen from the side it opens to.</summary>
    public int HingeIndex
    {
        get
        {
            PlanDoor? door = GetDoor();
            if (door is null)
            {
                return 1;
            }

            return (int)door.Hinge;
        }
        set
        {
            PlanDoor? door = GetDoor();
            if (door is not null && !_refreshing && value >= 0 && value <= (int)DoorHingeType.Top && value != HingeIndex)
            {
                door.Double = door.HasTwoLeaves;
                door.Hinge = (DoorHingeType)value;
                ApplyOpening("Set the door's hinge");
            }
        }
    }

    /// <summary>Left, right or up, seen from the side it slides on.</summary>
    public int SlideIndex
    {
        get
        {
            PlanDoor? door = GetDoor();
            if (door is null)
            {
                return 0;
            }

            return (int)door.Slide;
        }
        set
        {
            PlanDoor? door = GetDoor();
            if (door is not null && !_refreshing && value >= 0 && value <= (int)DoorSlideType.Up && value != SlideIndex)
            {
                door.Double = door.HasTwoLeaves;
                door.Slide = (DoorSlideType)value;
                ApplyOpening("Set where the door slides");
            }
        }
    }

    /// <summary>Out of the wall's outer side, or in.</summary>
    public int OpensIndex
    {
        get
        {
            PlanDoor? door = GetDoor();
            if (door is null || door.Outward)
            {
                return 0;
            }

            return 1;
        }
        set
        {
            PlanDoor? door = GetDoor();
            if (door is not null && !_refreshing && value >= 0)
            {
                door.Outward = value == 0;
                ApplyOpening("Set where the door opens");
            }
        }
    }

    public double DoorAngle
    {
        get { return GetDoorNumber(0); }
        set { SetDoorNumber(0, value, "Set the door's angle"); }
    }

    public double LeafThickness
    {
        get { return GetDoorNumber(1); }
        set { SetDoorNumber(1, value, "Set the leaf's thickness"); }
    }

    public double HandleHeight
    {
        get { return GetDoorNumber(2); }
        set { SetDoorNumber(2, value, "Move the handle"); }
    }

    public double HandleInset
    {
        get { return GetDoorNumber(3); }
        set { SetDoorNumber(3, value, "Move the handle"); }
    }

    public double DoorMargin
    {
        get { return GetDoorNumber(4); }
        set { SetDoorNumber(4, value, "Set the door's margin"); }
    }

    public double LeafWindowWidth
    {
        get { return GetDoorNumber(5); }
        set { SetDoorNumber(5, value, "Set the leaf's window"); }
    }

    public double LeafWindowHeight
    {
        get { return GetDoorNumber(6); }
        set { SetDoorNumber(6, value, "Set the leaf's window"); }
    }

    public double LeafWindowFrom
    {
        get { return GetDoorNumber(7); }
        set { SetDoorNumber(7, value, "Set the leaf's window"); }
    }

    /// <summary>Whether each leaf has a window.</summary>
    public bool HasLeafWindow
    {
        get
        {
            PlanDoor? door = GetDoor();
            return door is not null && door.WindowWidth > 0;
        }
        set
        {
            PlanDoor? door = GetDoor();
            PlanOpening? opening = GetOpening();
            if (door is null || opening is null || _refreshing)
            {
                return;
            }

            door.WindowWidth = 0;
            if (value)
            {
                float leaf = opening.Width;
                if (door.Double)
                {
                    leaf = opening.Width / 2;
                }

                door.WindowWidth = MathF.Min(NewLeafWindow, leaf * 0.6f);
            }

            ApplyOpening("Set the leaf's window");
        }
    }

    public bool LeafGlass
    {
        get
        {
            PlanDoor? door = GetDoor();
            return door is not null && door.Glass;
        }
        set
        {
            PlanDoor? door = GetDoor();
            if (door is not null && !_refreshing)
            {
                door.Glass = value;
                ApplyOpening("Set the leaf's glass");
            }
        }
    }

    /// <summary>Whether a window has a pane of glass to see through; without one it is an open hole.</summary>
    public bool WindowGlass
    {
        get
        {
            PlanOpening? opening = GetOpening();
            return opening is not null && opening.Glass;
        }
        set
        {
            PlanOpening? opening = GetOpening();
            if (opening is not null && !_refreshing)
            {
                opening.Glass = value;
                opening.HasLook = true;
                ApplyOpening("Set the window's glass");
            }
        }
    }

    /// <summary>How wide the frame round the opening is; 0 has none.</summary>
    public double FrameWidth
    {
        get
        {
            PlanOpening? opening = GetOpening();
            if (opening is null)
            {
                return 0;
            }

            return opening.Frame;
        }
        set
        {
            PlanOpening? opening = GetOpening();
            if (opening is not null && !_refreshing)
            {
                opening.Frame = (float)Math.Clamp(value, 0, MaxFrame);
                opening.HasLook = true;
                ApplyOpening("Set the frame");
            }
        }
    }

    /// <summary>Whether the opening fits its wall, and what is wrong when it doesn't.</summary>
    public string Fits
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            PlanOpening? opening = GetOpening();
            if (mode is null || opening is null || mode.EditsDraft)
            {
                return string.Empty;
            }

            string misfit = PlanEdits.GetMisfit(mode.Plan, mode.Storey, opening, mode.Clearance);
            if (misfit.Length == 0)
            {
                return "yes";
            }

            return "no: " + misfit;
        }
    }

    public bool IsMisfit
    {
        get
        {
            string fits = Fits;
            return fits.Length > 0 && fits != "yes";
        }
    }

    /// <summary>Sets the opening on the floor: anchored at the bottom.</summary>
    [RelayCommand]
    public void PutOnFloor()
    {
        PlanOpening? opening = GetOpening();
        if (opening is null)
        {
            return;
        }

        opening.Anchor = OpeningAnchorType.Bottom;
        opening.Lift = 0;
        ApplyOpening("Put the opening on the floor");
    }

    /// <summary>Slides the picked opening to its wall's middle.</summary>
    [RelayCommand]
    public void CentreOnWall()
    {
        ArchitectMode? mode = _viewport.Architect;
        if (mode is null)
        {
            return;
        }

        PlanOpening? opening = mode.SelectedOpening;
        if (opening is null)
        {
            return;
        }

        PlanWall? wall = mode.Storey.FindWall(opening.Wall);
        if (wall is null)
        {
            return;
        }

        opening.Along = PlanEdits.GetLength(mode.Storey, wall) / 2;
        mode.Apply("Centre the opening on its wall");
    }

    /// <summary>Takes the picked part out of the building: a door goes with its fitting.</summary>
    [RelayCommand]
    public void RemovePart()
    {
        DeleteSelected();
    }

    private PlanDoor? GetDoor()
    {
        PlanOpening? opening = GetOpening();
        if (opening is null)
        {
            return null;
        }

        return opening.Door;
    }

    // Top hinges and upward slides always make one leaf, even when an earlier motion left Double set.
    private static void EnsureLeafCount(PlanDoor door)
    {
        if (!door.Double || door.HasTwoLeaves)
        {
            return;
        }

        if (door.Motion == DoorMotionType.Swing)
        {
            door.Hinge = DoorHingeType.Left;
        }
        else
        {
            door.Slide = DoorSlideType.Left;
        }
    }

    private static int GetKind(PlanOpening opening)
    {
        if (opening.Door is not null)
        {
            return DoorKind;
        }

        if (opening.Window)
        {
            return WindowKind;
        }

        return DoorwayKind;
    }

    private static string GetKindName(PlanOpening opening)
    {
        int kind = GetKind(opening);
        if (kind == DoorKind)
        {
            return "Door";
        }

        if (kind == WindowKind)
        {
            return "Window";
        }

        return "Doorway";
    }

    // The door's numbers by their place: angle, thickness, handle height, handle inset, margin, window width, height and from.
    private double GetDoorNumber(int which)
    {
        PlanDoor? door = GetDoor();
        if (door is null)
        {
            return 0;
        }

        if (which == 0)
        {
            return door.Angle;
        }

        if (which == 1)
        {
            return door.Thickness;
        }

        if (which == 2)
        {
            return door.HandleHeight;
        }

        if (which == 3)
        {
            return door.HandleInset;
        }

        if (which == 4)
        {
            return door.Margin;
        }

        if (which == 5)
        {
            return door.WindowWidth;
        }

        if (which == 6)
        {
            return door.WindowHeight;
        }

        return door.WindowFrom;
    }

    private void SetDoorNumber(int which, double value, string name)
    {
        PlanDoor? door = GetDoor();
        if (door is null || _refreshing)
        {
            return;
        }

        float number = (float)value;
        if (which == 0)
        {
            door.Angle = Math.Clamp(number, 1, 179);
        }
        else if (which == 1)
        {
            door.Thickness = Math.Max(number, 0.01f);
        }
        else if (which == 2)
        {
            door.HandleHeight = Math.Max(number, 0);
        }
        else if (which == 3)
        {
            door.HandleInset = Math.Max(number, 0);
        }
        else if (which == 4)
        {
            door.Margin = Math.Clamp(number, 0, 0.5f);
        }
        else if (which == 5)
        {
            door.WindowWidth = Math.Max(number, 0.05f);
        }
        else if (which == 6)
        {
            door.WindowHeight = Math.Max(number, 0.05f);
        }
        else
        {
            door.WindowFrom = Math.Max(number, 0);
        }

        ApplyOpening(name);
    }
}
