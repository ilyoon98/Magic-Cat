using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using Element = ElementalPlayerUnit.Element;

/// <summary>원소별 역할과 포설 쿨타임을 한 화면에서 비교하는 전투 선택판.</summary>
internal sealed class ElementPicker : MonoBehaviour
{
    private static readonly string[] Names = { "불", "땅", "나무", "물" };
    private static readonly string[] Roles = { "밟으면 화상", "길을 막는 벽", "다음 원소 효과 2배", "밟으면 밀치기" };
    private static readonly Key[] Keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 };
    private static readonly Color[] Tints =
    {
        new(0.45f, 0.23f, 0.14f), new(0.40f, 0.31f, 0.17f),
        new(0.23f, 0.38f, 0.24f), new(0.19f, 0.32f, 0.43f)
    };
    internal static ElementPicker Instance { get; private set; }
    internal bool IsOpen => gameObject.activeSelf;
    internal bool ConsumedThisFrame => closedFrame == Time.frameCount;
    private readonly Button[] choices = new Button[4];
    private readonly Text[] states = new Text[4];
    private ElementalPlayerUnit player;
    private CanvasGroup page;
    private float openedAt;
    private int closedFrame = -1;

    internal static void Build(Transform canvas)
    {
        var root = new GameObject("ElementPicker", typeof(RectTransform), typeof(Image));
        var outer = (RectTransform)root.transform;
        outer.SetParent(canvas, false);
        outer.anchorMin = Vector2.zero;
        outer.anchorMax = Vector2.one;
        outer.offsetMin = outer.offsetMax = Vector2.zero;
        root.GetComponent<Image>().color = new Color(.02f,.05f,.11f,.53f);
        var picker = root.AddComponent<ElementPicker>();
        Instance = picker;
        var outside = root.AddComponent<Button>();
        outside.transition = Selectable.Transition.None;
        outside.navigation = new Navigation { mode = Navigation.Mode.None };
        outside.onClick.AddListener(picker.Close);
        picker.BuildChoices(outer);
        root.SetActive(false);
    }

    internal void Open(ElementalPlayerUnit caster)
    {
        player = caster;
        var placement = caster.GetSkill(1) as Skill_ElementPlace;
        for (int i = 0; i < choices.Length; i++)
        {
            bool selected = i == (int)caster.CurrentElement;
            choices[i].image.color = selected ? Color.Lerp(Tints[i], StarLayout.Gold, .28f) : Color.Lerp(BattlePixelStyle.Selected, Tints[i], .52f);
            int cooldown = placement?.CooldownFor((Element)i) ?? 0;
            states[i].text = cooldown > 0 ? $"설치까지 {cooldown}턴" : selected ? "장착 중" : "";
        }
        transform.SetAsLastSibling();
        openedAt = Time.unscaledTime;
        gameObject.SetActive(true);
        MenuFocusOutline.Select(choices[(int)caster.CurrentElement]);
    }

    internal void HandleKeys(BattleGamepadFrame pad)
    {
        var keyboard = Keyboard.current;
        if (pad.Cancel || pad.SkillIndex == 2 || pad.Pause ||
            keyboard?.escapeKey.wasPressedThisFrame == true || keyboard?.eKey.wasPressedThisFrame == true
            || Mouse.current?.rightButton.wasPressedThisFrame == true)
        {
            Close();
            return;
        }
        if (keyboard != null)
            for (int i = 0; i < Keys.Length; i++)
                if (keyboard[Keys[i]].wasPressedThisFrame) { Choose(i); return; }
    }

    internal void Close()
    {
        if (!IsOpen) return;
        closedFrame = Time.frameCount;
        player = null;
        MenuFocusOutline.ClearWithin(gameObject);
        gameObject.SetActive(false);
    }

    private void Choose(int index)
    {
        if (player != null && TurnManager.Instance?.GetPlayer() == player)
            player.TrySelectElement((Element)index);
        Close();
        GameUI.Instance?.Refresh();
    }

    private void Update()
    {
        float t = Mathf.Clamp01((Time.unscaledTime - openedAt) / 0.17f);
        float ease = 1f - Mathf.Pow(1f - t, 3f);
        page.alpha = 0.68f + 0.32f * ease;
        ((RectTransform)page.transform).anchoredPosition = new Vector2(0f, -16f * (1f - ease));
    }

    private void BuildChoices(Transform outer)
    {
        Image card = MakeImage(outer, "PickerCard", Vector2.zero, new Vector2(1050f, 352f));
        AtlasUI.Surface(card, AtlasUI.Shape.Paper, BattlePixelStyle.Panel);
        page = card.gameObject.AddComponent<CanvasGroup>();
        MakeLabel(card.transform, "Title", "원소 선택", new Vector2(0f, 131f), new Vector2(860f, 54f), 39)
            .color = UITheme.StarlightGold;
        for (int i = 0; i < choices.Length; i++)
        {
            int index = i;
            Image tile = MakeImage(card.transform, $"Element{i + 1}", new Vector2((i - 1.5f) * 247f, -23f), new Vector2(225f, 232f));
            var choice = tile.gameObject.AddComponent<Button>();
            UITheme.PrepareButton(choice, Tints[i]);
            AtlasUI.Surface(tile, AtlasUI.Shape.Paper, Tints[i]);
            choice.onClick.AddListener(() => Choose(index));
            choices[i] = choice;
            Image art = MakeImage(tile.transform, "ElementIcon", new Vector2(0f, 41f), new Vector2(92f, 92f));
            art.sprite = UnitSpriteCache.LoadSprite($"FloorObjects/Shared/Element_{(Element)i}");
            art.preserveAspect = true;
            art.raycastTarget = false;
            MakeLabel(tile.transform, "Shortcut", (i + 1).ToString(), new Vector2(-81f, 82f), new Vector2(38f, 38f), 23);
            MakeLabel(tile.transform, "ElementName", Names[i], new Vector2(0f, -19f), new Vector2(186f, 43f), 32);
            MakeLabel(tile.transform, "Effect", Roles[i], new Vector2(0f, -56f), new Vector2(208f, 34f), 22);
            states[i] = MakeLabel(tile.transform, "Status", "", new Vector2(0f, -90f), new Vector2(190f, 28f), 19);
        }
        for (int i = 0; i < choices.Length; i++)
            MenuFocusOutline.Connect(choices[i], left: choices[(i + 3) % 4], right: choices[(i + 1) % 4]);
    }

    private static Image MakeImage(Transform parent, string name, Vector2 position, Vector2 size)
    {
        var image = new GameObject(name).AddComponent<Image>();
        Place(image.rectTransform, parent, position, size);
        return image;
    }

    private static Text MakeLabel(Transform parent, string name, string content, Vector2 position, Vector2 size, int fontSize)
    {
        var text = new GameObject(name).AddComponent<Text>();
        Place(text.rectTransform, parent, position, size);
        text.text = content;
        text.font = UITheme.BodyFont;
        text.color = UITheme.FrostText;
        text.fontSize = fontSize;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        UITheme.StyleText(text, fontSize >= 30);
        return text;
    }

    private static void Place(RectTransform rect, Transform parent, Vector2 position, Vector2 size)
    {
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = Vector2.one * 0.5f;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
