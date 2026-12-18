using UnityEngine;

/// <summary>
/// 적 발밑의 작은 월드 체력바.
/// 체력 변화 시에만 갱신하며, 전투 아트를 가리지 않도록 한 타일보다 좁게 표시한다.
/// </summary>
public class EnemyHPDisplay : MonoBehaviour
{
    private const float BarWidth = 0.76f;
    private const float BarHeight = 0.135f;
    private const float Edge = 0.018f;
    private const float TrailHold = 0.075f;
    private const float TrailDuration = 0.44f;

    private static Texture2D barTexture;
    private static Sprite centeredBarSprite;
    private static Sprite leftBarSprite;

    private Unit unit;
    private Transform displayRoot;
    private SpriteRenderer fillRenderer;
    private SpriteRenderer trailRenderer;
    private TextMesh valueText;
    private TextMesh valueShadow;
    private float healthRatio = -1f;
    private float displayedTrail, trailStart, damagedAt;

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
        root.transform.localPosition = new Vector3(0f, -0.40f, 0f);
        displayRoot = root.transform;

        var border = MakeBar("Border", displayRoot, centered: true, sortingOrder: 9);
        border.transform.localScale = new Vector3(BarWidth + Edge * 2f, BarHeight + Edge * 2f, 1f);
        border.color = new Color(0.51f, 0.44f, 0.30f, 1f);

        var background = MakeBar("Background", displayRoot, centered: true, sortingOrder: 10);
        background.transform.localScale = new Vector3(BarWidth, BarHeight, 1f);
        background.color = new Color(0.108f, 0.095f, 0.070f, 1f);

        trailRenderer = MakeBar("DamageTrail", displayRoot, centered: false, sortingOrder: 11);
        trailRenderer.transform.localPosition = new Vector3(-BarWidth * 0.5f, 0f, 0f);
        trailRenderer.color = new Color(1f, 0.98f, 0.89f);
        fillRenderer = MakeBar("Fill", displayRoot, centered: false, sortingOrder: 12);
        fillRenderer.transform.localPosition = trailRenderer.transform.localPosition;
        fillRenderer.color = new Color(1f,.68f,.40f);

        valueShadow = MakeValueText("ValueShadow", new Vector3(0.008f, -0.003f, 0f), 13);
        valueText = MakeValueText("Value", new Vector3(0f, 0.008f, 0f), 14);

        if (unit.maxHp <= 6)
        {
            for (int i=1;i<unit.maxHp;i++)
            {
                var tick = MakeBar("Divider",displayRoot,centered:true,sortingOrder:13);
                tick.color = background.color;
                tick.transform.localPosition = new Vector3(BarWidth*(i/(float)unit.maxHp-.5f),0,0);
                tick.transform.localScale = new Vector3(.035f,BarHeight,1);
            }
        }
        UpdateDisplay();
    }

    public void UpdateAnchor(Vector2Int tile)
    {
        if (displayRoot == null || BoardManager.Instance == null) return;
        displayRoot.localPosition = new Vector3(0,-.395f,0);
        displayRoot.localScale = Vector3.one;
    }

    public void UpdateDisplay()
    {
        if (unit == null || fillRenderer == null || valueText == null) return;

        int maxHp = Mathf.Max(1, unit.maxHp);
        int hp = Mathf.Clamp(unit.currentHp, 0, maxHp);
        float ratio = hp / (float)maxHp;

        if (ratio != healthRatio)
        {
            if (healthRatio < 0f || ratio >= healthRatio)
                SetTrail(ratio);
            else
            {
                trailStart = displayedTrail;
                damagedAt = Time.unscaledTime;
            }
            healthRatio = ratio;
            fillRenderer.transform.localScale = new Vector3(BarWidth * ratio, BarHeight, 1f);
        }
        valueText.gameObject.SetActive(maxHp>6);
        valueShadow.gameObject.SetActive(maxHp>6);
        valueText.text = valueShadow.text = $"{hp}/{maxHp}";
        RefreshValueContrast();
    }

    private void Update()
    {
        if (trailRenderer == null || displayedTrail <= healthRatio) return;
        float hold = healthRatio > 0f ? TrailHold : 0.035f;
        float duration = healthRatio > 0f ? TrailDuration : 0.18f;
        float progress = Mathf.Clamp01((Time.unscaledTime - damagedAt - hold) / duration);
        SetTrail(Mathf.Lerp(trailStart, healthRatio, Mathf.SmoothStep(0f, 1f, progress)));
        RefreshValueContrast();
    }

    private void SetTrail(float ratio)
    {
        displayedTrail = ratio;
        trailRenderer.transform.localScale = new Vector3(BarWidth * ratio, BarHeight, 1f);
    }

    private void RefreshValueContrast()
    {
        var dark = new Color(0.095f, 0.13f, 0.075f);
        bool overFill = displayedTrail > 0.55f;
        valueText.color = overFill ? dark : Color.white;
        valueShadow.color = overFill ? new Color(1f, 1f, 0.90f, 0.53f) : dark;
    }

    private TextMesh MakeValueText(string name, Vector3 position, int order)
    {
        var text = new GameObject(name).AddComponent<TextMesh>();
        text.transform.SetParent(displayRoot, false);
        text.transform.localPosition = position;
        text.fontSize = 28;
        text.characterSize = 0.042f;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.fontStyle = FontStyle.Bold;
        text.GetComponent<MeshRenderer>().sortingOrder = order;
        return text;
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
