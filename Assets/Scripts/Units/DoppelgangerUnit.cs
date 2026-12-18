using System.Collections;
using UnityEngine;

/// <summary>
/// 도플갱어 — INDEX 10 (스테이지 3 몬스터 2)
///
/// 주인공의 복제체. 매우 긴 일반 공격(Enemy.csv ATTackRange를 크게 잡아 사실상
/// 보드 전체 직선)과 순간이동을 사용한다.
///
/// [AI 행동 우선순위]
///   1. 공격 준비 완료 → 공격 실행 (기본 EnemyUnit AI)
///   2. 다른 도플갱어가 공격을 예고 중이면 대기한다. 그 외에는 사선이 맞으면 공격 준비.
///   3. 사선이 맞지 않음 → moveSpeed(teleportRange) 내에서 플레이어와 사선이 맞는
///      빈 칸으로 순간이동. 순간이동한 턴에는 공격하지 않고 사선을 예고한다.
///   4. 순간이동 가능한 칸이 없으면 BFS 1칸 이동으로 대체.
///
/// 사거리 판정과 예고 하이라이트는 Unit.GetAttackableTiles/IsInAttackRange(직선+벽 차단)를
/// 그대로 재사용 — 별도 오버라이드 불필요.
/// </summary>
public class DoppelgangerUnit : EnemyUnit
{
    /// <summary>순간이동 가능 거리 — Enemy.csv MoveSpeed 컬럼을 재사용</summary>
    private int TeleportRange => moveSpeed;

    private bool hasCopiedPlayer;
    private bool imitationVisible;
    private bool replacingPlayer;
    private Sprite[] shadeHurt, shadeVanish;
    protected override bool CanShowAmbientPose => imitationVisible && !replacingPlayer;
    private protected override Sprite[] EnemyReactionFrames => imitationVisible
        ? base.EnemyReactionFrames : shadeHurt;
    private protected override Sprite[] EnemyDefeatFrames => imitationVisible
        ? base.EnemyDefeatFrames : shadeVanish;
    private Sprite originalBlobSprite;
    private Color originalBlobColor;
    private Vector3 originalScale;
    private bool hasBoardPosition;

    protected override void Awake()
    {
        base.Awake();
        shadeHurt = UnitSpriteCache.LoadBoardFrames("Effects/StarlightShadeHurt", 1, 64);
        shadeVanish = UnitSpriteCache.LoadBoardFrames("Effects/StarlightShadeVanish", 16, 64);
        var renderer = GetComponent<SpriteRenderer>();
        if (renderer != null)
        {
            originalBlobSprite = renderer.sprite;
            originalBlobColor = renderer.color;
        }
        originalScale = transform.localScale;
    }

    public override void ExecuteTurn(PlayerUnit player)
    {
        if (!IsAlive || player == null) return;

        // ① 공격 준비 완료 → 공격 실행
        if (willAttackNextTurn)
        {
            UpdateFacing(GridPos, player.GridPos);
            RevealImitation(player);
            ClearWarning();
            willAttackNextTurn = false;
            GameUI.Instance?.ShowNotify($"⚠ {CombatHitSource.GetEnemyName(this)} 공격!", 1.0f);

            if (IsInAttackRange(player))
            {
                Attack(player);
            }
            return;
        }

        // 한 번에 한 마리만 사선을 예고한다. 이미 예고한 공격은 위에서 그대로 처리한다.
        if (EnemyManager.Instance != null)
        {
            foreach (var enemy in EnemyManager.Instance.GetActiveEnemies())
                if (enemy is DoppelgangerUnit other && other != this && other.IsAlive && other.willAttackNextTurn)
                    return;
        }

        // ② 플레이어와 사선이 맞음 → 공격 준비 (이동 없음)
        if (IsInAttackRange(player))
        {
            RevealImitation(player);
            willAttackNextTurn = true;
            return;
        }

        // ③ 사선이 맞지 않음 → 사선이 맞는 위치로 순간이동하고 다음 턴 공격 예고
        Vector2Int? dest = FindTeleportAlignSpot(player);
        if (dest != null)
        {
            PlaceOnBoard(dest.Value);
            if (!IsAlive) return;
            UpdateFacing(GridPos, player.GridPos);
            RevealImitation(player, arrivedByTeleport: true);
            willAttackNextTurn = true;
            GameUI.Instance?.ShowNotify($"⚡ {CombatHitSource.GetEnemyName(this)} 순간이동 — 공격 사선 예고!", 1.2f);
            return;
        }

        // ④ 순간이동 불가 → BFS 1칸 이동으로 대체
        AdvanceOneTileToward(player.GridPos);
    }

