namespace Apex.Platform;

// Straight-alpha BGRA, top-down.
public sealed record PixelImage(byte[] Bgra, int Width, int Height);
