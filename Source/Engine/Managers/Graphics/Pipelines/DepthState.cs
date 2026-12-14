namespace Straylight.Engine.Managers.Graphics.Pipelines;

/// <summary>Depth testing and writing of a pipeline.</summary>
public struct DepthState
{
    public static readonly DepthState Disabled = new DepthState(false, false, CompareFunction.Always);

    public bool Test;
    public bool Write;
    public CompareFunction Compare;

    public DepthState(bool test, bool write, CompareFunction compare = CompareFunction.LessEqual)
    {
        Test = test;
        Write = write;
        Compare = compare;
    }
}
