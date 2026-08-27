using UnityEngine;

/// <summary>
/// 데미지/힐 숫자가 위로 떠오르며 사라지는 팝업
/// </summary>
public class DamagePopup : MonoBehaviour
{
    private TextMesh textMesh;
    private float lifetime = 1.05f;
    private float elapsed;
    private Vector3 velocity;
    private Vector3 startScale;

    public static void Create(Vector3 worldPos, int amount, bool isHeal = false, bool isCritical = false)
    {
        var go = new GameObject("DamagePopup");
        go.transform.position = worldPos + new Vector3(Random.Range(-0.2f, 0.2f), 0.3f, 0f);
        go.transform.localScale = Vector3.one * 0.55f;

        var tm = go.AddComponent<TextMesh>();
        tm.fontSize = isCritical ? 56 : 42;
        tm.characterSize = 0.08f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontStyle = isCritical ? FontStyle.Bold : FontStyle.Normal;

        if (isHeal)
        {
            tm.text = amount > 0 ? $"+{amount}" : "MAX";
            tm.color = amount > 0
                ? new Color(0.30f, 1f, 0.52f)
                : new Color(0.65f, 0.90f, 0.72f);
        }
        else
        {
            tm.text = amount > 0
                ? (isCritical ? $"!! {amount} !!" : $"-{amount}")
                : "BLOCK";
            tm.color = isCritical ? new Color(1f, 0.3f, 0.1f) : new Color(1f, 0.85f, 0.2f);
        }

        tm.GetComponent<MeshRenderer>().sortingOrder = 20;

        var popup = go.AddComponent<DamagePopup>();
        popup.textMesh = tm;
        popup.velocity = new Vector3(Random.Range(-0.18f, 0.18f), isCritical ? 1.75f : 1.35f, 0f);
        popup.startScale = isCritical ? Vector3.one * 1.08f : Vector3.one;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        transform.position += velocity * Time.deltaTime;
        velocity = Vector3.Lerp(velocity, new Vector3(0f, 0.35f, 0f), 6f * Time.deltaTime);

        float t = Mathf.Clamp01(elapsed / lifetime);
        float punch = t < 0.16f
            ? Mathf.Lerp(0.55f, 1.22f, t / 0.16f)
            : Mathf.Lerp(1.22f, 0.92f, (t - 0.16f) / 0.84f);
        transform.localScale = startScale * punch;

        float alpha = t < 0.48f ? 1f : Mathf.InverseLerp(1f, 0.48f, t);
        var c = textMesh.color;
        c.a = alpha;
        textMesh.color = c;

        if (elapsed >= lifetime)
            Destroy(gameObject);
    }
}
