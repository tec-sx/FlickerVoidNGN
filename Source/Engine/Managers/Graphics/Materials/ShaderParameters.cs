using System.Collections.Generic;

namespace Straylight.Engine.Managers.Graphics.Materials;

/// <summary>
/// The parameters a shader declares, which the content build writes to <c>Name.slparams</c> beside its compiled stages; materials
/// pack their values in this order (<see cref="MaterialLayout"/>).
/// </summary>
public sealed class ShaderParameters
{
    public const string Extension = ".slparams";

    public List<ShaderParameter> Parameters { get; set; } = new List<ShaderParameter>();
}
