using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// BGM / SFX 통합 관리
///
/// BGM : Resources/Audio/BGM/{name}.mp3  (루프)
/// SFX : Resources/Audio/SFX/{name}.mp3  (원샷)
///
/// 볼륨은 PlayerPrefs에 저장
/// PlayBGM("BGM_Title") / PlaySFX("SFX_Attack") 식으로 호출
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    private AudioSource bgmSource;
    private AudioSource sfxSource;
    private Coroutine bgmTransitionRoutine;
    private float bgmVolume = 0.8f;
    private readonly Dictionary<string, AudioClip> generatedSfx = new Dictionary<string, AudioClip>();
    private readonly Dictionary<string, AudioClip> generatedBgm = new Dictionary<string, AudioClip>();

    private const string BGM_VOL_KEY = "BGMVolume";
    private const string SFX_VOL_KEY = "SFXVolume";

    public float BGMVolume => bgmVolume;
    public float SFXVolume => sfxSource != null ? sfxSource.volume : 1.0f;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        bgmSource = gameObject.AddComponent<AudioSource>();
        bgmSource.loop        = true;
        bgmSource.playOnAwake = false;
        bgmVolume             = PlayerPrefs.GetFloat(BGM_VOL_KEY, 0.8f);
        bgmSource.volume      = bgmVolume;

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.loop        = false;
        sfxSource.playOnAwake = false;
        sfxSource.volume      = PlayerPrefs.GetFloat(SFX_VOL_KEY, 1.0f);
    }

    // ── 볼륨 ────────────────────────────────────────────────────────────
    public void SetBGMVolume(float v)
    {
        bgmVolume = Mathf.Clamp01(v);
        if (bgmSource != null) bgmSource.volume = bgmVolume;
        PlayerPrefs.SetFloat(BGM_VOL_KEY, bgmVolume);
        PlayerPrefs.Save();
    }

    public void SetSFXVolume(float v)
    {
        if (sfxSource == null) return;
        sfxSource.volume = Mathf.Clamp01(v);
        PlayerPrefs.SetFloat(SFX_VOL_KEY, sfxSource.volume);
        PlayerPrefs.Save();
    }

    // ── BGM ─────────────────────────────────────────────────────────────
    /// <summary>Resources/Audio/BGM/{name} 재생 (이미 같은 클립이 재생 중이면 유지)</summary>
    public void PlayBGM(string name)
    {
        var clip = LoadBGMClip(name);
        if (clip == null) return;
        if (bgmTransitionRoutine != null)
        {
            StopCoroutine(bgmTransitionRoutine);
            bgmTransitionRoutine = null;
        }
        if (bgmSource.clip == clip && bgmSource.isPlaying)
        {
            bgmSource.volume = bgmVolume;
            return;
        }
        bgmSource.clip = clip;
        bgmSource.volume = bgmVolume;
        bgmSource.Play();
    }

    /// <summary>현재 곡을 짧게 내린 뒤 새 곡을 올려 화면 전환의 끊김을 줄인다.</summary>
    public void CrossfadeBGM(string name, float duration = 0.8f)
    {
        var clip = LoadBGMClip(name);
        if (clip == null || bgmSource == null) return;
        if (bgmSource.clip == clip && bgmSource.isPlaying) return;

        if (bgmTransitionRoutine != null) StopCoroutine(bgmTransitionRoutine);
        bgmTransitionRoutine = StartCoroutine(CrossfadeBGMCoroutine(clip, duration));
    }

    private AudioClip LoadBGMClip(string name)
    {
        var clip = Resources.Load<AudioClip>($"Audio/BGM/{name}");
        return clip != null ? clip : GetGeneratedBGM(name);
    }

    private System.Collections.IEnumerator CrossfadeBGMCoroutine(AudioClip nextClip, float duration)
    {
        float half = Mathf.Max(0.05f, duration * 0.5f);
        float startVolume = bgmSource.isPlaying ? bgmSource.volume : 0f;
        float elapsed = 0f;

        while (elapsed < half)
        {
            elapsed += Time.unscaledDeltaTime;
            bgmSource.volume = Mathf.Lerp(startVolume, 0f, Mathf.Clamp01(elapsed / half));
            yield return null;
        }

        bgmSource.Stop();
        bgmSource.clip = nextClip;
        bgmSource.volume = 0f;
        bgmSource.Play();

        elapsed = 0f;
        while (elapsed < half)
        {
            elapsed += Time.unscaledDeltaTime;
            bgmSource.volume = Mathf.Lerp(0f, bgmVolume, Mathf.Clamp01(elapsed / half));
            yield return null;
        }

        bgmSource.volume = bgmVolume;
        bgmTransitionRoutine = null;
    }

    public void StopBGM()
    {
        if (bgmTransitionRoutine != null)
        {
            StopCoroutine(bgmTransitionRoutine);
            bgmTransitionRoutine = null;
        }
        bgmSource?.Stop();
    }

    public void FadeBGM(float targetVolume, float duration)
    {
        if (bgmTransitionRoutine != null) StopCoroutine(bgmTransitionRoutine);
        bgmTransitionRoutine = StartCoroutine(FadeBGMCoroutine(targetVolume, duration));
    }

    private System.Collections.IEnumerator FadeBGMCoroutine(float target, float dur)
    {
        float start = bgmSource.volume;
        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime;
            bgmSource.volume = Mathf.Lerp(start, target, t / dur);
            yield return null;
        }
        bgmSource.volume = target;
        if (target <= 0f) bgmSource.Stop();
        bgmTransitionRoutine = null;
    }

    // ── SFX ─────────────────────────────────────────────────────────────
    /// <summary>Resources/Audio/SFX/{name} 원샷 재생</summary>
    public void PlaySFX(string name)
    {
        var clip = Resources.Load<AudioClip>($"Audio/SFX/{name}");
        if (clip == null)
            clip = GetGeneratedSFX(name);
        if (clip == null || sfxSource == null) return;

        // AudioSource.volume이 이미 전체 SFX 볼륨을 담당하므로 volumeScale은 1로 둔다.
        sfxSource.PlayOneShot(clip, 1f);
    }

    /// <summary>
    /// 실제 음원이 아직 없을 때만 사용하는 짧은 합성 효과음.
    /// Resources에 같은 이름의 AudioClip을 추가하면 자동으로 원본 음원이 우선된다.
    /// </summary>
    private AudioClip GetGeneratedSFX(string name)
    {
        if (generatedSfx.TryGetValue(name, out AudioClip cached)) return cached;

        float duration;
        float startFrequency;
        float endFrequency;
        float noise;
        float gain;

        switch (name)
        {
            case "SFX_UI_Click":
                duration = 0.065f; startFrequency = 720f; endFrequency = 480f; noise = 0.02f; gain = 0.24f; break;
            case "SFX_Turn_Player":
                duration = 0.20f; startFrequency = 420f; endFrequency = 720f; noise = 0.01f; gain = 0.22f; break;
            case "SFX_Turn_Enemy":
                duration = 0.22f; startFrequency = 250f; endFrequency = 145f; noise = 0.06f; gain = 0.26f; break;
            case "SFX_Enemy_Warning":
                duration = 0.24f; startFrequency = 780f; endFrequency = 410f; noise = 0.035f; gain = 0.22f; break;
            case "SFX_Move":
                duration = 0.075f; startFrequency = 260f; endFrequency = 170f; noise = 0.12f; gain = 0.18f; break;
            case "SFX_Attack":
                duration = 0.11f; startFrequency = 210f; endFrequency = 72f; noise = 0.34f; gain = 0.30f; break;
            case "SFX_Hit":
                duration = 0.13f; startFrequency = 125f; endFrequency = 48f; noise = 0.48f; gain = 0.32f; break;
            case "SFX_Critical":
                duration = 0.19f; startFrequency = 360f; endFrequency = 58f; noise = 0.42f; gain = 0.34f; break;
            case "SFX_HeavyAttack":
                duration = 0.17f; startFrequency = 185f; endFrequency = 46f; noise = 0.38f; gain = 0.33f; break;
            case "SFX_Heal":
                duration = 0.30f; startFrequency = 520f; endFrequency = 980f; noise = 0.01f; gain = 0.20f; break;
            case "SFX_Skill_Q":
                duration = 0.27f; startFrequency = 340f; endFrequency = 920f; noise = 0.035f; gain = 0.25f; break;
            case "SFX_Skill_E":
                duration = 0.28f; startFrequency = 290f; endFrequency = 650f; noise = 0.055f; gain = 0.25f; break;
            case "SFX_Death":
                duration = 0.32f; startFrequency = 170f; endFrequency = 42f; noise = 0.30f; gain = 0.30f; break;
            case "SFX_StageIntro_1":
                duration = 0.55f; startFrequency = 260f; endFrequency = 1040f; noise = 0.04f; gain = 0.25f; break;
            case "SFX_StageIntro_2":
                duration = 0.62f; startFrequency = 180f; endFrequency = 460f; noise = 0.12f; gain = 0.28f; break;
            case "SFX_StageIntro_3":
                duration = 0.72f; startFrequency = 330f; endFrequency = 1320f; noise = 0.02f; gain = 0.24f; break;
            case "SFX_MapTransition":
                duration = 0.38f; startFrequency = 410f; endFrequency = 720f; noise = 0.025f; gain = 0.20f; break;
            case "SFX_BossWarning":
                duration = 0.82f; startFrequency = 150f; endFrequency = 52f; noise = 0.20f; gain = 0.30f; break;
            case "SFX_Archmage_WaveStart":
                duration = 0.72f; startFrequency = 185f; endFrequency = 760f; noise = 0.025f; gain = 0.27f; break;
            case "SFX_Archmage_WaveImminent":
                duration = 0.58f; startFrequency = 520f; endFrequency = 118f; noise = 0.10f; gain = 0.31f; break;
            case "SFX_Archmage_WaveCancel":
                duration = 0.48f; startFrequency = 940f; endFrequency = 260f; noise = 0.18f; gain = 0.28f; break;
            case "SFX_Archmage_WaveUnleash":
                duration = 1.05f; startFrequency = 92f; endFrequency = 31f; noise = 0.25f; gain = 0.34f; break;
            case "SFX_Archmage_Stagger":
                duration = 0.40f; startFrequency = 680f; endFrequency = 210f; noise = 0.08f; gain = 0.25f; break;
            case "SFX_Doppelganger_Transform":
                duration = 0.54f; startFrequency = 280f; endFrequency = 860f; noise = 0.09f; gain = 0.27f; break;
            case "SFX_Player_DollTransform":
                duration = 0.58f; startFrequency = 760f; endFrequency = 145f; noise = 0.14f; gain = 0.29f; break;
            case "SFX_Player_TrapBind":
                duration = 0.52f; startFrequency = 390f; endFrequency = 980f; noise = 0.08f; gain = 0.27f; break;
            case "SFX_Player_Hypnosis":
                duration = 0.68f; startFrequency = 520f; endFrequency = 610f; noise = 0.035f; gain = 0.25f; break;
            case "SFX_Player_GoblinCarry":
                duration = 0.48f; startFrequency = 310f; endFrequency = 190f; noise = 0.18f; gain = 0.26f; break;
            case "SFX_MapClear":
                duration = 0.46f; startFrequency = 440f; endFrequency = 920f; noise = 0.015f; gain = 0.22f; break;
            case "SFX_Result_Clear":
                duration = 0.66f; startFrequency = 480f; endFrequency = 1180f; noise = 0.01f; gain = 0.24f; break;
            case "SFX_Result_AllClear":
                duration = 0.92f; startFrequency = 520f; endFrequency = 1580f; noise = 0.008f; gain = 0.25f; break;
            case "SFX_Result_Defeat":
                duration = 0.68f; startFrequency = 190f; endFrequency = 44f; noise = 0.18f; gain = 0.27f; break;
            default:
                duration = 0.10f; startFrequency = 440f; endFrequency = 330f; noise = 0.04f; gain = 0.18f; break;
        }

        const int sampleRate = 44100;
        int sampleCount = Mathf.Max(1, Mathf.CeilToInt(duration * sampleRate));
        var samples = new float[sampleCount];
        var random = new System.Random(name.GetHashCode());
        double phase = 0.0;

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleCount;
            float frequency = Mathf.Lerp(startFrequency, endFrequency, t);
            phase += 2.0 * System.Math.PI * frequency / sampleRate;

            float attack = Mathf.Clamp01(t / 0.055f);
            float decay = Mathf.Pow(1f - t, 2.1f);
            float envelope = attack * decay;
            float tone = (float)(System.Math.Sin(phase) * 0.78 + System.Math.Sin(phase * 2.01) * 0.22);
            float noiseSample = ((float)random.NextDouble() * 2f - 1f) * noise * (1f - t);
            samples[i] = Mathf.Clamp((tone + noiseSample) * envelope * gain, -1f, 1f);
        }

        var clip = AudioClip.Create($"Generated_{name}", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        generatedSfx[name] = clip;
        return clip;
    }

    private AudioClip GetGeneratedBGM(string name)
    {
        if (generatedBgm.TryGetValue(name, out AudioClip cached)) return cached;

        bool bossTrack = name.Contains("Boss");

        int rootMidi;
        bool minor;
        float tempo;
        float energy;

        if (name.Contains("Title"))
        {
            rootMidi = 45; minor = true; tempo = 90f; energy = 0.72f;   // A minor
        }
        else if (name.Contains("Gallery"))
        {
            rootMidi = 43; minor = false; tempo = 90f; energy = 0.58f;  // G major
        }
        else if (name.Contains("Result_AllClear"))
        {
            rootMidi = 55; minor = false; tempo = 126f; energy = 1.00f; // G major, 피날레
        }
        else if (name.Contains("Result_Clear"))
        {
            rootMidi = 48; minor = false; tempo = 120f; energy = 0.92f; // C major
        }
        else if (name.Contains("Result_Defeat"))
        {
            rootMidi = 36; minor = true; tempo = 90f; energy = 0.48f;   // C minor
        }
        else if (name.Contains("StageSelect"))
        {
            rootMidi = 45; minor = false; tempo = 105f; energy = 0.68f;
        }
        else if (name.Contains("Stage1"))
        {
            rootMidi = 45; minor = true; tempo = 120f; energy = 0.88f;
        }
        else if (name.Contains("Stage2"))
        {
            rootMidi = 40; minor = true; tempo = 105f; energy = 0.78f;
        }
        else
        {
            rootMidi = 38; minor = true; tempo = 120f; energy = 0.96f;
        }

        if (bossTrack)
        {
            tempo += 18f;
            energy = Mathf.Min(1.08f, energy + 0.16f);
            rootMidi -= 2;
        }

        // 4마디 코드 진행 + 8분음표 멜로디. 실제 음원 파일이 없을 때도
        // 단순 드론 대신 게임 화면별로 구분되는 짧은 음악 루프가 들린다.
        int[] progression = minor
            ? new[] { 0, 5, 3, 7 }   // i - VI - III - VII
            : new[] { 0, 5, 7, 0 };  // I - IV - V - I
        int[] scale = minor
            ? new[] { 0, 2, 3, 5, 7, 8, 10, 12 }
            : new[] { 0, 2, 4, 5, 7, 9, 11, 12 };
        int[] melodyPattern =
        {
             0, 2, 4, 2,  5, 4, 2, -1,
             1, 3, 5, 3,  6, 5, 3, -1,
             4, 5, 7, 5,  4, 2, 1, -1,
             2, 4, 5, 4,  2, 1, 0, -1,
        };

        const int sampleRate = 22050;
        const float duration = 16f;
        int sampleCount = Mathf.CeilToInt(duration * sampleRate);
        var samples = new float[sampleCount];
        float secondsPerBeat = 60f / tempo;
        float secondsPerStep = secondsPerBeat * 0.5f;
        float chordDuration = duration / progression.Length;
        int themeSeed = name.GetHashCode();

        for (int i = 0; i < sampleCount; i++)
        {
            float time = i / (float)sampleRate;

            int chordIndex = Mathf.FloorToInt(time / chordDuration) % progression.Length;
            int previousChord = (chordIndex + progression.Length - 1) % progression.Length;
            float chordTime = time - chordIndex * chordDuration;
            float chordBlend = Smooth01(chordTime / 0.18f);
            float pad = Mathf.Lerp(
                MakeChord(time, rootMidi + progression[previousChord], minor),
                MakeChord(time, rootMidi + progression[chordIndex], minor),
                chordBlend);

            float beatPosition = time / secondsPerBeat;
            float beatPhase = beatPosition - Mathf.Floor(beatPosition);
            float bassEnvelope = Mathf.Exp(-beatPhase * 5.2f);
            float bassFrequency = MidiToFrequency(rootMidi - 12 + progression[chordIndex]);
            float bass = Mathf.Sin(time * Mathf.PI * 2f * bassFrequency) * bassEnvelope;

            int step = Mathf.FloorToInt(time / secondsPerStep);
            float stepPhase = (time - step * secondsPerStep) / secondsPerStep;
            int patternNote = melodyPattern[step % melodyPattern.Length];
            float melody = 0f;
            if (patternNote >= 0)
            {
                float noteFrequency = MidiToFrequency(rootMidi + 12 + scale[patternNote]);
                float noteEnvelope = Smooth01(stepPhase / 0.10f)
                                   * Mathf.Pow(1f - Mathf.Clamp01(stepPhase), 1.65f);
                melody = (Mathf.Sin(time * Mathf.PI * 2f * noteFrequency)
                        + Mathf.Sin(time * Mathf.PI * 4f * noteFrequency) * 0.24f)
                        * noteEnvelope;
            }

            int arpTone = step % 3;
            int chordThird = minor ? 3 : 4;
            int arpOffset = arpTone == 0 ? 0 : arpTone == 1 ? chordThird : 7;
            float arpFrequency = MidiToFrequency(rootMidi + 24 + progression[chordIndex] + arpOffset);
            float arpEnvelope = Mathf.Pow(1f - Mathf.Clamp01(stepPhase), 3.2f);
            float arpeggio = Mathf.Sin(time * Mathf.PI * 2f * arpFrequency) * arpEnvelope;

            // 전투 화면에는 아주 낮은 마법 펄스를 더한다. 메뉴 화면에서는 거의 들리지 않는다.
            float rhythmAmount = name.Contains("Stage") && !name.Contains("Select") ? 1f : 0.22f;
            if (bossTrack) rhythmAmount = 1.38f;
            float pulse = Mathf.Sin(time * Mathf.PI * 2f * (58f - beatPhase * 26f))
                        * Mathf.Exp(-beatPhase * 10f) * rhythmAmount;
            float noise = HashNoise(i, themeSeed) * Mathf.Exp(-beatPhase * 18f)
                        * rhythmAmount;
            float bossWarning = bossTrack
                ? Mathf.Sin(time * Mathf.PI * 2f * 46f) * Mathf.Exp(-beatPhase * 7f) * 0.012f
                : 0f;

            float value = pad * 0.050f
                        + bass * 0.030f
                        + melody * 0.034f
                        + arpeggio * 0.014f
                        + pulse * 0.018f
                        + noise * 0.005f
                        + bossWarning;

            // 루프 경계의 클릭을 없애는 매우 짧은 크로스페이드 여백.
            float loopEnvelope = Smooth01(time / 0.035f)
                               * Smooth01((duration - time) / 0.035f);
            samples[i] = Mathf.Clamp(value * energy * loopEnvelope, -0.24f, 0.24f);
        }

        var clip = AudioClip.Create($"Generated_{name}", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        generatedBgm[name] = clip;
        return clip;
    }

    private static float MakeChord(float time, int rootMidi, bool minor)
    {
        float root = MidiToFrequency(rootMidi);
        float third = MidiToFrequency(rootMidi + (minor ? 3 : 4));
        float fifth = MidiToFrequency(rootMidi + 7);
        float shimmer = MidiToFrequency(rootMidi + 12);
        float slowBreath = 0.86f + Mathf.Sin(time * Mathf.PI * 0.25f) * 0.08f;
        return (Mathf.Sin(time * Mathf.PI * 2f * root) * 0.52f
              + Mathf.Sin(time * Mathf.PI * 2f * third) * 0.25f
              + Mathf.Sin(time * Mathf.PI * 2f * fifth) * 0.19f
              + Mathf.Sin(time * Mathf.PI * 2f * shimmer) * 0.08f) * slowBreath;
    }

    private static float MidiToFrequency(int midi)
    {
        return 440f * Mathf.Pow(2f, (midi - 69) / 12f);
    }

    private static float Smooth01(float value)
    {
        value = Mathf.Clamp01(value);
        return value * value * (3f - 2f * value);
    }

    private static float HashNoise(int sampleIndex, int seed)
    {
        unchecked
        {
            uint value = (uint)(sampleIndex * 747796405) + (uint)seed * 2891336453u;
            value = (value >> ((int)(value >> 28) + 4)) ^ value;
            value *= 277803737u;
            value = (value >> 22) ^ value;
            return (value & 0xFFFFu) / 32767.5f - 1f;
        }
    }
}
