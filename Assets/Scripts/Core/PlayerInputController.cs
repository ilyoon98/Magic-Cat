using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using System.Collections.Generic;

/// <summary>
/// 플레이어 입력 처리
///
/// [턴당 최대 2행동] 이동 / 평타 / 스킬 각 1회씩
///   WASD / 화살표 / 인접한 빈 칸 좌클릭 → 이동
///   적 클릭 → 평타 미리보기, 조준 중 클릭 → 유효한 공격 확정
///   Q / E           → 스킬 (미리보기 진입 또는 즉시 발동)
///   Space           → 턴 조기 종료
///   ESC / 우클릭    → 미리보기 취소 / 인게임 메뉴 토글
/// </summary>
public class PlayerInputController : MonoBehaviour
{
    public static bool IsSkillPending => _instance != null && _instance.state == InputState.SkillPending;
    private static PlayerInputController _instance;

    private PlayerUnit  player;
    private StatusEffectHandler playerEffects;
    private FloorObject inspectedFire;
    private TurnManager turnManager;
    private readonly BattleGamepadInput gamepadInput = new BattleGamepadInput();
    private BattleTargetCursor targetCursor;
    private bool gamepadAiming;
    private Gamepad hintDevice;
    private Vector2Int gamepadAimCell = new Vector2Int(-1, -1);
    private Vector2Int lastMoveDirection = Vector2Int.up;

    // ── 입력 상태 ─────────────────────────────────────────────────────────
    private enum InputState { Normal, AttackPending, SkillPending }
    private InputState state = InputState.Normal;

    private int        pendingSkillIndex  = 0;
    private Vector2Int pendingAttackDir   = Vector2Int.zero; // AttackPending 상태의 현재 방향
    // 백마법 모드처럼 방향이 아닌 절대 좌표로 대상을 지정하는 경우에만 값이 들어간다.
    private Vector2Int? pendingAttackTarget = null;

