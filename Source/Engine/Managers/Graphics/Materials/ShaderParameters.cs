using System.Collections.Generic;

namespace Straylight.Engine.Managers.Graphics.Materials;

/// <summary>
/// The parameters a shader declares, which the content build writes to <c>Name.fvparams</c> beside its compiled stages; materials
/// pack their values in this order (<see cref="MaterialLayout"/>).
/// </summary>
public sealed class ShaderParameters
{
    public const string Extension = ".fvparams";

    public List<ShaderParameter> Parameters { get; set; } = new List<ShaderParameter>();
}
