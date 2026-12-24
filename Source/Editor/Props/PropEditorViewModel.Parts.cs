using System;
using System.Collections.Generic;
using System.Numerics;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Landscape;
using Straylight.Editor.Core.Props;
using Straylight.Editor.Creations;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Props.Files;

namespace Straylight.Editor.Props;

/// <summary>What of the prop is chosen, in the view or in the outliner, and its rows: a part with its joint, or a light.</summary>
public sealed partial class PropEditorViewModel
{
    private const string PartStart = "part.";
    private const string HelperStart = "helper.";
    private const string ByClick = "By a click";
    private const string BySwing = "By itself, it swings";
    private const string WithStart = "With ";
    private const float Centimetres = 100;
    private const float DoorOpens = 105;
    private const float SlideShare = 0.8f;
    private const string LitShade = "Extensions/Props/Materials/Lamp Shade Lit.slmat";
    private const string NoGlow = "Nothing";

    private ColorFieldViewModel? _lightColor;

    public int ChosenPart
    {
        get
        {
            for (int i = 0; i < _file.Parts.Length; i++)
            {
                if (Part is not null && Part.Id == GetPartId(i))
                {
                    return i;
                }
            }

            return -1;
        }
    }

    public int ChosenHelper
    {
        get
        {
            for (int i = 0; i < _file.Helpers.Length; i++)
            {
                if (Part is not null && Part.Id == GetHelperId(i))
                {
                    return i;
                }
            }

            return -1;
        }
    }

    public string ChosenName
    {
        get
        {
            if (Part is null)
            {
                return string.Empty;
            }

            return Part.Name;
        }
    }

    public string ChosenIcon
    {
        get
        {
            if (Part is null)
            {
                return nameof(LucideIcons.Cube);
            }

            return Part.Icon;
        }
    }

    public bool HasChosen
    {
        get { return Part is not null; }
    }

    public bool IsPartChosen
    {
        get { return ChosenPart >= 0; }
    }

    public bool IsLightChosen
    {
        get
        {
            int helper = ChosenHelper;
            return helper >= 0 && _file.Helpers[helper].Type == PropHelperType.Light;
        }
    }

    /// <summary>In centimetres, along the part's own ways.</summary>
    public double SizeAcross
    {
        get { return GetSize(0); }
        set { SetSize(0, value); }
    }

    public double SizeUp
    {
        get { return GetSize(1); }
        set { SetSize(1, value); }
    }

    public double SizeDeep
    {
        get { return GetSize(2); }
        set { SetSize(2, value); }
    }

    /// <summary>Whether what is chosen is as deep as it is wide, being round.</summary>
    public bool IsRound
    {
        get
        {
            int part = ChosenPart;
            return part >= 0 && (_file.Parts[part].ShapeType == PropShapeType.Cylinder || _file.Parts[part].ShapeType == PropShapeType.Lathe);
        }
    }

    /// <summary>In centimetres from the prop's middle, and its foot from the ground.</summary>
    public double PlaceAcross
    {
        get { return GetPlace(0); }
        set { SetPlace(0, value); }
    }

    public double PlaceUp
    {
        get { return GetPlace(1); }
        set { SetPlace(1, value); }
    }

    public double PlaceDeep
    {
        get { return GetPlace(2); }
        set { SetPlace(2, value); }
    }

    public bool HasEdges
    {
        get
        {
            int part = ChosenPart;
            return part >= 0 && (_file.Parts[part].ShapeType == PropShapeType.Box || _file.Parts[part].ShapeType == PropShapeType.Wedge);
        }
    }

    /// <summary>How far its edges are rounded, in millimetres.</summary>
    public double Bevel
    {
        get
        {
            int part = ChosenPart;
            if (part < 0)
            {
                return 0;
            }

            return Math.Round(_file.Parts[part].Bevel * 1000, 1);
        }
        set
        {
            _file.Parts[ChosenPart].Bevel = (float)value / 1000;
            Keep();
        }
    }

    public IReadOnlyList<string> PartMatters { get; }

    /// <summary>0 for the prop's own, else one more than the matter's number.</summary>
    public int PartMatterIndex
    {
        get
        {
            int part = ChosenPart;
            if (part < 0)
            {
                return 0;
            }

            return _file.Parts[part].Matter + 1;
        }
        set
        {
            int part = ChosenPart;
            if (part >= 0 && value >= 0 && value != PartMatterIndex)
            {
                _file.Parts[part].Matter = value - 1;
                Keep();
            }
        }
    }

