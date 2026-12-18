using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>보스 전장 진입 시에만 재생한다. 시안의 기준 해상도는 960×540이다.</summary>
internal sealed class BossWarningOverlay : MonoBehaviour
{
    private const float BandSpeed = 150f;
    private const float BandPeriod = 72f;
    private Image wash;
    private RawImage backdrop, title, upper, lower;
    private CanvasGroup group;

    internal static BossWarningOverlay Build(RectTransform canvas)
    {
        var wash = BattlePixelStyle.Plate(canvas, "BossWarning", Vector2.zero, Vector2.zero,
            Vector2.zero, Color.clear);
        wash.rectTransform.anchorMax = Vector2.one;
        wash.raycastTarget = true;
        var overlay = wash.gameObject.AddComponent<BossWarningOverlay>();
        overlay.group = wash.gameObject.AddComponent<CanvasGroup>();
        overlay.wash = wash;
        overlay.backdrop = MakeImage(wash.transform, "Backdrop", BattlePixelStyle.LoadSprite("BossWarningBackdrop").texture);
        var strip = BattlePixelStyle.LoadSprite("BossWarningBand").texture;
        strip.wrapMode = TextureWrapMode.Repeat;
        overlay.upper = MakeImage(wash.transform, "Upper", strip);
        overlay.lower = MakeImage(wash.transform, "Lower", strip);
        overlay.title = MakeImage(wash.transform, "WARNING", BattlePixelStyle.LoadSprite("BossWarningTitle").texture);
        return overlay;
    }

    private static RawImage MakeImage(Transform parent, string name, Texture texture)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        image.rectTransform.SetParent(parent, false);
        image.raycastTarget = false;
        image.texture = texture;
        return image;
    }

    internal void Play(bool retry)
    {
        group.alpha = 0f;
        transform.SetAsLastSibling();
        gameObject.SetActive(true);
        StartCoroutine(Show(retry));
    }

    private IEnumerator Show(bool retry)
    {
        // 재도전 페이드가 끝나고 전장이 한 프레임 보인 뒤에 경고음을 낸다.
        while (SpecialSceneController.Instance?.IsTransitioning == true) yield return null;
        yield return null;
        bool still = CombatPresentationSettings.Density == 0;
        float unfold = retry ? .16f : .26f;
        float duration = retry ? .80f : 1.60f;
        AudioManager.Instance?.StartBossWarningLoop();
        for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
        {
            DrawFrame(t, unfold, duration, still);
            yield return null;
        }
        gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        // 정상 퇴장과 도중에 홈으로 돌아가는 경로를 함께 처리한다.
        if (AudioManager.Instance != null) AudioManager.Instance.StopBossWarningLoop();
    }

    private void DrawFrame(float time, float unfold, float duration, bool still)
    {
        Vector2 size = wash.rectTransform.rect.size;
        float scale = Mathf.Min(size.x / 960f, size.y / 540f);
        if (scale <= 0f) return;

        float edge = Mathf.Min(time, duration - time);
        float open = still ? 1f : Mathf.SmoothStep(0f, 1f, edge / unfold);
        group.alpha = edge > 0f ? 1f : 0f;
        float fade = Mathf.Clamp01(edge / (still ? unfold : .07f));
        float pulse = still ? .35f : .5f - .5f * Mathf.Cos(2f * Mathf.PI * time / duration);
        wash.color = new Color(0.84f, 0.025f, 0.09f, (.14f + .29f * pulse) * fade);
        upper.color = lower.color = title.color = new Color(1f, 1f, 1f, fade);

        float gap = 27f + Mathf.Round(64f * open);
        float phase = still ? 0 : Mathf.Repeat(Mathf.Round(time * BandSpeed) / BandPeriod, 1f);
        // 양의 UV 오프셋은 무늬를 왼쪽으로 이동시킨다.
        SetBand(upper, size.x, scale, gap, phase);
        SetBand(lower, size.x, scale, -gap, -phase);

        // 글자가 나타나는 동안에도 두 띠 사이로 전장이 비치지 않게 한다.
        float height = 2f * (gap - 27f);
        RevealCenter(backdrop, size.x, height, 128f, scale);
        RevealCenter(title, 540f * scale, height, 120f, scale);
    }

    private static void RevealCenter(RawImage image, float width, float opening, float fullHeight, float scale)
    {
        float height = Mathf.Min(fullHeight, opening);
        image.rectTransform.sizeDelta = new Vector2(width, height * scale);
        float visible = height / fullHeight;
        image.uvRect = new Rect(0f, (1f - visible) * .5f, 1f, visible);
    }

    private static void SetBand(RawImage band, float width, float scale, float y, float phase)
    {
        band.rectTransform.sizeDelta = new Vector2(width, 54f * scale);
        band.rectTransform.anchoredPosition = new Vector2(0, y * scale);
        band.uvRect = new Rect(phase, 0, width / (BandPeriod * scale), 1);
    }
}
