using System.Windows.Media;

namespace WindowsPet.Renderer;

/// <summary>
/// Represents a single frame of pixel art. Each cell is either a Color (filled)
/// or null (transparent).
/// </summary>
public sealed class SpriteFrame
{
    /// <summary>Width in pixels (before scaling).</summary>
    public int Width { get; }

    /// <summary>Height in pixels (before scaling).</summary>
    public int Height { get; }

    /// <summary>
    /// 2-D grid of colors. Index as [row, col] (y, x).
    /// null = transparent pixel.
    /// </summary>
    public Color?[,] Pixels { get; }

    public SpriteFrame(int width, int height, Color?[,] pixels)
    {
        if (pixels.GetLength(0) != height || pixels.GetLength(1) != width)
            throw new ArgumentException("Pixel grid dimensions must match width and height.");

        Width = width;
        Height = height;
        Pixels = pixels;
    }

    /// <summary>
    /// Returns a new SpriteFrame that is horizontally flipped.
    /// </summary>
    public SpriteFrame FlipHorizontal()
    {
        var flipped = new Color?[Height, Width];
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                flipped[y, Width - 1 - x] = Pixels[y, x];
            }
        }
        return new SpriteFrame(Width, Height, flipped);
    }
}