    /// <summary>0 for one that is fixed, 1 for one that swings and 2 for one that slides.</summary>
    public int MoveIndex
    {
        get
        {
            int part = ChosenPart;
            if (part < 0)
            {
                return 0;
            }

            return (int)_file.Parts[part].Joint.Type;
        }
        set
        {
            int part = ChosenPart;
            if (part < 0 || value < 0 || value == MoveIndex)
            {
                return;
            }

            if (value == (int)PropJointType.Hinge)
            {
                PropCarpenter.Hang(_file, part, PropEdgeType.Left, DoorOpens);
            }
            else if (value == (int)PropJointType.Slider)
            {
                Bounds box = PropCarpenter.GetBox(_file);
                PropFace front = PropCarpenter.FindFront(_file, part);
                Vector3 across = Vector3.Abs(front.Normal);
                float depth = Vector3.Dot(box.Max - box.Min, across);
                PropCarpenter.Slide(_file, part, front.Normal, depth * SlideShare);
            }
            else
            {
                PropCarpenter.Fix(_file, part);
            }

            Keep();
            _stage?.ShowOpen(part);
        }
    }

    public bool Swings
    {
        get { return MoveIndex == (int)PropJointType.Hinge; }
    }

    public bool Slides
    {
        get { return MoveIndex == (int)PropJointType.Slider; }
    }

    public bool Moves
    {
        get { return MoveIndex > 0; }
    }

    /// <summary>The edge it hangs by: left, right, top or bottom.</summary>
    public int EdgeIndex
    {
        get
        {
            if (!Swings)
            {
                return 0;
            }

            return (int)PropCarpenter.FindEdge(_file, ChosenPart);
        }
        set
        {
            if (Swings && value >= 0 && value != EdgeIndex)
            {
                int part = ChosenPart;
                PropCarpenter.Hang(_file, part, (PropEdgeType)value, (float)Angle);
                Keep();
                _stage?.ShowOpen(part);
            }
        }
    }

    /// <summary>How far it swings open, in degrees.</summary>
    public double Angle
    {
        get
        {
            if (!Swings)
            {
                return 0;
            }

            float angle = _file.Parts[ChosenPart].Joint.Open;
            float degrees = float.RadiansToDegrees(angle);
            return Math.Round(degrees);
        }
        set
        {
            if (Swings)
            {
                float angle = float.DegreesToRadians((float)value);
                SetOpening(angle);
            }
        }
    }

    /// <summary>How far it slides out, in centimetres.</summary>
    public double Travel
    {
        get
        {
            if (!Slides)
            {
                return 0;
            }

            return Math.Round(_file.Parts[ChosenPart].Joint.Open * Centimetres);
        }
        set
        {
            if (Slides)
            {
                SetOpening((float)value / Centimetres);
            }
        }
    }

    /// <summary>What can open it: a click, nothing as it swings, or another part it goes with.</summary>
    public IReadOnlyList<string> Openers { get; private set; } = Array.Empty<string>();

    public string Opener
    {
        get
        {
            if (!Moves)
            {
                return ByClick;
            }

            PropJoint joint = _file.Parts[ChosenPart].Joint;
            if (joint.Drive == PropDriveType.Free)
            {
                return BySwing;
            }

            if (joint.Drive == PropDriveType.Follows && joint.Leader >= 0)
            {
                return WithStart + GetName(joint.Leader);
            }

            return ByClick;
        }
        set
        {
            if (!Moves || value is null || value == Opener)
            {
                return;
            }

            ref PropJoint joint = ref _file.Parts[ChosenPart].Joint;
            joint.Leader = -1;
            joint.Drive = PropDriveType.Toggle;
            if (value == BySwing)
            {
                joint.Drive = PropDriveType.Free;
            }

            for (int i = 0; i < _file.Parts.Length; i++)
            {
                if (value == WithStart + GetName(i))
                {
                    joint.Drive = PropDriveType.Follows;
                    joint.Leader = i;
                }
            }

            Keep();
        }
    }

    public bool CanRemove
    {
        get { return ChosenHelper >= 0 || (IsPartChosen && CountLeft(ChosenPart) > 0); }
    }

