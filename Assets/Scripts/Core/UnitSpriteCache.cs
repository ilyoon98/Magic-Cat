using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 유닛 스프라이트 로드 및 캐시 유틸리티.
///
/// LoadSprite():
///   - Resources/{path} 에서 Sprite 또는 Texture2D를 로드한다.
///   - ppu(pixels per unit)를 "이미지 높이 = 1 world unit(= 1 타일)"이 되도록 재계산한다.
///   - pivot = center(0.5, 0.5) → 유닛 transform이 타일 중심에 있을 때
///     스프라이트 하단이 자동으로 타일 하단에 정렬된다.
///     (sprite bottom = tileCenter.y − height/2 = tileCenter.y − 0.5 = tile bottom)
/// </summary>
public static class UnitSpriteCache
{
    private static Sprite _circleSprite;
    private static Sprite _softGlowSprite;
    private static Sprite _bottomShadeSprite;
    private static Sprite _playerTokenSprite;
    private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>();
    private static readonly Dictionary<string, Sprite[]> BoardFrameCache = new();

    // Enter Play Mode Options에서 Domain Reload를 꺼 둔 경우에도 이전 플레이 세션의
    // 초상화 fallback이 남지 않도록 매 플레이 시작 전에 런타임 캐시를 비운다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeCache()
    {
        _circleSprite = null;
        _softGlowSprite = null;
        _bottomShadeSprite = null;
        _playerTokenSprite = null;
        SpriteCache.Clear();
        BoardFrameCache.Clear();
    }

    public static Sprite CircleSprite
    {
        get
        {
            if (_circleSprite == null) _circleSprite = CreateCircle();
            return _circleSprite;
        }
    }

    /// <summary>중심이 불투명하고 가장자리로 갈수록 사라지는 원형 광원. 무배경 초상화 뒤 백라이트용.</summary>
    public static Sprite SoftGlowSprite
    {
        get
        {
            if (_softGlowSprite == null) _softGlowSprite = CreateSoftGlow();
            return _softGlowSprite;
        }
    }

    /// <summary>아래쪽이 불투명하고 위로 갈수록 사라지는 세로 그라데이션. 전체 화면 원화 위 버튼 음영용.</summary>
    public static Sprite BottomShadeSprite
    {
        get
        {
            if (_bottomShadeSprite == null) _bottomShadeSprite = CreateBottomShade();
            return _bottomShadeSprite;
        }
    }

    public static Sprite PlayerTokenSprite
    {
        get
        {
            if (_playerTokenSprite == null) _playerTokenSprite = CreateHexToken();
            return _playerTokenSprite;
        }
    }

    /// <summary>
    /// Resources/{path} 에서 스프라이트를 로드하고
    /// ppu = 이미지 높이로 재설정하여 반환한다.
    ///
    /// - Sprite 타입 텍스처 → Resources.Load&lt;Sprite&gt; 후 텍스처 추출 → 재생성
    /// - Default 타입 텍스처 → Resources.Load&lt;Texture2D&gt; 후 생성
    /// - 둘 다 없으면 null 반환
    /// </summary>
    public static Sprite LoadSprite(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (SpriteCache.TryGetValue(path, out Sprite cached) && cached != null)
            return cached;

        // 1차: Sprite 타입으로 로드 (meta에서 Sprite로 설정된 경우)
        Sprite baseSp = Resources.Load<Sprite>(path);
        if (baseSp != null)
        {
            Texture2D tex = baseSp.texture;
            // ppu = 이미지 높이 → sprite height = 1.0 world unit = 1 타일
            float ppu = tex.height;
            Sprite sprite = Sprite.Create(
                tex,
                new Rect(0, 0, tex.width, tex.height),
                new Vector2(0.5f, 0.5f), // center pivot
                ppu);
            SpriteCache[path] = sprite;
            return sprite;
        }

        // 2차: Texture2D로 로드 (Default 타입인 경우)
        Texture2D tex2d = Resources.Load<Texture2D>(path);
        if (tex2d == null) return null;

        float ppu2 = tex2d.height;
        Sprite textureSprite = Sprite.Create(
            tex2d,
            new Rect(0, 0, tex2d.width, tex2d.height),
            new Vector2(0.5f, 0.5f),
            ppu2);
        SpriteCache[path] = textureSprite;
        return textureSprite;
    }