    // ── 미리보기 타일 목록 ────────────────────────────────────────────────
    private readonly List<Vector2Int> previewTiles       = new List<Vector2Int>();
    private readonly List<Vector2Int> targetRangeTiles   = new List<Vector2Int>();
    private readonly List<Vector2Int> attackPreviewTiles = new List<Vector2Int>();
    private readonly List<Vector2Int> moveTiles          = new List<Vector2Int>();
    private static readonly Vector2Int[] MoveDirections =
        { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

    private Vector2Int lastPreviewDir       = Vector2Int.zero;
    private static readonly Vector2Int NoPreviewTarget = new Vector2Int(-1, -1);
    private Vector2Int lastPreviewTarget = NoPreviewTarget;
    private int lastPreviewVersion = -1;
    private Vector2Int lastAttackPreviewDir = Vector2Int.zero;
    // 백마법 모드 미리보기는 방향과 무관하므로 dir이 아닌 별도 플래그로 중복 빌드를 막는다.
    private bool       whiteEnemyPreviewBuilt = false;
    private Vector2Int lastHover            = new Vector2Int(-1, -1);
    private string lastTileInfoSignature;

    public void Init(PlayerUnit p)
    {
        _instance   = this;
        player      = p;
        playerEffects = p.GetComponent<StatusEffectHandler>();
        turnManager = TurnManager.Instance;
        gamepadAiming = false;
        hintDevice = null;
        GameUI.Instance?.SetBattleInput(null);
    }

    // ── 이동 가능 타일 하이라이트 ─────────────────────────────────────────
    public void RefreshMoveHighlight()
    {
        bool isPlayerTurn = GameManager.Instance?.CurrentState == GameManager.GameState.PlayerTurn
            && !GameManager.IsResolvingVictory;
        if (!isPlayerTurn)
        {
            ClearBoardPreviews();
            return;
        }
        if (state != InputState.Normal) return;

        ClearAttackPreview();
        lastAttackPreviewDir = Vector2Int.zero;
        ClearMoveHighlight();

        if (player == null || !player.CanMove) return;

        foreach (var dir in MoveDirections)
        {
            Vector2Int pos = player.GridPos + dir;
            var tile = BoardManager.Instance.GetTile(pos);
            // 공격 예고 모서리는 위험한 이동 가능 칸에도 유지된다.
            if (tile != null && !tile.IsOccupied && !tile.IsWall)
            {
                tile.SetHighlight(GetMoveHighlight(pos));
                moveTiles.Add(pos);
            }
        }
    }

    public void ClearBoardPreviews()
    {
        if (state == InputState.SkillPending) CancelSkill(silent: true);
        else if (state == InputState.AttackPending) CancelAttackPending(silent: true);
        else ClearAttackPreview();

        ClearHoverHighlight();
        ClearMoveHighlight();
        ClearTileInspector();
        HideTargetCursor();
    }

    private void ClearMoveHighlight(bool immediately = false)
    {
        foreach (var pos in moveTiles)
        {
            var tile = BoardManager.Instance.GetTile(pos);
            tile?.SetHighlight(Tile.HighlightType.None);
            if (immediately) tile?.ApplyHighlightImmediately();
        }
        moveTiles.Clear();
    }

    /// <summary>
    /// 미리보기를 걷어낸 뒤 되돌릴 기본 하이라이트.
    /// 공격 예고는 Tile.IsDanger 레이어가 따로 들고 있으므로 None만 돌려주면
    /// Tile이 알아서 빨간색으로 렌더한다 — 여기서 신경 쓸 것은 이동 범위뿐이다.
    /// </summary>
    private Tile.HighlightType BaseHighlight(Vector2Int pos)
    {
        return moveTiles.Contains(pos) ? GetMoveHighlight(pos) : Tile.HighlightType.None;
    }

    private Tile.HighlightType GetMoveHighlight(Vector2Int pos) =>
        Tile.HighlightType.Move;

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    private void Update()
    {
        if (_instance != this || GameManager.Instance == null || player == null || turnManager == null) return;
        var gameState = GameManager.Instance.CurrentState;
        bool resultOrTransition = gameState == GameManager.GameState.MapClear || gameState == GameManager.GameState.GameOver
            || GameManager.IsResolvingVictory
            || GameUI.BlocksBattleInput;
        bool canUseBoardInput = !resultOrTransition && CanUseBoardInput();
        var pad = gamepadInput.Read(state != InputState.Normal, canUseBoardInput);
        var picker = ElementPicker.Instance;
        if (picker != null && picker.ConsumedThisFrame) return;
        if (picker != null && picker.IsOpen)
        {
            if (Keyboard.current?.anyKey.wasPressedThisFrame == true || HasDesktopCommand() || Gamepad.current == null)
                SetGamepadAiming(false);
            else if (pad.HasBattleInput) SetGamepadAiming(true);
            if (!canUseBoardInput) picker.Close();
            else if (player.HasActedThisTurn && (pad.EndTurn || Keyboard.current?.spaceKey.wasPressedThisFrame == true))
            {
                picker.Close();
                turnManager.SkipTurn();
            }
            else picker.HandleKeys(pad);
            return;
        }
        if (canUseBoardInput && picker != null && player is ElementalPlayerUnit elemental
            && (Keyboard.current?.eKey.wasPressedThisFrame == true || pad.SkillIndex == 2))
        {
            CancelPendingAction(silent: true);
            SetGamepadAiming(pad.SkillIndex == 2 && Keyboard.current?.eKey.wasPressedThisFrame != true);
            ClearTileInspector();
            HideTargetCursor();
            picker.Open(elemental);
            return;
        }
        if (resultOrTransition || GameUI.MenuClosedThisFrame)
        {
            ClearTileInspector();
            HideTargetCursor();
            if (gameState == GameManager.GameState.MapClear || gameState == GameManager.GameState.GameOver)
                gamepadAimCell = NoPreviewTarget;
            return;
        }

        bool desktopCommand = HasDesktopCommand();
        HandleEsc();
        if (!desktopCommand && pad.Pause && HandleGamepadPause()) return;

        if (!canUseBoardInput || !CanUseBoardInput())
        {
            ClearTileInspector();
            HideTargetCursor();
            return;
        }

        bool useGamepadFrame = !desktopCommand && pad.HasBattleInput;
        if (useGamepadFrame)
        {
            SetGamepadAiming(true);
            if (pad.CursorDirection != Vector2Int.zero)
                MoveGamepadCursor(pad.CursorDirection);
        }
        else if (desktopCommand || Mouse.current?.delta.ReadValue().sqrMagnitude > 4f || Gamepad.current == null)
        {
            SetGamepadAiming(false);
        }

        // 원소 선택은 위에서 처리하고, 행동 소진 뒤에는 턴 종료만 받는다.
        if (player.HasActedThisTurn)
        {
            ClearTileInspector();
            HideTargetCursor();
            if (useGamepadFrame && pad.EndTurn) turnManager.SkipTurn();
            else HandleSkip();
            return;
        }

        if (gamepadAiming) ShowGamepadCursor();
        else if (state != InputState.Normal) HideTargetCursor();
        if (state == InputState.Normal) UpdateTileInspector();
        else ClearTileInspector();

        // ── SkillPending ─────────────────────────────────────────────────
        if (state == InputState.SkillPending)
        {
            UpdateSkillPreview();
            if (!useGamepadFrame || !HandleGamepadBattleAction(pad))
                HandleSkillConfirmCancel();
            return;
        }

        // ── AttackPending ────────────────────────────────────────────────
        if (state == InputState.AttackPending)
        {
            UpdateAttackPendingPreview();
            if (!useGamepadFrame || !HandleGamepadBattleAction(pad))
                HandleAttackConfirmCancel();
            return;
        }

        // ── Normal ───────────────────────────────────────────────────────
        RefreshMoveHighlight();
        UpdateHoverHighlight();

        // 투사체 비행 중 — 착탄 전까지 행동 입력 차단
        if (player is BlackWhitePlayerUnit bwFlight && bwFlight.IsProjectilePending)
            return;

        if (useGamepadFrame && HandleGamepadBattleAction(pad)) return;

        HandleMove();
        if (!CanUseBoardInput() || HandleBoardClick()) return;
        HandleSkillKeyPress();
        HandleSkip();
    }

    private bool CanUseBoardInput() => GameManager.Instance.CurrentState == GameManager.GameState.PlayerTurn
        && turnManager.CurrentPhase == TurnManager.TurnPhase.PlayerTurn
        && player.IsAlive && !GameManager.IsResolvingVictory
        && !GameUI.IsMenuOpen && !GameUI.MenuClosedThisFrame && !SettingsPanel.IsOpen && !HowToPlayPanel.IsOpen;

    private static bool HasDesktopCommand()
    {
        var mouse = Mouse.current;
        if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
            return true;

        var kb = Keyboard.current;
        return kb != null && (ReadKeyboardMove() != Vector2Int.zero || kb.qKey.wasPressedThisFrame
            || kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame);
    }

    private bool HandleGamepadPause()
    {
        if (GameUI.Instance == null || GameManager.Instance.CurrentState == GameManager.GameState.Idle
            || GameUI.MenuClosedThisFrame || SettingsPanel.IsOpen || SettingsPanel.ConsumedEscapeThisFrame
            || HowToPlayPanel.IsOpen || HowToPlayPanel.ConsumedEscapeThisFrame)
            return false;

        if (GameUI.IsMenuOpen)
            GameUI.Instance.CloseMenu();
        else
        {
            CancelPendingAction(silent: true);
            GameUI.Instance.OpenMenu();
        }

        ClearTileInspector();
        HideTargetCursor();
        return true;
    }

    private bool HandleGamepadBattleAction(BattleGamepadFrame pad)
    {
        if (pad.EndTurn)
        {
            CancelPendingAction(silent: true);
            turnManager.SkipTurn();
            return true;
        }

        if (pad.Cancel && state != InputState.Normal)
        {
            CancelPendingAction(silent: false);
            return true;
        }

        if (pad.SkillIndex != 0)
        {
            if (state == InputState.SkillPending && pendingSkillIndex == pad.SkillIndex)
            {
                if (player.GetSkill(pendingSkillIndex)?.SameKeyConfirms == true) ConfirmSkill();
                else CancelSkill();
            }
            else
            {
                CancelPendingAction(silent: true);
                TryEnterSkillMode(pad.SkillIndex);
            }
            return true;
        }

        if (pad.Confirm)
        {
            if (state == InputState.SkillPending)
                ConfirmSkill();
            else if (state == InputState.AttackPending)
            {
                bool hasTarget = IsWhiteAttackMode ? pendingAttackTarget.HasValue : gamepadAimCell != player.GridPos;
                if (hasTarget) ConfirmAttack();
                else
                {
                    AudioManager.Instance?.PlaySFX("SFX_Invalid");
                    GameUI.Instance?.ShowNotify("공격 대상을 선택하세요", 0.7f);
                }
            }
            else if (player.CanAttack)
                ArmGamepadAttack();
            return true;
        }

        if (pad.MoveDirection != Vector2Int.zero)
        {
            TryMoveInDirection(pad.MoveDirection);
            return true;
        }

        return false;
    }

    private void CancelPendingAction(bool silent)
    {
        if (state == InputState.SkillPending) CancelSkill(silent);
        else if (state == InputState.AttackPending) CancelAttackPending(silent);
    }

    private void ArmGamepadAttack()
    {
        if (IsWhiteAttackMode)
        {
            if (!HasLivingEnemy(gamepadAimCell)) gamepadAimCell = FindNearestEnemy();
            if (HasLivingEnemy(gamepadAimCell)) EnterWhiteAttackPending(gamepadAimCell);
            return;
        }

        if (gamepadAimCell == player.GridPos)
            gamepadAimCell = DefaultGamepadAimCell();
        if (gamepadAimCell != player.GridPos)
            EnterAttackPending(GridUtil.SnapToCardinal(gamepadAimCell - player.GridPos));
    }

    private bool IsWhiteAttackMode => player is BlackWhitePlayerUnit mage
        && mage.CurrentMode == BlackWhitePlayerUnit.Mode.White;

    private static bool HasLivingEnemy(Vector2Int cell) =>
        BoardManager.Instance.GetTile(cell)?.OccupiedUnit is EnemyUnit enemy && enemy.IsAlive;

    private Vector2Int FindNearestEnemy()
    {
        var board = BoardManager.Instance;
        Vector2Int closest = NoPreviewTarget;
        int distance = int.MaxValue;
        for (int x = 0; x < board.Width; x++)
        {
            for (int y = 0; y < board.Height; y++)
            {
                var cell = new Vector2Int(x, y);
                Vector2Int offset = cell - player.GridPos;
                int candidate = Mathf.Abs(offset.x) + Mathf.Abs(offset.y);
                if (candidate >= distance || !HasLivingEnemy(cell)) continue;
                closest = cell;
                distance = candidate;
            }
        }
        return closest;
    }

    private void SetGamepadAiming(bool active)
    {
        var device = active ? Gamepad.current : null;
        if (hintDevice != device)
        {
            hintDevice = device;
            GameUI.Instance?.SetBattleInput(device);
        }
        if (gamepadAiming == active) return;
        gamepadAiming = active;
        ClearTileInspector();
        if (active)
        {
            Vector2Int? armedTarget = pendingAttackTarget;
            if (state == InputState.AttackPending && !armedTarget.HasValue && pendingAttackDir != Vector2Int.zero)
                armedTarget = player.GridPos + pendingAttackDir;
            if (armedTarget.HasValue && BoardManager.Instance.IsInBounds(armedTarget.Value))
            {
                gamepadAimCell = armedTarget.Value;
            }
            else
            {
                Vector2Int mouseCell = GetMouseGridPos();
                gamepadAimCell = state != InputState.Normal && BoardManager.Instance.IsInBounds(mouseCell)
                    && !IsPointerOverHud() ? mouseCell : DefaultGamepadAimCell();
            }
        }
        HideTargetCursor();
        if (state == InputState.SkillPending) lastPreviewVersion = -1;
    }

    private Vector2Int DefaultGamepadAimCell()
    {
        var board = BoardManager.Instance;
        var cell = player.GridPos + lastMoveDirection;
        if (board.IsInBounds(cell)) return cell;

        foreach (var direction in MoveDirections)
        {
            cell = player.GridPos + direction;
            if (board.IsInBounds(cell)) return cell;
        }
        return player.GridPos;
    }

    private void MoveGamepadCursor(Vector2Int direction)
    {
        var board = BoardManager.Instance;
        if (!board.IsInBounds(gamepadAimCell)) gamepadAimCell = DefaultGamepadAimCell();
        Vector2Int next = gamepadAimCell + direction;
        if (board.IsInBounds(next)) gamepadAimCell = next;
    }

    private void ShowGamepadCursor()
    {
        if (!BoardManager.Instance.IsInBounds(gamepadAimCell)) gamepadAimCell = DefaultGamepadAimCell();
        bool previewsMove = state == InputState.Normal && player.CanMove && moveTiles.Count > 0
            && (moveTiles.Contains(gamepadAimCell) || gamepadAimCell == player.GridPos);
        ShowTargetCursor(gamepadAimCell, previewsMove);
    }

    private void ShowTargetCursor(Vector2Int cell, bool previewsMove)
    {
        if (targetCursor == null) targetCursor = BattleTargetCursor.Create(transform);
        targetCursor.Show(cell, previewsMove);
    }

    private void HideTargetCursor()
    {
        if (targetCursor != null) targetCursor.Hide();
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
        Vector2Int hover = GetAimGridPos();
        Tile cur = BoardManager.Instance.GetTile(hover);

        bool isMoveTile = moveTiles.Contains(hover);
        bool canShowAtk = player.CanAttack && cur?.OccupiedUnit is EnemyUnit && !isMoveTile;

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
            Vector2Int dir = delta.x == 0 || delta.y == 0 ? delta : Vector2Int.zero;
            if (dir != Vector2Int.zero) dir = GridUtil.SnapToCardinal(dir);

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

        if (hover != lastHover && (isMoveTile || canShowAtk) && !IsAimOverHud())
            GameUI.Instance?.particles?.World(BoardManager.Instance.GridToWorld(hover) + Vector3.down*.31f,
                canShowAtk || inspectedFire != null ? StarLayout.Gold : StarLayout.Mint,8);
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
                cur.SetHighlight(GetMoveHighlight(hover));
            else if (attackPreviewTiles.Contains(hover))
            {
                bool isEnemy = cur.IsOccupied && cur.OccupiedUnit is EnemyUnit;
                cur.SetHighlight(isEnemy ? Tile.HighlightType.Attack : Tile.HighlightType.Skill);
            }
            else
                cur.SetHighlight(Tile.HighlightType.None);
        }

        if (!gamepadAiming)
        {
            bool crossingPlayer = hover == player.GridPos && moveTiles.Count > 0 && targetCursor?.IsVisible == true;
            if (!IsPointerOverHud() && inspectedFire == null && (isMoveTile || crossingPlayer))
                ShowTargetCursor(hover, previewsMove: true);
            else HideTargetCursor();
        }

        lastHover = hover;
    }

