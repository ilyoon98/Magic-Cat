using UnityEngine;
using UnityEngine.UI;

/// <summary>Extends only the artwork to the right of a fixed menu control.</summary>
internal sealed class MenuSelectionMotion
{
    private readonly Button button;
    private readonly bool compact;
    private readonly Image shadow, edge, face, star, echo;
    private readonly Vector2 size;
    private float began, from;
    private bool focused;
    internal float Value { get; private set; }

    // Cards use the same timing but extend their own scenery and frame.
    internal static MenuSelectionMotion BindCard(Button button) =>
        new MenuSelectionMotion(button, true, true);

    internal static void BindTab(Button button, bool compact) =>
        _ = new MenuSelectionMotion(button, compact, false);

    private MenuSelectionMotion(Button target, bool small, bool card)
    {
        button = target;
        compact = small;
        target.GetComponent<UIButtonFeedback>().SelectionMotion = this;
        target.transition = Selectable.Transition.None;
        if (card) return;

        var root = (RectTransform)target.transform;
        size = root.rect.size;
        Image Layer(string name, int order)
        {
            var image = StarLayout.Box(root, name, 0, 0, size.x, size.y, Color.clear);
            AtlasUI.Surface(image, AtlasUI.Shape.Tab, Color.clear);
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, .5f);
            rect.anchoredPosition = Vector2.zero;
            rect.SetSiblingIndex(order);
            return image;
        }

        shadow = Layer("FocusShadow", 0);
        edge = Layer("FocusEdge", 1);
        face = Layer("FocusFill", 2);
        star = StarLayout.Icon(root, AtlasUI.Shape.Spell, 0, 0, compact ? 26 : 37, StarLayout.Gold);
        if (!compact) echo = StarLayout.Icon(root, AtlasUI.Shape.Spell, 0, 0, 19, StarLayout.Mint);
        Reset();
    }

    internal void Reset()
    {
        focused = false;
        Value = 0;
        if (!edge) return;
        shadow.enabled = edge.enabled = face.enabled = star.enabled = false;
        if (echo) echo.enabled = false;
    }

    internal void Tick(bool selected, bool pressed)
    {
        if (!selected && !focused && Value == 0) return;
        if (selected != focused)
        {
            focused = selected;
            began = Time.unscaledTime;
            from = Value;
        }

        bool animate = CombatPresentationSettings.Density > 0;
        float t = Time.unscaledTime - began;
        if (!animate) Value = focused ? 1 : 0;
        else if (!focused) Value = Mathf.SmoothStep(from, 0, t / .115f);
        else
        {
            // Retarget from the current width so rapid direction changes don't snap.
            float peak = compact ? 1.09f : 1.23f;
            const float rise = .092f;
            float remaining = 1 - t/rise;
            Value = t < rise ? Mathf.Lerp(from, peak, 1 - remaining*remaining)
                : Mathf.SmoothStep(peak, 1, (t-rise)/(compact ? .095f : .124f));
        }

        if (!edge) return;
        if (Value <= 0 && !focused) { Reset(); return; }
        float flash = animate && focused ? Mathf.Clamp01(1 - t/.24f) : 0;
        DrawTab(pressed, flash);
    }

    private void DrawTab(bool pressed, float flash)
    {
        // The narrowest tab gap is 18 units. Peak travel and shadow use 15.
        float f = Mathf.Clamp01(Value);
        float extension = Mathf.Round((compact ? 12 : 86) * Value);
        float w = size.x + extension;
        bool gold = button.image.color == StarLayout.Gold;
        Color highlight = gold ? new Color32(255,225,153,255) : new Color32(40,78,104,255);
        Color baseColor = button.image.color;
        float opacity = baseColor.a == 0 ? f : 1;
        shadow.enabled = edge.enabled = face.enabled = star.enabled = true;
        shadow.rectTransform.anchoredPosition = new Vector2(0, -(compact ? 4 : 6)*f);
        shadow.rectTransform.sizeDelta = new Vector2(w + (compact ? 2 : 8)*f, size.y);
        shadow.color = Color.Lerp(Color.clear, new Color32(67,206,191,240), f);
        edge.rectTransform.sizeDelta = new Vector2(w, size.y);
        edge.color = Color.Lerp(baseColor, Color.Lerp(StarLayout.Gold, BattlePixelStyle.Paper, flash), f);
        face.rectTransform.sizeDelta = new Vector2(w-(compact ? 5 : 14)*f, size.y-(compact ? 7 : 10)*f);
        var tint = Color.Lerp(baseColor, highlight, f);
        if (pressed) tint *= .83f;
        tint.a = opacity;
        face.color = tint;
        star.color = gold ? BattlePixelStyle.Ink : StarLayout.Gold;
        star.rectTransform.anchoredPosition = new Vector2(size.x*.5f + extension - (compact ? 23 : 45), 0);
        star.rectTransform.localScale = Vector3.one * Value;
        star.rectTransform.localEulerAngles = Vector3.forward * ((1-f)*64);
        if (!echo) return;
        echo.enabled = flash > 0;
        echo.rectTransform.anchoredPosition = new Vector2(size.x*.5f + extension-27, 15+16*(1-flash));
        echo.rectTransform.localScale = Vector3.one * Mathf.Sin(Mathf.PI*flash);
    }
}
