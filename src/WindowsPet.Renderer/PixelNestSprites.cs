using System.Windows.Media;

namespace WindowsPet.Renderer;

/// <summary>
/// Programmatic pixel-art sprite for the cat's nest/home (32x20).
/// The nest is a cozy basket/bed shape the cat can return to.
/// </summary>
public static class PixelNestSprites
{
    private static readonly Color Wood   = Color.FromRgb(139, 90, 43);    // basket weave
    private static readonly Color WoodLt = Color.FromRgb(180, 120, 60);   // lighter weave
    private static readonly Color WoodDk = Color.FromRgb(100, 65, 30);    // dark rim
    private static readonly Color Cushion = Color.FromRgb(200, 160, 180); // soft pink cushion
    private static readonly Color CushLt  = Color.FromRgb(220, 185, 200); // light cushion
    private static readonly Color CushDk  = Color.FromRgb(170, 130, 150); // cushion shadow

    private static Color? C(char c) => c switch
    {
        'W' => Wood,
        'L' => WoodLt,
        'D' => WoodDk,
        'C' => Cushion,
        'P' => CushLt,
        'S' => CushDk,
        _   => null
    };

    /// <summary>
    /// Returns the nest sprite frame (32 wide x 20 tall).
    /// </summary>
    public static SpriteFrame CreateNestFrame()
    {
        const int Width = 32;
        const int Height = 20;

        string[] rows =
        {
            "................................", // 0
            "................................", // 1
            "................................", // 2
            "................................", // 3
            "................................", // 4
            "................................", // 5
            "......DDDDDDDDDDDDDDDDDD......", // 6  rim top
            ".....DWWLLWWLLWWLLWWLLWWLLD.....", // 7  rim
            "....DWWLLWWLLWWLLWWLLWWLLWWD....", // 8  rim
            "....DWLPPPPPPPPPPPPPPPPPPLWD....", // 9  inner cushion top
            "....DWPCCCCCCCCCCCCCCCCCPWLD....", // 10 cushion
            "....DLPCCCPPCCPPCCPPCCCCPLWD....", // 11 cushion pattern
            "....DWPCCCCCCCCCCCCCCCCPPWLD....", // 12 cushion
            "....DLPCCCPPCCPPCCPPCCCCPLWD....", // 13 cushion pattern
            "....DWPCCCCCCCCCCCCCCCCPPWLD....", // 14 cushion
            "....DLPSSSSSSSSSSSSSSSSSLWLD....", // 15 cushion shadow
            "....DWWLLWWLLWWLLWWLLWWLLWWD....", // 16 basket bottom
            ".....DWWLLWWLLWWLLWWLLWWLLD.....", // 17 basket bottom
            "......DDDDDDDDDDDDDDDDDD......", // 18 base
            "................................", // 19
        };

        var pixels = new Color?[Height, Width];
        for (int y = 0; y < Height; y++)
        {
            string row = rows[y].PadRight(Width, '.');
            for (int x = 0; x < Width; x++)
                pixels[y, x] = C(row[x]);
        }
        return new SpriteFrame(Width, Height, pixels);
    }
}
