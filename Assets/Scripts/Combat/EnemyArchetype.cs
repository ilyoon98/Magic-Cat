using System;
using System.Collections.Generic;
using UnityEngine;

public enum EnemyAttackVisual
{
    Generic, GoblinSlash, OrcCleave, BriarLash, SlimeLunge, SmallSlimePounce, EyeballRay,
    ShadowClaw, MartenArc, StarMothPrism, OwlPulse, DoppelgangerBeam, GolemQuake,
    CentaurusCharge, ArchmageRitual
}

internal interface IEnemyPresentationEffects
{
    void PlayEnemyAttackVisual(EnemyAttackVisual visual, Vector3 from, Vector3 to);
    void PlayEnemyMoveVisual(EnemyAttackVisual visual, Vector3 from, Vector3 to);
    void PlayEnemySpawnVisual(EnemyAttackVisual visual, Vector3 position);
}

internal readonly struct AttackMotion
{
    internal readonly float Width, Height, Tilt, Duration, Windup;

    internal AttackMotion(float width, float height, float tilt, float duration, float windup)
    {
        Width = width;
        Height = height;
        Tilt = tilt;
        Duration = duration;
        Windup = windup;
    }
}

internal sealed class UnitMotionProfile
{
    internal static UnitMotionProfile Default { get; } = new();
    internal readonly (float Time, float Arc, bool EffectOnLanding) Move;
    internal readonly (float Scale, float Time, float Lift, float Tilt, float Wobble) Spawn;
    private readonly AttackMotion attack;

    internal UnitMotionProfile(AttackMotion attack = default,
        (float Time, float Arc, bool EffectOnLanding)? move = null,
        (float Scale, float Time, float Lift, float Tilt, float Wobble)? spawn = null)
    {
        this.attack = attack;
        Move = move ?? (0.15f, 0.075f, false);
        Spawn = spawn ?? (0.56f, 0.26f, 0f, 0f, 0f);
    }

    internal AttackMotion GetAttack(bool heavy) => attack.Duration > 0f ? attack : heavy
        ? new AttackMotion(0.16f, -0.12f, 7f, 0.24f, 0.16f)
        : new AttackMotion(0.10f, -0.07f, 4f, 0.18f, 0.12f);
}

/// <summary>몬스터가 생성될 때 AI 유형과 전투 표현을 한 번 연결한다.</summary>
internal sealed class EnemyArchetype
{
    internal const string SlimeSplashFrames = "Effects/Slime_PixelSplash";
    private static readonly EnemyArchetype Default = new(Use<EnemyUnit>, EnemyAttackVisual.Generic,
        UnitMotionProfile.Default, new Color(1f, 0.58f, 0.33f));

