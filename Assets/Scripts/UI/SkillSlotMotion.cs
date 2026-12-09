using UnityEngine;
using UnityEngine.UI;

/// <summary>스킬 상태를 보간하고, 능력이 돌아오는 순간에 한 번만 빛을 낸다.</summary>
internal sealed class SkillSlotMotion : MonoBehaviour
{
    private const float SweepTime = 0.54f;
    private const float GleamTime = 0.64f;
    private Image ring;
    private Image gleam;
    private Image readyEdge;
    private readonly Image[] sparks = new Image[7];
    private RectTransform slot;
    private float sizeFactor;
    private float goal = -1f, startFill, movingAt, gleamAt = -10f;
    private int identity;

    internal void Build(RectTransform root, Image progress)
    {
        slot = root;
        sizeFactor = root.sizeDelta.x / 148f;
        ring = progress;
        gleam = AddMark("ReadyGleam", AtlasUI.Shape.Seal, 189f);
        readyEdge = AddMark("ReadyEdge", AtlasUI.Shape.Ring, 198f);
        for (int i = 0; i < sparks.Length; i++)
            sparks[i] = AddMark($"ReadySpark{i}", AtlasUI.Shape.Spell, 20f + i * 4f);
        StopGleam();
    }

    internal void SetProgress(float fill, int key, bool flashOnGain)
    {
        fill = Mathf.Clamp01(fill);
        if (goal < 0f)
        {
            ring.fillAmount = goal = fill;
            identity = key;
            return;
        }
        if (goal == fill && key == identity) return;
        if (identity != key || fill < goal) StopGleam();
        else if (fill > goal && flashOnGain)
        {
            gleamAt = Time.unscaledTime;
            gleam.enabled = true;
            readyEdge.enabled = true;
            foreach (Image spark in sparks) spark.enabled = true;
        }
        startFill = ring.fillAmount;
        movingAt = Time.unscaledTime;
        goal = fill;
        identity = key;
    }

    internal void ResetProgress()
    {
        goal = -1f;
        if (slot != null) StopGleam();
    }

    private void Update()
    {
        if (ring == null || goal < 0f) return;
        if (ring.fillAmount != goal)
        {
            float t = Mathf.Clamp01((Time.unscaledTime - movingAt) / SweepTime);
            ring.fillAmount = Mathf.SmoothStep(startFill, goal, t);
        }
        if (!gleam.enabled) return;

        float phase = Mathf.Clamp01((Time.unscaledTime - gleamAt) / GleamTime);
        float falloff = Mathf.Pow(1f - phase, 2f);
        gleam.color = new Color(1f, 0.83f, 0.40f, falloff * 0.81f * CombatPresentationSettings.FlashScale);
        readyEdge.color = new Color(1f, 0.94f, 0.66f, falloff * CombatPresentationSettings.FlashScale);
        readyEdge.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.77f, 1.26f, phase);
        slot.localScale = Vector3.one * (1f + Mathf.Sin(phase * Mathf.PI) * falloff * 0.36f);
        for (int i = 0; i < sparks.Length; i++)
        {
            float angle = (25f + i * 360f / sparks.Length) * Mathf.Deg2Rad;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            sparks[i].rectTransform.anchoredPosition = direction * (Mathf.Lerp(62f, 131f, phase) * sizeFactor);
            sparks[i].rectTransform.localScale = Vector3.one * (1f - phase * 0.50f);
            sparks[i].color = new Color(1f, 0.91f, 0.60f, falloff);
        }
        if (phase >= 1f) StopGleam();
    }

    private void StopGleam()
    {
        slot.localScale = Vector3.one;
        gleam.enabled = false;
        readyEdge.enabled = false;
        foreach (Image spark in sparks) spark.enabled = false;
    }

    private Image AddMark(string name, AtlasUI.Shape shape, float size)
    {
        var image = new GameObject(name).AddComponent<Image>();
        image.transform.SetParent(slot, false);
        image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.one * 0.5f;
        image.rectTransform.sizeDelta = Vector2.one * (size * sizeFactor);
        image.raycastTarget = false;
        AtlasUI.Surface(image, shape, Color.clear);
        return image;
    }
}
