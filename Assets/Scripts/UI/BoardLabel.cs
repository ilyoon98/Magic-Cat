using UnityEngine;

internal static class BoardLabel
{
    internal static void Create(Transform parent, string objectName, string label, Vector3 offset,
        Color color, float size, int order = 13)
    {
        var root = new GameObject(objectName);
        root.transform.SetParent(parent, false);
        root.transform.localPosition = offset;
        MakeText(root.transform, "Shadow", label, new Vector3(0.018f, -0.019f, 0f),
            new Color(0.025f, 0.035f, 0.046f), size, order - 1);
        MakeText(root.transform, "Label", label, Vector3.zero, color, size, order);
    }

    private static void MakeText(Transform parent, string name, string label, Vector3 offset,
        Color color, float size, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = offset;
        var text = go.AddComponent<TextMesh>();
        text.font = UITheme.StrongFont;
        text.fontSize = 40;
        text.characterSize = size;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.text = label;
        text.color = color;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = text.font.material;
        renderer.sortingOrder = order;
    }
}