    public bool CanHollow
    {
        get
        {
            int part = ChosenPart;
            if (part < 0 || _file.Parts[part].ShapeType != PropShapeType.Box)
            {
                return false;
            }

            Vector3 size = _file.Parts[part].Size;
            return size.X >= PropCarpenter.LeastHollow && size.Y >= PropCarpenter.LeastHollow && size.Z >= PropCarpenter.LeastHollow;
        }
    }

    public ColorFieldViewModel? LightColor
    {
        get
        {
            if (!IsLightChosen)
            {
                return null;
            }

            if (_lightColor is null)
            {
                LandscapeColor color = new LandscapeColor("Colour", GetLightColor, SetLightColor);
                _lightColor = new ColorFieldViewModel(color);
            }

            _lightColor.Refresh();
            return _lightColor;
        }
    }

    public double Strength
    {
        get
        {
            PropHelper light = GetLight();
            return Math.Round(light.Intensity, 1);
        }
        set
        {
            _file.Helpers[ChosenHelper].Intensity = (float)value;
            Keep();
        }
    }

    public double Reach
    {
        get
        {
            PropHelper light = GetLight();
            return Math.Round(light.Range, 1);
        }
        set
        {
            _file.Helpers[ChosenHelper].Range = (float)value;
            Keep();
        }
    }

    /// <summary>0 for a light that shines all round, 1 for one that shines in a cone.</summary>
    public int ConeIndex
    {
        get
        {
            if (GetLight().Cone > 0)
            {
                return 1;
            }

            return 0;
        }
        set
        {
            if (IsLightChosen && value >= 0 && value != ConeIndex)
            {
                _file.Helpers[ChosenHelper].Cone = value * 35;
                Keep();
            }
        }
    }

    public bool HasCone
    {
        get { return GetLight().Cone > 0; }
    }

    /// <summary>The whole cone, in degrees.</summary>
    public double Cone
    {
        get
        {
            PropHelper light = GetLight();
            return Math.Round(light.Cone * 2);
        }
        set
        {
            _file.Helpers[ChosenHelper].Cone = (float)value / 2;
            Keep();
        }
    }

    public bool LightShadows
    {
        get { return GetLight().Shadows; }
        set
        {
            if (IsLightChosen && value != LightShadows)
            {
                _file.Helpers[ChosenHelper].Shadows = value;
                Keep();
            }
        }
    }

    public bool LightIsOn
    {
        get { return GetLight().IsOn; }
        set
        {
            if (IsLightChosen && value != LightIsOn)
            {
                _file.Helpers[ChosenHelper].IsOn = value;
                Keep();
            }
        }
    }

    /// <summary>How much it trembles as a flame does, in percent.</summary>
    public double Flicker
    {
        get
        {
            PropHelper light = GetLight();
            return Math.Round(light.Flicker * 100);
        }
        set
        {
            _file.Helpers[ChosenHelper].Flicker = (float)value / 100;
            Keep();
        }
    }

    /// <summary>The paints that can glow while the light is on, and none.</summary>
    public IReadOnlyList<string> Glows { get; private set; } = Array.Empty<string>();

    public string Glow
    {
        get
        {
            int look = GetLight().GlowLook;
            if (!IsLightChosen || look < 0)
            {
                return NoGlow;
            }

            return _file.Looks[look].Name;
        }
        set
        {
            if (!IsLightChosen || value is null || value == Glow)
            {
                return;
            }

            ref PropHelper light = ref _file.Helpers[ChosenHelper];
            light.GlowLook = _file.FindLook(value);
            light.GlowFile = string.Empty;
            if (light.GlowLook >= 0)
            {
                light.GlowFile = LitShade;
            }

            Keep();
        }
    }

    public void ChoosePart(int part)
    {
        if (part < 0)
        {
            Part = null;
            return;
        }

        string id = GetPartId(part);
        Choose(id);
    }

    public void ChooseHelper(int helper)
    {
        string id = GetHelperId(helper);
        Choose(id);
    }

    /// <summary>Paints the part chosen and what is painted as it was with another material; a paint nothing wears is left out.</summary>
    public void PaintPart(string material)
    {
        int part = ChosenPart;
        if (part < 0)
        {
            return;
        }

        string name = System.IO.Path.GetFileNameWithoutExtension(material);
        _file.Parts[part].Look = PropCarpenter.FindLook(_file, name, material);
        Keep();
    }

