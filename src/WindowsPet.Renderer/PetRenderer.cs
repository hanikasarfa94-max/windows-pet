using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WindowsPet.Domain.Enums;

namespace WindowsPet.Renderer;

/// <summary>
/// Renders a <see cref="SpriteFrame"/> onto a WPF
/// <see cref="WriteableBitmap"/> suitable for display in an Image control.
/// Each source pixel is drawn as a <c>scale x scale</c> block so a 16x16
/// sprite becomes 32x32 at scale 2, etc.
/// </summary>
public sealed class PetRenderer
{
    private readonly int _defaultScale;

    /// <summary>
    /// Creates a new renderer.
    /// </summary>
    /// <param name="defaultScale">
    /// Scale factor used when <see cref="RenderFrame(SpriteFrame, FacingDirection)"/>
    /// is called without an explicit scale. Default is 2 (16x16 -> 32x32).
    /// </param>
    public PetRenderer(int defaultScale = 2)
    {
        if (defaultScale < 1)
            throw new ArgumentOutOfRangeException(nameof(defaultScale));
        _defaultScale = defaultScale;
    }

    /// <summary>
    /// Render the frame at the default scale.
    /// </summary>
    public WriteableBitmap RenderFrame(SpriteFrame frame, FacingDirection facing)
    {
        return RenderFrame(frame, facing, _defaultScale);
    }

    /// <summary>
    /// Render a <see cref="SpriteFrame"/> into a <see cref="WriteableBitmap"/>.
    /// </summary>
    /// <param name="frame">The sprite frame to render.</param>
    /// <param name="facing">
    /// Direction the pet is facing. <see cref="FacingDirection.Left"/> causes
    /// a horizontal flip of the sprite data.
    /// </param>
    /// <param name="scale">
    /// Integer scale factor. Each source pixel becomes a
    /// <paramref name="scale"/> x <paramref name="scale"/> block.
    /// </param>
    /// <returns>
    /// A 32-bit BGRA <see cref="WriteableBitmap"/> with pre-multiplied alpha.
    /// Transparent pixels have alpha 0.
    /// </returns>
    public WriteableBitmap RenderFrame(SpriteFrame frame, FacingDirection facing, double scale)
    {
        int intScale = Math.Max(1, (int)Math.Round(scale));
        int bmpWidth = frame.Width * intScale;
        int bmpHeight = frame.Height * intScale;

        // Flip once if needed so we don't pay the cost per pixel lookup.
        SpriteFrame source = facing == FacingDirection.Left
            ? frame.FlipHorizontal()
            : frame;

        var bitmap = new WriteableBitmap(
            bmpWidth, bmpHeight, 96, 96, PixelFormats.Bgra32, null);

        bitmap.Lock();
        try
        {
            unsafe
            {
                byte* backBuffer = (byte*)bitmap.BackBuffer;
                int stride = bitmap.BackBufferStride;

                for (int sy = 0; sy < source.Height; sy++)
                {
                    for (int sx = 0; sx < source.Width; sx++)
                    {
                        Color? color = source.Pixels[sy, sx];

                        byte b, g, r, a;
                        if (color.HasValue)
                        {
                            a = color.Value.A;
                            r = color.Value.R;
                            g = color.Value.G;
                            b = color.Value.B;
                        }
                        else
                        {
                            a = 0; r = 0; g = 0; b = 0;
                        }

                        // Fill the scale x scale block
                        for (int dy = 0; dy < intScale; dy++)
                        {
                            int py = sy * intScale + dy;
                            for (int dx = 0; dx < intScale; dx++)
                            {
                                int px = sx * intScale + dx;
                                int offset = py * stride + px * 4;
                                backBuffer[offset + 0] = b;     // Blue
                                backBuffer[offset + 1] = g;     // Green
                                backBuffer[offset + 2] = r;     // Red
                                backBuffer[offset + 3] = a;     // Alpha
                            }
                        }
                    }
                }
            }

            bitmap.AddDirtyRect(new Int32Rect(0, 0, bmpWidth, bmpHeight));
        }
        finally
        {
            bitmap.Unlock();
        }

        bitmap.Freeze(); // make cross-thread safe & immutable
        return bitmap;
    }
}
