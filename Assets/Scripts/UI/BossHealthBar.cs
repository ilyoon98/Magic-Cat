using UnityEngine;
using UnityEngine.UI;

/// <summary>One header slot for the living map boss. Board forecasts keep their own space.</summary>
internal sealed class BossHealthBar
{
    private const int Width = 254;
    private readonly RectTransform root;
    private readonly Image portrait;
    private readonly Text caption;
    private readonly Text value;
    private readonly RectTransform fill;
    private EnemyUnit owner;
    private int shownHp = -1;
    private int shownMax;

    internal BossHealthBar(Transform header)
    {
        root = BattlePixelStyle.Plate(header, "BossHealth", Vector2.up,
            new Vector2(553, -50), new Vector2(342, 84), Color.clear).rectTransform;
        portrait = StarLayout.Box(root, "Face", -136, 1, 70, 70, Color.white);
        portrait.preserveAspect = true;
        caption = StarLayout.TextAt(root, "Name", -5, 12, 168, 44, "", 28,
            BattlePixelStyle.Paper, TextAnchor.MiddleLeft);
        value = StarLayout.TextAt(root, "HP", 120, 12, 94, 44, "", 25,
            new Color32(255, 197, 170, 255), TextAnchor.MiddleRight);

        var track = StarLayout.Box(root, "Track", 39, -19, Width + 6, 22, new Color32(81, 45, 61, 255));
        fill = BattlePixelStyle.Plate(track.transform, "Fill", new Vector2(0, .5f),
            new Vector2(3, 0), new Vector2(Width, 16), new Color32(223, 78, 79, 255)).rectTransform;
        fill.pivot = new Vector2(0, .5f);
        var shine = StarLayout.Box(fill, "Highlight", 0, -2, 0, 4, new Color32(255, 156, 113, 255)).rectTransform;
        shine.anchorMin = Vector2.up;
        shine.anchorMax = Vector2.one;
        root.gameObject.SetActive(false);
    }

    internal void Bind(EnemyUnit boss, string name)
    {
        if (boss == null)
        {
            owner = null;
            root.gameObject.SetActive(false);
            return;
        }
        if (owner != boss)
        {
            owner = boss;
            shownHp = -1;
            caption.text = name;
            portrait.sprite = boss.GetComponent<SpriteRenderer>()?.sprite;
            // The mage's idle sheet includes extra transparent space for spell poses.
            portrait.rectTransform.sizeDelta = Vector2.one * (boss is ArchmageUnit ? 104 : 70);
            portrait.enabled = portrait.sprite != null;
            root.gameObject.SetActive(true);
        }
        Refresh(boss);
    }

    internal void Refresh(EnemyUnit boss)
    {
        if (boss == null || boss != owner) return;
        if (!boss.IsAlive)
        {
            Bind(null, null);
            return;
        }
        if (shownHp == boss.currentHp && shownMax == boss.maxHp) return;
        shownHp = boss.currentHp;
        shownMax = boss.maxHp;
        value.text = $"{shownHp}/{shownMax}";
        float ratio = Mathf.Clamp01((float)shownHp / Mathf.Max(1, shownMax));
        fill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Round(Width * ratio));
    }
}