    /// <summary>Takes out what is chosen: a part with all that is on it, or a light. The last part stays.</summary>
    [RelayCommand]
    public void Remove()
    {
        if (!CanRemove)
        {
            return;
        }

        int helper = ChosenHelper;
        int part = ChosenPart;
        Part = null;
        if (helper >= 0)
        {
            List<PropHelper> helpers = new List<PropHelper>(_file.Helpers);
            helpers.RemoveAt(helper);
            _file.Helpers = helpers.ToArray();
        }
        else
        {
            PropCarpenter.Remove(_file, part);
        }

        Keep();
    }

    [RelayCommand]
    public void Copy()
    {
        CopyPart(false);
    }

    [RelayCommand]
    public void Mirror()
    {
        CopyPart(true);
    }

    [RelayCommand]
    public void Hollow()
    {
        int part = ChosenPart;
        if (part >= 0 && PropCarpenter.Hollow(_file, part, Vector3.UnitZ))
        {
            Keep();
        }
    }

    private static string GetIcon(in PropPart part)
    {
        if (part.Joint.Type == PropJointType.Hinge)
        {
            return nameof(LucideIcons.Door);
        }

        if (part.Joint.Type == PropJointType.Slider)
        {
            return nameof(LucideIcons.Drawer);
        }

        if (part.ShapeType == PropShapeType.Cylinder || part.ShapeType == PropShapeType.Lathe)
        {
            return nameof(LucideIcons.Cylinder);
        }

        if (part.ShapeType == PropShapeType.Wedge)
        {
            return nameof(LucideIcons.Wedge);
        }

        return nameof(LucideIcons.Cube);
    }

    private static string GetIcon(PropHelperType type)
    {
        if (type == PropHelperType.Light)
        {
            return nameof(LucideIcons.PointLight);
        }

        if (type == PropHelperType.Sound)
        {
            return nameof(LucideIcons.Volume);
        }

        if (type == PropHelperType.Grip)
        {
            return nameof(LucideIcons.Hand);
        }

        return nameof(LucideIcons.Pin);
    }

    private static string GetShapeName(PropShapeType type)
    {
        if (type == PropShapeType.Box)
        {
            return "Box";
        }

        if (type == PropShapeType.Cylinder)
        {
            return "Cylinder";
        }

        if (type == PropShapeType.Wedge)
        {
            return "Wedge";
        }

        if (type == PropShapeType.Lathe)
        {
            return "Turned";
        }

        return "Shape";
    }

    private string GetPartId(int part)
    {
        return PartStart + _file.Parts[part].Id;
    }

    private string GetHelperId(int helper)
    {
        return HelperStart + _file.Helpers[helper].Name;
    }

    // "Door.2" is told as "Door 2", and one without a name by its shape.
    private string GetName(int part)
    {
        string name = _file.Parts[part].Name;
        string number = _file.Parts[part].Id.ToString();
        if (name.Length == 0 || name == "Part." + number)
        {
            return GetShapeName(_file.Parts[part].ShapeType) + " " + number;
        }

        return name.Replace('.', ' ');
    }

    private void ListParts()
    {
        List<CreationPart> rows = new List<CreationPart>();
        List<string> openers = new List<string>();
        openers.Add(ByClick);
        openers.Add(BySwing);
        AddRows(rows, -1, 0);
        for (int i = 0; i < _file.Parts.Length; i++)
        {
            if (_file.Parts[i].Joint.Type != PropJointType.None && i != ChosenPart)
            {
                string name = GetName(i);
                openers.Add(WithStart + name);
            }
        }

        for (int i = 0; i < _file.Helpers.Length; i++)
        {
            PropHelper helper = _file.Helpers[i];
            string id = GetHelperId(i);
            string name = helper.Name.Replace('.', ' ');
            string icon = GetIcon(helper.Type);
            CreationPart row = new CreationPart(id, name, icon, string.Empty, 0);
            rows.Add(row);
        }

        List<string> glows = new List<string>();
        glows.Add(NoGlow);
        for (int i = 0; i < _file.Looks.Length; i++)
        {
            glows.Add(_file.Looks[i].Name);
        }

        if (!IsSame(openers, Openers))
        {
            Openers = openers;
        }

        if (!IsSame(glows, Glows))
        {
            Glows = glows;
        }

        if (!IsSame(rows))
        {
            string chosen = string.Empty;
            if (Part is not null)
            {
                chosen = Part.Id;
            }

            Parts = rows;
            Choose(chosen);
        }
    }

