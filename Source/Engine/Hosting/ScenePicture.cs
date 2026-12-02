using FlickerVoid.Engine.Graphics.Textures;

namespace FlickerVoid.Engine.Hosting;

/// <summary>A picture of the scene as drawn: rows of four-byte pixels in the frame's format, each <see cref="RowPitch"/> bytes after the last.</summary>
public sealed record ScenePicture(int Width, int Height, int RowPitch, PixelFormat Format, byte[] Pixels);
