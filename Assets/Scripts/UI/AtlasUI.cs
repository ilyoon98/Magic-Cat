using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>지도와 전투 HUD가 공유하는 종이, 금속, 룬 형태.</summary>
internal static class AtlasUI
{
    internal enum Shape { Paper, Tab, Seal, Move, Attack, Spell, Sun, Moon, Portal, Lock, Check, PhotoMask, Ring, Expand }
    internal static readonly Color Paper = new Color(0.87f, 0.74f, 0.52f);
    internal static readonly Color Ink = new Color(0.12f, 0.091f, 0.070f);
    internal static readonly Color Charcoal = new Color(0.19f, 0.16f, 0.12f);
    private static readonly Dictionary<Shape, Sprite> Sprites = new();

    internal static void Surface(Image image, Shape shape, Color color)
    {
        image.sprite = Get(shape);
        image.type = shape is Shape.Paper or Shape.Tab or Shape.PhotoMask ? Image.Type.Sliced : Image.Type.Simple;
        image.color = color;
    }

    internal static Image AddScenicBackdrop(Transform parent, int stage)
    {
        var view = new GameObject("Scenery", typeof(RectTransform), typeof(RectMask2D));
        view.transform.SetParent(parent, false);
        var rect = (RectTransform)view.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var image = new GameObject("Landscape").AddComponent<Image>();
        image.transform.SetParent(view.transform, false);
        image.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        image.color = new Color(0.40f, 0.41f, 0.38f, 0.58f);
        image.raycastTarget = false;
        SetScenicBackdrop(image, stage);
        return image;
    }

    internal static void SetScenicBackdrop(Image image, int stage)
    {
        image.sprite = StageArt.Entrance(stage)
            ?? UnitSpriteCache.LoadSprite($"Stage/Stage{stage}/Landscape_{stage}")
            ?? UnitSpriteCache.LoadSprite($"Stage/Stage{stage}/Background_{stage}");
        image.enabled = image.sprite != null;
        if (image.enabled)
            image.GetComponent<AspectRatioFitter>().aspectRatio = image.sprite.rect.width / image.sprite.rect.height;
    }

