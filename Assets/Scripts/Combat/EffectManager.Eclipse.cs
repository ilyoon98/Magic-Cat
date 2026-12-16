using System.Collections;
using UnityEngine;

// 전투 효과만 재생한다. 판정과 입력 시간은 발사체와 스킬에서 관리한다.
public partial class EffectManager
{
    private const string EclipsePath = "Effects/Eclipse";

    internal static Sprite[] EclipseProjectile(BlackWhitePlayerUnit.Mode mode)
    {
        string name = mode switch
        {
            BlackWhitePlayerUnit.Mode.Black => "Umbral",
            BlackWhitePlayerUnit.Mode.White => "Ivory",
            _ => "Silver"
        };
        return UnitSpriteCache.LoadBoardFrames(EclipsePath + name, 8, 48);
    }

    private void PlayEclipseCast(Vector3 caster, bool dark) =>
        PlayBoardClip(EclipsePath + (dark ? "NightCast" : "DayCast"), caster, .42f, order: 4);

    internal void MarkWhiteTarget(Vector3 target, float flightTime) =>
        PlayBoardClip(EclipsePath + "Daymark", target, Mathf.Max(.12f, flightTime));

    internal void PlayEclipseImpact(Vector3 position, bool dark, bool empowered = false)
    {
        AudioManager.Instance?.PlaySFX(dark ? "SFX_Pierce" : "SFX_SunSeal");
        PlayBoardClip(EclipsePath + (dark ? "MoonBreak" : "Smite"), position, dark ? .34f : .38f,
            scale: empowered ? 1.07f : .82f);
    }

    internal void PlayEclipseChain(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        PlayBoardClip(EclipsePath + "Chain", (from + to) * .5f, .17f,
            angle: Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, span: delta.magnitude);
    }

    internal void PlayHolyGroundPlacement(FloorObject holy, int radius, bool empowered)
    {
        // 벽이나 기존 설치물이 있어도 중심에서 같은 거리에 있는 칸은 함께 빛난다.
        Vector3 pos = BoardManager.Instance.GridToWorld(holy.GridPos);
        PlayBoardClip(EclipsePath + "Seal", pos, .42f, scale: empowered ? 1f : .89f,
            delay: .07f * radius, anchor: holy);
    }

    internal void PlayHolyGroundTrigger(Vector3 position, bool player, bool restored = false)
    {
        if (!restored) AudioManager.Instance?.PlaySFX("SFX_SunSeal");
        if (!player)
            PlayBoardClip(EclipsePath + "Smite", position, .44f);
        else if (restored)
            PlayBoardClip(EclipsePath + "Mercy", position, .64f);
        else
            PlayBoardClip(EclipsePath + "Grace", position, .32f, scale: .78f);
    }

    internal void PlayEclipseVictory(Vector3 position) =>
        PlayBoardClip(EclipsePath + "Coronation", position, .39f, scale: 1.25f, order: 4);

    // 96×96, 48 px/칸. 기존 풀에 귀속시켜 맵을 나가면 대기 중이거나 재생 중인 효과도 같이 정리한다.
    private void PlayBoardClip(string path, Vector3 pos, float duration, int order = 8,
        float scale = 1f, float angle = 0f, float span = 0f, float delay = 0f, FloorObject anchor = null,
        bool unscaled = false)
    {
        Sprite[] frames = UnitSpriteCache.LoadBoardFrames(path, 16, 48);
        if (frames == null || !isActiveAndEnabled) return;
        StartCoroutine(AnimateBoardClip(frames, pos, duration, order, scale, angle, span, delay, anchor, unscaled));
    }

    private IEnumerator AnimateBoardClip(Sprite[] frames, Vector3 pos, float duration, int order,
        float scale, float angle, float span, float delay, FloorObject anchor, bool unscaled)
    {
        bool bound = anchor != null;
        if (delay > 0f)
        {
            if (unscaled) yield return new WaitForSecondsRealtime(delay);
            else yield return new WaitForSeconds(delay);
        }
        if (bound && (anchor == null || !anchor.isActiveAndEnabled)) yield break;
        bool reduced = CombatPresentationSettings.Density == 0;
        if (reduced) scale *= .86f;
        SpriteRenderer mark = AcquireMark(frames[0], order);
        mark.color = new Color(1f, 1f, 1f, reduced ? .73f : 1f);
        mark.flipX = mark.flipY = false;
        mark.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, 0f, angle));
        mark.transform.localScale = new Vector3(span > 0f ? span : scale, scale, 1f);
        float elapsed = 0f;
        while (elapsed < duration && (!bound || (anchor != null && anchor.isActiveAndEnabled)))
        {
            mark.sprite = frames[Mathf.Min(frames.Length - 1, (int)(elapsed / duration * frames.Length))];
            yield return null;
            elapsed += unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
        }
        ReleasePooledObject(mark.gameObject, attackStreakPool, MaxSpritePoolSize);
    }
}
