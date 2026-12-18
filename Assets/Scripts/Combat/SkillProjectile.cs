using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System;

/// <summary>
/// 스킬 발사체 — 비행 중 통과한 지점과 도착 지점에서 판정을 실행한다.
/// </summary>
public class SkillProjectile : MonoBehaviour
{
    private static Sprite glowSprite;
    private static Material trailMaterial;
    private static readonly HashSet<SkillProjectile> ActiveProjectiles = new HashSet<SkillProjectile>();

    private bool cancelled;
    private Color projectileColor;
    private SpriteRenderer coreRenderer;
    private SpriteRenderer centerRenderer;
    private SpriteRenderer haloRenderer;
    private TrailRenderer projectileTrail;
    private Sprite[] flightFrames;

    private readonly struct ImpactWaypoint
    {
        public readonly float Progress;
        public readonly EnemyUnit Target;

        public ImpactWaypoint(float progress, EnemyUnit target)
        {
            Progress = progress;
            Target = target;
        }
    }

    public static bool HasActiveProjectiles => ActiveProjectiles.Count > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        ActiveProjectiles.Clear();
    }

    public static void Fire(Vector3 from, Vector3 to, Color color, float speed, Action onHit,
        Sprite[] frames = null) =>
        Launch(from, to, color, speed, onHit, null, null, frames, 1f);

    /// <summary>발사 순간의 적과 칸 중심을 가까운 칸부터 기록한다.</summary>
    internal static void FireThroughEnemies(Vector3 from, Vector3 to, Color color, float speed,
        IReadOnlyList<EnemyUnit> orderedTargets, Action<EnemyUnit> onImpact, Action onArrival = null,
        Sprite[] frames = null, float scale = 1f)
    {
        var waypoints = new ImpactWaypoint[orderedTargets.Count];
        Vector3 path = to - from;
        float pathLengthSquared = path.sqrMagnitude;
        float inversePathLengthSquared = pathLengthSquared > 0f ? 1f / pathLengthSquared : 0f;
        for (int i = 0; i < waypoints.Length; i++)
        {
            EnemyUnit enemy = orderedTargets[i];
            Vector3 cell = BoardManager.Instance.GridToWorld(enemy.GridPos);
            float progress = Vector3.Dot(cell - from, path) * inversePathLengthSquared;
            waypoints[i] = new ImpactWaypoint(Mathf.Clamp01(progress), enemy);
        }

        Launch(from, to, color, speed, onArrival, waypoints, onImpact, frames, scale);
    }

    private static void Launch(Vector3 from, Vector3 to, Color color, float speed, Action onArrival,
        ImpactWaypoint[] waypoints, Action<EnemyUnit> onImpact, Sprite[] frames, float scale)
    {
        var go = new GameObject("SkillProjectile");

        bool pixel = frames != null && frames.Length > 0;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = pixel ? frames[0] : GetGlowSprite();
        sr.color = pixel ? Color.white : color;
        sr.sortingOrder = 8;
        go.transform.localScale = Vector3.one * (pixel ? scale : .35f);

        // 픽셀 탄은 원화에 코어와 외곽광이 있어 공용 광원을 이중으로 만들지 않는다.
        SpriteRenderer halo = null;
        SpriteRenderer core = null;
        if (!pixel)
        {
            halo = GlowLayer(go.transform, "Halo", 2.15f, 7, new Color(color.r, color.g, color.b, .28f));
            core = GlowLayer(go.transform, "Core", .38f, 9, new Color(1f, 1f, 1f, .94f));
        }

        // 이동 경로를 읽기 쉽게 짧은 꼬리광을 남긴다.
        var trail = go.AddComponent<TrailRenderer>();
        trail.time = pixel ? .11f : .16f;
        trail.minVertexDistance = 0.025f;
        trail.startWidth = pixel ? .095f * scale : .21f;
        trail.endWidth = 0.015f;
        trail.startColor = new Color(color.r, color.g, color.b, 0.96f);
        trail.endColor = new Color(color.r, color.g, color.b, 0f);
        var material = GetTrailMaterial();
        if (material != null) trail.material = material;
        trail.sortingLayerName = "Default";
        trail.sortingOrder = 7;

        go.transform.position = from;
        var projectile = go.AddComponent<SkillProjectile>();
        projectile.projectileColor = color;
        projectile.coreRenderer = sr;
        projectile.centerRenderer = core;
        projectile.haloRenderer = halo;
        projectile.projectileTrail = trail;
        projectile.flightFrames = pixel ? frames : null;
        ActiveProjectiles.Add(projectile);
        projectile.StartCoroutine(projectile.Move(to, speed, onArrival, waypoints, onImpact));
    }

    private static SpriteRenderer GlowLayer(Transform parent, string name, float scale, int order, Color color)
    {
        var layer = new GameObject(name).AddComponent<SpriteRenderer>();
        layer.transform.SetParent(parent, false);
        layer.transform.localScale = Vector3.one * scale;
        layer.sprite = GetGlowSprite();
        layer.color = color;
        layer.sortingOrder = order;
        return layer;
    }

    /// <summary>전투 화면 이탈 시 남은 투사체와 지연된 명중 콜백을 모두 취소한다.</summary>
    public static void CancelAll()
    {
        foreach (var projectile in new List<SkillProjectile>(ActiveProjectiles))
        {
            if (projectile == null) continue;
            projectile.cancelled = true;
            Destroy(projectile.gameObject);
        }
        ActiveProjectiles.Clear();
    }

    private void OnDestroy()
    {
        ActiveProjectiles.Remove(this);
    }

    private IEnumerator Move(Vector3 target, float speed, Action onArrival,
        ImpactWaypoint[] waypoints, Action<EnemyUnit> onImpact)
    {
        Vector3 start = transform.position;
        Vector3 path = target - start;
        float duration = speed > 0f ? path.magnitude / speed : 0f;
        float angle = Mathf.Atan2(path.y, path.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
        float elapsed = 0f;
        int nextImpact = 0;

        try
        {
            while (!cancelled && elapsed < duration)
            {
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 2.2f);
                transform.position = Vector3.Lerp(start, target, eased);
                ResolveReachedWaypoints(eased, waypoints, onImpact, ref nextImpact);
                if (cancelled) yield break;

                if (flightFrames != null)
                {
                    coreRenderer.sprite = flightFrames[(int)(elapsed * 30f) % flightFrames.Length];
                }
                else if (haloRenderer != null)
                {
                    float pulse = 0.39f + Mathf.Sin(elapsed * 30f) * 0.035f;
                    transform.localScale = new Vector3(pulse * 1.22f, pulse, 1f);
                    float haloPulse = 2.10f + Mathf.Sin(elapsed * 22f + 0.8f) * 0.20f;
                    haloRenderer.transform.localScale = Vector3.one * haloPulse;
                }
                elapsed += Time.deltaTime;
                yield return null;
            }

            if (cancelled) yield break;
            transform.position = target;
            ResolveReachedWaypoints(1f, waypoints, onImpact, ref nextImpact);
            if (cancelled) yield break;
            onArrival?.Invoke();
            if (cancelled) yield break;

            // 비행과 판정이 끝난 뒤에는 광원만 짧게 남긴다.
            ActiveProjectiles.Remove(this);
            if (flightFrames == null)
                yield return StartCoroutine(ImpactPulse());
        }
        finally
        {
            // 취소 또는 콜백 예외로 중단돼도 턴 종료가 이 투사체를 기다리지 않게 한다.
            ActiveProjectiles.Remove(this);
            if (!cancelled && this != null) Destroy(gameObject);
        }
    }

    private void ResolveReachedWaypoints(float progress, ImpactWaypoint[] waypoints, Action<EnemyUnit> onImpact, ref int nextImpact)
    {
        if (waypoints == null) return;
        while (!cancelled && nextImpact < waypoints.Length && waypoints[nextImpact].Progress <= progress)
        {
            EnemyUnit enemy = waypoints[nextImpact++].Target;
            if (enemy != null && enemy.IsAlive) onImpact(enemy);
        }
    }

    private IEnumerator ImpactPulse()
    {
        if (projectileTrail != null)
        {
            projectileTrail.emitting = false;
            projectileTrail.Clear();
        }

        const float duration = 0.14f;
        float elapsed = 0f;
        Vector3 startScale = transform.localScale;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 2f);
            transform.localScale = Vector3.Lerp(startScale, Vector3.one * 0.78f, eased);

            float alpha = 1f - t;
            if (coreRenderer != null)
                coreRenderer.color = new Color(projectileColor.r, projectileColor.g, projectileColor.b, alpha);
            if (centerRenderer != null)
                centerRenderer.color = new Color(1f, 1f, 1f, alpha * 0.94f);
            if (haloRenderer != null)
                haloRenderer.color = new Color(projectileColor.r, projectileColor.g, projectileColor.b, alpha * 0.30f);
            yield return null;
        }
    }

    private static Sprite GetGlowSprite()
    {
        if (glowSprite != null) return glowSprite;

        int size = 32;
        var tex = new Texture2D(size, size);
        tex.name = "RuntimeProjectileGlow";
        var pixels = new Color[size * size];
        float center = size / 2f;
        float radius = size / 2f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - center, dy = y - center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                // 작은 화면에서도 흰 코어 바깥의 속성색이 남도록 안쪽은 선명하게 유지한다.
                float alpha = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(.36f, 1f, dist / radius));
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        tex.SetPixels(pixels);
        tex.Apply();
        glowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        glowSprite.name = "RuntimeProjectileGlowSprite";
        return glowSprite;
    }

    private static Material GetTrailMaterial()
    {
        if (trailMaterial != null) return trailMaterial;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("UI/Default");
        if (shader == null) return null;
        trailMaterial = new Material(shader) { name = "RuntimeProjectileTrail" };
        return trailMaterial;
    }
}
