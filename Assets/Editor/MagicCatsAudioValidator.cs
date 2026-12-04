using System;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

/// <summary>저장 데이터나 재생 모드 없이 합성 음악과 효과음의 PCM을 검증한다.</summary>
public static class MagicCatsAudioValidator
{
    private const string MenuPath = "QA/Validate Generated Audio";
    private const float MusicPeakLimit = 0.40f;
    private const float CuePeakLimit = 0.55f;
    private const float EdgeLimit = 0.001f;
    private const BindingFlags SynthMembers = BindingFlags.Instance | BindingFlags.NonPublic;

    private static readonly string[] BattleLoops =
    {
        "BGM_Stage1", "BGM_Stage2", "BGM_Stage3",
        "BGM_Stage1_Boss", "BGM_Stage2_Boss", "BGM_Stage3_Boss"
    };

    private static readonly string[] CueNames =
    {
        "SFX_Cast_Fire", "SFX_Cast_Earth", "SFX_Cast_Wood", "SFX_Cast_Water",
        "SFX_Attune_Fire", "SFX_Attune_Earth", "SFX_Attune_Wood", "SFX_Attune_Water",
        "SFX_Cast_BlackMagic", "SFX_Cast_WhiteMagic", "SFX_Cast_Teleport", "SFX_Cast_ArcaneBlast",
        "SFX_Aim", "SFX_Invalid", "SFX_MapRecord",
        "SFX_Impact_Goblin", "SFX_Impact_Orc", "SFX_Impact_Centaur", "SFX_Impact_BriarHound",
        "SFX_Impact_Slime", "SFX_Impact_Eyeball", "SFX_Impact_ShadowHand", "SFX_Impact_Golem",
        "SFX_Impact_EclipseMarten", "SFX_Impact_StarMoth", "SFX_Impact_Doppelganger", "SFX_Impact_ChronoOwl",
        "SFX_Impact_Archmage", "SFX_Impact_Trap", "SFX_Impact_Burn", "SFX_Impact_WallLaunch"
    };

    [MenuItem(MenuPath, false, 52)]
    public static void ValidateFromMenu()
    {
        bool valid = Validate(out string report);
        WriteReport(valid, report);
        EditorUtility.DisplayDialog(valid ? "생성 음원 검증 통과" : "생성 음원 검증 실패", report, "확인");
    }

    [MenuItem(MenuPath, true)]
    private static bool CanValidateFromMenu() => !EditorApplication.isPlayingOrWillChangePlaymode;

    /// <summary>Unity -batchmode -executeMethod MagicCatsAudioValidator.ValidateBatch 진입점.</summary>
    public static void ValidateBatch()
    {
        bool valid = Validate(out string report);
        WriteReport(valid, report);
        if (Application.isBatchMode) EditorApplication.Exit(valid ? 0 : 1);
    }

    private static void WriteReport(bool valid, string report)
    {
        if (valid) Debug.Log(report);
        else Debug.LogError(report);
    }

