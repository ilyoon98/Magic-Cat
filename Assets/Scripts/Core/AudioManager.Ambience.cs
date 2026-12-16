using UnityEngine;

public partial class AudioManager
{
    private AudioSource ambience;
    private int ambienceStage;
    private float ambienceFade;
    private bool endingAmbience;

    // One quiet loop outside the combat voice pool. Replaying a map never adds a source.
    internal void StartBattleAmbience(int stage)
    {
        if (stage < 1 || stage > 3) return;
        endingAmbience = false;
        if (ambienceStage == stage && ambience != null && ambience.clip != null) return;
        if (ambience == null)
        {
            ambience = CreateMusicSource("Battle Ambience");
            ambience.priority = 192;
        }

        string key = $"Ambience_Stage{stage}";
        if (!generatedSfx.TryGetValue(key, out var clip))
        {
            clip = CreateStageAmbience(key, stage);
            generatedSfx.Add(key, clip);
        }

        ambience.Stop();
        ambienceStage = stage;
        ambience.clip = clip;
        ambienceFade = 0;
        ambience.volume = 0;
        ambience.Play();
    }

    internal void EndBattleAmbience(bool immediate)
    {
        if (ambienceStage == 0) return;
        endingAmbience = true;
        if (!immediate) return;
        ambience.Stop();
        ambience.clip = null;
        ambienceStage = 0;
        ambienceFade = 0;
        ambience.volume = 0;
    }

    private void UpdateAmbience()
    {
        if (ambienceStage == 0) return;
        ambienceFade = Mathf.MoveTowards(ambienceFade, endingAmbience ? 0 : 1,
            Time.unscaledDeltaTime * (endingAmbience ? 5f : 1.8f));
        if (endingAmbience && ambienceFade <= 0) EndBattleAmbience(true);
        else ApplyAmbienceGain();
    }

    private void ApplyAmbienceGain()
    {
        if (ambienceStage != 0)
            ambience.volume = sfxVolume * ambienceFade * duckGain * (warningSiren != null ? .45f : 1f);
    }

    // Filtered air, stream, embers and observatory escapement. The deterministic
    // generator shares neither a random stream nor a clock with board simulation.
    private static AudioClip CreateStageAmbience(string name, int stage)
    {
        const int seconds = 12;
        var samples = new float[MusicSampleRate * seconds];
        float low = 0, mid = 0, air = 0, gust = .7f, ember = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            float white = HashNoise(i, stage * 7919);
            low += .024f * (white - low);
            mid += .13f * (white - mid);
            air += .5f * (white - air);
            if (i % 512 == 0) gust += .085f * (.75f + .54f * HashNoise(i, 83) - gust);
            float bed = low * .088f;
            if (stage == 1)
                bed += (mid - low) * .064f + (air - mid) * .011f;
            else if (stage == 2)
            {
                if (white > .99945f) ember = .09f + .045f * HashNoise(i, 789);
                bed += low * .065f + (air - low) * (.006f + ember);
                ember *= .993f;
            }
            else bed *= .67f;
            samples[i] = bed * gust;
        }

        if (stage == 1)
        {
            AddMusicNote(samples, 1.9f, .12f, 86, .028f, MusicVoice.Keys);
            AddMusicNote(samples, 2.06f, .17f, 93, .022f, MusicVoice.Keys);
            AddMusicNote(samples, 8.34f, .21f, 81, .027f, MusicVoice.Keys);
        }
        else if (stage == 3)
        {
            for (int beat = 0; beat < 16; beat++)
                AddMusicNote(samples, .25f + beat * .75f, .065f, beat % 2 == 0 ? 70 : 63,
                    beat % 2 == 0 ? .042f : .027f, MusicVoice.Pluck);
            AddMusicNote(samples, 2.5f, 1.55f, 79, .019f, MusicVoice.Bell);
            AddMusicNote(samples, 7.75f, 1.85f, 86, .017f, MusicVoice.Bell);
        }

        // Crossfade to silence at the seam to avoid a click when the filter resets.
        const int edge = MusicSampleRate / 20;
        for (int i = 0; i < edge; i++)
        {
            float mix = (float)i / edge;
            samples[i] *= mix;
            samples[samples.Length - 1 - i] *= mix;
        }
        return CreateMusicClip(name, samples);
    }
}
