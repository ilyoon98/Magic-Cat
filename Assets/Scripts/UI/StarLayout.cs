using UnityEngine;
using UnityEngine.UI;

/// <summary>Reference coordinates for the three menus and battle side panels.</summary>
internal sealed class StarLayout : MonoBehaviour
{
    internal static readonly Color Gold = new Color32(255, 218, 145, 255);
    internal static readonly Color Mint = new Color32(130, 241, 220, 255);
    internal static readonly Color[] Tints = { Mint, new Color32(222, 183, 255, 255), new Color32(145, 211, 255, 255) };
    internal static readonly string[] Heroes = { "루미", "녹스", "아스터" };
    internal static readonly string[] Places = { "룬의 숲", "월식 회랑", "별빛 성채" };
    internal static readonly string[] Roles = { "원소마법사", "흑백마법사", "비전마법사" };
    static readonly Vector2 Mid = Vector2.one * .5f;
    RectTransform page;
    bool hud;

    internal static RectTransform Page(Transform parent, bool battle = false)
    {
        var page = new GameObject(battle ? "BattleLayout" : "Page", typeof(RectTransform)).GetComponent<RectTransform>();
        page.SetParent(parent, false);
        page.sizeDelta = new Vector2(1920,1080);
        var layout = page.gameObject.AddComponent<StarLayout>();
        layout.page = page;
        layout.hud = battle;
        if (!battle)
        {
            layout.fade = page.gameObject.AddComponent<CanvasGroup>();
            layout.Began();
        }
        layout.Fit();
        return page;
    }

    Vector2 fitted;
    CanvasGroup fade;
    float entered;
    void Began()
    {
        entered = Time.unscaledTime;
        page.anchoredPosition = Vector2.zero;
        fade.alpha = CombatPresentationSettings.Density == 0 ? 1 : .22f;
    }
    void LateUpdate()
    {
        Fit();
        if (fade == null || fade.alpha >= 1) return;
        float t = Mathf.Clamp01((Time.unscaledTime - entered) / .27f);
        float rest = (1-t)*(1-t)*(1-t);
        page.anchoredPosition = new Vector2(0, -32*rest);
        fade.alpha = 1-.78f*rest;
    }
    void OnEnable()
    {
        Fit();
        if (fade != null) Began();
    }
    void Fit()
    {
        if (page == null || !(page.parent is RectTransform root)) return;
        var s = root.rect.size;
        if (s.x <= 1 || s.y <= 1 || s == fitted) return;
        fitted = s;
        float scale = Mathf.Min(s.x / 1920f, s.y / 1080f);
        // Keep board margins across aspect ratios. Large font settings use the spare edge space.
        scale = Mathf.Lerp(scale, Mathf.Clamp(1f / 1.12f, scale * .94f, scale * 1.055f), .85f);
        if (hud) page.sizeDelta = s / scale;
        page.localScale = Vector3.one * scale;
    }

    internal static Image Box(Transform parent, string name, float x, float y, float w, float h, Color color)
        => BattlePixelStyle.Plate(parent, name, Mid, new Vector2(x,y), new Vector2(w,h), color);

    internal static Text TextAt(Transform parent, string name, float x, float y, float w, float h,
        string value, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter)
        => BattlePixelStyle.Label(parent, name, Mid, new Vector2(x,y), new Vector2(w,h), value,size,color,align);

    internal static Image Icon(Transform parent, AtlasUI.Shape shape, float x, float y, float size, Color color)
    {
        Image img = Box(parent, shape.ToString(),x,y,size,size,color);
        if (shape == AtlasUI.Shape.Ring)
        {
            img.sprite = RuneSprite();
            img.gameObject.AddComponent<RuneTurn>();
        }
        else AtlasUI.Surface(img,shape,color);
        return img;
    }

    internal static Button Action(Transform root, string name, string caption, float x,float y,float w,float h,
        int size, bool primary = false)
    {
        var fill = Box(root,name,x,y,w,h,Color.white);
        var btn = fill.gameObject.AddComponent<Button>();
        btn.targetGraphic = fill;
        UITheme.PrepareButton(btn,Gold);
        fill.raycastTarget = true;
        if (fill.TryGetComponent<Outline>(out var stroke)) stroke.enabled = false;
        AtlasUI.Surface(fill, AtlasUI.Shape.Tab, primary ? Gold : BattlePixelStyle.Selected);
        TextAt(fill.transform,"Caption",0,0,w-26,h-6,caption,size,primary ? BattlePixelStyle.Ink : BattlePixelStyle.Paper);
        return btn;
    }