    internal static Sprite Get(Shape shape)
    {
        if (Sprites.TryGetValue(shape, out var sprite) && sprite != null) return sprite;
        const int size = 96;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = $"Atlas_{shape}", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 p = new Vector2(x + 0.5f, y + 0.5f) / size * 2f - Vector2.one;
            float edge = GetEdge(shape, p);
            float light = 1f;
            if (shape is Shape.Paper or Shape.Tab or Shape.Seal)
            {
                float grain = (Mathf.PerlinNoise(x * 0.23f, y * 0.23f) - 0.5f) * 0.055f;
                float bevel = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.10f, -0.035f, edge));
                float line = 1f - Mathf.Clamp01(Mathf.Abs(edge + 0.115f) * 27f);
                light = (0.92f + 0.07f * p.y + grain - bevel * 0.28f + line * 0.08f);
            }
            const float feather = 0.020f;
            float alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-feather, feather, edge));
            pixels[y * size + x] = new Color(light, light, light, alpha);
        }

        texture.SetPixels(pixels);
        texture.Apply(false, true);
        Vector4 border = shape is Shape.Paper or Shape.Tab or Shape.PhotoMask ? Vector4.one * 22f : Vector4.zero;
        sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f,
            100, 0, SpriteMeshType.FullRect, border);
        Sprites[shape] = sprite;
        return sprite;
    }

    private static float GetEdge(Shape shape, Vector2 p)
    {
        float x = Mathf.Abs(p.x), y = Mathf.Abs(p.y), radius = p.magnitude;
        switch (shape)
        {
            case Shape.Paper:
            case Shape.Tab:
                float corner = shape == Shape.Paper ? 1.69f : 1.55f;
                float fray = shape == Shape.Paper ? Mathf.Sin(p.y * 23f) * 0.018f : 0f;
                return Mathf.Max(Mathf.Max(x - 0.975f + fray, y - 0.94f), x + y - corner);
            case Shape.Seal:
                return Mathf.Max(Mathf.Max(x - 0.92f, y - 0.92f), x + y - 1.34f);
            case Shape.Move:
                return Mathf.Min(Mathf.Max(y - 0.18f, x - 0.49f),
                    Mathf.Max(Mathf.Abs(p.y) - (0.80f - p.x) * 0.82f, 0.04f - p.x));
            case Shape.Attack:
                float u = (p.x + p.y) * 0.707f, v = (p.x - p.y) * 0.707f;
                float blade = Mathf.Max(Mathf.Abs(v) - Mathf.Min(0.17f, (0.82f - u) * 0.62f), -u - 0.26f);
                float guard = Mathf.Max(Mathf.Abs(u + 0.29f) - 0.07f, Mathf.Abs(v) - 0.34f);
                float grip = Mathf.Max(Mathf.Abs(u + 0.52f) - 0.22f, Mathf.Abs(v) - 0.09f);
                return Mathf.Min(blade, Mathf.Min(guard, grip));
            case Shape.Spell:
                return x * 0.88f + y * 0.71f + Mathf.Min(x, y) * 1.26f - 0.59f;
            case Shape.Sun:
                float angle = Mathf.Atan2(p.y, p.x);
                float ray = 0.40f + 0.39f * Mathf.Pow(0.5f + 0.5f * Mathf.Cos(angle * 8f), 4f);
                return radius - ray;
            case Shape.Moon:
                return Mathf.Max(radius - 0.68f, 0.57f - (p - new Vector2(0.32f, 0.20f)).magnitude);
            case Shape.Portal:
                return Mathf.Min(Mathf.Abs(x + y - 0.76f) - 0.095f, x + y - 0.31f);
            case Shape.Lock:
                float body = Mathf.Max(x - 0.48f, Mathf.Abs(p.y + 0.20f) - 0.32f);
                float arch = Mathf.Max(Mathf.Abs((p - new Vector2(0f, 0.21f)).magnitude - 0.29f) - 0.082f, 0.10f - p.y);
                return Mathf.Min(body, arch);
            case Shape.Check:
                return Mathf.Min(DistanceToSegment(p, new Vector2(-0.58f, 0.02f), new Vector2(-0.18f, -0.38f)),
                    DistanceToSegment(p, new Vector2(-0.18f, -0.38f), new Vector2(0.59f, 0.43f))) - 0.15f;
            case Shape.PhotoMask:
                return new Vector2(Mathf.Max(x - 0.61f, 0f), Mathf.Max(y - 0.61f, 0f)).magnitude - 0.38f;
            case Shape.Ring:
                return Mathf.Abs(radius - 0.83f) - 0.051f;
            case Shape.Expand:
                float vertical = Mathf.Max(Mathf.Abs(x - 0.56f) - 0.07f, Mathf.Abs(y - 0.40f) - 0.21f);
                float horizontal = Mathf.Max(Mathf.Abs(y - 0.56f) - 0.07f, Mathf.Abs(x - 0.40f) - 0.21f);
                return Mathf.Min(vertical, horizontal);
            default:
                return radius - 0.8f;
        }
    }

    private static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
    {
        Vector2 segment = end - start;
        float fraction = Mathf.Clamp01(Vector2.Dot(point - start, segment) / segment.sqrMagnitude);
        return (point - start - segment * fraction).magnitude;
    }
}

/// <summary>The menu, cutscenes and gallery use the same set of stage illustrations.</summary>
internal static class StageArt
{
    internal const int Home = 0;
    static readonly string[] Scenes = { "Home", "Forest", "Eclipse", "Citadel" };

    internal static Sprite Entrance(int stage) => stage >= 0 && stage < Scenes.Length
        ? UnitSpriteCache.LoadSprite("Stage/Shared/" + Scenes[stage]) : null;

    internal static Sprite Battle(int stage) => UnitSpriteCache.LoadSprite($"Stage/Shared/Arena{stage}");
    internal static Sprite Victory(int stage) => UnitSpriteCache.LoadSprite($"Stage/Shared/Victory{stage}");
}
