using UnityEngine;

/// <summary>
/// 치트 상태 관리 싱글톤
/// </summary>
public class CheatManager : MonoBehaviour
{
    public static CheatManager Instance { get; private set; }

    public bool Invincible         { get; private set; }
    public bool ZeroCooldown       { get; private set; }
    public bool TeleportMode       { get; private set; }
    /// <summary>
    /// false(기본) = 패배·체력·캐릭터 이미지를 블러 처리로 가림.
    /// true = 이미지 원본 노출 (사무실 외 환경에서 확인 용)
    /// </summary>
    public bool ShowSensitiveImages { get; private set; } = false;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    public bool ToggleInvincible()      { Invincible         = !Invincible;         return Invincible; }
    public bool ToggleZeroCooldown()    { ZeroCooldown       = !ZeroCooldown;       return ZeroCooldown; }
    public bool ToggleTeleportMode()    { TeleportMode       = !TeleportMode;       return TeleportMode; }
    public bool ToggleShowImages()      { ShowSensitiveImages = !ShowSensitiveImages; return ShowSensitiveImages; }

    /// <summary>
    /// 반복 플레이 QA에서 현재 맵의 전멸·전환 경로를 실제 사망 콜백으로 검증한다.
    /// F1 개발 패널에서만 노출된다.
    /// </summary>
    public void DefeatAllEnemies()
    {
        if (EnemyManager.Instance == null) return;

        foreach (var enemy in EnemyManager.Instance.GetActiveEnemies())
            if (enemy != null && enemy.IsAlive)
                enemy.DefeatInstantly();
    }

    /// <summary>순간이동 완료 후 PlayerInputController에서 호출</summary>
    public void DisableTeleportMode() { TeleportMode = false; }
}
