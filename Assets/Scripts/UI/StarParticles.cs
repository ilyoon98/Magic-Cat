using UnityEngine;
using UnityEngine.UI;

/// <summary>One unlit, non-interactive mesh for menu sparks, tile focus and landing rings.</summary>
internal sealed class StarParticles : MaskableGraphic
{
    struct Spark
    {
        public Vector2 origin, travel;
        public Color color;
        public float born, life, size;
        public bool ring;
    }

    readonly Spark[] pool = new Spark[192];
    int next;
    float until;
    uint seed = 49283;

    float Sample()
    {
        seed = unchecked(seed * 1664525u + 1013904223u);
        return (seed >> 8) / 16777216f;
    }

    internal static StarParticles Build(Transform root)
    {
        var layer = new GameObject("StarParticles", typeof(RectTransform), typeof(CanvasRenderer))
            .AddComponent<StarParticles>();
        var r = layer.rectTransform;
        r.SetParent(root, false);
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        layer.raycastTarget = false;
        layer.maskable = false;
        return layer;
    }

    bool ambient;
    int lastDensity = -1;

    internal static StarParticles BuildAmbient(Transform parent)
    {
        var layer = Build(parent);
        layer.ambient = true;
        return layer;
    }

    // Fixed phases keep glints independent of gameplay randomness and frame rate.
    void DrawGlints(VertexHelper vh, int density)
    {
        var area = rectTransform.rect;
        int count = density == 0 ? 0 : density == 1 ? 14 : 30;
        for (int i = 0; i < count; i++)
        {
            float t = Mathf.Repeat(Time.unscaledTime * (.16f + .023f * (i % 5)) + i * .38197f, 1f);
            float x = .05f + .9f * Mathf.Repeat(i * .75488f, 1f);
            float y = .21f + .66f * Mathf.Repeat(i * .56984f, 1f);
            if (x > .18f && x < .82f && y > .45f && y < .76f) y += .28f;
            var v = Rect.NormalizedToPoint(area, new Vector2(x, y));
            v.x = Mathf.Round(v.x + Mathf.Sin(t * 6.28f + i) * 12);
            v.y = Mathf.Round(v.y + (t - .5f) * 110);
            Color c = i % 3 == 0 ? StarLayout.Mint : StarLayout.Gold;
            c.a = Mathf.Pow(Mathf.Sin(t * Mathf.PI), 2f) * .9f;
            float r = i % 4 == 0 ? 2f + Mathf.Round(5f * c.a) : 2f;
            Quad(vh, v, r, 1.5f, c);
            Quad(vh, v, 1.5f, r, c);
        }
    }

    internal void Accent(RectTransform target, Color tint, int count = 12, float spread = 55f)
    {
        if (target == null || !target.gameObject.activeInHierarchy) return;
        var point = target.rect.center;
        if (target.rect.width > 190f) point.x += target.rect.width * .39f;
        Burst(rectTransform.InverseTransformPoint(target.TransformPoint(point)), tint, count, spread);
    }

    internal void World(Vector3 point, Color tint, int count, bool ring = false, float delay = 0f)
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector2 viewport = cam.WorldToViewportPoint(point);
        Vector2 local = Vector2.Scale(viewport - rectTransform.pivot,rectTransform.rect.size);
        float cell = rectTransform.rect.height / (cam.orthographicSize * 2);
        Burst(local, tint, count, cell * .49f, ring, delay);
    }

    void Burst(Vector2 pos, Color tint, int count, float spread, bool ring = false, float delay = 0f)
    {
        int density = CombatPresentationSettings.Density;
        if (density == 0 || !isActiveAndEnabled) return;
        transform.SetAsLastSibling();
        float now = Time.unscaledTime + delay;
        int n = density == 1 ? (count + 1) / 2 : count;
        int dots = !ring ? 0 : density == 1 ? 15 : 30;
        for (int i = 0; i < n + dots; i++)
        {
            bool edge = i < dots;
            float a = edge ? i * 6.283185f / dots : Sample() * 6.283185f;
            float radius = spread * (edge ? 1f : .27f + Sample() * .73f);
            pool[next] = new Spark
            {
                origin = pos, travel = new Vector2(Mathf.Cos(a), edge ? Mathf.Sin(a) * .38f : Mathf.Sin(a) * .55f + .5f) * radius,
                born = now + (edge ? 0 : .045f * Sample()), life = edge ? .32f : .26f + Sample() * .23f,
                color = edge || i % 4 != 0 ? tint : BattlePixelStyle.Paper,
                size = edge ? 3 : i % 4 == 0 ? 7 : 3 + Sample() * 3, ring = edge
            };
            next = (next + 1) % pool.Length;
        }
        until = Mathf.Max(until, now + .56f);
        SetVerticesDirty();
    }

    void Update()
    {
        if (ambient)
        {
            int density = CombatPresentationSettings.Density;
            if (density != 0 || density != lastDensity) SetVerticesDirty();
            lastDensity = density;
            return;
        }
        if (until <= 0f) return;
        if (Time.unscaledTime >= until || CombatPresentationSettings.Density == 0)
        {
            until = 0;
            System.Array.Clear(pool, 0, pool.Length);
        }
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (ambient)
        {
            DrawGlints(vh, CombatPresentationSettings.Density);
            return;
        }
        float now = Time.unscaledTime;
        foreach (var p in pool)
        {
            if (p.life <= 0 || now < p.born || now >= p.born + p.life) continue;
            float t = (now - p.born) / p.life, f = 1f - t;
            Vector2 v = p.origin + p.travel * (1 - f*f*f);
            if (!p.ring) v.y += 20 * t;
            v.x = Mathf.Round(v.x / 2) * 2;
            v.y = Mathf.Round(v.y / 2) * 2;
            var c = p.color;
            c.a *= Mathf.Min(1, f * 2.3f);
            float r = Mathf.Max(1, Mathf.Round(p.size * .5f * (1 - .7f * t)));
            if (p.size >= 7 && t < .68f)
            {
                Quad(vh, v, r * 3, r, c);
                Quad(vh, v, r, r * 3, c);
            }
            else Quad(vh, v, r, r, c);
        }
    }

    static void Quad(VertexHelper vh, Vector2 v, float x, float y, Color32 c)
    {
        int i = vh.currentVertCount;
        vh.AddVert(new Vector3(v.x-x, v.y-y), c, Vector2.zero);
        vh.AddVert(new Vector3(v.x-x, v.y+y), c, Vector2.zero);
        vh.AddVert(new Vector3(v.x+x, v.y+y), c, Vector2.zero);
        vh.AddVert(new Vector3(v.x+x, v.y-y), c, Vector2.zero);
        vh.AddTriangle(i,i+1,i+2);
        vh.AddTriangle(i,i+2,i+3);
    }
}
