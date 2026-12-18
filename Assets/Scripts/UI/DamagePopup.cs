using UnityEngine;

/// <summary>
/// 데미지/힐 숫자가 위로 떠오르며 사라지는 팝업
/// </summary>
public class DamagePopup : MonoBehaviour
{
    private TextMesh textMesh;
    private TextMesh shadow;
    private float lifetime;
    private float elapsed;
    private Vector3 origin;
    private float scale;

    public static void Create(Vector3 worldPos, int amount, bool isHeal = false, bool isCritical = false,
        bool isPlayerDamage = false, bool instant = false, Color? impactTint = null)
    {
        var go = new GameObject("DamagePopup");
        go.transform.position = worldPos + Vector3.up * (isPlayerDamage ? 0.47f : impactTint.HasValue ? .49f : .34f);
        string number = instant ? "즉사" : isHeal ? $"+{amount}" : amount > 0 ? $"-{amount}" : "막힘";
        Color color = isHeal ? new Color(0.59f, 1f, 0.75f) :
            isPlayerDamage ? new Color(1f, 0.62f, 0.52f) :
            isCritical ? new Color(1f, 0.78f, 0.40f) : new Color(1f, 0.94f, 0.80f);
        if (impactTint.HasValue) color = Color.Lerp(impactTint.Value, Color.white, isCritical ? .38f : .68f);
        int size = isPlayerDamage || isCritical ? 52 : 42;
        var shadowRoot = new GameObject("Shadow");
        shadowRoot.transform.SetParent(go.transform, false);
        shadowRoot.transform.localPosition = new Vector3(0.023f, -0.035f, 0f);

        var popup = go.AddComponent<DamagePopup>();
        float characterSize = isPlayerDamage ? 0.094f : 0.075f;
        popup.textMesh = CreateText(go, number, color, size, characterSize, 32);
        popup.shadow = CreateText(shadowRoot, number, new Color(0.095f, 0.045f, 0.060f), size, characterSize, 31);
        popup.origin = go.transform.position;
        popup.scale = isPlayerDamage ? 1.02f : 0.60f;
        popup.lifetime = isPlayerDamage || isCritical ? 0.72f : 0.56f;
        go.transform.localScale = Vector3.one * popup.scale * 0.86f;
    }

    private static TextMesh CreateText(GameObject target, string content, Color color, int size,
        float characterSize, int order)
    {
        var label = target.AddComponent<TextMesh>();
        label.font = UITheme.StrongFont;
        label.fontSize = size;
        label.characterSize = characterSize;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.fontStyle = FontStyle.Bold;
        label.text = content;
        label.color = color;
        var renderer = target.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = label.font.material;
        renderer.sortingOrder = order;
        return label;
    }

    private void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / lifetime);
        float rise = 1f - Mathf.Pow(1f - t, 3f);
        float punch = t < 0.14f ? Mathf.Lerp(0.86f, 1.24f, t / 0.14f)
            : Mathf.Lerp(1.24f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.14f, 0.4f, t)));
        float motion = CombatPresentationSettings.MotionScale;
        transform.position = origin + Vector3.up * 0.45f * rise * motion;
        transform.localScale = Vector3.one * scale * Mathf.Lerp(1f, punch, motion);

        float alpha = 1f - Mathf.InverseLerp(0.56f, 1f, t);
        var c = textMesh.color;
        c.a = alpha;
        textMesh.color = c;
        c = shadow.color;
        c.a = alpha;
        shadow.color = c;

        if (elapsed >= lifetime)
            Destroy(gameObject);
    }
}
