using UnityEngine;
using UnityEngine.UI;

/// <summary>Point-filtered effects in UI space. IdleHero alone controls the portrait.</summary>
internal sealed class HomeMagic
{
    private readonly Image image;
    private readonly Sprite[] frames;

    private HomeMagic(Transform parent, string clip, int count, float x, float y, float w, float h)
    {
        image = StarLayout.Box(parent, clip, x, y, w, h, Color.white);
        image.enabled = false;
        frames = UnitSpriteCache.LoadBoardFrames("Effects/" + clip, count);
    }

    internal static HomeMagic Aurora(Transform page) =>
        new HomeMagic(page, "HomeAurora", 16, 153, 304, 623, 362);

    internal static HomeMagic Meteor(Transform page) =>
        new HomeMagic(page, "HomeComet", 18, 143, 342, 498, 498);

    internal static HomeMagic Spell(Image portrait, int stage)
    {
        // Offsets in the idle atlas's 112 x 160 logical pixels.
        float scale = portrait.rectTransform.sizeDelta.x / 112f;
        var (clip, x, y) = stage switch
        {
            1 => ("HomeTide", -28, 49),
            2 => ("HomeTwins", -19, 25),
            _ => ("HomeAtlas", 9, 26)
        };
        return new HomeMagic(portrait.transform, clip, 16, x * scale, y * scale, 48 * scale, 48 * scale);
    }

    internal void Sample(float time, float duration, float opacity = 1)
    {
        bool visible = frames != null && time >= 0 && time < duration;
        if (image.enabled != visible) image.enabled = visible;
        if (!visible) return;
        var sprite = frames[Mathf.Min((int)(time / duration * frames.Length), frames.Length - 1)];
        if (image.sprite != sprite) image.sprite = sprite;
        if (image.color.a != opacity) image.color = new Color(1, 1, 1, opacity);
    }
}
