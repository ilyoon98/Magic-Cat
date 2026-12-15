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
    private float hold;
    private Vector2 axis;
    private bool finishing;
    private Sprite reactionSprite;

    private void Awake()
    {
        source = GetComponent<SpriteRenderer>();
        outline = GetComponent<EnemyOutline>();
        properties = new MaterialPropertyBlock();
        impact = new GameObject("HitSprite").AddComponent<SpriteRenderer>();
        impact.transform.SetParent(transform, false);
        impact.enabled = false;
    }

    internal void Play(EnemyImpact hit, Sprite reaction = null)
    {
        if (!isActiveAndEnabled || source == null || source.sprite == null) return;
        hold = CombatPresentationSettings.HitStopEnabled ? hit.Stop : 0f;
        duration = hold + (hit.Lethal ? .32f : hit.Heavy ? .26f : .16f);
        strength = hit.Recoil * CombatPresentationSettings.MotionScale;
        axis = hit.Direction;
        finishing = hit.Lethal;
        reactionSprite = reaction;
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

        float t = Mathf.Clamp01(1f - (endedAt - time) / (duration - hold));
        float decay = (1f - t) * (1f - t);
        float push = finishing ? 1f - .25f * decay : Mathf.Cos(t * 5.5f) * decay;
        if (finishing) push *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.52f, 1f, t));
        Vector2 worldOffset = (axis * push + Vector2.up * (.24f * Mathf.Sin(t * Mathf.PI))) * strength;
        Vector2 offset = transform.InverseTransformVector(worldOffset);
        impact.sharedMaterial = source.sharedMaterial;
        impact.sprite = reactionSprite != null ? reactionSprite : source.sprite;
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
        outline?.SetImpactPose(offset, reactionSprite);
    }

    private void OnDisable() => StopMotion();

    internal void StopMotion()
    {
        endedAt = 0f;
        reactionSprite = null;
        if (source != null) source.forceRenderingOff = false;
        if (impact != null) impact.enabled = false;
        outline?.SetImpactPose(Vector2.zero, null);
    }
}
