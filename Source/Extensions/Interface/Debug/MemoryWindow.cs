using Hexa.NET.ImGui;
using Straylight.Engine;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Services.Memory;

namespace Straylight.Extensions.Interface.Debug;

/// <summary>What memory holds: the collector's and its collections, the native memory by who holds it, and the GPU's with what the driver allows.</summary>
public sealed class MemoryWindow : DebugWindow
{
    private const double Megabyte = 1 << 20;

    private static readonly string[] Holders = new string[] { "Files", "Meshes", "Textures", "Sound", "Other" };

    private readonly EngineCore _engine;

    public MemoryWindow(EngineCore engine)
        : base("Memory", "Engine")
    {
        _engine = engine;
    }

    public override void Draw()
    {
        MemoryStatistics memory = new MemoryStatistics();
        _engine.Memory.GetStatistics(ref memory);
        DebugText line = DebugText.Line;
        line.Add("Collected ").Add(memory.ManagedBytes / Megabyte, "0.0").Add(" MB, ").Add(memory.FrameAllocatedBytes).Add(" bytes last frame").Draw();
        line.Add("Collections ").Add(memory.Gen0Collections).Add(", ").Add(memory.Gen1Collections).Add(", ").Add(memory.Gen2Collections)
            .Add(", while held ").Add(memory.CollectionsWhileHeld).Add(", paused ").Add(memory.PauseTotal.TotalMilliseconds, "0.0").Add(" ms").Draw();
        line.Add("Native ").Add(memory.NativeBytes / Megabyte, "0.0").Add(" MB").Draw();
        for (int i = 0; i < Holders.Length; i++)
        {
            long bytes = memory.GetNativeBytes((MemoryTagType)i);
            line.Add(Holders[i]).Add(" ").Add(bytes / Megabyte, "0.0").Add(" MB").Draw();
        }

        if (_engine.Graphics is null)
        {
            return;
        }

        ImGui.Separator();
        GpuMemoryStatistics gpu = new GpuMemoryStatistics();
        _engine.Graphics.Device.GetMemory(ref gpu);
        line.Add("GPU ").Add(gpu.UsedBytes / Megabyte, "0.0").Add(" MB in ").Add(gpu.Objects).Add(" buffers and textures").Draw();
        line.Add("Blocks ").Add(gpu.Blocks).Add(", ").Add(gpu.BlockBytes / Megabyte, "0.0").Add(" MB").Draw();
        if (gpu.BudgetBytes > 0)
        {
            line.Add("Program ").Add(gpu.ProgramBytes / Megabyte, "0").Add(" of ").Add(gpu.BudgetBytes / Megabyte, "0").Add(" MB allowed").Draw();
        }
    }
}
