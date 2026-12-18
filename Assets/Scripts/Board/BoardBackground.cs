using UnityEngine;

/// <summary>
/// 보드 뒤에 배치되는 배경 이미지
/// 전장별 Arena 이미지를 카메라 크기에 맞추고, 누락 시 기존 배경을 사용한다.
/// </summary>
public class BoardBackground : MonoBehaviour
{
    public static BoardBackground Instance { get; private set; }

    private SpriteRenderer sr;
    private SpriteRenderer frame;
    private bool fitCamera;
    private Material defaultBackdrop;
    private Material motionMaterial;
    private string motionAtlas;
    private bool motionRequested;
    private float motionTime;
    private const int MotionFps = 30;
    private const float MotionDuration = 8f;
    private static readonly int MotionFrame = Shader.PropertyToID("_MotionFrame");
    private static Sprite fallbackSprite;
    private static readonly Color DefaultCameraColor = new Color(0.06f, 0.07f, 0.10f);

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        sr = new GameObject("BattleBackdrop").AddComponent<SpriteRenderer>();
        sr.transform.SetParent(transform, false);
        defaultBackdrop = sr.sharedMaterial;
        frame = new GameObject("BattlePixelFrame").AddComponent<SpriteRenderer>();
        frame.transform.SetParent(transform, false);
        frame.sortingOrder = -1;
        frame.enabled = false;
        sr.sortingLayerName = "Default";
        sr.sortingOrder     = -2; // 타일(0,1) 보다 뒤
        sr.color            = Color.clear;
    }

    /// <summary>스테이지 배경 이미지 적용. stage=0 이면 초기화(투명)</summary>
    public void SetStage(int stage)
    {
        Sprite arena = stage > 0 ? StageArt.Battle(stage) : null;
        // 맵 이동과 재도전은 기존 루프를 유지하고, 다른 전장에 들어갈 때만 교체한다.
        string nextAtlas = arena == null ? null : stage switch
        {
            1 => "RuneForestMotion",
            2 => "EclipseHallMotion",
            3 => "StarlightCitadelMotion",
            _ => null
        };
        if (motionAtlas != nextAtlas)
        {
            StopMotion();
            motionAtlas = nextAtlas;
        }
        if (stage <= 0)
        {
            fitCamera = false;
            frame.enabled = false;
            sr.sprite = null;
            sr.color  = Color.clear;
            if (Camera.main != null) Camera.main.backgroundColor = DefaultCameraColor;
            return;
        }

        var board = BoardManager.Instance;
        if (board != null)
        {
            frame.sprite = BattleBoardFrame.Get(board.Width, board.Height);
            frame.transform.position = (board.GridToWorld(Vector2Int.zero)
                + board.GridToWorld(new Vector2Int(board.Width - 1, board.Height - 1))) * 0.5f;
            frame.enabled = true;
        }

        if (stage == 1 && arena == null) arena = BattlePixelStyle.LoadSprite("Forest");
        fitCamera = arena != null;
        if (fitCamera)
        {
            sr.sprite = arena;
            sr.color = new Color(.48f, .56f, .67f);
            if (motionAtlas != null) UpdateMotion(0f);
            if (Camera.main != null) Camera.main.backgroundColor = BattlePixelStyle.Ink;
            FitToCamera();
            return;
        }

        Sprite sp = LoadSprite($"Stage/Stage{stage}/Background_{stage}");
        if (sp == null)
        {
            // Stage 이미지가 로컬 작업 환경에서 빠져 있어도 보드가 허공에 뜨지 않도록
            // 파일을 복구하는 대신 런타임 저대비 후광을 사용한다.
            sp = GetFallbackSprite();
            sr.sprite = sp;
            sr.color = stage switch
            {
                1 => new Color(0.12f, 0.23f, 0.18f, 0.72f),
                2 => new Color(0.12f, 0.16f, 0.29f, 0.74f),
                _ => new Color(0.18f, 0.14f, 0.25f, 0.72f)
            };
            if (Camera.main != null)
            {
                Camera.main.backgroundColor = stage switch
                {
                    1 => new Color(0.035f, 0.065f, 0.055f),
                    2 => new Color(0.035f, 0.045f, 0.085f),
                    _ => new Color(0.055f, 0.04f, 0.075f)
                };
            }
            FitToBoard(sp);
            return;
        }

        sr.sprite = sp;
        sr.color = new Color(.56f,.65f,.81f,1);
        if (Camera.main != null) Camera.main.backgroundColor = BattlePixelStyle.Ink;
        fitCamera = true;
        FitToCamera();
    }

    private void LateUpdate()
    {
        if (fitCamera) FitToCamera();
        if (motionAtlas != null) UpdateMotion(Time.deltaTime);
    }

    // 전장과 같은 UV를 사용해 해상도가 달라져도 폭포와 화로의 위치가 맞는다.
    private void UpdateMotion(float deltaTime)
    {
        bool animate = CombatPresentationSettings.Density > 0;
        if (animate != motionRequested)
        {
            motionRequested = animate;
            if (animate && motionMaterial == null)
            {
                Shader shader = Resources.Load<Shader>("Rendering/BattleBackdropMotion");
                Texture2D atlas = Resources.Load<Texture2D>("Stage/Shared/" + motionAtlas);
                if (shader != null && shader.isSupported && atlas != null && atlas.width == 4096)
                {
                    motionMaterial = new Material(shader) { name = motionAtlas };
                    motionMaterial.SetTexture("_MotionAtlas", atlas);
                }
                else Debug.LogWarning($"[BoardBackground] {motionAtlas} 로드 실패로 정적 배경을 사용합니다.");
            }
            sr.sharedMaterial = animate && motionMaterial != null ? motionMaterial : defaultBackdrop;
        }
        if (!animate || motionMaterial == null || deltaTime <= 0f) return;
        int previous = (int)(motionTime * MotionFps);
        motionTime = Mathf.Repeat(motionTime + deltaTime, MotionDuration);
        int current = (int)(motionTime * MotionFps);
        if (previous != current) motionMaterial.SetInt(MotionFrame, current);
    }

    private void StopMotion()
    {
        motionRequested = false;
        motionTime = 0f;
        if (motionMaterial == null) return;
        if (sr != null) sr.sharedMaterial = defaultBackdrop;
        // 전장 전용 아틀라스는 크기가 커서 다른 전장과 동시에 보관하지 않는다.
        var atlas = motionMaterial.GetTexture("_MotionAtlas");
        Destroy(motionMaterial);
        motionMaterial = null;
        if (atlas != null) Resources.UnloadAsset(atlas);
    }

    private void OnDestroy()
    {
        StopMotion();
    }

    private void FitToCamera()
    {
        var cam = Camera.main;
        if (cam == null || sr.sprite == null) return;
        float height = cam.orthographicSize * 2f;
        var spriteSize = sr.sprite.bounds.size;
        float scale = Mathf.Max(height / spriteSize.y, height * cam.aspect / spriteSize.x);
        var p = cam.transform.position;
        sr.transform.SetPositionAndRotation(new Vector3(p.x, p.y, 1f), Quaternion.identity);
        sr.transform.localScale = new Vector3(scale, scale, 1f);
    }

    private void FitToBoard(Sprite sp)
    {
        if (BoardManager.Instance == null) return;

        int   w = BoardManager.Instance.Width;
        int   h = BoardManager.Instance.Height;

        // 보드를 약간 넘치게(여백 0.7) 덮음
        float targetW = (w - 1) + 1.4f;
        float targetH = (h - 1) + 1.4f;

        float sprW = sp.bounds.size.x;
        float sprH = sp.bounds.size.y;

        // 비율 유지 + 보드 전체 커버 (cover 방식)
        float scaleX = targetW / sprW;
        float scaleY = targetH / sprH;
        float scale  = Mathf.Max(scaleX, scaleY);

        sr.transform.localScale = new Vector3(scale, scale, 1f);

        // 보드 중심에 배치, z=1f (카메라 near=-100 이므로 양수도 렌더링됨)
        float cx = (w - 1) * 0.5f;
        float cy = (h - 1) * 0.5f;
        sr.transform.position = new Vector3(cx, cy, 1f);
    }

    private static Sprite LoadSprite(string path)
    {
        Sprite sp = Resources.Load<Sprite>(path);
        if (sp != null) return sp;
        Texture2D tex = Resources.Load<Texture2D>(path);
        if (tex == null) return null;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
    }

    private static Sprite GetFallbackSprite()
    {
        if (fallbackSprite != null) return fallbackSprite;

        const int size = 64;
        var tex = new Texture2D(size, size)
        {
            name = "RuntimeBoardHalo",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color[size * size];
        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float maxDistance = center.magnitude;

        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float distance = Vector2.Distance(new Vector2(x, y), center) / maxDistance;
            float alpha = Mathf.Lerp(0.92f, 0.08f, Mathf.SmoothStep(0.28f, 1f, distance));
            pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }

        tex.SetPixels(pixels);
        tex.Apply();
        fallbackSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        fallbackSprite.name = "RuntimeBoardHaloSprite";
        return fallbackSprite;
    }
}
