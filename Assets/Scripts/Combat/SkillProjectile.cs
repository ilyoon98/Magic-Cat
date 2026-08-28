using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System;

/// <summary>
/// 스킬 발사체 - 출발지에서 목표 위치까지 날아간 뒤 이펙트 실행
/// </summary>
public class SkillProjectile : MonoBehaviour
{
    private static Sprite glowSprite;
    private static Material trailMaterial;
    private static readonly HashSet<SkillProjectile> ActiveProjectiles = new HashSet<SkillProjectile>();

    private bool cancelled;

    public static bool HasActiveProjectiles => ActiveProjectiles.Count > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        ActiveProjectiles.Clear();
    }

    public static void Fire(Vector3 from, Vector3 to, Color color, float speed, Action onHit)
    {
        var go = new GameObject("SkillProjectile");

        // 발사체 시각 — 빛나는 원
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetGlowSprite();
        sr.color = color;
        sr.sortingOrder = 8;
        go.transform.localScale = Vector3.one * 0.35f;

        // 이동 경로를 읽기 쉽게 짧은 꼬리광을 남긴다.
        var trail = go.AddComponent<TrailRenderer>();
        trail.time = 0.16f;
        trail.minVertexDistance = 0.025f;
        trail.startWidth = 0.18f;
        trail.endWidth = 0.015f;
        trail.startColor = new Color(color.r, color.g, color.b, 0.82f);
        trail.endColor = new Color(color.r, color.g, color.b, 0f);
        var material = GetTrailMaterial();
        if (material != null) trail.material = material;
        trail.sortingLayerName = "Default";
        trail.sortingOrder = 7;

        go.transform.position = from;
        var projectile = go.AddComponent<SkillProjectile>();
        ActiveProjectiles.Add(projectile);
        projectile.StartCoroutine(projectile.Move(to, speed, onHit));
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

    private IEnumerator Move(Vector3 target, float speed, Action onHit)
    {
        float dist = Vector3.Distance(transform.position, target);
        float duration = dist / speed;
        Vector3 start = transform.position;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 2.2f);
            transform.position = Vector3.Lerp(start, target, eased);
            // 이동 방향으로 회전
            Vector3 dir = (target - start).normalized;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0, 0, angle);
            float pulse = 0.34f + Mathf.Sin(elapsed * 30f) * 0.035f;
            transform.localScale = Vector3.one * pulse;
            elapsed += Time.deltaTime;
            yield return null;
        }

        transform.position = target;
        if (!cancelled)
            onHit?.Invoke();
        Destroy(gameObject);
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
                float alpha = Mathf.Clamp01(1f - dist / radius);
                alpha = alpha * alpha; // 가운데가 밝은 glow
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