    private static readonly Dictionary<int, EnemyArchetype> ByIndex = new()
    {
        [1] = Make<GoblinUnit>(EnemyAttackVisual.GoblinSlash, new Color(1f, 0.61f, 0.22f),
            new AttackMotion(0.18f, -0.14f, 20f, 0.19f, 0.18f),
            move: (0.12f, 0.13f, false), spawn: (0.42f, 0.24f, 0.18f, -8f, 0f),
            sprites: ("Units/Stage1/Goblin_Stage1_Slash", "Units/Stage1/Goblin_Stage1_Reactions", "Effects/Goblin_PixelHit"),
            artworkFacesLeft: true),
        [2] = Make<EnemyUnit>(EnemyAttackVisual.OrcCleave, new Color(1f, 0.40f, 0.21f),
            new AttackMotion(0.25f, -0.13f, 32f, 0.29f, 0.28f),
            sprites: ("Units/Stage1/Orc_Stage1_Cleave", "Units/Stage1/Orc_Stage1_Reactions", "Effects/Orc_PixelHit"),
            artworkFacesLeft: true),
        [3] = Make<CentaurusUnit>(EnemyAttackVisual.CentaurusCharge, new Color(1f, 0.70f, 0.21f),
            new AttackMotion(0.28f, -0.10f, 14f, 0.26f, 0.22f),
            spawn: (0.50f, 0.34f, 0.18f, -6f, 0f),
            sprites: (null, "Units/Stage1/Centaurus_Stage1_Reactions", "Effects/Centaurus_PixelHit"),
            artworkFacesLeft: true),
        [4] = Make<SlimeUnit>(EnemyAttackVisual.SlimeLunge, new Color(0.71f, 0.41f, 0.93f),
            new AttackMotion(0.35f, -0.26f, 5f, 0.24f, 0.26f),
            sprites: ("Units/Stage2/Slime_Stage2_Lunge", "Units/Stage2/Slime_Stage2_Hurt", SlimeSplashFrames),
            artworkFacesLeft: true,
            defeat: ("Units/Stage2/Slime_Stage2_Split", 13)),
        [5] = Make<SmallSlimeUnit>(EnemyAttackVisual.SmallSlimePounce, new Color(0.80f, 0.58f, 0.97f),
            new AttackMotion(-0.16f, 0.36f, 8f, 0.18f, 0.24f),
            spawn: (0.38f, 0.26f, 0.23f, -7f, 0.20f),
            sprites: ("Units/Stage2/SmallSlime_Stage2_Pounce", "Units/Stage2/SmallSlime_Stage2_Hurt", SlimeSplashFrames),
            artworkFacesLeft: true,
            defeat: ("Units/Stage2/SmallSlime_Stage2_Pop", 10)),
        [6] = Make<GolemUnit>(EnemyAttackVisual.GolemQuake, new Color(1f, 0.66f, 0.28f),
            new AttackMotion(0.32f, -0.31f, 9f, 0.32f, 0.34f),
            move: (0.22f, 0.025f, true), spawn: (1.18f, 0.38f, 0.30f, 0f, 0f),
            sprites: ("Units/Stage2/Golem_Stage2_Slam", "Units/Stage2/Golem_Stage2_Hurt", null),
            artworkFacesLeft: true,
            defeat: ("Units/Stage2/Golem_Stage2_Crumble", 18)),
        [7] = Make<EyeballUnit>(EnemyAttackVisual.EyeballRay, new Color(1f, 0.74f, 0.32f),
            new AttackMotion(-0.15f, 0.21f, 3f, 0.24f, 0.25f),
            sprites: ("Effects/EclipseEyeCast", "Effects/EclipseEyeHurt", null),
            artworkFacesLeft: true,
            defeat: ("Effects/EclipseEyeVanish", 12)),
        [8] = Make<ShadowHandUnit>(EnemyAttackVisual.ShadowClaw, new Color(0.80f, 0.40f, 1f),
            new AttackMotion(-0.15f, 0.28f, 24f, 0.24f, 0.27f),
            move: (0.10f, 0.01f, false), spawn: (0.68f, 0.30f, -0.22f, 0f, 0f),
            sprites: ("Effects/EclipseClawCast", "Effects/EclipseClawHurt", null),
            artworkFacesLeft: true,
            defeat: ("Effects/EclipseClawVanish", 12)),
        [9] = Make<StarMothUnit>(EnemyAttackVisual.StarMothPrism, new Color(0.54f, 1f, 0.91f),
            new AttackMotion(0.34f, 0.06f, 7f, 0.25f, 0.17f),
            move: (0.11f, 0.17f, false), spawn: (0.72f, 0.34f, 0.34f, 10f, 0f),
            artworkFacesLeft: true, poseSet: "Effects/StarlightMoth"),
        [10] = Make<DoppelgangerUnit>(EnemyAttackVisual.DoppelgangerBeam, new Color(0.71f, 0.44f, 1f),
            new AttackMotion(-0.12f, 0.24f, 18f, 0.29f, 0.24f),
            spawn: (0.34f, 0.36f, -0.08f, 0f, 0.24f),
            artworkFacesLeft: true, poseSet: "Effects/StarlightMirror"),
        [11] = Make<ArchmageUnit>(EnemyAttackVisual.ArchmageRitual, new Color(0.82f, 0.49f, 1f),
            new AttackMotion(0.17f, 0.24f, 14f, 0.40f, 0.32f),
            spawn: (0.62f, 0.48f, 0.12f, 14f, 0f)),
        [12] = Make<EnemyUnit>(EnemyAttackVisual.MartenArc, new Color(0.90f, 0.63f, 1f),
            new AttackMotion(0.22f, -0.06f, 25f, 0.21f, 0.17f),
            sprites: ("Effects/EclipseMartenCast", "Effects/EclipseMartenHurt", null),
            artworkFacesLeft: true,
            defeat: ("Effects/EclipseMartenVanish", 12)),
        [13] = Make<EnemyUnit>(EnemyAttackVisual.BriarLash, new Color(0.68f, 0.92f, 0.36f),
            new AttackMotion(-0.14f, 0.23f, 25f, 0.25f, 0.29f),
            sprites: ("Units/Stage1/BriarHound_Stage1_Lash", "Units/Stage1/BriarHound_Stage1_Reactions", "Effects/BriarHound_PixelHit"),
            artworkFacesLeft: true,
            defeat: ("Units/Stage1/BriarHound_Stage1_LeafDissolve", 16)),
        [14] = Make<EnemyUnit>(EnemyAttackVisual.OwlPulse, new Color(0.53f, 0.87f, 1f),
            new AttackMotion(0.30f, 0.12f, 5f, 0.29f, 0.20f),
            artworkFacesLeft: true, poseSet: "Effects/StarlightOwl"),
    };

    internal readonly Func<GameObject, EnemyUnit> Create;
    internal readonly EnemyAttackVisual Visual;
    internal readonly UnitMotionProfile Motion;
    internal readonly Color Accent;
    internal readonly (string Attack, string Reaction, string Impact) Sprites;
    internal readonly bool ArtworkFacesLeft;
    internal readonly string PoseSet;
    internal readonly (string Path, int Frames) Defeat;

    private EnemyArchetype(Func<GameObject, EnemyUnit> create, EnemyAttackVisual visual,
        UnitMotionProfile motion, Color accent, (string Attack, string Reaction, string Impact) sprites = default,
        bool artworkFacesLeft = false, (string Path, int Frames) defeat = default, string poseSet = null)
    {
        Create = create;
        Visual = visual;
        Motion = motion;
        Accent = accent;
        PoseSet = poseSet;
        Sprites = poseSet == null ? sprites : (poseSet + "Cast", poseSet + "Hurt", sprites.Impact);
        ArtworkFacesLeft = artworkFacesLeft;
        Defeat = poseSet == null ? defeat : (poseSet + "Vanish", 16);
    }

    internal static EnemyArchetype Find(int index) => ByIndex.TryGetValue(index, out var archetype) ? archetype : Default;

    private static EnemyUnit Use<T>(GameObject owner) where T : EnemyUnit =>
        owner.TryGetComponent<T>(out var existing) ? existing : owner.AddComponent<T>();

    private static EnemyArchetype Make<T>(EnemyAttackVisual visual, Color accent, AttackMotion attack,
        (float Time, float Arc, bool EffectOnLanding)? move = null,
        (float Scale, float Time, float Lift, float Tilt, float Wobble)? spawn = null,
        (string Attack, string Reaction, string Impact) sprites = default, bool artworkFacesLeft = false,
        (string Path, int Frames) defeat = default, string poseSet = null) where T : EnemyUnit =>
        new(Use<T>, visual, new UnitMotionProfile(attack, move, spawn), accent, sprites, artworkFacesLeft, defeat, poseSet);
}