    /// <summary>
    /// 처음 공격 사선을 잡는 순간 점액형 기본 상태에서 현재 플레이어의 보드 외형으로 변한다.
    /// 완전히 같은 토큰으로 오인하지 않도록 원래 점액 실루엣과 보라색 틴트를 뒤에 남긴다.
    /// </summary>
    private void RevealImitation(PlayerUnit player, bool arrivedByTeleport = false)
    {
        if (hasCopiedPlayer || player == null) return;

        int stage = StageManager.Instance != null ? StageManager.Instance.CurrentStage : 3;
        Sprite imitationSprite = UnitSpriteCache.LoadPlayerBoardSprite(stage, player.currentHp);
        var renderer = GetComponent<SpriteRenderer>();
        if (renderer == null || imitationSprite == null) return;

        hasCopiedPlayer = true;
        CreateBlobShadow(renderer);
        StartCoroutine(TransitionToImitation(renderer, imitationSprite));

        Vector3 worldPos = BoardManager.Instance != null
            ? BoardManager.Instance.GridToWorld(GridPos)
            : transform.position;
        if (!arrivedByTeleport) EffectManager.Instance?.PlayMirrorReveal(worldPos);
        AudioManager.Instance?.PlaySFX("SFX_Doppelganger_Transform");
        GameUI.Instance?.ShowNotify("도플갱어가 플레이어의 모습을 복제했다!", 1.25f);
    }

    private void CreateBlobShadow(SpriteRenderer sourceRenderer)
    {
        if (originalBlobSprite == null || transform.Find("DoppelgangerShadowForm") != null) return;

        var shadowObject = new GameObject("DoppelgangerShadowForm");
        shadowObject.transform.SetParent(transform, false);
        shadowObject.transform.localPosition = new Vector3(0f, -0.035f, 0f);
        shadowObject.transform.localScale = Vector3.one * 1.13f;

        var shadowRenderer = shadowObject.AddComponent<SpriteRenderer>();
        shadowRenderer.sprite = originalBlobSprite;
        shadowRenderer.color = new Color(0.32f, 0.06f, 0.58f, 0.42f);
        shadowRenderer.sortingOrder = sourceRenderer.sortingOrder - 1;
        shadowRenderer.flipX = sourceRenderer.flipX;
    }

    private IEnumerator TransitionToImitation(SpriteRenderer renderer, Sprite imitationSprite)
    {
        const float duration = 0.28f;
        float elapsed = 0f;
        bool swapped = false;
        Vector3 startScale = originalScale == Vector3.zero ? transform.localScale : originalScale;

        while (elapsed < duration && renderer != null)
        {
            if (!IsAlive || replacingPlayer) yield break;
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float pulse = Mathf.Sin(progress * Mathf.PI) * 0.18f;
            transform.localScale = startScale * (1f + pulse);

            if (!swapped && progress >= 0.46f)
            {
                swapped = true;
                imitationVisible = true;
                if (!IsPlayingAttackPose) renderer.sprite = imitationSprite;
                renderer.color = Color.white;
            }
            else if (!swapped)
            {
                renderer.color = Color.Lerp(originalBlobColor, new Color(0.92f, 0.72f, 1f, 1f), progress * 2f);
            }

            yield return null;
        }

        if (IsAlive && !replacingPlayer) transform.localScale = startScale;
    }

    protected override void OnDeath()
    {
        var shadow = transform.Find("DoppelgangerShadowForm");
        if (shadow != null) shadow.gameObject.SetActive(false);
        base.OnDeath();
    }

