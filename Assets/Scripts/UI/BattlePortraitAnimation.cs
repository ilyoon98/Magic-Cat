using System;
using UnityEngine;

/// <summary>Loads a stage's battle portrait atlas and samples its authored frame timings.</summary>
internal sealed class BattlePortraitAnimation : IDisposable
{
    private readonly Sequence[] sequences = new Sequence[4];

    internal static BattlePortraitAnimation Load(int stage)
    {
        string resourcePath = $"Portraits/Stage{stage}/Stage{stage}_HP_Idle_Atlas";
        Texture2D texture = Resources.Load<Texture2D>(resourcePath);
        TextAsset manifest = Resources.Load<TextAsset>(resourcePath + "_Timing");
        if (texture == null || manifest == null) return null;

        AtlasData data = JsonUtility.FromJson<AtlasData>(manifest.text);
        if (data?.animations == null || data.animations.Length != 4) return null;

        var idle = new BattlePortraitAnimation();
        foreach (AnimationData animation in data.animations)
        {
            if (animation.hp < 0 || animation.hp >= idle.sequences.Length ||
                idle.sequences[animation.hp] != null || animation.frames == null || animation.frames.Length == 0)
            {
                idle.Dispose();
                return null;
            }

            var sequence = new Sequence(animation.frames.Length);
            idle.sequences[animation.hp] = sequence;
            int elapsedMs = 0;
            for (int i = 0; i < animation.frames.Length; i++)
            {
                FrameData frame = animation.frames[i];
                if (frame.x < 0 || frame.y < 0 || frame.width <= 0 || frame.height <= 0 ||
                    frame.x + frame.width > texture.width || frame.y + frame.height > texture.height ||
                    frame.durationMs <= 0)
                {
                    idle.Dispose();
                    return null;
                }

                // The manifest uses top-left coordinates. Unity sprite rects use bottom-left.
                var rect = new Rect(frame.x, texture.height - frame.y - frame.height, frame.width, frame.height);
                Sprite sprite = Sprite.Create(texture, rect, data.pivotNormalized, frame.height, 0, SpriteMeshType.FullRect);
                sprite.name = frame.name;
                sequence.Frames[i] = sprite;
                elapsedMs += frame.durationMs;
                sequence.EndTimesMs[i] = elapsedMs;
            }
        }
        return idle;
    }

    internal float GetDurationSeconds(int hp) => sequences[hp].EndTimesMs[^1] / 1000f;

    internal Sprite Sample(int hp, float elapsedSeconds)
    {
        Sequence sequence = sequences[hp];
        float timeMs = Mathf.Max(0f, elapsedSeconds) * 1000f;
        // The defeat pose holds on its last frame until the result screen opens.
        if (hp != 0) timeMs %= sequence.EndTimesMs[^1];

        int index = 0;
        while (index < sequence.Frames.Length - 1 && timeMs >= sequence.EndTimesMs[index])
            index++;

        return sequence.Frames[index];
    }

    public void Dispose()
    {
        foreach (Sequence sequence in sequences)
        {
            if (sequence == null) continue;
            foreach (Sprite sprite in sequence.Frames)
                if (sprite != null) UnityEngine.Object.Destroy(sprite);
        }
    }

    private sealed class Sequence
    {
        public readonly Sprite[] Frames;
        public readonly int[] EndTimesMs;

        public Sequence(int count)
        {
            Frames = new Sprite[count];
            EndTimesMs = new int[count];
        }
    }

    [Serializable]
    private sealed class AtlasData
    {
        public Vector2 pivotNormalized = default;
        public AnimationData[] animations = null;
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
