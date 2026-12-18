using System.Collections;
using UnityEngine;

/// <summary>상태별 고정 슬롯을 두어 체력바와 공격 예고 영역을 비워 둔다.</summary>
public sealed class UnitStatusDisplay : MonoBehaviour
{
    internal enum Kind { Burn, Conductive, Stagger }

    private static readonly Color[] StatusColors =
    {
        new Color(1f, 0.62f, 0.30f),
        new Color(0.35f, 0.94f, 1f),
        new Color(1f, 0.88f, 0.41f)
    };

    private static readonly string[][] GlyphPixels =
    {
        new[] { "...#.....", "...##....", "..####...", "..####.#.", ".###.###.", ".##..###.", ".#######.", "..#####..", "...###..." },
        new[] { ".....##..", "....##...", "...##....", "..##.....", ".######..", "....##...", "...##....", "..##.....", "..#......" },
        new[] { "....#....", "....#....", "...###...", "...###...", "#########", "...###...", "...###...", "....#....", "....#...." }
    };

    private static readonly Sprite[] GlyphSprites = new Sprite[GlyphPixels.Length];
    private readonly Badge[] badges = new Badge[GlyphPixels.Length];

    private sealed class Badge
    {
        internal SpriteRenderer Back;
        internal SpriteRenderer Glyph;
        internal Color Color;
        internal Coroutine Transition;
    }

    internal void SetStatus(Kind kind, bool active, bool animate)
    {
        int index = (int)kind;
        var badge = badges[index];
        if (badge == null)
        {
            if (!active) return;
            badges[index] = badge = CreateBadge(kind);
        }

        if (badge.Transition != null)
        {
            StopCoroutine(badge.Transition);
            badge.Transition = null;
        }

        GameObject root = badge.Back.gameObject;
        if (!animate || !CombatPresentationSettings.FlashEnabled || !isActiveAndEnabled)
        {
            SetAppearance(badge, 1f, 1f);
            root.SetActive(active);
            return;
        }

        root.SetActive(true);
        badge.Transition = StartCoroutine(AnimateTransition(badge, active));
    }

    private Badge CreateBadge(Kind kind)
    {
        int index = (int)kind;
        var background = new GameObject(kind.ToString());
        background.transform.SetParent(transform, false);
        background.transform.localPosition = GetComponentInParent<EnemyUnit>() != null
            ? Vector3.up * ((1 - index) * .215f)
            : Vector3.right * ((index - 1) * .235f);
        var back = background.AddComponent<SpriteRenderer>();
        back.sprite = UnitSpriteCache.CircleSprite;
        // 타일 하이라이트(최대 12)보다 위, 전투 피해 팝업(20)과는 겹치지 않게 한다.
        back.sortingOrder = 13;

        var icon = new GameObject("Glyph");
        icon.transform.SetParent(background.transform, false);
        icon.transform.localScale = Vector3.one * 0.77f;
        var glyph = icon.AddComponent<SpriteRenderer>();
        glyph.sprite = GetGlyphSprite(kind);
        glyph.sortingOrder = 14;

        return new Badge { Back = back, Glyph = glyph, Color = StatusColors[index] };
    }

    private IEnumerator AnimateTransition(Badge badge, bool active)
    {
        const float duration = 0.15f;
        float motion = CombatPresentationSettings.MotionScale;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            float progress = elapsed / duration;
            float remaining = 1f - progress;
            float scale = active ? 1f + 0.18f * motion * remaining : 1f - 0.3f * motion * progress;
            float opacity = active ? 1f : 0.68f * remaining;
            SetAppearance(badge, scale, opacity);
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        SetAppearance(badge, 1f, 1f);
        badge.Back.gameObject.SetActive(active);
        badge.Transition = null;
    }

    private static void SetAppearance(Badge badge, float scale, float opacity)
    {
        badge.Back.transform.localScale = Vector3.one * (0.215f * scale);
        badge.Back.color = new Color(0.025f, 0.035f, 0.055f, 0.94f * opacity);
        Color foreground = badge.Color;
        foreground.a *= opacity;
        badge.Glyph.color = foreground;
    }

    private static Sprite GetGlyphSprite(Kind kind)
    {
        int index = (int)kind;
        if (GlyphSprites[index] != null) return GlyphSprites[index];

        string[] image = GlyphPixels[index];
        int size = image.Length;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = $"StatusGlyph_{kind}",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color[size * size];
        for (int row = 0; row < size; row++)
        for (int column = 0; column < size; column++)
            pixels[(size - 1 - row) * size + column] = image[row][column] == '#' ? Color.white : Color.clear;
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f, size,
            0, SpriteMeshType.FullRect);
        sprite.name = texture.name;
        return GlyphSprites[index] = sprite;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        foreach (var badge in badges)
        {
            if (badge == null) continue;
            badge.Transition = null;
            badge.Back.gameObject.SetActive(false);
        }
    }
}
