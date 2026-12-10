using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
internal sealed class EnemyOutline : MonoBehaviour
{
    private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
    private static readonly int UvBoundsId = Shader.PropertyToID("_UvBounds");
    private static readonly int WidthId = Shader.PropertyToID("_Width");
    private static readonly Dictionary<Sprite, Sprite> FullSprites = new();
    private static Material material;

    private SpriteRenderer source;
    private SpriteRenderer outline;
    private Sprite lastSprite;
    private Sprite impactSprite;
    private MaterialPropertyBlock properties;
    private Color restColor;
    private Color attackColor;
    private float accentUntil;

    internal void Initialize(bool boss, Color attackTint)
    {
        restColor = boss ? new Color(1f, 0.58f, 0.40f, 0.87f) : new Color(0.98f, 0.78f, 0.55f, 0.78f);
        attackColor = Color.Lerp(attackTint, Color.white, 0.38f);
        attackColor.a = 1f;
        Refresh();
    }

    internal void Accent(float seconds) => accentUntil = Time.unscaledTime + seconds;

    internal void HideForDefeat()
    {
        if (outline != null) outline.enabled = false;
        enabled = false;
    }

    internal void SetImpactPose(Vector2 offset, Sprite sprite)
    {
        if (outline != null) outline.transform.localPosition = offset;
        if (impactSprite == sprite) return;
        impactSprite = sprite;
        Refresh();
    }

    private void Awake()
    {
        source = GetComponent<SpriteRenderer>();
        if (material == null)
        {
            Shader shader = Resources.Load<Shader>("Rendering/EnemyOutline");
            if (shader == null) return;
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }
        outline = new GameObject("EnemyOutline").AddComponent<SpriteRenderer>();
        outline.transform.SetParent(transform, false);
        outline.sharedMaterial = material;
        properties = new MaterialPropertyBlock();
    }

    private void LateUpdate() => Refresh();

    private void Refresh()
    {
        if (outline == null || source == null) return;
        Sprite visibleSprite = impactSprite != null ? impactSprite : source.sprite;
        outline.enabled = source.enabled && visibleSprite != null;
        if (!outline.enabled) return;

        if (visibleSprite != lastSprite)
        {
            lastSprite = visibleSprite;
            outline.sprite = GetFullSprite(lastSprite);
            Vector2 min = Vector2.one;
            Vector2 max = Vector2.zero;
            foreach (Vector2 uv in outline.sprite.uv)
            {
                min = Vector2.Min(min, uv);
                max = Vector2.Max(max, uv);
            }
            properties.SetVector(UvBoundsId, new Vector4(min.x, min.y, max.x, max.y));
            properties.SetFloat(WidthId, Mathf.Max(1f, lastSprite.rect.height * 0.021f));
        }

        outline.sortingLayerID = source.sortingLayerID;
        outline.sortingOrder = source.sortingOrder - 1;
        outline.transform.localScale = new Vector3(source.flipX ? -1f : 1f, source.flipY ? -1f : 1f, 1f);
        float accent = Mathf.Clamp01((accentUntil - Time.unscaledTime) * 6f);
        Color tint = Color.Lerp(restColor, attackColor, accent);
        tint.a *= source.color.a;
        properties.SetColor(OutlineColorId, tint);
        outline.SetPropertyBlock(properties);
    }

    private static Sprite GetFullSprite(Sprite sprite)
    {
        if (sprite.packed) return sprite;
        if (FullSprites.TryGetValue(sprite, out Sprite full) && full != null) return full;
        full = Sprite.Create(sprite.texture, sprite.rect, sprite.pivot / sprite.rect.size,
            sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        FullSprites[sprite] = full;
        return full;
    }
}
