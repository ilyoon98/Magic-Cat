using UnityEngine;
using UnityEngine.InputSystem;

internal struct BattleGamepadFrame
{
    public Vector2Int MoveDirection;
    public Vector2Int CursorDirection;
    public int SkillIndex;
    public bool Confirm;
    public bool Cancel;
    public bool EndTurn;
    public bool Pause;

    public bool HasBattleInput => MoveDirection != Vector2Int.zero || CursorDirection != Vector2Int.zero
                                  || SkillIndex != 0 || Confirm || Cancel || EndTurn;
}

/// <summary>이동과 행동은 새 입력만 받고 조준 커서만 누른 상태에서 반복한다.</summary>
internal sealed class BattleGamepadInput
{
    private const float StickPress = 0.55f;
    private const float StickRelease = 0.32f;
    private const float CursorInitialDelay = 0.34f;
    private const float CursorRepeatDelay = 0.11f;

    private Gamepad device;
    private Vector2Int previousDpad;
    private Vector2Int previousLeftStick;
    private Vector2Int previousRightStick;
    private Vector2Int previousCursor;
    private float nextCursorTime;

    public BattleGamepadFrame Read(bool targeting, bool allowBattleInput)
    {
        Gamepad current = Gamepad.current;
        bool changedDevice = current != device;
        device = current;
        var frame = new BattleGamepadFrame();
        if (current == null) return frame;

        Vector2Int dpad = ReadDirection(current.dpad.ReadValue(), 0.1f);
        Vector2Int left = ReadStick(current.leftStick.ReadValue(), changedDevice ? Vector2Int.zero : previousLeftStick);
        Vector2Int right = ReadStick(current.rightStick.ReadValue(), changedDevice ? Vector2Int.zero : previousRightStick);
        Vector2Int cursor = right != Vector2Int.zero ? right : targeting ? dpad : Vector2Int.zero;

        frame.Pause = current.startButton.wasPressedThisFrame;
        if (allowBattleInput)
        {
            frame.Confirm = current.buttonSouth.wasPressedThisFrame;
            frame.Cancel = current.buttonEast.wasPressedThisFrame;
            frame.EndTurn = current.buttonWest.wasPressedThisFrame;
            if (current.rightShoulder.wasPressedThisFrame) frame.SkillIndex = 2;
            else if (current.leftShoulder.wasPressedThisFrame) frame.SkillIndex = 1;

            if (!changedDevice && !targeting)
            {
                if (dpad != Vector2Int.zero && dpad != previousDpad) frame.MoveDirection = dpad;
                else if (left != Vector2Int.zero && left != previousLeftStick) frame.MoveDirection = left;
            }
        }

        if (!allowBattleInput || changedDevice)
            nextCursorTime = float.PositiveInfinity;
        else if (cursor != Vector2Int.zero)
        {
            float now = Time.unscaledTime;
            bool changedDirection = cursor != previousCursor;
            if (changedDirection || now >= nextCursorTime)
            {
                frame.CursorDirection = cursor;
                nextCursorTime = now + (changedDirection ? CursorInitialDelay : CursorRepeatDelay);
            }
        }

        previousDpad = dpad;
        previousLeftStick = left;
        previousRightStick = right;
        previousCursor = cursor;
        return frame;
    }

    private static Vector2Int ReadStick(Vector2 axis, Vector2Int previous)
    {
        float threshold = previous == Vector2Int.zero ? StickPress : StickRelease;
        Vector2 previousAxis = previous;
        if (Vector2.Dot(axis, previousAxis) >= threshold
            && Vector2.Dot(axis, previousAxis) + 0.12f >= Mathf.Max(Mathf.Abs(axis.x), Mathf.Abs(axis.y)))
            return previous;
        return ReadDirection(axis, threshold);
    }

    private static Vector2Int ReadDirection(Vector2 axis, float threshold)
    {
        float horizontal = Mathf.Abs(axis.x);
        float vertical = Mathf.Abs(axis.y);
        if (Mathf.Max(horizontal, vertical) < threshold) return Vector2Int.zero;
        if (horizontal > vertical) return axis.x > 0f ? Vector2Int.right : Vector2Int.left;
        return axis.y > 0f ? Vector2Int.up : Vector2Int.down;
    }
}
