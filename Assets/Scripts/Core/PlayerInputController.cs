using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using System.Collections.Generic;

/// <summary>
/// 플레이어 입력 처리
///
/// [턴당 최대 2행동] 이동 / 평타 / 스킬 각 1회씩
///   WASD / 화살표   → 이동
///   좌클릭 1회      → 평타 미리보기 진입 (방향 하이라이트)
///   좌클릭 2회      → 평타 실행 (미리보기 상태에서 재클릭)
///   Q / E           → 스킬 (미리보기 진입 또는 즉시 발동)
///   Space           → 턴 조기 종료
///   ESC / 우클릭    → 미리보기 취소 / 인게임 메뉴 토글
/// </summary>
public class PlayerInputController : MonoBehaviour
{
    public static bool IsSkillPending => _instance != null && _instance.state == InputState.SkillPending;
    private static PlayerInputController _instance;

    private PlayerUnit  player;
    private TurnManager turnManager;

    // ── 입력 상태 ─────────────────────────────────────────────────────────
    private enum InputState { Normal, AttackPending, SkillPending }
    private InputState state = InputState.Normal;

    private int        pendingSkillIndex  = 0;
    private Vector2Int pendingAttackDir   = Vector2Int.zero; // AttackPending 상태의 현재 방향
    // 백마법 모드처럼 방향이 아닌 절대 좌표로 대상을 지정하는 경우에만 값이 들어간다.
    private Vector2Int? pendingAttackTarget = null;

