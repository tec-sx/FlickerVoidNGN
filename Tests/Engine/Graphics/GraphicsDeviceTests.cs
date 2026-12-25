using System.Numerics;
using System.Runtime.InteropServices;
using BCnEncoder.Shared;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Resources;
using Straylight.Engine.Graphics.Samplers;
using Straylight.Engine.Graphics.Textures;
using MemoryPropertyFlags = Silk.NET.Vulkan.MemoryPropertyFlags;

namespace Straylight.Engine.Graphics.Tests;

public sealed class GraphicsDeviceTests : IDisposable
{
    private static readonly Vector4 Blue = new Vector4(0, 0, 1, 1);
    private static readonly Vector4 Red = new Vector4(1, 0, 0, 1);
    private static readonly uint BluePixel = GraphicsDeviceTestsBuilder.Rgba(0, 0, 255, 255);
    private static readonly uint RedPixel = GraphicsDeviceTestsBuilder.Rgba(255, 0, 0, 255);

    private GraphicsDeviceTestsBuilder? _builder;

    public void Dispose()

    {

        _builder?.Dispose();

    }

    [Fact]
    public void ReportsItsAdapter()
    {
        using GraphicsDevice device = CreateDevice();

        device.AdapterName.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void ReportsItsMemoryAndWhatItHasAllocated()
    {
        using GraphicsDevice device = CreateDevice();
        GraphicsInfo info = device.GetInfo();
        GpuMemoryStatistics before = new GpuMemoryStatistics();
        GpuMemoryStatistics during = new GpuMemoryStatistics();
        GpuMemoryStatistics after = new GpuMemoryStatistics();
        BufferDescription description = new BufferDescription(1 << 20, BufferUsage.ShaderRead);
        device.WaitIdle();
        device.GetMemory(ref before);

        GpuBuffer buffer = device.CreateBuffer(description);
        device.GetMemory(ref during);
        buffer.Dispose();
        device.WaitIdle();
        device.GetMemory(ref after);

        info.AdapterName.Should().Be(device.AdapterName);
        info.ApiVersion.Should().MatchRegex(@"^1\.\d+\.\d+$");
        info.DeviceMemoryBytes.Should().BeGreaterThan(0);
        during.UsedBytes.Should().BeGreaterThanOrEqualTo(before.UsedBytes + (1 << 20));
        during.Objects.Should().Be(before.Objects + 1);
        during.Blocks.Should().Be(before.Blocks, "it shares a block with what was there");
        after.UsedBytes.Should().BeLessThanOrEqualTo(during.UsedBytes - (1 << 20));
        after.Objects.Should().Be(before.Objects);
    }

    [Fact]
    public void CopiesInitialBufferDataToTheGpu()
    {
        using GraphicsDevice device = CreateDevice();
        byte[] data = new byte[256];
        for (int value = 0; value < data.Length; value++)
        {
            data[value] = (byte)value;
        }
        BufferDescription gpuDescription = new BufferDescription(data.Length, BufferUsage.CopySource);
        BufferDescription readbackDescription = new BufferDescription(data.Length, BufferUsage.CopyDestination, MemoryLocation.Readback);
        using GpuBuffer gpu = device.CreateBuffer(gpuDescription, data);
        using GpuBuffer readback = device.CreateBuffer(readbackDescription);
        using CommandList commands = device.CreateCommandList();

        commands.Begin();
        commands.Barrier(gpu, ResourceState.CopySource);
        commands.CopyBuffer(gpu, 0, readback, 0, data.Length);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();

        byte[] read = new byte[data.Length];
        readback.Read(read);
        read.Should().Equal(data);
    }

    [Fact]
    public void ReadbackBuffersTakeCachedMemoryWhereTheDeviceHasIt()
    {
        using GraphicsDevice device = CreateDevice();
        MemoryPropertyFlags cached = MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit | MemoryPropertyFlags.HostCachedBit;
        BufferDescription description = new BufferDescription(4096, BufferUsage.CopyDestination, MemoryLocation.Readback);
        using GpuBuffer readback = device.CreateBuffer(description);

        bool offered = device.Memory.HasType(cached);
        bool taken = (readback.MemoryFlags & MemoryPropertyFlags.HostCachedBit) != 0;

        taken.Should().Be(offered, "the CPU reads a readback buffer, and uncached memory reads it many times slower");
    }

    [Fact]
    public void UploadBuffersTakeCpuWrites()
    {
        using GraphicsDevice device = CreateDevice();
        byte[] data = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
        BufferDescription uploadDescription = new BufferDescription(16, BufferUsage.CopySource, MemoryLocation.Upload);
        BufferDescription readbackDescription = new BufferDescription(8, BufferUsage.CopyDestination, MemoryLocation.Readback);
        using GpuBuffer upload = device.CreateBuffer(uploadDescription);
        using GpuBuffer readback = device.CreateBuffer(readbackDescription);
        using CommandList commands = device.CreateCommandList();

        upload.Write(data, 8);
        commands.Begin();
        commands.CopyBuffer(upload, 8, readback, 0, 8);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();

        byte[] read = new byte[8];
        readback.Read(read);
        read.Should().Equal(data);
    }

    [Fact]
    public void ClearsARenderTarget()
    {
        using GraphicsDevice device = CreateDevice();
        using GpuTexture target = GraphicsDeviceTestsBuilder.CreateTarget(device);
        using CommandList commands = device.CreateCommandList();

        commands.Begin();
        GraphicsDeviceTestsBuilder.BeginRendering(commands, target, Red);
        commands.EndRendering();
        commands.End();
        device.Submit(commands);

        uint[] pixels = GraphicsDeviceTestsBuilder.ReadPixels(device, target);
        pixels.Should().AllBeEquivalentTo(RedPixel);
    }

    [Fact]
    public void ClearsARectangleOfTheColorBeingDrawn()
    {
        using GraphicsDevice device = CreateDevice();
        using GpuTexture target = GraphicsDeviceTestsBuilder.CreateTarget(device);
        using CommandList commands = device.CreateCommandList();

        commands.Begin();
        GraphicsDeviceTestsBuilder.BeginRendering(commands, target, Red);
        commands.ClearColor(1, 2, 2, 1, Blue);
        commands.EndRendering();
        commands.End();
        device.Submit(commands);

        uint[] pixels = GraphicsDeviceTestsBuilder.ReadPixels(device, target);
        int size = GraphicsDeviceTestsBuilder.TargetSize;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool inside = y == 2 && x >= 1 && x < 3;
                uint expected = RedPixel;
                if (inside)
                {
                    expected = BluePixel;
                }

                pixels[y * size + x].Should().Be(expected, "pixel ({0}, {1}) is {2} the rectangle", x, y, inside ? "inside" : "outside");
            }
        }
    }

    [Fact]
    public void CopiesATextureIntoOneOfTheSameSizeAndAnotherFormatOfTheSameBytes()
    {
        using GraphicsDevice device = CreateDevice();
        TextureDescription sourceDescription = new TextureDescription(GraphicsDeviceTestsBuilder.TargetSize, GraphicsDeviceTestsBuilder.TargetSize, PixelFormat.Rgba8UNormSrgb, TextureUsage.RenderTarget | TextureUsage.CopySource);
        using GpuTexture source = device.CreateTexture(sourceDescription);
        TextureDescription destinationDescription = sourceDescription with { Format = PixelFormat.Rgba8UNorm, Usage = TextureUsage.CopyDestination | TextureUsage.CopySource | TextureUsage.ShaderRead };
        using GpuTexture destination = device.CreateTexture(destinationDescription);
        using CommandList commands = device.CreateCommandList();

        commands.Begin();
        GraphicsDeviceTestsBuilder.BeginRendering(commands, source, Red);
        commands.EndRendering();
        commands.Barrier(source, ResourceState.CopySource);
        commands.Barrier(destination, ResourceState.CopyDestination);
        commands.CopyTexture(source, destination);
        commands.End();
        device.Submit(commands);

        uint[] pixels = GraphicsDeviceTestsBuilder.ReadPixels(device, destination);
        pixels.Should().AllBeEquivalentTo(RedPixel, "the bytes are copied as they are, without converting between formats");
    }

    [Fact]
    public void CopiesASmallerTextureIntoACornerOfALargerOne()
    {
        using GraphicsDevice device = CreateDevice();
        const int Small = GraphicsDeviceTestsBuilder.TargetSize / 2;
        TextureDescription sourceDescription = new TextureDescription(Small, Small, PixelFormat.Rgba8UNorm, TextureUsage.RenderTarget | TextureUsage.CopySource);
        using GpuTexture source = device.CreateTexture(sourceDescription);
        TextureDescription destinationDescription = new TextureDescription(GraphicsDeviceTestsBuilder.TargetSize, GraphicsDeviceTestsBuilder.TargetSize, PixelFormat.Rgba8UNorm, TextureUsage.RenderTarget | TextureUsage.CopyDestination | TextureUsage.CopySource);
        using GpuTexture destination = device.CreateTexture(destinationDescription);
        using CommandList commands = device.CreateCommandList();

        commands.Begin();
        GraphicsDeviceTestsBuilder.BeginRendering(commands, source, Red);
        commands.EndRendering();
        GraphicsDeviceTestsBuilder.BeginRendering(commands, destination, Blue);
        commands.EndRendering();
        commands.Barrier(source, ResourceState.CopySource);
        commands.Barrier(destination, ResourceState.CopyDestination);
        commands.CopyTexture(source, destination, Small, Small);
        commands.End();
        device.Submit(commands);

        uint[] pixels = GraphicsDeviceTestsBuilder.ReadPixels(device, destination);
        int size = GraphicsDeviceTestsBuilder.TargetSize;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool inCorner = x >= Small && y >= Small;
                uint expected = inCorner ? RedPixel : BluePixel;
                pixels[(y * size) + x].Should().Be(expected, $"pixel {x},{y} is {(inCorner ? "inside" : "outside")} the copied corner");
            }
        }
    }

    [Fact]
    public void CopiesARectangleToTheSamePlaceInAnotherTexture()
    {
        using GraphicsDevice device = CreateDevice();
        const int Half = GraphicsDeviceTestsBuilder.TargetSize / 2;
        TextureDescription description = new TextureDescription(GraphicsDeviceTestsBuilder.TargetSize, GraphicsDeviceTestsBuilder.TargetSize, PixelFormat.Rgba8UNorm, TextureUsage.RenderTarget | TextureUsage.CopyDestination | TextureUsage.CopySource);
        using GpuTexture source = device.CreateTexture(description);
        using GpuTexture destination = device.CreateTexture(description);
        using CommandList commands = device.CreateCommandList();

        commands.Begin();
        GraphicsDeviceTestsBuilder.BeginRendering(commands, source, Red);
        commands.EndRendering();
        GraphicsDeviceTestsBuilder.BeginRendering(commands, destination, Blue);
        commands.EndRendering();
        commands.Barrier(source, ResourceState.CopySource);
        commands.Barrier(destination, ResourceState.CopyDestination);
        commands.CopyTextureRegion(source, destination, Half, 0, Half, Half);
        commands.End();
        device.Submit(commands);

        uint[] pixels = GraphicsDeviceTestsBuilder.ReadPixels(device, destination);
        int size = GraphicsDeviceTestsBuilder.TargetSize;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool copied = x >= Half && y < Half;
                uint expected = copied ? RedPixel : BluePixel;
                pixels[(y * size) + x].Should().Be(expected, $"pixel {x},{y} is {(copied ? "inside" : "outside")} the copied rectangle");
            }
        }
    }

    [Fact]
    public void ClearsARectangleOfTheDepthBeingDrawn()
    {
        using GraphicsDevice device = CreateDevice();
        const int Half = GraphicsDeviceTestsBuilder.TargetSize / 2;
        TextureDescription description = new TextureDescription(GraphicsDeviceTestsBuilder.TargetSize, GraphicsDeviceTestsBuilder.TargetSize, PixelFormat.Depth32Float, TextureUsage.DepthStencil | TextureUsage.CopySource);
        using GpuTexture depth = device.CreateTexture(description);
        using CommandList commands = device.CreateCommandList();

        commands.Begin();
        commands.Barrier(depth, ResourceState.DepthWrite);
        commands.BeginRendering(ReadOnlySpan<ColorTarget>.Empty, new DepthTarget(depth, LoadAction.Clear, clearDepth: 0.5f));
        commands.ClearDepth(0, Half, Half, Half, 1);
        commands.EndRendering();
        commands.End();
        device.Submit(commands);

        uint[] texels = GraphicsDeviceTestsBuilder.ReadPixels(device, depth);
        int size = GraphicsDeviceTestsBuilder.TargetSize;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool cleared = x < Half && y >= Half;
                float expected = cleared ? 1 : 0.5f;
                float value = BitConverter.Int32BitsToSingle((int)texels[(y * size) + x]);
                value.Should().Be(expected, $"texel {x},{y} is {(cleared ? "inside" : "outside")} the cleared rectangle");
            }
        }
    }

    [Fact]
    public void DrawsVerticesPulledFromABindlessBuffer()
    {
        using GraphicsDevice device = CreateDevice();
        GraphicsDeviceTestsBuilder builder = _builder!;

        // Two triangles covering the top half of the target: y is up in clip space, so the top rows are drawn.
        float[] positions = new float[] { -1, 1, 0, 1, 1, 0, 1, 0, 0, -1, 1, 0, 1, 0, 0, -1, 0, 0 };
        byte[] vertexData = MemoryMarshal.AsBytes(positions.AsSpan()).ToArray();
        BufferDescription vertexDescription = new BufferDescription(vertexData.Length, BufferUsage.ShaderRead);
        using GpuBuffer vertices = device.CreateBuffer(vertexDescription, vertexData);
        using GpuTexture target = GraphicsDeviceTestsBuilder.CreateTarget(device);
        using GpuPipeline pipeline = builder.CreatePipeline(device, TestShaders.PulledVertex, TestShaders.SolidColorPixel);
        using CommandList commands = device.CreateCommandList();

        commands.Begin();
        GraphicsDeviceTestsBuilder.BeginRendering(commands, target, Blue);
        commands.SetPipeline(pipeline);
        DrawConstants constants = new DrawConstants(vertices.BindlessIndex, 0, 0, 0, Red);
        commands.PushConstants(constants);
        commands.Draw(6);
        commands.EndRendering();
        commands.End();
        device.Submit(commands);

        uint[] pixels = GraphicsDeviceTestsBuilder.ReadPixels(device, target);
        int half = GraphicsDeviceTestsBuilder.TargetSize * GraphicsDeviceTestsBuilder.TargetSize / 2;
        uint[] expected = new uint[half * 2];
        expected.AsSpan(0, half).Fill(RedPixel);
        expected.AsSpan(half).Fill(BluePixel);
        pixels.Should().Equal(expected);
    }

    [Fact]
    public void DrawsIndexedVertices()
    {
        using GraphicsDevice device = CreateDevice();
        GraphicsDeviceTestsBuilder builder = _builder!;

        // Two triangles covering the whole target, drawn through an index buffer.
        float[] positions = new float[] { -1, 1, 0, 1, 1, 0, 1, -1, 0, -1, -1, 0 };
        ushort[] indices = new ushort[] { 0, 1, 2, 0, 2, 3 };
        byte[] vertexData = MemoryMarshal.AsBytes(positions.AsSpan()).ToArray();
        byte[] indexData = MemoryMarshal.AsBytes(indices.AsSpan()).ToArray();
        BufferDescription vertexDescription = new BufferDescription(vertexData.Length, BufferUsage.ShaderRead);
        BufferDescription indexDescription = new BufferDescription(indexData.Length, BufferUsage.Index);
        using GpuBuffer vertices = device.CreateBuffer(vertexDescription, vertexData);
        using GpuBuffer indexBuffer = device.CreateBuffer(indexDescription, indexData);
        using GpuTexture target = GraphicsDeviceTestsBuilder.CreateTarget(device);
        using GpuPipeline pipeline = builder.CreatePipeline(device, TestShaders.PulledVertex, TestShaders.SolidColorPixel);
        using CommandList commands = device.CreateCommandList();

        commands.Begin();
        GraphicsDeviceTestsBuilder.BeginRendering(commands, target, Blue);
        commands.SetPipeline(pipeline);
        commands.SetIndexBuffer(indexBuffer, IndexFormat.UInt16);
        DrawConstants constants = new DrawConstants(vertices.BindlessIndex, 0, 0, 0, Red);
        commands.PushConstants(constants);
        commands.DrawIndexed(indices.Length);
        commands.EndRendering();
        commands.End();
        device.Submit(commands);

        uint[] pixels = GraphicsDeviceTestsBuilder.ReadPixels(device, target);
        pixels.Should().AllBeEquivalentTo(RedPixel);
    }

    [Fact]
    public void DrawsIndexedVerticesAsItsArgumentsBufferSays()
    {
        using GraphicsDevice device = CreateDevice();
        GraphicsDeviceTestsBuilder builder = _builder!;

        // The same two triangles as DrawsIndexedVertices, their counts read from a buffer: 6 indices, 1 instance.
        float[] positions = new float[] { -1, 1, 0, 1, 1, 0, 1, -1, 0, -1, -1, 0 };
        ushort[] indices = new ushort[] { 0, 1, 2, 0, 2, 3 };
        uint[] arguments = new uint[] { 6, 1, 0, 0, 0 };
        byte[] vertexData = MemoryMarshal.AsBytes(positions.AsSpan()).ToArray();
        byte[] indexData = MemoryMarshal.AsBytes(indices.AsSpan()).ToArray();
        byte[] argumentData = MemoryMarshal.AsBytes(arguments.AsSpan()).ToArray();
        BufferDescription vertexDescription = new BufferDescription(vertexData.Length, BufferUsage.ShaderRead);
        BufferDescription indexDescription = new BufferDescription(indexData.Length, BufferUsage.Index);
        BufferDescription argumentDescription = new BufferDescription(argumentData.Length, BufferUsage.Indirect);
        using GpuBuffer vertices = device.CreateBuffer(vertexDescription, vertexData);
        using GpuBuffer indexBuffer = device.CreateBuffer(indexDescription, indexData);
        using GpuBuffer argumentBuffer = device.CreateBuffer(argumentDescription, argumentData);
        using GpuTexture target = GraphicsDeviceTestsBuilder.CreateTarget(device);
        using GpuPipeline pipeline = builder.CreatePipeline(device, TestShaders.PulledVertex, TestShaders.SolidColorPixel);
        using CommandList commands = device.CreateCommandList();

        commands.Begin();
        GraphicsDeviceTestsBuilder.BeginRendering(commands, target, Blue);
        commands.SetPipeline(pipeline);
        commands.SetIndexBuffer(indexBuffer, IndexFormat.UInt16);
        DrawConstants constants = new DrawConstants(vertices.BindlessIndex, 0, 0, 0, Red);
        commands.PushConstants(constants);
        commands.DrawIndexedIndirect(argumentBuffer);
        commands.EndRendering();
        commands.End();
        device.Submit(commands);

        uint[] pixels = GraphicsDeviceTestsBuilder.ReadPixels(device, target);
        pixels.Should().AllBeEquivalentTo(RedPixel);
    }

    [Fact]
    public void SamplesABindlessTexture()
    {
        using GraphicsDevice device = CreateDevice();
        GraphicsDeviceTestsBuilder builder = _builder!;

        // 2x2 texels: red, green on top; blue, white below. Point sampling maps each to a 2x2 quarter of the target.
        uint green = GraphicsDeviceTestsBuilder.Rgba(0, 255, 0, 255);
        uint white = GraphicsDeviceTestsBuilder.Rgba(255, 255, 255, 255);
        uint[] texels = new uint[] { RedPixel, green, BluePixel, white };
        byte[] textureData = MemoryMarshal.AsBytes(texels.AsSpan()).ToArray();
        TextureDescription textureDescription = new TextureDescription(2, 2, PixelFormat.Rgba8UNorm, TextureUsage.ShaderRead);
        SamplerDescription samplerDescription = new SamplerDescription(SamplerFilter.Point, SamplerAddressMode.Clamp);
        using GpuTexture texture = device.CreateTexture(textureDescription, textureData);
        using GpuSampler sampler = device.CreateSampler(samplerDescription);
        using GpuTexture target = GraphicsDeviceTestsBuilder.CreateTarget(device);
        using GpuPipeline pipeline = builder.CreatePipeline(device, TestShaders.FullScreenVertex, TestShaders.TexturedPixel);
        using CommandList commands = device.CreateCommandList();

        commands.Begin();
        GraphicsDeviceTestsBuilder.BeginRendering(commands, target, Vector4.Zero);
        commands.SetPipeline(pipeline);
        DrawConstants constants = new DrawConstants(0, texture.BindlessIndex, sampler.BindlessIndex, 0, Vector4.Zero);
        commands.PushConstants(constants);
        commands.Draw(3);
        commands.EndRendering();
        commands.End();
        device.Submit(commands);

        uint[] pixels = GraphicsDeviceTestsBuilder.ReadPixels(device, target);
        uint[] expected =
        [
            RedPixel, RedPixel, green, green,
            RedPixel, RedPixel, green, green,
            BluePixel, BluePixel, white, white,
            BluePixel, BluePixel, white, white,
        ];
        pixels.Should().Equal(expected);
    }

    [Fact]
    public void GivesEachReadableResourceItsOwnBindlessSlot()
    {
        using GraphicsDevice device = CreateDevice();
        BufferDescription readable = new BufferDescription(16, BufferUsage.ShaderRead);
        BufferDescription copyOnly = new BufferDescription(16, BufferUsage.CopySource);
        TextureDescription texture = new TextureDescription(1, 1, PixelFormat.Rgba8UNorm, TextureUsage.ShaderRead);
        using GpuBuffer first = device.CreateBuffer(readable);
        using GpuBuffer second = device.CreateBuffer(readable);
        using GpuBuffer hidden = device.CreateBuffer(copyOnly);
        using GpuTexture image = device.CreateTexture(texture);

        uint[] slots = [first.BindlessIndex, second.BindlessIndex, image.BindlessIndex];

        slots.Should().OnlyHaveUniqueItems().And.NotContain(BindlessIndex.None);
        hidden.BindlessIndex.Should().Be(BindlessIndex.None);
    }

    [Fact]
    public void RejectsPushConstantsThatAreTooLargeOrNotWholeWords()
    {
        using GraphicsDevice device = CreateDevice();
        using CommandList commands = device.CreateCommandList();
        commands.Begin();

        Action tooLarge = () => commands.PushConstants(new TooLargeConstants());
        Action partialWord = () => commands.PushConstants((ushort)1);

        tooLarge.Should().Throw<ArgumentException>();
        partialWord.Should().Throw<ArgumentException>();
        commands.End();
    }

    [Fact]
    public void DispatchesAComputeShaderThatWritesABuffer()
    {
        using GraphicsDevice device = CreateDevice();
        const int Words = 128;
        BufferDescription description = new BufferDescription(Words * 4, BufferUsage.ShaderWrite | BufferUsage.CopySource);
        BufferDescription readbackDescription = new BufferDescription(Words * 4, BufferUsage.CopyDestination, MemoryLocation.Readback);
        using GpuBuffer buffer = device.CreateBuffer(description);
        using GpuBuffer readback = device.CreateBuffer(readbackDescription);
        using GpuPipeline pipeline = _builder!.CreateComputePipeline(device, TestShaders.WriteBufferCompute);
        using CommandList commands = device.CreateCommandList();

        commands.Begin();
        commands.Barrier(buffer, ResourceState.ShaderWrite);
        commands.SetPipeline(pipeline);
        DrawConstants constants = new DrawConstants(buffer.BindlessIndex, 0, 0, 0, Vector4.Zero);
        commands.PushConstants(constants);
        commands.Dispatch(Words / 64);
        commands.Barrier(buffer, ResourceState.CopySource);
        commands.CopyBuffer(buffer, 0, readback, 0, Words * 4);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();

        uint[] words = new uint[Words];
        readback.Read(MemoryMarshal.AsBytes(words.AsSpan()));
        uint[] expected = new uint[Words];
        for (int index = 0; index < Words; index++)
        {
            expected[index] = (uint)index * 3;
        }
        words.Should().Equal(expected);
        buffer.BindlessIndex.Should().NotBe(BindlessIndex.None);
    }

    [Fact]
    public void WritesATextureFromAComputeShader()
    {
        using GraphicsDevice device = CreateDevice();
        int size = GraphicsDeviceTestsBuilder.TargetSize;
        TextureDescription description = new TextureDescription(size, size, PixelFormat.Rgba8UNorm, TextureUsage.ShaderWrite | TextureUsage.CopySource);
        using GpuTexture texture = device.CreateTexture(description);
        using GpuPipeline pipeline = _builder!.CreateComputePipeline(device, TestShaders.FillTextureCompute);
        using CommandList commands = device.CreateCommandList();

        commands.Begin();
        commands.Barrier(texture, ResourceState.ShaderWrite);
        commands.SetPipeline(pipeline);
        DrawConstants constants = new DrawConstants(0, texture.BindlessIndex, 0, 0, new Vector4(1, 0, 0, 1));
        commands.PushConstants(constants);
        commands.Dispatch(1, 1);
        commands.End();
        device.Submit(commands);

        uint[] pixels = GraphicsDeviceTestsBuilder.ReadPixels(device, texture);
        pixels.Should().AllBeEquivalentTo(RedPixel);
    }

    [Fact]
    public void GeneratesTheMipChainOfInitialData()
    {
        using GraphicsDevice device = CreateDevice();

        // 2x2 texels of black and white average to mid grey in the 1x1 level.
        uint black = GraphicsDeviceTestsBuilder.Rgba(0, 0, 0, 255);
        uint white = GraphicsDeviceTestsBuilder.Rgba(255, 255, 255, 255);
        uint[] texels = new uint[] { black, white, white, black };
        byte[] data = MemoryMarshal.AsBytes(texels.AsSpan()).ToArray();
        TextureDescription description = new TextureDescription(2, 2, PixelFormat.Rgba8UNorm, TextureUsage.ShaderRead | TextureUsage.CopySource) { MipLevels = 2 };
        using GpuTexture texture = device.CreateTexture(description, data);

        uint[] top = GraphicsDeviceTestsBuilder.ReadPixels(device, texture);
        uint[] last = GraphicsDeviceTestsBuilder.ReadPixels(device, texture, mipLevel: 1);

        top.Should().Equal(texels);
        last.Should().ContainSingle();
        byte[] grey = BitConverter.GetBytes(last[0]);
        grey[0].Should().BeInRange(126, 129);
        grey[3].Should().Be(255);
    }

    [Fact]
    public void UploadsEveryLevelGivenInsteadOfFilteringThem()
    {
        using GraphicsDevice device = CreateDevice();

        // The 1x1 level is green, which filtering the black and white 2x2 level could never give.
        uint black = GraphicsDeviceTestsBuilder.Rgba(0, 0, 0, 255);
        uint white = GraphicsDeviceTestsBuilder.Rgba(255, 255, 255, 255);
        uint green = GraphicsDeviceTestsBuilder.Rgba(0, 255, 0, 255);
        uint[] texels = new uint[] { black, white, white, black, green };
        byte[] data = MemoryMarshal.AsBytes(texels.AsSpan()).ToArray();
        TextureDescription description = new TextureDescription(2, 2, PixelFormat.Rgba8UNorm, TextureUsage.ShaderRead | TextureUsage.CopySource) { MipLevels = 2 };
        using GpuTexture texture = device.CreateTexture(description, data);

        uint[] top = GraphicsDeviceTestsBuilder.ReadPixels(device, texture);
        uint[] last = GraphicsDeviceTestsBuilder.ReadPixels(device, texture, mipLevel: 1);

        top.Should().Equal(black, white, white, black);
        last.Should().Equal(green);
    }

    [Fact]
    public void DrawsIntoTheFullSizeOfATextureThatHasSmallerOnes()
    {
        using GraphicsDevice device = CreateDevice();
        TextureUsage usage = TextureUsage.RenderTarget | TextureUsage.ShaderRead | TextureUsage.CopyDestination | TextureUsage.CopySource;
        TextureDescription description = new TextureDescription(4, 4, PixelFormat.Rgba8UNorm, usage, 3);
        using GpuTexture texture = device.CreateTexture(description);
        using CommandList commands = device.CreateCommandList();

        commands.Begin();
        GraphicsDeviceTestsBuilder.BeginRendering(commands, texture, Red);
        commands.EndRendering();
        commands.Barrier(texture, ResourceState.CopyDestination);
        commands.FillMipLevels(texture);
        commands.End();
        device.Submit(commands);

        GraphicsDeviceTestsBuilder.ReadPixels(device, texture).Should().AllBeEquivalentTo(RedPixel);
        GraphicsDeviceTestsBuilder.ReadPixels(device, texture, mipLevel: 2).Should().Equal(RedPixel);
    }

    [Theory]
    [InlineData(PixelFormat.Bc7UNormSrgb, 55, 255)]
    [InlineData(PixelFormat.Bc4UNorm, 128, 0)]
    public void SamplesABlockCompressedTexture(PixelFormat format, int red, int green)
    {
        using GraphicsDevice device = CreateDevice();
        GraphicsDeviceTestsBuilder builder = _builder!;

        // A 4x4 texture is one block; its 2x2 and 1x1 levels are a block each too.
        CompressionFormat compression = format == PixelFormat.Bc4UNorm ? CompressionFormat.Bc4 : CompressionFormat.Bc7;
        BCnEncoder.Encoder.BcEncoder encoder = new BCnEncoder.Encoder.BcEncoder(compression);
        encoder.OutputOptions.GenerateMipMaps = true;
        byte[] lime = new byte[16 * 4];
        for (int texel = 0; texel < 16; texel++)
        {
            lime[texel * 4] = 128;
            lime[texel * 4 + 1] = 255;
            lime[texel * 4 + 2] = 0;
            lime[texel * 4 + 3] = 255;
        }

        byte[][] levels = encoder.EncodeToRawBytes(lime, 4, 4, BCnEncoder.Encoder.PixelFormat.Rgba32);
        int size = 0;
        foreach (byte[] level in levels)
        {
            size += level.Length;
        }

        byte[] data = new byte[size];
        int offset = 0;
        foreach (byte[] level in levels)
        {
            level.CopyTo(data, offset);
            offset += level.Length;
        }

        TextureDescription textureDescription = new TextureDescription(4, 4, format, TextureUsage.ShaderRead) { MipLevels = levels.Length };
        SamplerDescription samplerDescription = new SamplerDescription(SamplerFilter.Point, SamplerAddressMode.Clamp);
        using GpuTexture texture = device.CreateTexture(textureDescription, data);
        using GpuSampler sampler = device.CreateSampler(samplerDescription);
        using GpuTexture target = GraphicsDeviceTestsBuilder.CreateTarget(device);
        using GpuPipeline pipeline = builder.CreatePipeline(device, TestShaders.FullScreenVertex, TestShaders.TexturedPixel);
        using CommandList commands = device.CreateCommandList();

        commands.Begin();
        GraphicsDeviceTestsBuilder.BeginRendering(commands, target, Vector4.Zero);
        commands.SetPipeline(pipeline);
        DrawConstants constants = new DrawConstants(0, texture.BindlessIndex, sampler.BindlessIndex, 0, Vector4.Zero);
        commands.PushConstants(constants);
        commands.Draw(3);
        commands.EndRendering();
        commands.End();
        device.Submit(commands);

        uint[] pixels = GraphicsDeviceTestsBuilder.ReadPixels(device, target);
        levels.Should().HaveCount(3);
        foreach (uint pixel in pixels)
        {
            byte[] channels = BitConverter.GetBytes(pixel);
            ((int)channels[0]).Should().BeCloseTo(red, 2);
            ((int)channels[1]).Should().BeCloseTo(green, 2);
            ((int)channels[2]).Should().BeCloseTo(0, 2);
        }
    }

    [Theory]
    [InlineData(PixelFormat.Rgba8UNorm, 10, 3, 40, 3)]
    [InlineData(PixelFormat.R8UNorm, 5, 2, 5, 2)]
    [InlineData(PixelFormat.Bc7UNormSrgb, 10, 10, 48, 3)]
    [InlineData(PixelFormat.Bc4UNorm, 1, 1, 8, 1)]
    public void MeasuresRowsInBlocksOfCompressedFormats(PixelFormat format, int width, int height, int rowSize, int rowCount)
    {
        format.GetRowSize(width).Should().Be(rowSize);
        format.GetRowCount(height).Should().Be(rowCount);
    }

    [Fact]
    public void MeasuresTheDataOfEveryLevel()
    {
        TextureDescription description = new TextureDescription(10, 10, PixelFormat.Bc7UNormSrgb, TextureUsage.ShaderRead) { MipLevels = 4 };

        // 10x10, 5x5, 2x2 and 1x1 texels are 3x3, 2x2, 1 and 1 blocks of 16 bytes.
        description.GetLevelSize(1).Should().Be(64);
        description.GetDataSize().Should().Be((9 + 4 + 1 + 1) * 16);
    }

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(256, 64, 9)]
    [InlineData(5, 3, 3)]
    public void CountsTheLevelsOfAFullMipChain(int width, int height, int levels)
    {
        TextureDescription.CountMipLevels(width, height).Should().Be(levels);
    }

    [Fact]
    public void FiltersASamplerAlongTheSlantUpToWhatTheGpuCan()
    {
        using GraphicsDevice device = CreateDevice();
        SamplerDescription slanted = new SamplerDescription(SamplerFilter.Linear, SamplerAddressMode.Wrap);
        slanted.Anisotropy = 8;
        SamplerDescription most = new SamplerDescription(SamplerFilter.Linear, SamplerAddressMode.Wrap);
        most.Anisotropy = 1024;
        SamplerDescription odd = new SamplerDescription(SamplerFilter.Linear, SamplerAddressMode.Wrap);
        odd.Anisotropy = float.NaN;
        SamplerDescription plain = new SamplerDescription(SamplerFilter.Linear, SamplerAddressMode.Wrap);

        using GpuSampler eight = device.CreateSampler(slanted);
        using GpuSampler limit = device.CreateSampler(most);
        using GpuSampler none = device.CreateSampler(odd);
        using GpuSampler unasked = device.CreateSampler(plain);

        device.MaxAnisotropy.Should().BeGreaterThanOrEqualTo(1);
        eight.Anisotropy.Should().Be(Math.Min(8, device.MaxAnisotropy));
        limit.Anisotropy.Should().Be(device.MaxAnisotropy);
        none.Anisotropy.Should().Be(1, "a number that is none filters plainly");
        unasked.Anisotropy.Should().Be(1);
    }

    [Fact]
    public void FiltersPlainlyOnAGpuWithoutTheFeature()
    {
        _builder = new GraphicsDeviceTestsBuilder();
        using GraphicsDevice device = _builder.WithoutAnisotropy().Build();
        SamplerDescription slanted = new SamplerDescription(SamplerFilter.Linear, SamplerAddressMode.Wrap);
        slanted.Anisotropy = 8;

        using GpuSampler sampler = device.CreateSampler(slanted);

        device.MaxAnisotropy.Should().Be(1);
        sampler.Anisotropy.Should().Be(1, "the validation layer fails the test if the sampler asked for what the device was not made with");
    }

    private GraphicsDevice CreateDevice()
    {
        _builder = new GraphicsDeviceTestsBuilder();
        return _builder.Build();
    }

    [Fact]
    public void HasDepthOfFourSamplesWhenAskedAndNotWhenNot()
    {
        _builder = new GraphicsDeviceTestsBuilder().WithFeatures(GraphicsFeatures.FourSamples);
        using GraphicsDevice asked = _builder.Build();
        using GraphicsDeviceTestsBuilder plain = new GraphicsDeviceTestsBuilder().WithFeatures(GraphicsFeatures.None);
        using GraphicsDevice without = plain.Build();

        asked.Features.HasFlag(GraphicsFeatures.FourSamples).Should().BeTrue("every GPU of Vulkan 1.3 draws and reads depth at four samples");
        without.Features.HasFlag(GraphicsFeatures.FourSamples).Should().BeFalse();
    }

    [Fact]
    public void OpensTheGpuNamedLikeTheAdapterAskedFor()
    {
        using GraphicsDevice any = CreateDevice();
        string part = any.AdapterName.Substring(0, 4).ToUpperInvariant();
        using GraphicsDeviceTestsBuilder asking = new GraphicsDeviceTestsBuilder();

        using GraphicsDevice device = asking.WithAdapter(part).Build();

        device.AdapterName.Should().Be(any.AdapterName);
        asking.CountLogged(Microsoft.Extensions.Logging.LogLevel.Warning, "No GPU").Should().Be(0);
    }

    [Fact]
    public void OpensTheBestGpuAndSaysSoWhenNoneIsNamedLikeTheOneAskedFor()
    {
        using GraphicsDeviceTestsBuilder asking = new GraphicsDeviceTestsBuilder();

        using GraphicsDevice device = asking.WithAdapter("A card left in another machine").Build();

        asking.CountLogged(Microsoft.Extensions.Logging.LogLevel.Warning, "No GPU that can run the engine is named like \"A card left in another machine\", so the best of these is opened: ").Should().Be(1);
        asking.CountLogged(Microsoft.Extensions.Logging.LogLevel.Warning, device.AdapterName).Should().Be(1, "the warning lists what there is");
    }

    [Fact]
    public void GivesBackWhatItMadeWhenItsConstructorFailsLate()
    {
        using GraphicsDevice first = CreateDevice();
        using GraphicsDeviceTestsBuilder failing = new GraphicsDeviceTestsBuilder();

        Action open = () => failing.FailingLate().BuildOrThrow();

        open.Should().Throw<GraphicsUnavailableException>().WithMessage("The stand-in for a driver that fails late.");
        failing.CountLogged(Microsoft.Extensions.Logging.LogLevel.Error, "").Should().Be(0, "the validation layer saw everything destroyed in order");
    }
}
