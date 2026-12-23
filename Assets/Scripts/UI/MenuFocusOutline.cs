using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>uGUI 포커스에 테두리를 표시하고, 메뉴 안에서 방향 이동과 취소를 연결한다.</summary>
public sealed class MenuFocusOutline : MonoBehaviour, ISelectHandler, IDeselectHandler, ICancelHandler
{
    private GameObject outline;
    private Action onCancel;
    private Action onSelect;

    public static Selectable Current
    {
        get
        {
            var events = EventSystem.current;
            var selected = events != null ? events.currentSelectedGameObject : null;
            return selected != null ? selected.GetComponent<Selectable>() : null;
        }
    }

    public static bool CanSelect(Selectable control) =>
        control != null && control.isActiveAndEnabled && control.IsInteractable();

    public static bool IsWithin(Selectable control, GameObject panel) =>
        control != null && control.transform.IsChildOf(panel.transform);

    public static void Select(Selectable control)
    {
        if (CanSelect(control) && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(control.gameObject);
    }

    public static void ClearWithin(GameObject panel)
    {
        var events = EventSystem.current;
        var selected = events != null ? events.currentSelectedGameObject : null;
        if (selected != null && selected.transform.IsChildOf(panel.transform))
            events.SetSelectedGameObject(null);
    }

    public static void Connect(Selectable control, Selectable up = null, Selectable down = null,
        Selectable left = null, Selectable right = null, Action cancel = null, Action selected = null)
    {
        control.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnUp = up,
            selectOnDown = down,
            selectOnLeft = left,
            selectOnRight = right
        };

        var focus = control.GetComponent<MenuFocusOutline>();
        if (focus == null) focus = control.gameObject.AddComponent<MenuFocusOutline>();
        focus.onCancel = cancel;
        focus.onSelect = selected;
    }

    private void Awake()
    {
        if (TryGetComponent<UIButtonFeedback>(out var feedback) && feedback.SelectionMotion != null) return;
        outline = new GameObject("FocusOutline", typeof(RectTransform));
        var rect = (RectTransform)outline.transform;
        rect.SetParent(transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(-4f, -4f);
        rect.offsetMax = new Vector2(4f, 4f);

        AddEdge(rect, "Top", new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -3f), Vector2.zero);
        AddEdge(rect, "Bottom", Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 3f));
        AddEdge(rect, "Left", Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(3f, 0f));
        AddEdge(rect, "Right", new Vector2(1f, 0f), Vector2.one, new Vector2(-3f, 0f), Vector2.zero);
        outline.SetActive(false);
    }

    private static void AddEdge(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 offsetMin, Vector2 offsetMax)
    {
        var edge = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)edge.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
        var image = edge.GetComponent<Image>();
        image.color = UITheme.StarlightGold;
        image.raycastTarget = false;
    }

    public void OnSelect(BaseEventData eventData)
    {
        if (outline != null) outline.SetActive(true);
        onSelect?.Invoke();
    }

    public void OnDeselect(BaseEventData eventData)
    {
        if (outline != null) outline.SetActive(false);
    }

    public void OnCancel(BaseEventData eventData)
    {
        if (onCancel == null) return;
        eventData.Use();
        onCancel.Invoke();
    }

    private void OnDisable()
    {
        if (outline != null) outline.SetActive(false);
    }
}