    private static bool Validate(out string report)
    {
        if (!CanValidateFromMenu())
        {
            report = "[MagicCatsAudioValidator] 편집 모드에서 검증을 실행하세요.";
            return false;
        }

        var errors = new List<string>();
        var clips = new HashSet<AudioClip>();
        Dictionary<AudioClip, AudioClip> stems = null;
        GameObject probe = null;
        float musicPeak = 0f;
        float cuePeak = 0f;
        int loopCount = 0;
        int stemCount = 0;
        int cueCount = 0;

        try
        {
            // 재생용 초기화나 PlayerPrefs 접근 없이 실제 런타임 합성기만 호출한다.
            probe = EditorUtility.CreateGameObjectWithHideFlags(nameof(MagicCatsAudioValidator), HideFlags.HideAndDontSave);
            probe.SetActive(false);
            var audio = probe.AddComponent<AudioManager>();
            var getBgm = RequireSynthesizer("GetGeneratedBGM", typeof(string));
            var getCue = RequireSynthesizer("SynthesizeSfx", typeof(string), typeof(bool));
            stems = typeof(AudioManager).GetField("pressureStems", SynthMembers)?.GetValue(audio)
                as Dictionary<AudioClip, AudioClip> ?? throw new InvalidOperationException("전투 레이어 저장소를 찾을 수 없습니다.");

            foreach (string name in BattleLoops)
            {
                var main = (AudioClip)getBgm.Invoke(audio, new object[] { name });
                if (!ReadPcm(name, main, clips, errors, out var mainSamples, out float mainPeak)) continue;
                loopCount++;
                CheckEdges(name, mainSamples, main.channels, errors);
                musicPeak = Mathf.Max(musicPeak, mainPeak);

                stems.TryGetValue(main, out var stem);
                string stemName = name + "_CombatPressure";
                if (!ReadPcm(stemName, stem, clips, errors, out var stemSamples, out float stemPeak)) continue;
                stemCount++;
                CheckEdges(stemName, stemSamples, stem.channels, errors);
                musicPeak = Mathf.Max(musicPeak, stemPeak);

                if (main.samples != stem.samples || main.frequency != stem.frequency || main.channels != stem.channels)
                {
                    errors.Add($"{name}: 원곡과 레이어의 샘플 수, 주파수 또는 채널 수가 다릅니다.");
                    continue;
                }

                float combinedPeak = Mathf.Max(mainPeak, stemPeak);
                for (int i = 0; i < mainSamples.Length; i++)
                    combinedPeak = Mathf.Max(combinedPeak, Mathf.Abs(mainSamples[i] + stemSamples[i]));
                musicPeak = Mathf.Max(musicPeak, combinedPeak);
                if (combinedPeak > MusicPeakLimit)
                    errors.Add($"{name}: 합산 피크 {combinedPeak:F3} > {MusicPeakLimit:F2}");
            }

            var fingerprints = new Dictionary<string, string>();
            using var sha = SHA256.Create();
            foreach (string name in CueNames)
            {
                // 이름이 없는 경우에는 공용 대체음을 생성하지 않아 누락을 놓치지 않는다.
                var cue = (AudioClip)getCue.Invoke(audio, new object[] { name, false });
                if (!ReadPcm(name, cue, clips, errors, out var samples, out float peak)) continue;
                cueCount++;
                CheckEdges(name, samples, cue.channels, errors);
                cuePeak = Mathf.Max(cuePeak, peak);
                if (peak > CuePeakLimit) errors.Add($"{name}: 피크 {peak:F3} > {CuePeakLimit:F2}");

                var bytes = new byte[samples.Length * sizeof(float)];
                Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
                string fingerprint = Convert.ToBase64String(sha.ComputeHash(bytes));
                if (fingerprints.TryGetValue(fingerprint, out string otherName))
                    errors.Add($"{name}: {otherName}와 샘플이 같습니다.");
                else
                    fingerprints.Add(fingerprint, name);
            }
        }
        catch (Exception ex)
        {
            errors.Add(ex.GetBaseException().Message);
        }
        finally
        {
            if (stems != null)
                foreach (AudioClip clip in stems.Values) clips.Add(clip);
            foreach (AudioClip clip in clips)
                if (clip != null) UnityEngine.Object.DestroyImmediate(clip);
            if (probe != null) UnityEngine.Object.DestroyImmediate(probe);
        }

        string totals = $"전투 루프 {loopCount}/{BattleLoops.Length}개 · 레이어 {stemCount}/{BattleLoops.Length}개 · 효과음 {cueCount}/{CueNames.Length}개";
        string peaks = $"최대 피크 음악 {musicPeak:F3}, 효과음 {cuePeak:F3}";
        bool passed = errors.Count == 0;
        string result = passed ? "검증 통과" : $"검증 실패 {errors.Count}건";
        report = $"[MagicCatsAudioValidator] {result} · {totals} · {peaks}";
        if (!passed) report += "\n - " + string.Join("\n - ", errors);
        return passed;
    }

    private static MethodInfo RequireSynthesizer(string name, params Type[] parameters) =>
        typeof(AudioManager).GetMethod(name, SynthMembers, null, parameters, null)
        ?? throw new MissingMethodException(typeof(AudioManager).Name, name);

    private static bool ReadPcm(string name, AudioClip clip, HashSet<AudioClip> clips, List<string> errors,
        out float[] samples, out float peak)
    {
        samples = null;
        peak = 0f;
        if (clip == null)
        {
            errors.Add($"{name}: 합성 음원이 없습니다.");
            return false;
        }

        if (!clips.Add(clip)) errors.Add($"{name}: 다른 생성 음원과 같은 AudioClip 객체를 사용합니다.");
        if (clip.samples < 2 || clip.channels < 1 || clip.frequency < 1)
        {
            errors.Add($"{name}: 샘플 정보가 올바르지 않습니다.");
            return false;
        }

        samples = new float[clip.samples * clip.channels];
        if (!clip.GetData(samples, 0))
        {
            errors.Add($"{name}: PCM을 읽지 못했습니다.");
            return false;
        }

        foreach (float sample in samples)
        {
            if (float.IsNaN(sample) || float.IsInfinity(sample))
            {
                errors.Add($"{name}: 유한하지 않은 샘플이 있습니다.");
                return false;
            }
            peak = Mathf.Max(peak, Mathf.Abs(sample));
        }

        if (peak <= EdgeLimit) errors.Add($"{name}: 출력이 무음에 가깝습니다.");
        return true;
    }

    private static void CheckEdges(string name, float[] samples, int channels, List<string> errors)
    {
        for (int channel = 0; channel < channels; channel++)
        {
            float edge = Mathf.Max(Mathf.Abs(samples[channel]), Mathf.Abs(samples[samples.Length - channels + channel]));
            if (edge <= EdgeLimit) continue;
            errors.Add($"{name}: 시작 또는 끝 프레임의 진폭 {edge:F4} > {EdgeLimit:F3}");
            return;
        }
    }
}
