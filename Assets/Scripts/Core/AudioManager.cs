using UnityEngine;
using System.Collections;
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

    private enum MusicVoice { Pad, Bass, Pluck, Keys, Bell }

    private const int MusicSampleRate = 22050;
    private const int SfxVoiceCount = 8;
    private AudioSource bgmSource;
    private AudioSource nextBgmSource;
    private Coroutine bgmTransitionRoutine;
    private Coroutine bgmFadeRoutine;
    private AudioClip queuedBgm;
    private float queuedBgmDuration;
    private float bgmBlend;
    private float bgmEnvelope = 1f;
    private float bgmVolume = 0.8f;
    private float sfxVolume = 1f;
    private float duckGain = 1f;
    private float duckTarget = 1f;
    private float duckUntil;
    private int sfxVoiceCursor;
    private readonly AudioSource[] sfxVoices = new AudioSource[SfxVoiceCount];
    private readonly float[] sfxVoiceGains = new float[SfxVoiceCount];
    private readonly System.Random sfxVariation = new System.Random();
    private readonly Dictionary<string, float> lastCueTime = new Dictionary<string, float>();
    private readonly Dictionary<string, AudioClip> generatedSfx = new Dictionary<string, AudioClip>();
    private readonly Dictionary<string, AudioClip> generatedBgm = new Dictionary<string, AudioClip>();

    private const string BGM_VOL_KEY = "BGMVolume";
    private const string SFX_VOL_KEY = "SFXVolume";

    public float BGMVolume => bgmVolume;
    public float SFXVolume => sfxVolume;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        bgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(BGM_VOL_KEY, 0.8f));
        sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SFX_VOL_KEY, 1f));
        bgmSource = CreateSource(loop: true);
        nextBgmSource = CreateSource(loop: true);
        for (int i = 0; i < sfxVoices.Length; i++)
            sfxVoices[i] = CreateSource(loop: false);
        ApplyMusicGain();
    }

    private AudioSource CreateSource(bool loop)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.loop = loop;
        source.playOnAwake = false;
        source.priority = loop ? 32 : 128;
        return source;
    }

    private void Update()
    {
        if (Time.unscaledTime >= duckUntil) duckTarget = 1f;
        if (Mathf.Approximately(duckGain, duckTarget)) return;

        float speed = duckTarget < duckGain ? 9f : 1.8f;
        duckGain = Mathf.MoveTowards(duckGain, duckTarget, speed * Time.unscaledDeltaTime);
        ApplyMusicGain();
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        foreach (var clip in generatedSfx.Values) Destroy(clip);
        foreach (var clip in generatedBgm.Values) Destroy(clip);
        Instance = null;
    }

    // ── 볼륨 ────────────────────────────────────────────────────────────
    public void SetBGMVolume(float v)
    {
        bgmVolume = Mathf.Clamp01(v);
        ApplyMusicGain();
        PlayerPrefs.SetFloat(BGM_VOL_KEY, bgmVolume);
        PlayerPrefs.Save();
    }

    public void SetSFXVolume(float v)
    {
        sfxVolume = Mathf.Clamp01(v);
        for (int i = 0; i < sfxVoices.Length; i++)
            sfxVoices[i].volume = sfxVolume * sfxVoiceGains[i];
        PlayerPrefs.SetFloat(SFX_VOL_KEY, sfxVolume);
        PlayerPrefs.Save();
    }

    // ── BGM ─────────────────────────────────────────────────────────────
    /// <summary>Resources/Audio/BGM/{name} 재생 (이미 같은 클립이 재생 중이면 유지)</summary>
    public void PlayBGM(string name) => CrossfadeBGM(name, 0.36f);

    /// <summary>두 곡을 겹쳐 재생하고, 전환 도중에는 가장 최근 요청을 이어서 적용한다.</summary>
    public void CrossfadeBGM(string name, float duration = 0.8f)
    {
        if (string.IsNullOrEmpty(name)) return;
        var clip = LoadBGMClip(name);
        if (clip != null) RequestMusic(clip, duration);
    }

    private AudioClip LoadBGMClip(string name)
    {
        var clip = Resources.Load<AudioClip>($"Audio/BGM/{name}");
        return clip != null ? clip : GetGeneratedBGM(name);
    }

    private void RequestMusic(AudioClip clip, float duration)
    {
        if (bgmTransitionRoutine != null)
        {
            queuedBgm = nextBgmSource.clip == clip ? null : clip;
            queuedBgmDuration = duration;
            return;
        }

        if (bgmFadeRoutine != null)
        {
            StopCoroutine(bgmFadeRoutine);
            bgmFadeRoutine = null;
        }
        bgmEnvelope = 1f;
        if (!bgmSource.isPlaying || duration <= 0f)
        {
            bgmSource.clip = clip;
            ApplyMusicGain();
            bgmSource.Play();
        }
        else if (bgmSource.clip != clip)
        {
            bgmTransitionRoutine = StartCoroutine(CrossfadeBGMCoroutine(clip, duration));
        }
        else
        {
            ApplyMusicGain();
        }
    }

    private IEnumerator CrossfadeBGMCoroutine(AudioClip clip, float duration)
    {
        nextBgmSource.clip = clip;
        nextBgmSource.volume = 0f;
        nextBgmSource.Play();
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            bgmBlend = elapsed / duration;
            ApplyMusicGain();
            yield return null;
        }

        bgmSource.Stop();
        bgmSource.clip = null;
        (bgmSource, nextBgmSource) = (nextBgmSource, bgmSource);
        bgmBlend = 0f;
        ApplyMusicGain();
        bgmTransitionRoutine = null;
        var next = queuedBgm;
        queuedBgm = null;
        if (next != null) RequestMusic(next, queuedBgmDuration);
    }

    private void ApplyMusicGain()
    {
        float gain = bgmVolume * bgmEnvelope * duckGain;
        float angle = bgmBlend * Mathf.PI * 0.5f;
        bgmSource.volume = gain * Mathf.Cos(angle);
        nextBgmSource.volume = gain * Mathf.Sin(angle);
    }

    public void StopBGM()
    {
        if (bgmTransitionRoutine != null)
        {
            StopCoroutine(bgmTransitionRoutine);
            bgmTransitionRoutine = null;
        }
        if (bgmFadeRoutine != null)
        {
            StopCoroutine(bgmFadeRoutine);
            bgmFadeRoutine = null;
        }
        queuedBgm = null;
        bgmSource.Stop();
        nextBgmSource.Stop();
        bgmBlend = 0f;
        bgmEnvelope = 1f;
        duckTarget = duckGain = 1f;
        duckUntil = 0f;
        ApplyMusicGain();
    }

    public void FadeBGM(float targetVolume, float duration)
    {
        if (bgmFadeRoutine != null) StopCoroutine(bgmFadeRoutine);
        float targetGain = bgmVolume > 0f ? Mathf.Clamp01(targetVolume / bgmVolume) : 0f;
        if (duration > 0f)
            bgmFadeRoutine = StartCoroutine(FadeBGMCoroutine(targetGain, duration));
        else
            FinishFade(targetGain);
    }

    private IEnumerator FadeBGMCoroutine(float target, float duration)
    {
        float start = bgmEnvelope;
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            bgmEnvelope = Mathf.Lerp(start, target, elapsed / duration);
            ApplyMusicGain();
            yield return null;
        }
        FinishFade(target);
    }

    private void FinishFade(float target)
    {
        bgmFadeRoutine = null;
        if (target <= 0f) StopBGM();
        else
        {
            bgmEnvelope = target;
            ApplyMusicGain();
        }
    }

    // ── SFX ─────────────────────────────────────────────────────────────
    /// <summary>Resources/Audio/SFX/{name} 원샷 재생</summary>
    public void PlaySFX(string name)
    {
        if (string.IsNullOrEmpty(name) || sfxVolume <= 0f) return;
        float cooldown = name switch
        {
            "SFX_UI_Click" or "SFX_Aim" or "SFX_Move" => 0.045f,
            "SFX_Invalid" or "SFX_Enemy_Warning" => 0.12f,
            _ => 0.035f
        };
        float now = Time.unscaledTime;
        if (lastCueTime.TryGetValue(name, out float last) && now - last < cooldown) return;

        bool stinger = name is "SFX_MapClear" or "SFX_MapRecord" or "SFX_Result_Clear" or "SFX_Result_AllClear"
            or "SFX_Result_Defeat" or "SFX_BossWarning" or "SFX_Archmage_WaveUnleash";
        int priority = stinger ? 64 : name is "SFX_Hit" or "SFX_HeavyAttack" or "SFX_Critical" ? 96 : 144;
        int voiceIndex = FindSfxVoice(priority);
        if (voiceIndex < 0) return;

        var clip = Resources.Load<AudioClip>($"Audio/SFX/{name}");
        if (clip == null)
            clip = GetGeneratedSFX(name);
        if (clip == null) return;

        AudioSource voice = sfxVoices[voiceIndex];
        voice.Stop();
        voice.clip = clip;
        voice.priority = priority;
        bool vary = name is "SFX_Move" or "SFX_Attack" or "SFX_Hit" or "SFX_UI_Click" or "SFX_Aim";
        voice.pitch = vary ? NextVariation(0.95f, 1.06f) : 1f;
        sfxVoiceGains[voiceIndex] = stinger ? 0.78f : vary ? NextVariation(0.53f, 0.66f) : 0.68f;
        voice.volume = sfxVolume * sfxVoiceGains[voiceIndex];
        voice.Play();
        lastCueTime[name] = now;
        sfxVoiceCursor = (voiceIndex + 1) % sfxVoices.Length;

        if (stinger)
        {
            duckTarget = 0.62f;
            duckUntil = Mathf.Max(duckUntil, now + clip.length * 0.85f);
        }
    }

    private int FindSfxVoice(int priority)
    {
        int replaceable = -1;
        for (int i = 0; i < sfxVoices.Length; i++)
        {
            int index = (sfxVoiceCursor + i) % sfxVoices.Length;
            AudioSource voice = sfxVoices[index];
            if (!voice.isPlaying) return index;
            if (voice.priority >= priority && (replaceable < 0 || voice.priority > sfxVoices[replaceable].priority))
                replaceable = index;
        }
        return replaceable;
    }

    private float NextVariation(float min, float max) => Mathf.Lerp(min, max, (float)sfxVariation.NextDouble());

    /// <summary>
    /// 실제 음원이 아직 없을 때만 사용하는 짧은 합성 효과음.
    /// Resources에 같은 이름의 AudioClip을 추가하면 자동으로 원본 음원이 우선된다.
    /// </summary>
    private AudioClip GetGeneratedSFX(string name)
    {
        if (generatedSfx.TryGetValue(name, out AudioClip cached)) return cached;

        var chime = name switch
        {
            "SFX_Turn_Player" => CreateChime(name, new[] { 69, 76 }, 0.085f, 0.13f, 0.18f),
            "SFX_Heal" => CreateChime(name, new[] { 72, 76, 81 }, 0.075f, 0.22f, 0.16f),
            "SFX_MapClear" => CreateChime(name, new[] { 72, 76, 79 }, 0.092f, 0.25f, 0.22f),
            "SFX_MapRecord" => CreateChime(name, new[] { 72, 76, 79, 84 }, 0.075f, 0.34f, 0.23f),
            "SFX_Result_Clear" => CreateChime(name, new[] { 65, 69, 72, 77 }, 0.12f, 0.36f, 0.22f),
            "SFX_Result_AllClear" => CreateChime(name, new[] { 67, 74, 79, 83, 86 }, 0.115f, 0.52f, 0.24f),
            _ => null
        };
        if (chime != null)
        {
            generatedSfx[name] = chime;
            return chime;
        }

        float duration;
        float startFrequency;
        float endFrequency;
        float noise;
        float gain;

        switch (name)
        {
            case "SFX_UI_Click":
                duration = 0.065f; startFrequency = 720f; endFrequency = 480f; noise = 0.02f; gain = 0.24f; break;
            case "SFX_Aim":
                duration = 0.092f; startFrequency = 626f; endFrequency = 747f; noise = 0.018f; gain = 0.16f; break;
            case "SFX_Invalid":
                duration = 0.13f; startFrequency = 247f; endFrequency = 175f; noise = 0.065f; gain = 0.13f; break;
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

    private static AudioClip CreateChime(string name, int[] pitches, float spacing, float tail, float gain)
    {
        var samples = new float[Mathf.CeilToInt(((pitches.Length - 1) * spacing + tail) * MusicSampleRate)];
        for (int i = 0; i < pitches.Length; i++)
            AddMusicNote(samples, i * spacing, tail, pitches[i], gain, MusicVoice.Bell);

        return CreateMusicClip(name, samples);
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
            rootMidi = 45; minor = true; tempo = 112f; energy = 0.88f;
        }
        else if (name.Contains("Stage2"))
        {
            rootMidi = 40; minor = true; tempo = 108f; energy = 0.78f;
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

        // 숲은 현을 뜯듯 짧게, 달빛 무대는 3박자, 관측소는 높은 종소리로 구분한다.
        bool forest = name.Contains("Stage1");
        bool moon = name.Contains("Stage2");
        bool observatory = name.Contains("Stage3");
        bool battle = forest || moon || observatory;
        int beatsPerBar = moon && !bossTrack ? 3 : 4;
        int stepsPerBar = beatsPerBar * 2;
        float beat = 60f / tempo;
        float step = beat * 0.5f;
        float barLength = beat * beatsPerBar;
        int[] progression = minor ? new[] { 0, 5, 2, 6, 0, 3, 5, 4 } : new[] { 0, 4, 5, 3, 0, 1, 4, 0 };
        int[] scale = minor
            ? new[] { 0, 2, 3, 5, 7, 8, 10 }
            : new[] { 0, 2, 4, 5, 7, 9, 11 };
        int[] motif = forest ? new[] { 0, -1, 2, 4, -1, 5, 4, 2, 4, 2, -1, 1, 2, -1, 0, -1 }
            : moon && !bossTrack ? new[] { 0, -1, 2, 4, 2, -1, 5, -1, 4, 2, 1, -1 }
            : observatory ? new[] { 4, -1, -1, 7, 5, -1, 4, -1, 2, -1, 4, -1, 7, 6, -1, 4 }
            : new[] { 0, -1, 2, -1, 4, -1, -1, 2, 4, -1, 5, -1, 4, 2, -1, -1 };
        MusicVoice lead = observatory ? MusicVoice.Bell : forest ? MusicVoice.Pluck : MusicVoice.Keys;
        var samples = new float[Mathf.RoundToInt(barLength * progression.Length * MusicSampleRate)];
        for (int bar = 0; bar < progression.Length; bar++)
        {
            int degree = progression[bar];
            float start = bar * barLength;
            int chordRoot = rootMidi + ScalePitch(scale, degree);
            int chordThird = rootMidi + ScalePitch(scale, degree + 2);
            int chordFifth = rootMidi + ScalePitch(scale, degree + 4);
            // 각 마디의 화음을 짧게 숨 쉬게 해 반복 재생에서도 경계의 클릭을 줄인다.
            AddMusicNote(samples, start, barLength, chordRoot + 12, 0.029f * energy, MusicVoice.Pad);
            AddMusicNote(samples, start, barLength, chordThird + 12, 0.016f * energy, MusicVoice.Pad);
            AddMusicNote(samples, start, barLength, chordFifth + 12, 0.015f * energy, MusicVoice.Pad);

            for (int b = 0; b < beatsPerBar; b++)
            {
                float when = start + b * beat;
                int bassPitch = b % 2 == 0 ? chordRoot : chordFifth - (chordFifth - chordRoot > 7 ? 12 : 0);
                AddMusicNote(samples, when, beat * (bossTrack ? 0.66f : 0.92f), bassPitch,
                    (bossTrack ? 0.069f : battle ? 0.047f : 0.032f) * energy, MusicVoice.Bass);
                if (battle && (b % 2 == 0 || bossTrack))
                    AddPercussion(samples, when, (bossTrack ? 0.052f : 0.029f) * energy, false);
                if (battle && b % 2 == 1)
                    AddPercussion(samples, when + step, (bossTrack ? 0.028f : 0.012f) * energy, true);
            }

            int phraseOffset = (bar % 2) * stepsPerBar;
            for (int note = 0; note < stepsPerBar; note++)
            {
                int melodyDegree = motif[phraseOffset + note];
                float when = start + note * step;
                if (melodyDegree >= 0)
                {
                    int phraseVariation = bar is 3 or 7 ? 0 : bar is 1 or 5 ? 2 : degree % 3;
                    int pitch = rootMidi + 24 + ScalePitch(scale, melodyDegree + phraseVariation);
                    AddMusicNote(samples, when, step * (observatory ? 1.65f : 1.15f), pitch,
                        (battle ? 0.052f : 0.043f) * energy, lead);
                }
                if ((moon && note % 2 == 0) || (bossTrack && note % 2 == 1) || (observatory && note == 5))
                {
                    int reply = note % 3 == 0 ? chordFifth : chordThird;
                    AddMusicNote(samples, when, step * 0.84f, reply + 12, 0.031f * energy,
                        bossTrack ? MusicVoice.Pluck : MusicVoice.Keys);
                }
            }
        }

        var clip = CreateMusicClip(name, samples);
        generatedBgm[name] = clip;
        return clip;
    }

    private static int ScalePitch(int[] scale, int degree) => scale[degree % scale.Length] + 12 * (degree / scale.Length);

    private static AudioClip CreateMusicClip(string name, float[] samples)
    {
        for (int i = 0; i < samples.Length; i++)
            samples[i] = Mathf.Clamp(samples[i], -0.65f, 0.65f);

        var clip = AudioClip.Create($"Generated_{name}", samples.Length, 1, MusicSampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static void AddMusicNote(float[] samples, float start, float duration, int midi, float gain, MusicVoice voice)
    {
        int offset = Mathf.RoundToInt(start * MusicSampleRate);
        int count = Mathf.Min(Mathf.RoundToInt(duration * MusicSampleRate), samples.Length - offset);
        int attack = Mathf.RoundToInt((voice == MusicVoice.Pad ? 0.12f : 0.012f) * MusicSampleRate);
        int release = Mathf.RoundToInt((voice == MusicVoice.Pad ? 0.20f : 0.048f) * MusicSampleRate);
        double radians = 2 * System.Math.PI * 440 * System.Math.Pow(2, (midi - 69) / 12d) / MusicSampleRate;
        float partialGain = voice switch
        {
            MusicVoice.Bell => 0.34f,
            MusicVoice.Pluck => 0.28f,
            MusicVoice.Keys => 0.19f,
            MusicVoice.Bass => 0.16f,
            _ => 0.10f
        };
        double partialRatio = voice == MusicVoice.Bell ? 2.72 : 2;
        float decay = voice == MusicVoice.Pad ? 1f
            : Mathf.Exp((voice == MusicVoice.Bell ? -2.6f : -4.2f) / Mathf.Max(1, count));
        float sustain = gain;
        for (int n = 0; n < count; n++)
        {
            float edge = Mathf.Min(1f, Mathf.Min(n / (float)attack, (count - 1 - n) / (float)release));
            double phase = radians * n;
            float partial = partialGain * (1f - n / (float)count);
            samples[offset + n] += (float)(System.Math.Sin(phase) + partial * System.Math.Sin(phase * partialRatio))
                * sustain * edge;
            sustain *= decay;
        }
    }

    private static void AddPercussion(float[] samples, float start, float gain, bool brush)
    {
        int offset = Mathf.RoundToInt(start * MusicSampleRate);
        int count = Mathf.RoundToInt((brush ? 0.07f : 0.15f) * MusicSampleRate);
        float decay = Mathf.Exp(-6f / count);
        for (int n = 0; n < count && offset + n < samples.Length; n++)
        {
            float t = n / (float)MusicSampleRate;
            float wave = brush ? HashNoise(n, offset) : (float)System.Math.Sin(2 * System.Math.PI * (76f - 106f * t) * t);
            samples[offset + n] += wave * gain * Mathf.Min(1f, n / 70f);
            gain *= decay;
        }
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
