using UnityEngine;

internal static class BattleBoardFrame
{
    private const int Step = 32;
    private const int Left = 17, Bottom = 9, Padding = 28;
    internal const float RightOverhang = (Padding - Left) / (float)Step;
    private static readonly string[] Digits =
    {
        "111101101101111","010110010010111","111001111100111","111001111001111","101101111001001",
        "111100111001111","111100111101111","111001010010010","111101111101111","111101111001111"
    };
    private static readonly string[] Letters =
    {
        "010101111101101","110101110101110","111100100100111","110101101101110","111100110100111",
        "111100110100100","111100101101111","101101111101101","111010010010111","111001001101111",
        "101101110101101","100100100100111"
    };
    private static int cachedWidth, cachedHeight;
    private static Sprite cached;

    internal static Sprite Get(int columns, int rows)
    {
        if (cached != null && cachedWidth == columns && cachedHeight == rows) return cached;
        if (cached != null)
        {
            Object.Destroy(cached.texture);
            Object.Destroy(cached);
        }
        int boardWidth = columns * Step, boardHeight = rows * Step;
        int width = boardWidth + Padding, height = boardHeight + Padding;
        var data = new Color32[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            if ((x < 2 || x >= width - 2) && (y < 2 || y >= height - 2)) continue;
            bool border = x >= Left - 5 && x <= Left + boardWidth + 4 && y >= Bottom - 5 && y <= Bottom + boardHeight + 4
                && (x == Left - 5 || x == Left + boardWidth + 4 || y == Bottom - 5 || y == Bottom + boardHeight + 4);
            data[y * width + x] = border ? BattlePixelStyle.Line : BattlePixelStyle.Ink;
        }
        for (int c = 0; c < columns && c < Letters.Length; c++)
            Blit(Letters[c], data, width, Left + c * Step + 14, Bottom + boardHeight + 9);
        for (int r = 0; r < rows; r++)
        {
            int row = rows - r;
            int y = Bottom + r * Step + 13;
            if (row >= 10) Blit(Digits[row / 10], data, width, 4, y);
            Blit(Digits[row % 10], data, width, row >= 10 ? 8 : 6, y);
        }
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "BattlePixelBoardFrame", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(data);
        texture.Apply(false, true);
        cached = Sprite.Create(texture, new Rect(0, 0, width, height),
            new Vector2((Left + boardWidth * 0.5f) / width, (Bottom + boardHeight * 0.5f) / height),
            Step, 0, SpriteMeshType.FullRect);
        cachedWidth = columns;
        cachedHeight = rows;
        return cached;
    }

    private static void Blit(string glyph, Color32[] data, int stride, int x, int y)
    {
        for (int row = 0; row < 5; row++)
        for (int col = 0; col < 3; col++)
            if (glyph[row * 3 + col] == '1')
                data[(y + 4 - row) * stride + x + col] = BattlePixelStyle.Muted;
    }
}