    private bool HandleBoardClick()
    {
        var mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame || IsPointerOverHud()) return false;

        Vector2Int targetPos = GetMouseGridPos();
        Tile tile = BoardManager.Instance.GetTile(targetPos);
        if (tile == null) return false;

        // 치트 순간이동
        if (CheatManager.Instance != null && CheatManager.Instance.TeleportMode)
        {
            if (!tile.IsOccupied)
            {
                player.PlaceOnBoard(targetPos);
                CheatManager.Instance.DisableTeleportMode();
                CheatPanel.Instance?.RefreshUI();
            }
            return true;
        }

        Vector2Int delta = targetPos - player.GridPos;
        if (Mathf.Abs(delta.x) + Mathf.Abs(delta.y) == 1 && !tile.IsOccupied)
        {
            if (tile.IsWall) ShowInvalidAction("장애물이 이동을 막고 있습니다");
            else if (!player.CanMove) ShowInvalidAction("이번 턴 이동 행동을 이미 사용했습니다");
            else TryMoveInDirection(delta);
            return true;
        }

        if (!(tile.OccupiedUnit is EnemyUnit enemy) || !enemy.IsAlive) return false;

        if (!player.CanAttack)
            ShowInvalidAction("이번 턴 기본 공격을 이미 사용했습니다");
        else if (IsWhiteAttackMode)
            EnterWhiteAttackPending(targetPos);
        else if (delta.x != 0 && delta.y != 0)
            ShowInvalidAction("기본 공격은 직선으로 발사됩니다 · 적과 같은 줄로 이동");
        else
        {
            Vector2Int direction = GridUtil.SnapToCardinal(delta);
            if (player.GetDirectionalAttackTarget(direction) == null)
                ShowInvalidAction("장애물이 공격 경로를 막고 있습니다");
            else
                EnterAttackPending(direction);
        }
        return true;
    }

    private static void ShowInvalidAction(string message)
    {
        AudioManager.Instance?.PlaySFX("SFX_Invalid");
        GameUI.Instance?.ShowNotify(message, 1f);
    }

    private void HandleMove()
    {
        Vector2Int dir = ReadKeyboardMove();
        if (dir != Vector2Int.zero) TryMoveInDirection(dir);
    }

    private static Vector2Int ReadKeyboardMove()
    {
        var kb = Keyboard.current;
        if (kb == null) return Vector2Int.zero;

        Vector2Int dir = Vector2Int.zero;
        if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)    dir = Vector2Int.up;
        if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)  dir = Vector2Int.down;
        if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)  dir = Vector2Int.left;
        if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) dir = Vector2Int.right;
        return dir;
    }

    private void TryMoveInDirection(Vector2Int dir)
    {
        if (player.TryMove(dir))
        {
            HideTargetCursor();
            ClearMoveHighlight(immediately: true);
            lastMoveDirection = dir;
            if (gamepadAiming) gamepadAimCell = DefaultGamepadAimCell();
            turnManager.OnPlayerActed();
        }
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

        BuildAttackPreview(dir, immediate: true);
        lastAttackPreviewDir = dir;

        GameUI.Instance?.SetActionAim(GameUI.ActionAim.Attack);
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
        SetWhiteAttackTarget(enemyPos);

        GameUI.Instance?.SetActionAim(GameUI.ActionAim.Attack);
        AudioManager.Instance?.PlaySFX("SFX_Aim");
    }

    private void SetWhiteAttackTarget(Vector2Int? enemyPos)
    {
        pendingAttackTarget = enemyPos;
        if (!enemyPos.HasValue) return;

        var tile = BoardManager.Instance.GetTile(enemyPos.Value);
        if (tile != null)
        {
            tile.SetHighlight(Tile.HighlightType.Selected);
            attackPreviewTiles.Add(enemyPos.Value);
        }
    }

    // 조준 위치가 바뀌면 미리보기도 갱신
    private void UpdateAttackPendingPreview()
    {
        if (IsWhiteAttackMode)
        {
            if (!gamepadAiming) return;
            Vector2Int? target = HasLivingEnemy(gamepadAimCell) ? gamepadAimCell : null;
            if (target != pendingAttackTarget)
            {
                ClearAttackPreview();
                SetWhiteAttackTarget(target);
            }
            return;
        }

        Vector2Int hover = GetAimGridPos();
        if (!BoardManager.Instance.IsInBounds(hover) || IsAimOverHud()) return;
        Vector2Int delta = hover - player.GridPos;
        if (delta == Vector2Int.zero)
        {
            if (pendingAttackDir != Vector2Int.zero)
            {
                ClearAttackPreview();
                pendingAttackDir = Vector2Int.zero;
            }
            return;
        }

        Vector2Int dir = GridUtil.SnapToCardinal(delta);
        if (dir == pendingAttackDir) return;

        // 방향이 바뀌면 미리보기 갱신
        ClearAttackPreview();
        pendingAttackDir     = dir;
        lastAttackPreviewDir = dir;
        BuildAttackPreview(dir, immediate: true);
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
        if (IsWhiteAttackMode ? !pendingAttackTarget.HasValue || !HasLivingEnemy(pendingAttackTarget.Value)
            : player.GetDirectionalAttackTarget(pendingAttackDir) == null)
        {
            ShowInvalidAction("이 방향에 맞힐 적이 없습니다");
            return;
        }

        // 백마법 모드: 선택해 둔 적의 절대 좌표를 그대로 사용 (사거리 무제한)
        // 일반 모드: 플레이어 위치 + 방향 = 공격 목표
        Vector2Int targetPos = pendingAttackTarget ?? (player.GridPos + pendingAttackDir);

        if (player.TryAttackToward(targetPos))
        {
            CancelAttackPending(silent: true);
            turnManager.OnPlayerActed();
        }
        else
            ShowInvalidAction("공격 불가");
    }

    private void CancelAttackPending(bool silent = false)
    {
        ClearAttackPreview(immediate: true);
        state                = InputState.Normal;
        pendingAttackDir     = Vector2Int.zero;
        pendingAttackTarget  = null;
        lastAttackPreviewDir = Vector2Int.zero;
        GameUI.Instance?.SetActionAim(GameUI.ActionAim.None);

        if (!silent)
            GameUI.Instance?.ShowNotify("평타 취소", 0.5f);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // Skill 공통 진입
    // ═══════════════════════════════════════════════════════════════════════

    internal static int SelectedSkill => ElementPicker.Instance != null && ElementPicker.Instance.IsOpen ? 2
        : IsSkillPending ? _instance.pendingSkillIndex : 0;

    internal static void SelectFromHud(int index)
    {
        var input = _instance;
        if (input == null || input.player == null || input.turnManager == null || !input.CanUseBoardInput()
            || GameUI.BlocksBattleInput
            || ElementPicker.Instance?.IsOpen == true) return;
        bool cancel = IsSkillPending && input.pendingSkillIndex == index;
        input.CancelPendingAction(true);
        input.ClearTileInspector();
        input.SetGamepadAiming(false);
        if (cancel) return;
        if (index == 2 && input.player is ElementalPlayerUnit caster) ElementPicker.Instance.Open(caster);
        else input.TryEnterSkillMode(index);
    }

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
            if (player.TryUseSkill(skillIndex, GetAimGridPos()))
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
        lastPreviewTarget = NoPreviewTarget;
        lastPreviewVersion = -1;

        GameUI.Instance?.SetActionAim(GameUI.ActionAim.Skill);
        UpdateSkillPreview();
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
        var board = BoardManager.Instance;
        bool layoutChanged = lastPreviewVersion != board.LayoutVersion;
        lastPreviewVersion = board.LayoutVersion;
        Vector2Int target = IsAimOverHud() ? NoPreviewTarget : GetAimGridPos();

        if (skill.PreviewType == SkillBase.SkillPreviewType.Directional)
            UpdateDirectionalPreview(target, layoutChanged);
        else if (skill.PreviewType == SkillBase.SkillPreviewType.Teleport)
            UpdateTargetPreview(skill, target, layoutChanged);
        else if (skill.PreviewType == SkillBase.SkillPreviewType.Point)
            UpdatePointPreview(target, layoutChanged);
    }

    private void UpdateDirectionalPreview(Vector2Int target, bool layoutChanged)
    {
        Vector2Int delta = target - player.GridPos;
        Vector2Int dir = BoardManager.Instance.IsInBounds(target) && delta != Vector2Int.zero
            ? GridUtil.SnapToCardinal(delta)
            : Vector2Int.zero;
        if (!layoutChanged && dir == lastPreviewDir) return;

        ClearSkillPreview();
        lastPreviewDir = dir;
        if (dir == Vector2Int.zero) return;

        bossDamage = 0;
        ShowPiercingSkillLine(player.GridPos, dir, false);
        var arcane = pendingSkillIndex == 2 ? player as ArcanePlayerUnit : null;
        bool hasEcho = arcane != null && arcane.HasSpatialEcho;
        if (hasEcho)
        {
            ShowPiercingSkillLine(arcane.SpatialEchoPos, dir, true);
        }
        if (arcane != null)
        {
            string line = $"본체 {player.attackDamage*2}" + (hasEcho ? $"  ·  잔상 {player.attackDamage}" : "");
            if (StageManager.Instance.IsBossMap) line += $"     보스 예상 피해 {bossDamage}";
            GameUI.Instance?.Preview(line);
        }
        else if (player is BlackWhitePlayerUnit bw && bw.BlackEmpowered && pendingSkillIndex == 1)
        {
            var perpendicular = new Vector2Int(-dir.y, dir.x);
            ShowPiercingSkillLine(player.GridPos + perpendicular, dir, false);
            ShowPiercingSkillLine(player.GridPos - perpendicular, dir, false);
        }

    }

    private int bossDamage;

    private void ShowPiercingSkillLine(Vector2Int start, Vector2Int dir, bool echo)
    {
        foreach (var tile in GridUtil.GetOpenLine(start, dir))
        {
            bool overlaps = echo && previewTiles.Contains(tile.GridPos);
            bool hitsEnemy = tile.OccupiedUnit is EnemyUnit enemy && enemy.IsAlive;
            Tile.HighlightType highlight = echo && !overlaps ? Tile.HighlightType.EchoPath : Tile.HighlightType.Skill;
            if (hitsEnemy)
                highlight = overlaps ? Tile.HighlightType.DoubleHit : Tile.HighlightType.Attack;

            tile.SetHighlight(highlight);
            tile.ShowPath(echo,dir);
            if (tile.OccupiedUnit is ArchmageUnit)
                bossDamage += player.attackDamage * (echo ? 1 : 2);
            if (!overlaps) previewTiles.Add(tile.GridPos);
        }
    }

    private void UpdatePointPreview(Vector2Int target, bool layoutChanged)
    {
        if (!layoutChanged && target == lastPreviewTarget) return;
        ClearSkillPreview();
        lastPreviewTarget = target;
        if (!BoardManager.Instance.IsInBounds(target)) return;

        bool empowered = player is BlackWhitePlayerUnit bw && bw.WhiteEmpowered;
        foreach (var tile in Skill_WhiteMagic.GetPlacementTiles(target, empowered))
        {
            tile.SetHighlight(tile.OccupiedUnit is EnemyUnit ? Tile.HighlightType.Attack : Tile.HighlightType.Skill);
            previewTiles.Add(tile.GridPos);
        }
    }

    private void UpdateTargetPreview(SkillBase skill, Vector2Int target, bool layoutChanged)
    {
        bool teleport = skill is Skill_Teleport;
        var landingHighlight = teleport ? Tile.HighlightType.TeleportLanding : Tile.HighlightType.Move;
        if (layoutChanged)
        {
            ClearSkillPreview();
            if (skill is not Skill_ElementPlace) ShowTargetRange(skill, landingHighlight);
        }
        if (!layoutChanged && target == lastPreviewTarget) return;

        var board = BoardManager.Instance;
        board.GetTile(lastPreviewTarget)?.SetHighlight(targetRangeTiles.Contains(lastPreviewTarget)
            ? landingHighlight : Tile.HighlightType.None);
        lastPreviewTarget = target;

        Tile tile = board.GetTile(target);
        if (teleport) GameUI.Instance?.Preview("");
        if (tile == null) return;

        bool valid = skill.GetTargetError(player, tile) == null;
        if (valid && teleport)
        {
            string info = $"{(char)('A'+target.x)}{board.Height-target.y}";
            if (tile.IsWaveShelter) info += "  ·  파동 차단";
            else if (tile.WaveThreatTurns > 0) info += $"  ·  {tile.WaveThreatTurns}턴 후 파동";
            if (tile.IsDanger && tile.WaveThreatTurns != 1) info += "  ·  공격 위험";
            var floor = FloorObjectManager.Instance?.GetAt(target);
            if (floor != null) info += "  ·  "+floor.InfoTitle;
            GameUI.Instance?.Preview(info);
        }
        if (valid) GameUI.Instance?.particles?.World(board.GridToWorld(target)+Vector3.down*.3f,
            tile.WaveThreatTurns > 0 ? BattlePixelStyle.Warning : StarLayout.Mint,10);
        var selectedHighlight = teleport ? Tile.HighlightType.TeleportTarget : Tile.HighlightType.Selected;
        tile.SetHighlight(valid ? selectedHighlight : Tile.HighlightType.InvalidTarget);
        tile.ApplyHighlightImmediately();
    }

    private void ShowTargetRange(SkillBase skill, Tile.HighlightType highlight)
    {
        var board = BoardManager.Instance;
        for (int x = 0; x < board.Width; x++)
        for (int y = 0; y < board.Height; y++)
        {
            var pos = new Vector2Int(x, y);
            Tile tile = board.GetTile(pos);
            if (tile == null || skill.GetTargetError(player, tile) != null) continue;
            tile.SetHighlight(highlight);
            targetRangeTiles.Add(pos);
        }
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
        Vector2Int targetPos = GetAimGridPos();
        var skill = player.GetSkill(pendingSkillIndex);
        if (skill == null) { CancelSkill(silent: true); return; }
        if (IsAimOverHud() || !BoardManager.Instance.IsInBounds(targetPos)
            || (skill.PreviewType == SkillBase.SkillPreviewType.Directional && targetPos == player.GridPos)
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
        GameUI.Instance?.SetActionAim(GameUI.ActionAim.None);
        if (!silent)
            GameUI.Instance?.ShowNotify("스킬 취소", 0.5f);
    }

    private void ClearSkillPreview()
    {
        // BaseHighlight로 되돌린다 — 공격 예고(IsDanger)와 이동 범위가 함께 복구된다.
        // 예전엔 무조건 None으로 지워서 위험 표시가 영구히 사라졌다.
        GameUI.Instance?.Preview("");
        foreach (var pos in previewTiles)
        {
            var tile = BoardManager.Instance.GetTile(pos);
            tile?.HidePath();
            tile?.SetHighlight(BaseHighlight(pos));
        }
        previewTiles.Clear();

        foreach (var pos in targetRangeTiles)
            BoardManager.Instance.GetTile(pos)?.SetHighlight(BaseHighlight(pos));
        targetRangeTiles.Clear();

        BoardManager.Instance.GetTile(lastPreviewTarget)?.SetHighlight(BaseHighlight(lastPreviewTarget));

        lastPreviewDir    = Vector2Int.zero;
        lastPreviewTarget = NoPreviewTarget;
    }

    // ═══════════════════════════════════════════════════════════════════════
    // 공통 유틸
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// 백마법 모드: 사거리 무제한 — 맵 위의 모든 적 타일을 공격 대상으로 표시.
    /// 빈 칸은 선택할 수 없으므로 칠하지 않는다.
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

    private void BuildAttackPreview(Vector2Int dir, bool immediate = false)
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
                    if (immediate) tile.ApplyHighlightImmediately();
                    attackPreviewTiles.Add(pos);
                }
                break;
            }

            tile.SetHighlight(Tile.HighlightType.Skill);
            if (immediate) tile.ApplyHighlightImmediately();
            attackPreviewTiles.Add(pos);
            steps++;
            pos += dir;
        }
    }

    private void ClearAttackPreview(bool immediate = false)
    {
        foreach (var pos in attackPreviewTiles)
        {
            var tile = BoardManager.Instance.GetTile(pos);
            tile?.SetHighlight(BaseHighlight(pos));
            if (immediate) tile?.ApplyHighlightImmediately();
        }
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
        var board = BoardManager.Instance;
        if ((!gamepadAiming && mouse == null) || board == null || IsAimOverHud())
        {
            ClearTileInspector();
            return;
        }

        Vector2Int pos = GetAimGridPos();
        Tile tile = board.GetTile(pos);
        if (tile == null)
        {
            ClearTileInspector();
            return;
        }

        string title = null;
        string body = null;
        FloorObject floorObject = tile.IsOccupied ? null : FloorObjectManager.Instance?.GetAt(pos);
        FocusFire(floorObject != null && floorObject.IsFireFloor ? floorObject : null);

        if (tile.OccupiedUnit is EnemyUnit enemy)
        {
            title = CombatHitSource.GetEnemyName(enemy);
            body = $"HP {enemy.currentHp}/{enemy.maxHp}  ·  공격 {enemy.attackDamage}  ·  사거리 {enemy.attackRange}\n"
                 + enemy.GetIntentSummary();
        }
        else if (tile.OccupiedUnit is PlayerUnit hoveredPlayer)
        {
            title = StageManager.GetCharacterName(StageManager.Instance?.CurrentStage ?? 1);
            body = $"HP {hoveredPlayer.currentHp}/{hoveredPlayer.maxHp}  ·  남은 행동 {Mathf.Max(0, 2 - hoveredPlayer.ActionsUsed)}";
        }
        else
        {
            if (floorObject != null)
            {
                title = floorObject.InfoTitle;
                body = floorObject.InfoDescription;
                if (inspectedFire != null && playerEffects != null)
                {
                    bool conductive = playerEffects.IsConductive;
                    int damage = playerEffects.PreviewBurnDamage(FloorObject.FireDamage(conductive));
                    if (damage >= player.currentHp) title += " · <color=#FF9978>치명적</color>";
                    body = $"적 턴 시작 시 화상 피해 {damage}" + (conductive ? " (전도)" : "");
                }
                if (tile.IsWaveShelter) body += "\n방패 표시 · 파동을 피하는 칸";
            }
            else if (tile.IsWall)
            {
                title = "장애물";
                body = "이동과 공격을 막습니다.";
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
            }
            else if (tile.WaveThreatTurns > 0)
            {
                title = "인형화 파동 범위";
            }
        }

        if (string.IsNullOrEmpty(title))
        {
            ClearTileInspector();
            return;
        }

        string threat = tile.WaveThreatTurns > 0
            ? $"인형화 파동 · {tile.WaveThreatTurns}턴 후 즉사"
            : tile.IsDanger && !tile.IsWaveShelter ? "다음 적 턴 공격 범위" : null;
        if (threat != null)
            body = string.IsNullOrEmpty(body) ? threat : $"{body}\n{threat}";

        string signature = $"{pos.x}:{pos.y}|{title}|{body}";
        if (signature == lastTileInfoSignature) return;

        // 같은 칸 안에서 마우스를 움직여도 툴팁이 해당 칸을 가리지 않도록 한다.
        var camera = Camera.main;
        if (camera == null) { ClearTileInspector(); return; }
        Vector2 screenPosition = camera.WorldToScreenPoint(board.GridToWorld(pos));

        lastTileInfoSignature = signature;
        GameUI.Instance?.ShowTileInfo(title, body, screenPosition, clearTile: inspectedFire != null);
    }

    private void FocusFire(FloorObject floor)
    {
        if (inspectedFire == floor) return;
        if (inspectedFire != null) inspectedFire.FireFocused = false;
        inspectedFire = floor;
        if (inspectedFire != null) inspectedFire.FireFocused = true;
    }

    private void ClearTileInspector()
    {
        FocusFire(null);
        if (lastTileInfoSignature == null) return;
        lastTileInfoSignature = null;
        GameUI.Instance?.HideTileInfo();
    }

    private static bool IsPointerOverHud() => EventSystem.current?.IsPointerOverGameObject() == true;

    private bool IsAimOverHud() => !gamepadAiming && IsPointerOverHud();

    private Vector2Int GetAimGridPos() => gamepadAiming ? gamepadAimCell : GetMouseGridPos();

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
