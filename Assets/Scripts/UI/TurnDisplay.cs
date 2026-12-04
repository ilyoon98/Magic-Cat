using UnityEngine;
using UnityEngine.UI;

internal sealed class TurnDisplay : MonoBehaviour
{
    private const float EnterTime = 0.22f;
    private const float HoldTime = 0.32f;
    private const float ExitTime = 0.23f;
    private static readonly Color PlayerColor = new Color(0.72f, 0.96f, 0.78f);
    private static readonly Color EnemyColor = new Color(1f, 0.74f, 0.62f);

    private RectTransform canvas;
    private Image badge;
    private Image turnChip;
    private Text phase;
    private Text number;
    private RectTransform banner;
    private CanvasGroup bannerGroup;
    private float started;

    internal void Build(Transform header, RectTransform canvasRoot)
    {
        canvas = canvasRoot;
        badge = CreatePlate(header, "TurnBadge", new Vector2(0.625f, 0.66f),
            new Vector2(242f, 66f), Vector2.zero);
        AtlasUI.Surface(badge, AtlasUI.Shape.Tab, Color.white);
        turnChip = CreatePlate(badge.transform, "TurnNumberChip", new Vector2(1f, 0.5f),
            new Vector2(63f, 49f), new Vector2(-39f, 0f));
        AtlasUI.Surface(turnChip, AtlasUI.Shape.Seal, Color.white);
        number = CreateLabel(turnChip.transform, "TurnNumber", Vector2.zero, Vector2.one, 32, true);
        number.GetComponent<Shadow>().enabled = false;
        phase = CreateLabel(badge.transform, "TurnPhase", new Vector2(0f, 0f), new Vector2(0.70f, 1f), 35, true);

        var card = CreatePlate(canvas, "MyTurnBanner", new Vector2(0.5f, 0.60f),
            new Vector2(428f, 105f), Vector2.zero);
        banner = card.rectTransform;
        bannerGroup = card.gameObject.AddComponent<CanvasGroup>();
        bannerGroup.blocksRaycasts = false;
        bannerGroup.interactable = false;
        AtlasUI.Surface(card, AtlasUI.Shape.Tab, new Color(0.11f, 0.24f, 0.19f, 0.96f));
        var accent = CreatePlate(card.transform, "BannerAccent", new Vector2(0.5f, 0f),
            new Vector2(381f, 3f), new Vector2(0f, 7f));
        accent.color = PlayerColor;
        var caption = CreateLabel(card.transform, "BannerTitle", Vector2.zero, Vector2.one, 65, true);
        caption.font = UITheme.DisplayFont;
        caption.text = "MY TURN!";
        caption.color = PlayerColor;
        HideBanner();
    }

    internal void ShowPhase(bool playerTurn, bool enemyTurn, bool clearing, int turn)
    {
        badge.gameObject.SetActive(playerTurn || enemyTurn || clearing);
        Color accent = clearing ? UITheme.SpellGold : enemyTurn ? EnemyColor : PlayerColor;
        badge.color = clearing ? new Color(0.25f, 0.17f, 0.07f, 0.94f)
            : enemyTurn ? new Color(0.49f, 0.18f, 0.135f, 0.98f)
            : new Color(0.13f, 0.31f, 0.24f, 0.99f);
        turnChip.color = accent;
        turnChip.enabled = !clearing;
        number.enabled = !clearing;
        number.text = turn.ToString("00");
        number.color = new Color(0.045f, 0.075f, 0.10f);
        phase.text = clearing ? "전장 정리 중" : enemyTurn ? "상대 턴" : "내 턴";
        phase.color = accent;
        phase.rectTransform.anchorMax = new Vector2(clearing ? 1f : 0.72f, 1f);
        if (!playerTurn || clearing) HideBanner();
    }

    internal void ShowBanner()
    {
        started = Time.unscaledTime;
        banner.gameObject.SetActive(true);
        Update();
    }

    internal void HideBanner() => banner.gameObject.SetActive(false);

    private void Update()
    {
        if (banner == null || !banner.gameObject.activeSelf) return;
        float t = Time.unscaledTime - started;
        if (t >= EnterTime + HoldTime + ExitTime)
        {
            HideBanner();
            return;
        }

        float offscreen = (canvas.rect.width + banner.rect.width) * 0.5f + 12f;
        float enter = Mathf.Clamp01(t / EnterTime);
        float exit = Mathf.Clamp01((t - EnterTime - HoldTime) / ExitTime);
        float slide = Mathf.Pow(1f - enter, 3f) - exit * exit;
        banner.anchoredPosition = new Vector2(slide * offscreen, 0f);
        bannerGroup.alpha = Mathf.Clamp01(enter * 4f) * (1f - exit * exit);
    }

    private static Image CreatePlate(Transform parent, string name, Vector2 anchor, Vector2 size, Vector2 offset)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        var rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.sizeDelta = size;
        rect.anchoredPosition = offset;
        image.raycastTarget = false;
        return image;
    }

    private static Text CreateLabel(Transform parent, string name, Vector2 min, Vector2 max, int size, bool strong)
    {
        var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        var rect = text.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        text.alignment = TextAnchor.MiddleCenter;
        text.font = UITheme.StrongFont;
        text.fontSize = size;
        text.raycastTarget = false;
        UITheme.StyleText(text, strong);
        return text;
    }
}