    /// <summary>
    /// 플레이어를 쓰러뜨린 뒤에는 보라색 잔상까지 지우고 완전히 같은 모습으로 정착한다.
    /// 전투 중 예고용 복제와 패배 결과용 완전 대체를 분리한다.
    /// </summary>
    public void CompleteDefeatReplacement(PlayerUnit defeatedPlayer)
    {
        if (defeatedPlayer == null) return;
        int stage = StageManager.Instance != null ? StageManager.Instance.CurrentStage : 3;
        Sprite imitationSprite = UnitSpriteCache.LoadPlayerBoardSprite(stage, defeatedPlayer.maxHp);
        SpriteRenderer renderer = GetComponent<SpriteRenderer>();
        if (renderer == null || imitationSprite == null) return;

        replacingPlayer = true;
        hasCopiedPlayer = true;
        CreateBlobShadow(renderer);
        Transform hpDisplay = transform.Find("HPDisplay");
        if (hpDisplay != null) hpDisplay.gameObject.SetActive(false);
        StartCoroutine(TransitionToPerfectReplacement(
            renderer, imitationSprite, defeatedPlayer.transform.localScale));

        EffectManager.Instance?.PlayDoppelgangerTransform(transform.position);
    }

    private IEnumerator TransitionToPerfectReplacement(
        SpriteRenderer renderer, Sprite imitationSprite, Vector3 targetScale)
    {
        const float duration = 0.36f;
        float elapsed = 0f;
        bool swapped = false;
        Vector3 startScale = transform.localScale;

        while (elapsed < duration && renderer != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float pulse = Mathf.Sin(t * Mathf.PI) * 0.16f;
            transform.localScale = Vector3.Lerp(startScale, targetScale, t) * (1f + pulse);
            renderer.color = Color.Lerp(renderer.color, Color.white, t);

            if (!swapped && t >= 0.45f)
            {
                swapped = true;
                renderer.sprite = imitationSprite;
                Transform shadow = transform.Find("DoppelgangerShadowForm");
                if (shadow != null) shadow.gameObject.SetActive(false);
            }
            yield return null;
        }

        if (renderer != null)
        {
            renderer.sprite = imitationSprite;
            renderer.color = Color.white;
        }
        transform.localScale = targetScale;
    }

    public override void PlaceOnBoard(Vector2Int pos)
    {
        if (!hasBoardPosition)
        {
            base.PlaceOnBoard(pos);
            hasBoardPosition = true;
        }
        else
        {
            Vector2Int previous = GridPos;
            Vector3 from = transform.position;
            ForceMove(pos);
            UpdateFacing(previous, pos);
            OnMovePresented(from, transform.position);
            ActivateLandingTile(pos);
        }

        Transform shadow = transform.Find("DoppelgangerShadowForm");
        var rootRenderer = GetComponent<SpriteRenderer>();
        var shadowRenderer = shadow != null ? shadow.GetComponent<SpriteRenderer>() : null;
        if (rootRenderer != null && shadowRenderer != null)
            shadowRenderer.flipX = rootRenderer.flipX;
    }

    /// <summary>
    /// TeleportRange 내에서 플레이어와 같은 행/열이면서 시야가 트인(벽 없음) 빈 칸을 찾는다.
    /// 여러 후보 중 현재 위치에서 가장 가까운 칸을 선택한다.
    /// </summary>
    private Vector2Int? FindTeleportAlignSpot(PlayerUnit player)
    {
        Vector2Int? best = null;
        int bestDist = int.MaxValue;

        for (int dx = -TeleportRange; dx <= TeleportRange; dx++)
        {
            for (int dy = -TeleportRange; dy <= TeleportRange; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                int dist = Mathf.Abs(dx) + Mathf.Abs(dy);
                if (dist > TeleportRange) continue;

                Vector2Int candidate = GridPos + new Vector2Int(dx, dy);
                bool inLine = candidate.x == player.GridPos.x || candidate.y == player.GridPos.y;
                if (!inLine) continue;

                Tile tile = BoardManager.Instance.GetTile(candidate);
                if (tile == null || tile.IsWall || tile.IsOccupied) continue;
                if (!GridUtil.HasClearLine(candidate, player.GridPos)) continue;

                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = candidate;
                }
            }
        }
        return best;
    }
}