    // A part, and under it what is on it.
    private void AddRows(List<CreationPart> rows, int parent, int depth)
    {
        for (int i = 0; i < _file.Parts.Length; i++)
        {
            if (_file.Parts[i].Parent != parent)
            {
                continue;
            }

            string note = string.Empty;
            if (_file.Parts[i].Joint.Type == PropJointType.Hinge)
            {
                note = "swings";
            }
            else if (_file.Parts[i].Joint.Type == PropJointType.Slider)
            {
                note = "slides";
            }

            string id = GetPartId(i);
            string name = GetName(i);
            string icon = GetIcon(in _file.Parts[i]);
            CreationPart row = new CreationPart(id, name, icon, note, depth);
            rows.Add(row);
            AddRows(rows, i, depth + 1);
        }
    }

    private static bool IsSame(List<string> names, IReadOnlyList<string> others)
    {
        if (names.Count != others.Count)
        {
            return false;
        }

        for (int i = 0; i < names.Count; i++)
        {
            if (names[i] != others[i])
            {
                return false;
            }
        }

        return true;
    }

    // A list that says the same is kept, so a drag does not build the outliner's rows again each frame.
    private bool IsSame(List<CreationPart> rows)
    {
        if (rows.Count != Parts.Count)
        {
            return false;
        }

        for (int i = 0; i < rows.Count; i++)
        {
            CreationPart row = rows[i];
            CreationPart other = Parts[i];
            if (row.Id != other.Id || row.Note != other.Note || row.Name != other.Name || row.Icon != other.Icon || row.Margin != other.Margin)
            {
                return false;
            }
        }

        return true;
    }

    private int CountLeft(int part)
    {
        int left = 0;
        for (int i = 0; i < _file.Parts.Length; i++)
        {
            if (!PropCarpenter.IsOn(_file, i, part))
            {
                left++;
            }
        }

        return left;
    }

    private void CopyPart(bool mirrored)
    {
        int part = ChosenPart;
        if (part < 0)
        {
            return;
        }

        int copy = PropCarpenter.Copy(_file, part, mirrored);
        string id = GetPartId(copy);
        Keep();
        Choose(id);
    }

    private double GetSize(int axis)
    {
        int part = ChosenPart;
        if (part < 0)
        {
            return 0;
        }

        Bounds box = _file.Parts[part].Shape.GetBounds();
        return Math.Round((box.Max[axis] - box.Min[axis]) * Centimetres, 1);
    }

    private void SetSize(int axis, double value)
    {
        int part = ChosenPart;
        if (part >= 0 && value != GetSize(axis))
        {
            PropCarpenter.Resize(_file, part, axis, 0, (float)value / Centimetres);
            Keep();
        }
    }

    private double GetPlace(int axis)
    {
        int part = ChosenPart;
        if (part < 0)
        {
            return 0;
        }

        return Math.Round(_file.Parts[part].Place.Translation[axis] * Centimetres, 1);
    }

    private void SetPlace(int axis, double value)
    {
        int part = ChosenPart;
        if (part < 0 || value == GetPlace(axis))
        {
            return;
        }

        Vector3 moves = Vector3.Zero;
        moves[axis] = ((float)value / Centimetres) - _file.Parts[part].Place.Translation[axis];
        Matrix4x4 way = Matrix4x4.CreateTranslation(moves);
        PropCarpenter.Move(_file, part, in way);
        Keep();
    }

    private void SetOpening(float opening)
    {
        int part = ChosenPart;
        ref PropJoint joint = ref _file.Parts[part].Joint;
        joint.Max = opening;
        joint.Open = opening;
        Keep();
        _stage?.ShowOpen(part);
    }

    private PropHelper GetLight()
    {
        int helper = ChosenHelper;
        if (helper < 0)
        {
            return default;
        }

        return _file.Helpers[helper];
    }

    private Vector3 GetLightColor()
    {
        return GetLight().Color;
    }

    private void SetLightColor(Vector3 color)
    {
        int helper = ChosenHelper;
        if (helper >= 0)
        {
            _file.Helpers[helper].Color = color;
            Keep();
        }
    }
}