    // ── 미리보기 타일 목록 ────────────────────────────────────────────────
    private readonly List<Vector2Int> previewTiles       = new List<Vector2Int>();
    private readonly List<Vector2Int> teleportRangeTiles = new List<Vector2Int>();
    private readonly List<Vector2Int> attackPreviewTiles = new List<Vector2Int>();
    private readonly List<Vector2Int> moveTiles          = new List<Vector2Int>();
    private static readonly Vector2Int[] MoveDirections =
        { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

    private Vector2Int lastPreviewDir       = Vector2Int.zero;
    private Vector2Int lastPreviewTarget    = new Vector2Int(-999, -999);
    private Vector2Int lastAttackPreviewDir = Vector2Int.zero;
    // 백마법 모드 미리보기는 방향과 무관하므로 dir이 아닌 별도 플래그로 중복 빌드를 막는다.
    private bool       whiteEnemyPreviewBuilt = false;
    private Vector2Int lastHover            = new Vector2Int(-1, -1);
    private string lastTileInfoSignature;

    public void Init(PlayerUnit p)
    {
        _instance   = this;
        player      = p;
        turnManager = TurnManager.Instance;
    }

    // ── 이동 가능 타일 하이라이트 ─────────────────────────────────────────
    public void RefreshMoveHighlight()
    {
        bool isPlayerTurn = GameManager.Instance?.CurrentState == GameManager.GameState.PlayerTurn;
        if (state != InputState.Normal)
        {
            if (isPlayerTurn) return;
            if (state == InputState.SkillPending) CancelSkill(silent: true);
            else CancelAttackPending(silent: true);
        }

        ClearAttackPreview();
        lastAttackPreviewDir = Vector2Int.zero;
        ClearMoveHighlight();

        if (!isPlayerTurn || player == null || !player.CanMove) return;

        foreach (var dir in MoveDirections)
        {
            Vector2Int pos = player.GridPos + dir;
            var tile = BoardManager.Instance.GetTile(pos);
            // 공격 예고 모서리는 위험한 이동 가능 칸에도 유지된다.
            if (tile != null && !tile.IsOccupied && !tile.IsWall)
            {
                tile.SetHighlight(Tile.HighlightType.Move);
                moveTiles.Add(pos);
            }
        }
    }

    private void ClearMoveHighlight()
    {
        foreach (var pos in moveTiles)
            BoardManager.Instance.GetTile(pos)?.SetHighlight(Tile.HighlightType.None);
        moveTiles.Clear();
    }

    /// <summary>
    /// 미리보기를 걷어낸 뒤 되돌릴 기본 하이라이트.
    /// 공격 예고는 Tile.IsDanger 레이어가 따로 들고 있으므로 None만 돌려주면
    /// Tile이 알아서 빨간색으로 렌더한다 — 여기서 신경 쓸 것은 이동 범위뿐이다.
    /// </summary>
    private Tile.HighlightType BaseHighlight(Vector2Int pos)
    {
        return moveTiles.Contains(pos) ? Tile.HighlightType.Move : Tile.HighlightType.None;
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    private void Update()
    {
        if (GameManager.Instance == null || player == null) return;

        HandleEsc();

        if (GameManager.Instance.CurrentState == GameManager.GameState.PlayerTurn
            && !GameUI.IsMenuOpen && !SettingsPanel.IsOpen && !HowToPlayPanel.IsOpen)
            UpdateTileInspector();
        else
            ClearTileInspector();

        if (GameManager.Instance.CurrentState != GameManager.GameState.PlayerTurn) return;
        if (turnManager.CurrentPhase != TurnManager.TurnPhase.PlayerTurn) return;

        // ── SkillPending ─────────────────────────────────────────────────
        if (state == InputState.SkillPending)
        {
            UpdateSkillPreview();
            HandleSkillConfirmCancel();
            return;
        }

        // ── AttackPending ────────────────────────────────────────────────
        if (state == InputState.AttackPending)
        {
            UpdateAttackPendingPreview();
            HandleAttackConfirmCancel();
            return;
        }

        // ── Normal ───────────────────────────────────────────────────────
        RefreshMoveHighlight();
        UpdateHoverHighlight();

        // 투사체 비행 중 — 착탄 전까지 행동 입력 차단
        if (player is BlackWhitePlayerUnit bwFlight && bwFlight.IsProjectilePending)
            return;

        if (player.HasActedThisTurn)
        {
            ClearAttackPreview();
            return;
        }

        HandleMove();
        HandleFirstClickAttack();
        HandleSkillKeyPress();
        HandleSkip();
    }

    // ═══════════════════════════════════════════════════════════════════════
    // ESC
    // ═══════════════════════════════════════════════════════════════════════
    private void HandleEsc()
    {
        var kb = Keyboard.current;
        if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;

        // 위쪽 패널이 Esc를 처리한 프레임에는 뒤쪽 일시정지 메뉴까지 닫지 않는다.
        if (HowToPlayPanel.ConsumedEscapeThisFrame || HowToPlayPanel.IsOpen) return;
        if (SettingsPanel.ConsumedEscapeThisFrame || SettingsPanel.IsOpen) return;

        if (GameManager.Instance.CurrentState == GameManager.GameState.Idle) return;
        if (SpecialSceneController.Instance != null && SpecialSceneController.Instance.IsTransitioning) return;

        if (state == InputState.SkillPending)
        {
            CancelSkill();
            return;
        }
        if (state == InputState.AttackPending)
        {
            CancelAttackPending();
            return;
        }

        if (GameUI.Instance != null)
        {
            if (GameUI.IsMenuOpen) GameUI.Instance.CloseMenu();
            else                   GameUI.Instance.OpenMenu();
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    // Normal 상태 핸들러
    // ═══════════════════════════════════════════════════════════════════════

    private void UpdateHoverHighlight()
    {
        Vector2Int hover = GetMouseGridPos();
        Tile cur = BoardManager.Instance.GetTile(hover);

        bool isMoveTile = moveTiles.Contains(hover);
        bool canShowAtk = player.CanAttack && cur != null && !isMoveTile;

        // 백마법 모드: 사거리 무제한 — 맵 위의 모든 적을 대상으로 표시
        bool isWhiteMode = player is BlackWhitePlayerUnit bwHov
            && bwHov.CurrentMode == BlackWhitePlayerUnit.Mode.White;

        // 방향과 무관한 미리보기라 isMoveTile 여부로 지웠다 그렸다 하지 않는다.
        // (이동 범위 하이라이트와 대상이 겹치지 않으므로 동시에 유지 가능)
        if (isWhiteMode && player.CanAttack)
        {
            if (!whiteEnemyPreviewBuilt)
            {
                ClearAttackPreview();
                BuildWhiteModeEnemyPreview();
                whiteEnemyPreviewBuilt = true;
            }
        }
        else if (canShowAtk && !isWhiteMode)
        {
            Vector2Int delta = hover - player.GridPos;
            Vector2Int dir   = delta != Vector2Int.zero ? GridUtil.SnapToCardinal(delta) : Vector2Int.zero;

            if (dir != lastAttackPreviewDir)
            {
                ClearAttackPreview();
                if (dir != Vector2Int.zero)
                    BuildAttackPreview(dir);
                lastAttackPreviewDir = dir;
            }
        }
        else if (attackPreviewTiles.Count > 0)
        {
            ClearAttackPreview();
            lastAttackPreviewDir = Vector2Int.zero;
        }

        var prevTile = hover != lastHover ? BoardManager.Instance.GetTile(lastHover) : null;
        if (prevTile != null)
        {
            if (attackPreviewTiles.Contains(lastHover))
            {
                bool isEnemy = prevTile.IsOccupied && prevTile.OccupiedUnit is EnemyUnit;
                prevTile.SetHighlight(isEnemy ? Tile.HighlightType.Attack : Tile.HighlightType.Skill);
            }
            else
            {
                // 공격 예고는 Tile.IsDanger가 들고 있으므로 여기서 따로 지킬 필요가 없다
                prevTile.SetHighlight(BaseHighlight(lastHover));
            }
        }

        if (cur != null)
        {
            bool cheatTp = CheatManager.Instance != null && CheatManager.Instance.TeleportMode;
            if (cheatTp && !cur.IsOccupied)
                cur.SetHighlight(Tile.HighlightType.Selected);
            else if (isMoveTile)
                cur.SetHighlight(Tile.HighlightType.Move);
            else if (attackPreviewTiles.Contains(hover))
            {
                bool isEnemy = cur.IsOccupied && cur.OccupiedUnit is EnemyUnit;
                cur.SetHighlight(isEnemy ? Tile.HighlightType.Attack : Tile.HighlightType.Skill);
            }
            else
                cur.SetHighlight(player.CanAttack && cur.OccupiedUnit is EnemyUnit
                    ? Tile.HighlightType.Attack
                    : Tile.HighlightType.None);
        }

        lastHover = hover;
    }

    // 1차 클릭 — 평타 미리보기 진입 (이동은 WASD 전용)
    private void HandleFirstClickAttack()
    {
        var mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame || IsPointerOverHud()) return;

        Vector2Int targetPos = GetMouseGridPos();
        Tile tile = BoardManager.Instance.GetTile(targetPos);
        if (tile == null) return;

        // 치트 순간이동
        if (CheatManager.Instance != null && CheatManager.Instance.TeleportMode)
        {
            if (!tile.IsOccupied)
            {
                player.PlaceOnBoard(targetPos);
                CheatManager.Instance.DisableTeleportMode();
                CheatPanel.Instance?.RefreshUI();
                GameUI.Instance?.ShowNotify("✅ 이동 완료", 0.7f);
            }
            return;
        }

        // 평타 행동이 남아있지 않으면 무시
        if (!player.CanAttack) return;

        // 백마법 모드: 적 클릭 → 선택 하이라이트 (재클릭으로 확정)
        if (player is BlackWhitePlayerUnit bwWhite
            && bwWhite.CurrentMode == BlackWhitePlayerUnit.Mode.White)
        {
            // 적이 있는 타일만 선택 가능. 빈 칸 클릭은 무시
            if (tile.OccupiedUnit is EnemyUnit)
                EnterWhiteAttackPending(targetPos);
            return;
        }

        // 클릭 위치 기준으로 방향 산출 → 평타 미리보기 진입
        Vector2Int delta = targetPos - player.GridPos;
        if (delta == Vector2Int.zero) return;

        Vector2Int attackDir = GridUtil.SnapToCardinal(delta);
        EnterAttackPending(attackDir);
    }

    private void HandleMove()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        Vector2Int dir = Vector2Int.zero;
        if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)    dir = Vector2Int.up;
        if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)  dir = Vector2Int.down;
        if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)  dir = Vector2Int.left;
        if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) dir = Vector2Int.right;
        if (dir == Vector2Int.zero) return;

        if (player.TryMove(dir)) turnManager.OnPlayerActed();
        else AudioManager.Instance?.PlaySFX("SFX_Invalid");
    }

    private void HandleSkip()
    {
        var kb = Keyboard.current;
        if (kb != null && kb.spaceKey.wasPressedThisFrame)
            turnManager.SkipTurn();
    }

    // ═══════════════════════════════════════════════════════════════════════
    // AttackPending 상태
    // ═══════════════════════════════════════════════════════════════════════

    private void EnterAttackPending(Vector2Int dir)
    {
        ClearAttackPreview();
        ClearMoveHighlight();
        ClearHoverHighlight();
        lastAttackPreviewDir = Vector2Int.zero;

        state               = InputState.AttackPending;
        pendingAttackDir    = dir;
        pendingAttackTarget = null; // 방향 기반 — 절대 좌표 대상 없음

        BuildAttackPreview(dir);
        lastAttackPreviewDir = dir;

        GameUI.Instance?.SetActionPrompt("공격 방향 선택  ·  클릭 발사  ·  우클릭 취소");
        AudioManager.Instance?.PlaySFX("SFX_Aim");
    }

    /// <summary>백마법 모드 전용: 적 선택 → AttackPending 진입 (Selected 하이라이트)</summary>
    private void EnterWhiteAttackPending(Vector2Int enemyPos)
    {
        ClearAttackPreview();
        ClearMoveHighlight();
        ClearHoverHighlight();

        state               = InputState.AttackPending;
        pendingAttackDir    = Vector2Int.zero; // 사거리 무제한이라 방향 개념이 없음
        pendingAttackTarget = enemyPos;        // 선택된 적의 절대 좌표

        // 선택된 적 타일을 노란색(Selected)으로 표시
        var tile = BoardManager.Instance.GetTile(enemyPos);
        if (tile != null)
        {
            tile.SetHighlight(Tile.HighlightType.Selected);
            attackPreviewTiles.Add(enemyPos);
        }

        GameUI.Instance?.SetActionPrompt("같은 적 재클릭 발사  ·  우클릭 취소");
        AudioManager.Instance?.PlaySFX("SFX_Aim");
    }

    // 마우스 방향이 바뀌면 미리보기도 갱신
    private void UpdateAttackPendingPreview()
    {
        // 백마법 모드: 선택된 적 하이라이트만 유지, 방향 갱신 하지 않음
        if (player is BlackWhitePlayerUnit bwUpd
            && bwUpd.CurrentMode == BlackWhitePlayerUnit.Mode.White)
            return;

        Vector2Int hover = GetMouseGridPos();
        if (!BoardManager.Instance.IsInBounds(hover) || IsPointerOverHud()) return;
        Vector2Int delta = hover - player.GridPos;
        if (delta == Vector2Int.zero) return;

        Vector2Int dir = GridUtil.SnapToCardinal(delta);
        if (dir == pendingAttackDir) return;

        // 방향이 바뀌면 미리보기 갱신
        ClearAttackPreview();
        pendingAttackDir     = dir;
        lastAttackPreviewDir = dir;
        BuildAttackPreview(dir);
    }

    private void HandleAttackConfirmCancel()
    {
        var kb    = Keyboard.current;
        var mouse = Mouse.current;

        // ── 좌클릭 ───────────────────────────────────────────────────────
        if (mouse != null && mouse.leftButton.wasPressedThisFrame && !IsPointerOverHud())
        {
            Vector2Int clickedPos = GetMouseGridPos();
            if (!BoardManager.Instance.IsInBounds(clickedPos)) return;

            // 백마법 모드: 재클릭=확정, 다른 적=교체, 빈 칸=취소
            if (player is BlackWhitePlayerUnit bwCancel
                && bwCancel.CurrentMode == BlackWhitePlayerUnit.Mode.White)
            {
                if (pendingAttackTarget.HasValue && clickedPos == pendingAttackTarget.Value)
                {
                    // 같은 적 재클릭 → 확정
                    ConfirmAttack();
                }
                else
                {
                    var clickedTile = BoardManager.Instance.GetTile(clickedPos);
                    if (clickedTile != null && clickedTile.OccupiedUnit is EnemyUnit)
                        EnterWhiteAttackPending(clickedPos); // 다른 적 → 선택 교체
                    else
                        CancelAttackPending();               // 빈 칸 → 취소
                }
                return;
            }

            // 일반 모드: 즉시 공격 확정
            ConfirmAttack();
            return;
        }

        // ── 우클릭 → 취소 ───────────────────────────────────────────────
        if (mouse != null && mouse.rightButton.wasPressedThisFrame)
        {
            CancelAttackPending();
            return;
        }

        if (kb == null) return;

        // ── Q / E → 평타 취소 후 스킬로 전환 ────────────────────────────
        if (kb.qKey.wasPressedThisFrame)
        {
            CancelAttackPending(silent: true);
            TryEnterSkillMode(1);
            return;
        }
        if (kb.eKey.wasPressedThisFrame)
        {
            CancelAttackPending(silent: true);
            TryEnterSkillMode(2);
            return;
        }

        // ── 이동키 → 평타 취소 후 이동 ──────────────────────────────────
        bool moveKey = kb.wKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame
                    || kb.aKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame
                    || kb.upArrowKey.wasPressedThisFrame  || kb.downArrowKey.wasPressedThisFrame
                    || kb.leftArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame;
        if (moveKey)
        {
            CancelAttackPending(silent: true);
            HandleMove();
            return;
        }

        // ── Space → 평타 취소 후 턴 종료 ────────────────────────────────
        if (kb.spaceKey.wasPressedThisFrame)
        {
            CancelAttackPending(silent: true);
            turnManager.SkipTurn();
        }
    }

    private void ConfirmAttack()
    {
        // 백마법 모드: 선택해 둔 적의 절대 좌표를 그대로 사용 (사거리 무제한)
        // 일반 모드: 플레이어 위치 + 방향 = 공격 목표
        Vector2Int targetPos = pendingAttackTarget ?? (player.GridPos + pendingAttackDir);

        ClearAttackPreview();
        state               = InputState.Normal;
        pendingAttackDir    = Vector2Int.zero;
        pendingAttackTarget = null;
        GameUI.Instance?.SetActionPrompt(null);

        if (player.TryAttackToward(targetPos))
            turnManager.OnPlayerActed();
        else
        {
            AudioManager.Instance?.PlaySFX("SFX_Invalid");
            GameUI.Instance?.ShowNotify("공격 불가", 0.6f);
        }
    }

    private void CancelAttackPending(bool silent = false)
    {
        ClearAttackPreview();
        state                = InputState.Normal;
        pendingAttackDir     = Vector2Int.zero;
        pendingAttackTarget  = null;
        lastAttackPreviewDir = Vector2Int.zero;
        GameUI.Instance?.SetActionPrompt(null);

        if (!silent)
            GameUI.Instance?.ShowNotify("평타 취소", 0.5f);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // Skill 공통 진입
    // ═══════════════════════════════════════════════════════════════════════

    private void TryEnterSkillMode(int skillIndex)
    {
        if (GameManager.Instance?.CurrentState != GameManager.GameState.PlayerTurn) return;
        var skill = player.GetSkill(skillIndex);
        if (skill == null) return;

        if (!player.CanUseActionForSkill(skill))
        {
            string message = skill.UsesMoveAction
                ? "이번 턴 이동 행동을 이미 사용했습니다"
                : "이번 턴 스킬 행동을 이미 사용했습니다";
            AudioManager.Instance?.PlaySFX("SFX_Invalid");
            GameUI.Instance?.ShowNotify(message, 0.8f);
            return;
        }

        if (!skill.CanUse())
        {
            AudioManager.Instance?.PlaySFX("SFX_Invalid");
            GameUI.Instance?.ShowNotify("스킬 쿨타임 중", 0.7f);
            return;
        }

        // 즉시 발동 스킬
        if (skill.PreviewType == SkillBase.SkillPreviewType.None)
        {
            if (player.TryUseSkill(skillIndex, GetMouseGridPos()))
            {
                if (!skill.IsFree) turnManager.OnPlayerActed();
                else               GameUI.Instance?.Refresh();
            }
            return;
        }

        // 미리보기 모드
        ClearAttackPreview();
        ClearHoverHighlight();
        ClearMoveHighlight();
        state             = InputState.SkillPending;
        pendingSkillIndex = skillIndex;
        lastPreviewDir    = Vector2Int.zero;
        lastPreviewTarget = new Vector2Int(-999, -999);

        if (skill.PreviewType == SkillBase.SkillPreviewType.Teleport)
            ShowTeleportRange(skill);

        string key = skillIndex == 1 ? "Q" : "E";
        string confirm = skill.SameKeyConfirms ? $"클릭 / {key} 확정" : "클릭 확정";
        GameUI.Instance?.SetActionPrompt($"{skill.skillName}  ·  {confirm}  ·  우클릭 취소");
        AudioManager.Instance?.PlaySFX("SFX_Aim");
    }

    // ═══════════════════════════════════════════════════════════════════════
    // Normal 상태 스킬 키 처리
    // ═══════════════════════════════════════════════════════════════════════

    private void HandleSkillKeyPress()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        int skillIndex = 0;
        if (kb.qKey.wasPressedThisFrame) skillIndex = 1;
        if (kb.eKey.wasPressedThisFrame) skillIndex = 2;
        if (skillIndex == 0) return;

        TryEnterSkillMode(skillIndex);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // SkillPending 상태
    // ═══════════════════════════════════════════════════════════════════════

    private void UpdateSkillPreview()
    {
        var skill = player.GetSkill(pendingSkillIndex);
        if (skill == null) { CancelSkill(); return; }

        if (skill.PreviewType == SkillBase.SkillPreviewType.Directional)
            UpdateDirectionalPreview();
        else if (skill.PreviewType == SkillBase.SkillPreviewType.Teleport)
            UpdateTeleportPreview();
        else if (skill.PreviewType == SkillBase.SkillPreviewType.Point)
            UpdatePointPreview();
    }

    private void UpdateDirectionalPreview()
    {
        Vector2Int mousePos = GetMouseGridPos();
        Vector2Int delta    = mousePos - player.GridPos;
        if (delta == Vector2Int.zero) return;

        Vector2Int dir = GridUtil.SnapToCardinal(delta);
        if (dir == lastPreviewDir) return;
        lastPreviewDir = dir;

        ClearSkillPreview();

        // 비전 마나탄: 본체와 공간 잔상 양쪽의 관통 경로 미리보기
        if (player is ArcanePlayerUnit arcane && pendingSkillIndex == 2)
        {
            ShowPiercingSkillLine(player.GridPos, dir);
            if (arcane.HasSpatialEcho)
                ShowPiercingSkillLine(arcane.SpatialEchoPos, dir);
        }
        // 흑마법 강화 모드: 3줄 평행 미리보기
        else if (player is BlackWhitePlayerUnit bwUnit && bwUnit.BlackEmpowered
            && pendingSkillIndex == 1) // Q = 흑마법
        {
            Vector2Int perpA = new Vector2Int(-dir.y,  dir.x);
            Vector2Int perpB = new Vector2Int( dir.y, -dir.x);
            ShowSkillLine(player.GridPos,        dir);
            ShowSkillLine(player.GridPos + perpA, dir);
            ShowSkillLine(player.GridPos + perpB, dir);
        }
        else
        {
            ShowSkillLine(player.GridPos, dir);
        }
    }

    /// <summary>벽 전까지 모든 적을 관통하는 스킬 경로를 표시한다.</summary>
    private void ShowPiercingSkillLine(Vector2Int start, Vector2Int dir)
    {
        Vector2Int pos = start + dir;
        while (BoardManager.Instance.IsInBounds(pos))
        {
            var tile = BoardManager.Instance.GetTile(pos);
            if (tile == null || tile.IsWall) break;

            tile.SetHighlight(tile.OccupiedUnit is EnemyUnit
                ? Tile.HighlightType.Attack
                : Tile.HighlightType.Skill);
            previewTiles.Add(pos);
            pos += dir;
        }
    }

    /// <summary>지정 시작점에서 dir 방향으로 스킬 미리보기 타일을 추가한다.</summary>
    private void ShowSkillLine(Vector2Int start, Vector2Int dir)
    {
        Vector2Int pos = start + dir;
        while (BoardManager.Instance.IsInBounds(pos))
        {
            var tile = BoardManager.Instance.GetTile(pos);
            if (tile == null) break;
            if (tile.IsWall) break;

            if (tile.IsOccupied)
            {
                if (tile.OccupiedUnit is EnemyUnit)
                {
                    tile.SetHighlight(Tile.HighlightType.Attack);
                    previewTiles.Add(pos);
                }
                break;
            }

            tile.SetHighlight(Tile.HighlightType.Skill);
            previewTiles.Add(pos);
            pos += dir;
        }
    }

    /// <summary>Point 타입 스킬 미리보기 — 마우스 위치의 십자(+) 타일을 강조.</summary>
    private void UpdatePointPreview()
    {
        Vector2Int target = GetMouseGridPos();
        if (target == lastPreviewTarget) return;

        ClearSkillPreview();
        lastPreviewTarget = target;

        // 중심
        HighlightPointTile(target);

        // 4방향 인접 (강화 시 2칸 확장 미리보기)
        bool empowered = player is BlackWhitePlayerUnit bwP && bwP.WhiteEmpowered;
        int  armLen    = empowered ? 2 : 1;

        foreach (var dir in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
            for (int step = 1; step <= armLen; step++)
                HighlightPointTile(target + dir * step);
    }

    private void HighlightPointTile(Vector2Int pos)
    {
        var tile = BoardManager.Instance.GetTile(pos);
        if (tile == null || tile.IsWall) return;
        tile.SetHighlight(Tile.HighlightType.Skill);
        previewTiles.Add(pos);
    }

    private void UpdateTeleportPreview()
    {
        Vector2Int target = GetMouseGridPos();
        if (target == lastPreviewTarget) return;

        if (lastPreviewTarget.x != -999)
        {
            var prevTile = BoardManager.Instance.GetTile(lastPreviewTarget);
            if (prevTile != null)
            {
                prevTile.SetHighlight(teleportRangeTiles.Contains(lastPreviewTarget)
                    ? Tile.HighlightType.Move
                    : Tile.HighlightType.None);
            }
        }
        lastPreviewTarget = target;

        var tile2 = BoardManager.Instance.GetTile(target);
        if (tile2 == null) return;

        var skill = player.GetSkill(pendingSkillIndex);
        int dist  = Mathf.Abs(target.x - player.GridPos.x) + Mathf.Abs(target.y - player.GridPos.y);
        bool valid = IsValidTeleportTarget(skill, tile2, dist);

        tile2.SetHighlight(valid ? Tile.HighlightType.Selected : Tile.HighlightType.InvalidTarget);
    }

    private bool IsValidTeleportTarget(SkillBase skill, Tile tile, int dist)
    {
        if (tile == null) return false;
        if (skill is Skill_Teleport tp)
            return !tile.IsOccupied && dist > 0 && dist <= tp.teleportRange;
        if (skill is Skill_ElementPlace)
            return !tile.IsOccupied && dist > 0;
        return !tile.IsOccupied && dist > 0;
    }

    private void ShowTeleportRange(SkillBase skill)
    {
        ClearTeleportRange();

        int range = skill is Skill_Teleport tp ? tp.teleportRange : int.MaxValue;
        int bw    = BoardManager.Instance.Width;
        int bh    = BoardManager.Instance.Height;

        for (int x = -bw; x <= bw; x++)
        for (int y = -bh; y <= bh; y++)
        {
            int dist = Mathf.Abs(x) + Mathf.Abs(y);
            if (dist == 0 || dist > range) continue;

            Vector2Int pos = player.GridPos + new Vector2Int(x, y);
            var tile = BoardManager.Instance.GetTile(pos);
            if (tile == null || tile.IsOccupied || tile.IsWall) continue;

            // 함정·하트 등 바닥 오브젝트가 있는 칸은 설치 불가 → 파란 강조 제외
            if (FloorObjectManager.Instance?.GetAt(pos) != null) continue;

            tile.SetHighlight(Tile.HighlightType.Move);
            teleportRangeTiles.Add(pos);
        }
    }

    private void ClearTeleportRange()
    {
        foreach (var pos in teleportRangeTiles)
            BoardManager.Instance.GetTile(pos)?.SetHighlight(BaseHighlight(pos));
        teleportRangeTiles.Clear();
    }

    private void HandleSkillConfirmCancel()
    {
        var kb    = Keyboard.current;
        var mouse = Mouse.current;
        if (kb == null) return;

        var skill = player.GetSkill(pendingSkillIndex);

        bool sameKeyQ  = pendingSkillIndex == 1 && kb.qKey.wasPressedThisFrame;
        bool sameKeyE  = pendingSkillIndex == 2 && kb.eKey.wasPressedThisFrame;
        bool leftClick = mouse != null && mouse.leftButton.wasPressedThisFrame && !IsPointerOverHud();

        // ── 같은 키 재입력 ────────────────────────────────────────────────
        if (sameKeyQ || sameKeyE)
        {
            // SameKeyConfirms=false (원소포설 등 토글 방식) → 재입력 시 취소
            if (skill != null && !skill.SameKeyConfirms)
                CancelSkill();
            else
                ConfirmSkill();
            return;
        }

        // ── 좌클릭 확정 ──────────────────────────────────────────────────
        if (leftClick)
        {
            ConfirmSkill();
            return;
        }

        // ── 다른 스킬 키 → 취소 후 해당 스킬 진입 ────────────────────────
        bool ePressed = kb.eKey.wasPressedThisFrame;
        bool qPressed = kb.qKey.wasPressedThisFrame;
        bool otherSkillKey = (pendingSkillIndex == 1 && ePressed)
                          || (pendingSkillIndex == 2 && qPressed);
        if (otherSkillKey)
        {
            int otherIndex = pendingSkillIndex == 1 ? 2 : 1;
            CancelSkill(silent: true);
            TryEnterSkillMode(otherIndex);
            return;
        }

        // ── 이동 / 스킵 / 우클릭 → 취소 ─────────────────────────────────
        bool moveKey    = kb.wKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame
                       || kb.aKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame
                       || kb.upArrowKey.wasPressedThisFrame  || kb.downArrowKey.wasPressedThisFrame
                       || kb.leftArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame;
        bool spaceKey   = kb.spaceKey.wasPressedThisFrame;
        bool rightClick = mouse != null && mouse.rightButton.wasPressedThisFrame;

        if (moveKey || spaceKey || rightClick)
        {
            CancelSkill(silent: moveKey || spaceKey); // 행동 전환 시 "취소" 메시지 생략
            if (moveKey)  HandleMove();
            if (spaceKey) turnManager.SkipTurn();
        }
    }

    private void ConfirmSkill()
    {
        Vector2Int targetPos = GetMouseGridPos();
        var skill = player.GetSkill(pendingSkillIndex);
        if (skill == null) { CancelSkill(silent: true); return; }
        if (IsPointerOverHud() || !BoardManager.Instance.IsInBounds(targetPos)
            || !player.TryUseSkill(pendingSkillIndex, targetPos))
        {
            // 스킬이 자체 사유를 이미 띄웠으면 그걸 남긴다 (없을 때만 일반 메시지)
            AudioManager.Instance?.PlaySFX("SFX_Invalid");
            GameUI.Instance?.ShowNotify("스킬 사용 불가", 0.7f, onlyIfIdle: true);
            return;
        }

        CancelSkill(silent: true);
        if (skill.IsFree) GameUI.Instance?.Refresh();
        else turnManager.OnPlayerActed();
    }

    private void CancelSkill(bool silent = false)
    {
        ClearSkillPreview();
        state             = InputState.Normal;
        pendingSkillIndex = 0;
        GameUI.Instance?.SetActionPrompt(null);
        if (!silent)
            GameUI.Instance?.ShowNotify("스킬 취소", 0.5f);
    }

    private void ClearSkillPreview()
    {
        // BaseHighlight로 되돌린다 — 공격 예고(IsDanger)와 이동 범위가 함께 복구된다.
        // 예전엔 무조건 None으로 지워서 위험 표시가 영구히 사라졌다.
        foreach (var pos in previewTiles)
            BoardManager.Instance.GetTile(pos)?.SetHighlight(BaseHighlight(pos));
        previewTiles.Clear();

        ClearTeleportRange();

        if (lastPreviewTarget.x != -999)
            BoardManager.Instance.GetTile(lastPreviewTarget)?.SetHighlight(BaseHighlight(lastPreviewTarget));

        lastPreviewDir    = Vector2Int.zero;
        lastPreviewTarget = new Vector2Int(-999, -999);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 공통 유틸
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// 백마법 모드: 사거리 무제한 — 맵 위의 모든 적 타일을 공격 대상으로 표시.
    /// 빈 칸은 실제로 선택할 수 없으므로(HandleFirstClickAttack) 칠하지 않는다.
    /// </summary>
    private void BuildWhiteModeEnemyPreview()
    {
        int w = BoardManager.Instance.Width;
        int h = BoardManager.Instance.Height;
        for (int x = 0; x < w; x++)
        for (int y = 0; y < h; y++)
        {
            var pos  = new Vector2Int(x, y);
            var tile = BoardManager.Instance.GetTile(pos);
            if (tile == null || !tile.IsOccupied) continue;
            if (!(tile.OccupiedUnit is EnemyUnit)) continue;

            tile.SetHighlight(Tile.HighlightType.Attack);
            attackPreviewTiles.Add(pos);
        }
    }

    private void BuildAttackPreview(Vector2Int dir)
    {
        int maxSteps = player.AttackReach > 0 ? player.AttackReach : int.MaxValue;
        int steps    = 0;
        Vector2Int pos = player.GridPos + dir;

        while (BoardManager.Instance.IsInBounds(pos) && steps < maxSteps)
        {
            var tile = BoardManager.Instance.GetTile(pos);
            if (tile == null) break;

            // 벽 타일 — 공격 불가, 그 너머 하이라이트 없음
            if (tile.IsWall) break;

            if (tile.IsOccupied)
            {
                if (tile.OccupiedUnit is EnemyUnit)
                {
                    tile.SetHighlight(Tile.HighlightType.Attack);
                    attackPreviewTiles.Add(pos);
                }
                break;
            }

            tile.SetHighlight(Tile.HighlightType.Skill);
            attackPreviewTiles.Add(pos);
            steps++;
            pos += dir;
        }
    }

    private void ClearAttackPreview()
    {
        foreach (var pos in attackPreviewTiles)
            BoardManager.Instance.GetTile(pos)?.SetHighlight(BaseHighlight(pos));
        attackPreviewTiles.Clear();
        lastAttackPreviewDir   = Vector2Int.zero;
        // 다음 프레임에 백모드 미리보기 재빌드 허용 (적이 죽으면 목록이 바뀌므로)
        whiteEnemyPreviewBuilt = false;
    }

    private void ClearHoverHighlight()
    {
        BoardManager.Instance.GetTile(lastHover)?.SetHighlight(BaseHighlight(lastHover));
        lastHover = new Vector2Int(-1, -1);
    }

    private void UpdateTileInspector()
    {
        var mouse = Mouse.current;
        if (mouse == null || BoardManager.Instance == null)
        {
            ClearTileInspector();
            return;
        }

        Vector2Int pos = GetMouseGridPos();
        Tile tile = BoardManager.Instance.GetTile(pos);
        if (tile == null)
        {
            ClearTileInspector();
            return;
        }

        string title = null;
        string body = null;

        if (tile.OccupiedUnit is EnemyUnit enemy)
        {
            title = enemy.name;
            body = $"HP {enemy.currentHp}/{enemy.maxHp}  ·  공격 {enemy.attackDamage}  ·  사거리 {enemy.attackRange}\n"
                 + enemy.GetIntentSummary();
        }
        else if (tile.OccupiedUnit is PlayerUnit hoveredPlayer)
        {
            title = "플레이어";
            body = $"HP {hoveredPlayer.currentHp}/{hoveredPlayer.maxHp}  ·  남은 행동 {Mathf.Max(0, 2 - hoveredPlayer.ActionsUsed)}";
        }
        else
        {
            FloorObject floorObject = FloorObjectManager.Instance?.GetAt(pos);
            if (floorObject != null)
            {
                title = floorObject.InfoTitle;
                body = floorObject.InfoDescription;
                if (tile.IsDanger) body += "\n다음 적 턴 공격 범위";
            }
            else if (tile.IsWall)
            {
                title = "장애물";
                body = "이동과 공격 경로를 막습니다.";
            }
            else if (tile.IsWaveShelter)
            {
                title = "파동 안전 칸";
                body = tile.IsDanger
                    ? "인형화 파동은 피할 수 있지만 다른 적의 공격 범위입니다."
                    : "대마법사의 인형화 파동을 피할 수 있습니다.";
            }
            else if (tile.IsDanger)
            {
                title = "공격 위험 칸";
                body = "다음 적 턴에 공격이 들어옵니다.";
            }
        }

        if (string.IsNullOrEmpty(title))
        {
            ClearTileInspector();
            return;
        }

        string signature = $"{pos.x}:{pos.y}|{title}|{body}";
        if (signature == lastTileInfoSignature) return;
        lastTileInfoSignature = signature;
        GameUI.Instance?.ShowTileInfo(title, body, mouse.position.ReadValue());
    }

    private void ClearTileInspector()
    {
        if (lastTileInfoSignature == null) return;
        lastTileInfoSignature = null;
        GameUI.Instance?.HideTileInfo();
    }

    private static bool IsPointerOverHud() => EventSystem.current?.IsPointerOverGameObject() == true;

    private Vector2Int GetMouseGridPos()
    {
        var mouse = Mouse.current;
        var camera = Camera.main;
        if (mouse == null || camera == null) return new Vector2Int(-1, -1);

        Vector2 mouseScreen = mouse.position.ReadValue();
        Vector3 world = camera.ScreenToWorldPoint(
            new Vector3(mouseScreen.x, mouseScreen.y, 0f));
        world.z = 0f;
        return BoardManager.Instance.WorldToGrid(world);
    }
}
