using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

internal static class BattlePixelStyle
{
    internal static readonly Color32 Ink = new(16, 29, 37, 255);
    internal static readonly Color32 Panel = new(18, 35, 43, 255);
    internal static readonly Color32 Line = new(72, 100, 96, 255);
    internal static readonly Color32 Paper = new(241, 230, 203, 255);
    internal static readonly Color32 Muted = new(164, 184, 183, 255);
    internal static readonly Color32 Blue = new(148, 224, 231, 255);
    internal static readonly Color32 Warning = new(255, 170, 144, 255);
    internal static readonly Color32 Ready = new(176, 219, 170, 255);
    internal static readonly Color32 Selected = new(29, 52, 58, 255);
    internal static readonly Color32 Brass = new(213, 174, 117, 255);

    private static readonly Dictionary<string, Sprite> Sprites = new();

    internal static Sprite LoadSprite(string name)
    {
        if (Sprites.TryGetValue(name, out var sprite)) return sprite;
        var texture = LoadTexture(name);
        if (texture == null) return null;
        sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * 0.5f,
            Mathf.Max(texture.width, texture.height), 0, SpriteMeshType.FullRect);
        sprite.name = name;
        Sprites.Add(name, sprite);
        return sprite;
    }

    internal static Texture2D LoadTexture(string name)
    {
        var data = Resources.Load<TextAsset>("BattlePixel/" + name);
        if (data == null) return null;
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
        {
            name = "BattlePixel_" + name,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        if (texture.LoadImage(data.bytes)) return texture;
        Object.Destroy(texture);
        return null;
    }

    internal static Image Plate(Transform parent, string name, Vector2 anchor, Vector2 offset, Vector2 size, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        var rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.anchoredPosition = offset;
        rect.sizeDelta = size;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    // The artwork measures against the normal UI scale (112% of the reference canvas).
    internal static void NormalizePanel(RectTransform rect)
    {
        const float designScale = 1f / 1.12f;
        rect.anchoredPosition *= designScale;
        rect.localScale = Vector3.one * designScale;
    }

    internal static void Rule(RectTransform parent, float y, float inset = 12f)
    {
        var rule = Plate(parent, "PixelRule", Vector2.up, Vector2.zero, Vector2.zero, Line).rectTransform;
        rule.anchorMin = Vector2.up;
        rule.anchorMax = Vector2.one;
        rule.offsetMin = new Vector2(inset, -y - 3f);
        rule.offsetMax = new Vector2(-inset, -y);
    }

    internal static Text Label(Transform parent, string name, Vector2 anchor, Vector2 offset, Vector2 size,
        string value, int fontSize, Color color, TextAnchor alignment)
    {
        var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        var rect = text.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.anchoredPosition = offset;
        rect.sizeDelta = size;
        text.font = UITheme.StrongFont;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.text = value;
        text.color = color;
        text.raycastTarget = false;
        UsePixelText(text);
        return text;
    }

    internal static void UsePixelText(Text source)
    {
        var pixel = new GameObject("PixelText", typeof(RectTransform), typeof(CanvasRenderer), typeof(BattlePixelLabel))
            .GetComponent<BattlePixelLabel>();
        var rect = pixel.rectTransform;
        rect.SetParent(source.rectTransform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        pixel.Bind(source);
    }
}

internal sealed class BattlePixelLabel : MaskableGraphic
{
    private struct Glyph
    {
        internal RectInt Rect;
        internal int Advance;
    }

    private struct Letter
    {
        internal Glyph Glyph;
        internal int Line;
        internal float Offset;
        internal Color32 Tint;
    }

    private static readonly Dictionary<char, Glyph> Glyphs = new();
    private static Texture2D atlas;
    private static bool attemptedLoad;

    private readonly List<Letter> letters = new();
    private readonly List<float> lineWidths = new();
    private Text source;
    private string previousText;
    private Color previousColor;
    private int previousSize;
    private TextAnchor previousAlignment;
    private bool canRender;

    public override Texture mainTexture => atlas;
    internal void Bind(Text text)
    {
        source = text;
        raycastTarget = false;
        LoadAtlas();
        Synchronize();
    }

    private static void LoadAtlas()
    {
        if (attemptedLoad) return;
        attemptedLoad = true;
        atlas = BattlePixelStyle.LoadTexture("GlyphAtlas");
        var metrics = Resources.Load<TextAsset>("BattlePixel/Glyphs");
        if (atlas == null || metrics == null) return;
        foreach (string row in metrics.text.Split('\n'))
        {
            string[] fields = row.Trim().Split(',');
            if (fields.Length != 6) continue;
            Glyphs[(char)int.Parse(fields[0])] = new Glyph
            {
                Rect = new RectInt(int.Parse(fields[1]), int.Parse(fields[2]), int.Parse(fields[3]), int.Parse(fields[4])),
                Advance = int.Parse(fields[5])
            };
        }
    }

    private void LateUpdate() => Synchronize();

    private void Synchronize()
    {
        if (source == null) return;
        if (previousText != source.text || previousColor != source.color ||
            previousSize != source.fontSize || previousAlignment != source.alignment)
        {
            previousText = source.text;
            previousColor = source.color;
            previousSize = source.fontSize;
            previousAlignment = source.alignment;
            canRender = atlas != null && Layout();
            SetVerticesDirty();
        }
        canvasRenderer.SetAlpha(source.enabled && canRender ? 1f : 0f);
        source.canvasRenderer.SetAlpha(canRender ? 0f : 1f);
    }

    private bool Layout()
    {
        letters.Clear();
        lineWidths.Clear();
        lineWidths.Add(0);
        int line = 0;
        Color active = previousColor;

        for (int i = 0; i < previousText.Length; i++)
        {
            char ch = previousText[i];
            if (ch == '\r') continue;
            if (ch == '\n') { lineWidths.Add(0); line++; continue; }
            if (ch == ' ') { lineWidths[line] += 6; continue; }
            if (ch == '<' && source.supportRichText)
            {
                int closing = previousText.IndexOf('>', i + 1);
                if (closing < 0) return false;
                string tag = previousText.Substring(i + 1, closing - i - 1);
                if (tag.StartsWith("color=") && ColorUtility.TryParseHtmlString(tag.Substring(6), out var value))
                {
                    active = value;
                    active.a *= previousColor.a;
                }
                else if (tag == "/color") active = previousColor;
                else if (tag != "b" && tag != "/b") return false;
                i = closing;
                continue;
            }
            if (!Glyphs.TryGetValue(ch, out var glyph)) return false;
            letters.Add(new Letter { Glyph = glyph, Line = line, Offset = lineWidths[line], Tint = active });
            lineWidths[line] += glyph.Advance;
        }
        return true;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (!canRender || atlas == null || letters.Count == 0) return;
        Rect bounds = GetPixelAdjustedRect();
        float largestWidth = 1f;
        foreach (float w in lineWidths) largestWidth = Mathf.Max(largestWidth, w);
        const float lineHeight = 18f;
        float scale = Mathf.Min(previousSize / 16f, bounds.width / largestWidth, bounds.height / (lineWidths.Count * lineHeight));
        if (scale <= 0f) return;
        int alignment = (int)previousAlignment;
        float blockHeight = lineWidths.Count * lineHeight * scale;
        float top = alignment / 3 == 0 ? bounds.yMax :
            alignment / 3 == 1 ? bounds.center.y + blockHeight / 2f : bounds.yMin + blockHeight;
        foreach (var letter in letters)
        {
            float lineWidth = lineWidths[letter.Line] * scale;
            float left = alignment % 3 == 0 ? bounds.xMin :
                alignment % 3 == 1 ? bounds.center.x - lineWidth / 2f : bounds.xMax - lineWidth;
            var r = letter.Glyph.Rect;
            float x0 = left + (letter.Offset + (letter.Glyph.Advance - r.width) / 2f) * scale;
            float y0 = top - ((letter.Line + 1) * lineHeight - 2f) * scale;
            float x1 = x0 + r.width * scale, y1 = y0 + r.height * scale;
            float u0 = (float)r.xMin / atlas.width, u1 = (float)r.xMax / atlas.width;
            float v0 = 1f - (float)r.yMax / atlas.height, v1 = 1f - (float)r.yMin / atlas.height;
            int i = mesh.currentVertCount;
            mesh.AddVert(new Vector2(x0, y0), letter.Tint, new Vector2(u0, v0));
            mesh.AddVert(new Vector2(x0, y1), letter.Tint, new Vector2(u0, v1));
            mesh.AddVert(new Vector2(x1, y1), letter.Tint, new Vector2(u1, v1));
            mesh.AddVert(new Vector2(x1, y0), letter.Tint, new Vector2(u1, v0));
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
