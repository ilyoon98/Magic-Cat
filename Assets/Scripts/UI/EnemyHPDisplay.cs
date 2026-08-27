using UnityEngine;

/// <summary>
/// 적 머리 위의 작은 월드 체력바.
/// 체력 변화 시에만 갱신하며, 전투 아트를 가리지 않도록 한 타일보다 좁게 표시한다.
/// </summary>
public class EnemyHPDisplay : MonoBehaviour
{
    private const float BarWidth = 0.76f;
    private const float BarHeight = 0.085f;

    private static Texture2D barTexture;
    private static Sprite centeredBarSprite;
    private static Sprite leftBarSprite;

    private Unit unit;
    private Transform displayRoot;
    private SpriteRenderer fillRenderer;
    private TextMesh valueText;

    public void Init(Unit target)
    {
        unit = target;
        if (displayRoot != null)
        {
            UpdateDisplay();
            return;
        }

        var root = new GameObject("HPDisplay");
        root.transform.SetParent(transform, false);
        root.transform.localPosition = new Vector3(0f, 0.59f, 0f);
        displayRoot = root.transform;

        var border = MakeBar("Border", displayRoot, centered: true, sortingOrder: 9);
        border.transform.localScale = new Vector3(BarWidth + 0.08f, BarHeight + 0.07f, 1f);
        border.color = new Color(0.015f, 0.02f, 0.035f, 0.96f);

        var background = MakeBar("Background", displayRoot, centered: true, sortingOrder: 10);
        background.transform.localScale = new Vector3(BarWidth, BarHeight, 1f);
        background.color = new Color(0.13f, 0.15f, 0.19f, 0.96f);

        fillRenderer = MakeBar("Fill", displayRoot, centered: false, sortingOrder: 11);
        fillRenderer.transform.localPosition = new Vector3(-BarWidth * 0.5f, 0f, 0f);
        fillRenderer.transform.localScale = new Vector3(BarWidth, BarHeight, 1f);

        var textGo = new GameObject("Value");
        textGo.transform.SetParent(displayRoot, false);
        textGo.transform.localPosition = new Vector3(0f, 0.008f, 0f);
        valueText = textGo.AddComponent<TextMesh>();
        valueText.fontSize = 28;
        valueText.characterSize = 0.032f;
        valueText.anchor = TextAnchor.MiddleCenter;
        valueText.alignment = TextAlignment.Center;
        valueText.fontStyle = FontStyle.Bold;
        valueText.color = new Color(0.96f, 0.98f, 1f, 0.96f);
        textGo.GetComponent<MeshRenderer>().sortingOrder = 12;

        UpdateDisplay();
    }

    public void UpdateDisplay()
    {
        if (unit == null || fillRenderer == null || valueText == null) return;

        int maxHp = Mathf.Max(1, unit.maxHp);
        int hp = Mathf.Clamp(unit.currentHp, 0, maxHp);
        float ratio = hp / (float)maxHp;

        fillRenderer.transform.localScale = new Vector3(BarWidth * ratio, BarHeight, 1f);
        fillRenderer.color = ratio > 0.55f
            ? new Color(0.24f, 0.86f, 0.43f, 1f)
            : ratio > 0.25f
                ? new Color(1f, 0.67f, 0.16f, 1f)
                : new Color(1f, 0.22f, 0.18f, 1f);

        valueText.text = $"{hp}/{maxHp}";
    }

    private static SpriteRenderer MakeBar(string name, Transform parent, bool centered, int sortingOrder)
    {
        EnsureSprites();
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = centered ? centeredBarSprite : leftBarSprite;
        renderer.sortingLayerName = "Default";
        renderer.sortingOrder = sortingOrder;
        return renderer;
    }

    private static void EnsureSprites()
    {
        if (centeredBarSprite != null && leftBarSprite != null) return;

        barTexture = new Texture2D(2, 2) { name = "RuntimeHealthBar", filterMode = FilterMode.Bilinear };
        barTexture.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
        barTexture.Apply();

        var rect = new Rect(0, 0, 2, 2);
        centeredBarSprite = Sprite.Create(barTexture, rect, new Vector2(0.5f, 0.5f), 2f);
        leftBarSprite = Sprite.Create(barTexture, rect, new Vector2(0f, 0.5f), 2f);
        centeredBarSprite.name = "RuntimeHealthBarCentered";
        leftBarSprite.name = "RuntimeHealthBarLeft";
    }
}