    internal static Sprite[] LoadBoardFrames(string path, int frameCount, int pixelsPerUnit = 0)
    {
        if (string.IsNullOrEmpty(path) || frameCount <= 0) return null;
        if (BoardFrameCache.TryGetValue(path, out Sprite[] cached))
        {
            float expected = pixelsPerUnit > 0 ? pixelsPerUnit : cached[0].rect.height;
            return cached.Length == frameCount && cached[0].pixelsPerUnit == expected ? cached : null;
        }

        Texture2D texture = Resources.Load<Texture2D>(path);
        if (texture == null || texture.width != texture.height * frameCount)
            return null;

        int size = texture.height;
        int ppu = pixelsPerUnit > 0 ? pixelsPerUnit : size;
        var frames = new Sprite[frameCount];
        for (int i = 0; i < frames.Length; i++)
        {
            var rect = new Rect(i * size, 0, size, size);
            frames[i] = Sprite.Create(texture, rect, new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
        }
        BoardFrameCache[path] = frames;
        return frames;
    }

    /// <summary>
    /// 플레이어 전용 보드 스프라이트를 찾는다.
    /// 전용 Units 이미지가 없으면 사용자가 보관한 HP별 Characters/Portraits 이미지를 사용한다.
    /// </summary>
    public static Sprite LoadPlayerSprite(int stage, int hp)
    {
        int safeHp = Mathf.Clamp(hp, 0, 3);
        string[] paths =
        {
            // Stage3A 메달은 체커보드가 화소에 박힌 자료이므로 실제 알파 원본을 우선한다.
            $"Units/Stage{stage}/Player_Stage{stage}",
            stage == 3 ? "Units/Stage3/Player_Stage3A" : null,
            stage == 3 ? $"Portraits/Stage3/Stage3A_HP{safeHp}" : null,
            stage >= 1 && stage <= 2 ? $"Portraits/Stage{stage}/Stage{stage}_Status_HP{safeHp}" : null,
            $"Characters/Stage{stage}_HP{safeHp}",
            $"Portraits/Stage{stage}/Stage{stage}_HP{safeHp}",
            $"Characters/Stage{stage}_HP3",
            $"Portraits/Stage{stage}/Stage{stage}_HP3",
        };

        foreach (string path in paths)
        {
            Sprite sprite = LoadSprite(path);
            if (sprite != null) return sprite;
        }

        return null;
    }

    /// <summary>
    /// 세로 전신 초상화를 한 칸짜리 보드 토큰에 맞는 상반신 크롭으로 변환한다.
    /// 원본 텍스처를 복사하거나 수정하지 않으며 HP별 이미지가 빠진 경우 HP3를 사용한다.
    /// </summary>
    public static Sprite LoadPlayerBoardSprite(int stage, int hp)
    {
        int safeHp = Mathf.Clamp(hp, 0, 3);
        string cacheKey = $"PlayerBoard/Stage{stage}_HP{safeHp}";
        if (SpriteCache.TryGetValue(cacheKey, out Sprite cached) && cached != null)
            return cached;

        if (stage is 2 or 3)
        {
            string boardPath = $"Units/Stage{stage}/Player_Stage{stage}";
            Sprite boardPortrait = LoadSprite(boardPath + "_Board") ?? LoadSprite(boardPath + "_Pixel");
            if (boardPortrait != null)
            {
                SpriteCache[cacheKey] = boardPortrait;
                return boardPortrait;
            }
        }

        // A안의 Stage 3 보드 이미지는 원형 메달 바깥 배경을 런타임에서 투명하게 잘라낸다.
        if (stage == 3)
        {
            Sprite stage3A = LoadCircularTokenSprite("Units/Stage3/Player_Stage3A");
            if (stage3A != null)
            {
                SpriteCache[cacheKey] = stage3A;
                return stage3A;
            }
        }

        // 보드 전용 유닛 이미지가 추가되면 별도 크롭 없이 가장 먼저 사용한다.
        Sprite dedicated = LoadSprite($"Units/Stage{stage}/Player_Stage{stage}");
        if (dedicated != null)
        {
            SpriteCache[cacheKey] = dedicated;
            return dedicated;
        }

        string[] portraitPaths =
        {
            stage >= 1 && stage <= 2 ? $"Portraits/Stage{stage}/Stage{stage}_Status_HP{safeHp}" : null,
            $"Characters/Stage{stage}_HP{safeHp}",
            $"Portraits/Stage{stage}/Stage{stage}_HP{safeHp}",
            $"Characters/Stage{stage}_HP3",
            $"Portraits/Stage{stage}/Stage{stage}_HP3",
        };

        foreach (string path in portraitPaths)
        {
            if (string.IsNullOrWhiteSpace(path)) continue;
            Sprite source = Resources.Load<Sprite>(path);
            if (source == null || source.texture == null) continue;

            Texture2D texture = source.texture;
            // Unity의 Rect 원점은 좌하단. 전신 이미지 상단 60%를 사용해 얼굴과 상체를 강조한다.
            var crop = new Rect(
                texture.width * 0.14f,
                texture.height * 0.38f,
                texture.width * 0.72f,
                texture.height * 0.60f);
            Sprite boardSprite = Sprite.Create(
                texture, crop, new Vector2(0.5f, 0.5f), crop.height,
                0u, SpriteMeshType.FullRect);
            boardSprite.name = $"Stage{stage}_PlayerBoard_HP{safeHp}";
            SpriteCache[cacheKey] = boardSprite;
            return boardSprite;
        }

        return null;
    }

    /// <summary>
    /// 사각 이미지의 중앙 원만 남겨 보드 표시말로 사용한다. 읽기 불가 텍스처라면
    /// 원본 Sprite를 반환하여 리소스 누락 대신 안전한 폴백을 제공한다.
    /// </summary>
    public static Sprite LoadCircularTokenSprite(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        string cacheKey = $"CircularToken/{path}";
        if (SpriteCache.TryGetValue(cacheKey, out Sprite cached) && cached != null)
            return cached;

        Sprite sourceSprite = Resources.Load<Sprite>(path);
        Texture2D source = sourceSprite != null
            ? sourceSprite.texture
            : Resources.Load<Texture2D>(path);
        if (source == null) return null;

        Color32[] pixels;
        try
        {
            pixels = source.GetPixels32();
        }
        catch (UnityException)
        {
            return LoadSprite(path);
        }

        int width = source.width;
        int height = source.height;
        float centerX = (width - 1) * 0.5f;
        float centerY = (height - 1) * 0.5f;
        float radius = Mathf.Min(width, height) * 0.495f;
        float radiusSq = radius * radius;

        for (int y = 0; y < height; y++)
        {
            float dy = y - centerY;
            int row = y * width;
            for (int x = 0; x < width; x++)
            {
                float dx = x - centerX;
                if (dx * dx + dy * dy <= radiusSq) continue;
                Color32 pixel = pixels[row + x];
                pixel.a = 0;
                pixels[row + x] = pixel;
            }
        }

        var maskedTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        maskedTexture.name = $"{source.name}_CircularToken";
        maskedTexture.SetPixels32(pixels);
        maskedTexture.Apply(false, false);

        Sprite result = Sprite.Create(
            maskedTexture,
            new Rect(0, 0, width, height),
            new Vector2(0.5f, 0.5f),
            height,
            0u,
            SpriteMeshType.FullRect);
        result.name = $"{source.name}_CircularToken";
        SpriteCache[cacheKey] = result;
        return result;
    }

    /// <summary>보드 위에 플레이어 원화와 현재 체력 색을 적용한다.</summary>
    public static void ConfigurePlayerBoardVisual(GameObject playerObject, int stage, int hp)
    {
        if (playerObject == null) return;

        var renderer = playerObject.GetComponent<SpriteRenderer>();
        if (renderer == null) renderer = playerObject.AddComponent<SpriteRenderer>();

        Sprite portrait = LoadPlayerBoardSprite(stage, hp);
        bool hasPortrait = portrait != null;
        Color accent = GetPlayerAccent(stage);
        Color healthTint = hp <= 1 ? new Color(1f, 0.76f, 0.73f)
            : hp == 2 ? new Color(1f, 0.93f, 0.82f) : Color.white;
        if (hp <= 1)
            accent = Color.Lerp(accent, new Color(0.96f, 0.36f, 0.36f), 0.72f);

        renderer.sprite = hasPortrait ? portrait : PlayerTokenSprite;
        renderer.color = hasPortrait ? healthTint : accent;
        renderer.sortingOrder = 5;
        renderer.maskInteraction = SpriteMaskInteraction.None;
        // The framed Stage 3 art has more padding around the figure than the unframed tokens.
        float contentHeight = hasPortrait && portrait.name == "Player_Stage3A_CircularToken" ? 0.83f : 0.91f;
        float size = hasPortrait ? 1.12f / contentHeight : 0.76f;
        playerObject.transform.localScale = Vector3.one * size;
        if (playerObject.transform.Find("PlayerCellLabel") == null)
            BoardLabel.Create(playerObject.transform, "PlayerCellLabel", "나", new Vector3(0f, -0.365f, 0f),
                new Color(0.76f, 0.97f, 1f), 0.055f, 16);
    }

    public static Color GetPlayerAccent(int stage) => stage switch
    {
        2 => new Color(0.70f, 0.35f, 1.00f),
        3 => new Color(0.95f, 0.85f, 0.30f),
        _ => new Color(0.35f, 0.65f, 1.00f),
    };

    // ── 런타임 생성 원형 스프라이트 ─────────────────────────────────────────

    private static Sprite CreateCircle()
    {
        int size = 64;
        var tex    = new Texture2D(size, size) { filterMode = FilterMode.Bilinear };
        var pixels = new Color[size * size];
        float c = size / 2f, r = c - 1f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - c, dy = y - c;
                pixels[y * size + x] = dx * dx + dy * dy <= r * r
                    ? Color.white : Color.clear;
            }
        tex.SetPixels(pixels);
        tex.Apply();
        // 원형은 ppu = size → 1 world unit 크기
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    private static Sprite CreateSoftGlow()
    {
        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "PortraitBacklight",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color[size * size];
        float center = (size - 1) / 2f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x - center) / center;
            float dy = (y - center) / center;
            float falloff = 1f - Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
            pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, falloff));
        }
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    private static Sprite CreateBottomShade()
    {
        const int height = 64;
        var texture = new Texture2D(1, height, TextureFormat.RGBA32, false)
        {
            name = "DefeatButtonShade",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color[height];
        for (int y = 0; y < height; y++)
        {
            float falloff = 1f - y / (height - 1f);
            pixels[y] = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, falloff));
        }
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, 1, height), new Vector2(0.5f, 0.5f), height);
    }

    private static Sprite CreateHexToken()
    {
        const int size = 96;
        var tex = new Texture2D(size, size) { filterMode = FilterMode.Bilinear };
        var pixels = new Color[size * size];
        Vector2[] vertices =
        {
            new Vector2(size * 0.50f, size * 0.02f),
            new Vector2(size * 0.94f, size * 0.25f),
            new Vector2(size * 0.94f, size * 0.75f),
            new Vector2(size * 0.50f, size * 0.98f),
            new Vector2(size * 0.06f, size * 0.75f),
            new Vector2(size * 0.06f, size * 0.25f),
        };

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool inside = true;
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector2 a = vertices[i];
                    Vector2 b = vertices[(i + 1) % vertices.Length];
                    if ((b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x) < 0f)
                    {
                        inside = false;
                        break;
                    }
                }
                pixels[y * size + x] = inside ? Color.white : Color.clear;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
