using System;
using UnityEngine;

/// <summary>Loads the HP and hit frames from a stage's battle portrait atlas.</summary>
internal sealed class BattlePortraitAnimation : IDisposable
{
    private readonly Sequence[] sequences = new Sequence[4];
    private Sequence hitSequence;

    internal float HitDurationSeconds => (hitSequence?.DurationMs ?? 0) / 1000f;
    internal (Vector2 FrameSize, Rect Content, float StandingHeight) Framing { get; private set; }

    internal static BattlePortraitAnimation Load(int stage)
    {
        string resourcePath = $"Portraits/Stage{stage}/Stage{stage}_HP_Idle_Atlas";
        Texture2D texture = Resources.Load<Texture2D>(resourcePath);
        TextAsset manifest = Resources.Load<TextAsset>(resourcePath + "_Timing");
        if (texture == null || manifest == null) return null;

        AtlasData data = JsonUtility.FromJson<AtlasData>(manifest.text);
        if (data?.animations == null || data.animations.Length != 4) return null;

        var portrait = new BattlePortraitAnimation();
        foreach (AnimationData animation in data.animations)
        {
            if (animation == null || animation.hp < 0 || animation.hp >= portrait.sequences.Length ||
                portrait.sequences[animation.hp] != null)
            {
                portrait.Dispose();
                return null;
            }

            Sequence sequence = LoadSequence(texture, data.pivotNormalized, animation.frames);
            if (sequence == null)
            {
                portrait.Dispose();
                return null;
            }
            portrait.sequences[animation.hp] = sequence;
        }

        portrait.hitSequence = LoadSequence(texture, data.pivotNormalized, data.hit);
        var framing = data.framing;
        Vector2 frameSize = portrait.sequences[3].Frames[0].rect.size;
        if (framing != null && framing.standingHeight > 0 && framing.standingHeight <= framing.height
            && framing.x >= 0 && framing.x + framing.width <= frameSize.x && framing.width > 0
            && framing.y >= 0 && framing.y + framing.height <= frameSize.y)
        {
            portrait.Framing = (frameSize, new Rect(framing.x, framing.y, framing.width, framing.height), framing.standingHeight);
        }
        return portrait;
    }

    private static Sequence LoadSequence(Texture2D texture, Vector2 pivot, FrameData[] frames)
    {
        if (frames == null || frames.Length == 0) return null;

        var sequence = new Sequence(frames.Length);
        int elapsedMs = 0;
        for (int i = 0; i < frames.Length; i++)
        {
            FrameData frame = frames[i];
            if (frame == null || frame.x < 0 || frame.y < 0 || frame.width <= 0 || frame.height <= 0 ||
                frame.width > texture.width - frame.x || frame.height > texture.height - frame.y ||
                frame.durationMs <= 0 || frame.durationMs > int.MaxValue - elapsedMs)
            {
                sequence.Dispose();
                return null;
            }

            // The manifest uses top-left coordinates. Unity sprite rects use bottom-left.
            var rect = new Rect(frame.x, texture.height - frame.y - frame.height, frame.width, frame.height);
            Sprite sprite = Sprite.Create(texture, rect, pivot, frame.height, 0, SpriteMeshType.FullRect);
            sprite.name = frame.name;
            sequence.Frames[i] = sprite;
            elapsedMs += frame.durationMs;
            sequence.EndTimesMs[i] = elapsedMs;
        }
        return sequence;
    }

    internal float GetDurationSeconds(int hp) => sequences[hp].DurationMs / 1000f;

    internal Sprite SampleHit(float elapsedSeconds) => hitSequence?.Sample(Mathf.Max(0f, elapsedSeconds) * 1000f);

    internal Sprite Sample(int hp, float elapsedSeconds)
    {
        Sequence sequence = sequences[hp];
        float timeMs = Mathf.Max(0f, elapsedSeconds) * 1000f;
        // The defeat pose holds on its last frame until the result screen opens.
        if (hp != 0) timeMs %= sequence.DurationMs;
        return sequence.Sample(timeMs);
    }

    public void Dispose()
    {
        foreach (Sequence sequence in sequences)
            sequence?.Dispose();
        hitSequence?.Dispose();
    }

    private sealed class Sequence : IDisposable
    {
        public readonly Sprite[] Frames;
        public readonly int[] EndTimesMs;
        public int DurationMs => EndTimesMs[^1];

        public Sequence(int count)
        {
            Frames = new Sprite[count];
            EndTimesMs = new int[count];
        }

        public Sprite Sample(float timeMs)
        {
            int index = 0;
            while (index < Frames.Length - 1 && timeMs >= EndTimesMs[index])
                index++;
            return Frames[index];
        }

        public void Dispose()
        {
            foreach (Sprite sprite in Frames)
                if (sprite != null) UnityEngine.Object.Destroy(sprite);
        }
    }

    [Serializable]
    private sealed class AtlasData
    {
        public Vector2 pivotNormalized = default;
        public FramingData framing = null;
        public AnimationData[] animations = null;
        public FrameData[] hit = null;
    }

    [Serializable]
    private sealed class FramingData
    {
        public int x = 0, y = 0, width = 0, height = 0, standingHeight = 0;
    }

    [Serializable]
    private sealed class AnimationData
    {
        public int hp = 0;
        public FrameData[] frames = null;
    }

    [Serializable]
    private sealed class FrameData
    {
        public string name = null;
        public int x = 0;
        public int y = 0;
        public int width = 0;
        public int height = 0;
        public int durationMs = 0;
    }
}
