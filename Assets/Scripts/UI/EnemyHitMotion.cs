using UnityEngine;

/// <summary>피격 표시말만 흔들고 타일 위치와 머리 위 체력바는 고정한다.</summary>
[DefaultExecutionOrder(30)]
internal sealed class EnemyHitMotion : MonoBehaviour
{
    private MaterialPropertyBlock properties;
    private SpriteRenderer source;
    private SpriteRenderer impact;
    private EnemyOutline outline;
    private float endedAt;
    private float duration;
    private float strength;

    private void Awake()
    {
        source = GetComponent<SpriteRenderer>();
        outline = GetComponent<EnemyOutline>();
        properties = new MaterialPropertyBlock();
        impact = new GameObject("HitSprite").AddComponent<SpriteRenderer>();
        impact.transform.SetParent(transform, false);
        impact.enabled = false;
    }

    internal void Play(bool heavy)
    {
        if (!isActiveAndEnabled || source == null || source.sprite == null) return;
        duration = heavy ? 0.29f : 0.16f;
        strength = (heavy ? 0.23f : 0.12f) * CombatPresentationSettings.MotionScale;
        endedAt = Time.unscaledTime + duration;
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (endedAt <= 0f) return;
        float time = Time.unscaledTime;
        if (time >= endedAt || source == null || !source.enabled)
        {
            StopMotion();
            return;
        }

        float t = 1f - (endedAt - time) / duration;
        float decay = (1f - t) * (1f - t);
        var offset = new Vector2(Mathf.Cos(t * 14f), Mathf.Sin(t * 14f) * 0.32f) * (strength * decay);
        impact.sharedMaterial = source.sharedMaterial;
        impact.sprite = source.sprite;
        impact.color = source.color;
        impact.sortingLayerID = source.sortingLayerID;
        impact.sortingOrder = source.sortingOrder;
        impact.flipX = source.flipX;
        impact.flipY = source.flipY;
        source.GetPropertyBlock(properties);
        impact.SetPropertyBlock(properties);
        impact.transform.localPosition = offset;
        impact.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 13f) * decay * strength * 37f);
        impact.enabled = true;
        source.forceRenderingOff = true;
        outline?.SetImpactOffset(offset);
    }

    private void OnDisable() => StopMotion();

    private void StopMotion()
    {
        endedAt = 0f;
        if (source != null) source.forceRenderingOff = false;
        if (impact != null) impact.enabled = false;
        outline?.SetImpactOffset(Vector2.zero);
    }
}