    internal static Text Counter(Button button, float width)
    {
        var caption = button.GetComponentInChildren<Text>();
        caption.alignment = TextAnchor.MiddleLeft;
        caption.rectTransform.sizeDelta = new Vector2(width - 60, 64);
        return TextAt(button.transform, "Count", 0, 0, width - 60, 64, "", 25, Gold, TextAnchor.MiddleRight);
    }

    internal static (Button back, Button swap, Text count) MenuHeader(Transform page, bool gallery)
    {
        Box(page, "Header", 0, 470, 1920, 140, new Color32(9,19,40,236));
        Box(page, "Rule", 0, 400, 1920, 3, BattlePixelStyle.Line);
        TextAt(page, "Title", 0, 470, 650, 80, gallery ? "그림 모음" : "전장 선택", 51, BattlePixelStyle.Paper);
        var back = Action(page, "BackBtn", "뒤로", -804, 470, 192, 78, 30);
        var swap = Action(page, "SwitchMenu", gallery ? "전장 선택" : "그림 모음", 738, 470, 324, 78, 28);
        return (back, swap, Counter(swap, 324));
    }

    private static Sprite rune;
    private static Sprite RuneSprite()
    {
        if (rune != null) return rune;
        const int n = 192;
        var pixels = new Color32[n*n];
        for (int y=0; y<n; y++)
        for (int x=0; x<n; x++)
        {
            float u=x-95.5f, v=y-95.5f, r=Mathf.Sqrt(u*u+v*v);
            float edge=Mathf.Abs(u)+Mathf.Abs(v);
            bool tick = r>86 && r<95 && Mathf.Abs(Mathf.Sin(24*Mathf.Atan2(v,u))) < .10f;
            bool gem = Mathf.Abs(edge-87)<1 && Mathf.Min(Mathf.Abs(u),Mathf.Abs(v))<7;
            byte alpha = (byte)(gem || tick || Mathf.Abs(r-92)<.7f ? 235 :
                Mathf.Abs(r-86)<.6f || Mathf.Abs(edge-86)<.8f || Mathf.Abs(r-64)<.5f ? 131 : 0);
            pixels[y*n+x] = new Color32(255,255,255,alpha);
        }
        var texture = new Texture2D(n,n,TextureFormat.RGBA32,false) {filterMode=FilterMode.Point};
        texture.SetPixels32(pixels);
        texture.Apply(false,true);
        rune = Sprite.Create(texture,new Rect(0,0,n,n),Mid,n,0,SpriteMeshType.FullRect);
        return rune;
    }

    internal static Image Hero(Transform parent, int stage, float x, float y, float scale)
    {
        var art = Box(parent,"Idle"+stage,x,y,112*scale,160*scale,Color.white);
        art.preserveAspect = true;
        art.gameObject.AddComponent<IdleHero>().Bind(art,stage);
        return art;
    }

    internal static void Backdrop(Transform root, int stage)
    {
        var image = AtlasUI.AddScenicBackdrop(root,stage);
        image.color = stage == StageArt.Home ? Color.white : new Color(.68f,.76f,.86f,.76f);
    }
}

internal sealed class IdleHero : MonoBehaviour
{
    Image image;
    BattlePortraitAnimation frames;
    int stage;
    internal void Bind(Image target,int index)
    {
        stage = index;
        image = target;
        frames = BattlePortraitAnimation.Load(index);
        if (frames == null) image.enabled = false;
        else Update();
    }
    void Update()
    {
        if (frames == null) return;
        var next = frames.Sample(3, CombatPresentationSettings.Density == 0 ? 0 : Time.unscaledTime + stage * .38f);
        if (image.sprite != next) image.sprite = next;
    }
    void OnDestroy() => frames?.Dispose();
}

internal sealed class RuneTurn : MonoBehaviour
{
    void Update()
    {
        if (CombatPresentationSettings.Density != 0)
            transform.localRotation = Quaternion.Euler(0,0,Time.unscaledTime * 3);
    }
}
