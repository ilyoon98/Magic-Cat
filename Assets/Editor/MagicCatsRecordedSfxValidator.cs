using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Checks the recorded clips that override AudioManager's synthesized fallbacks.</summary>
public static class MagicCatsRecordedSfxValidator
{
    private const string ResourceFolder = "Audio/SFX/";
    private const int SampleRate = 48000;
    private const float MaxPeak = 0.5f;
    private const float MaxEdge = 0.001f;

    private static readonly string[] Cues = { "SFX_Hit", "SFX_Cast_Fire", "SFX_Cast_Water" };

    [MenuItem("QA/Validate Recorded SFX")]
    public static void ValidateFromMenu() => Validate();

    public static void ValidateBatch()
    {
        bool valid = Validate();
        if (Application.isBatchMode) EditorApplication.Exit(valid ? 0 : 1);
    }

    public static bool Validate()
    {
        var failures = new List<string>();
        foreach (string cue in Cues)
        {
            string resourcePath = ResourceFolder + cue;
            string assetPath = "Assets/Resources/" + resourcePath + ".wav";
            var clip = Resources.Load<AudioClip>(resourcePath);
            if (clip == null || AssetDatabase.GetAssetPath(clip) != assetPath)
            {
                failures.Add($"{cue}: the recorded WAV is not available at {resourcePath}.");
                continue;
            }

            if (clip.channels != 1 || clip.frequency != SampleRate || clip.samples < 2)
            {
                failures.Add($"{cue}: expected a non-empty mono {SampleRate} Hz audio clip.");
                continue;
            }

            var importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer == null
                || importer.defaultSampleSettings.compressionFormat != AudioCompressionFormat.PCM
                || clip.loadType != AudioClipLoadType.DecompressOnLoad)
            {
                failures.Add($"{cue}: expected PCM imported with Decompress On Load.");
                continue;
            }

            var samples = new float[clip.samples];
            if (!clip.GetData(samples, 0))
            {
                failures.Add($"{cue}: could not read the imported PCM.");
                continue;
            }

            float peak = 0f;
            foreach (float sample in samples)
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            if (peak <= MaxEdge || peak > MaxPeak)
                failures.Add($"{cue}: clip peak {peak:F3} is outside the expected range.");
            if (Mathf.Abs(samples[0]) > MaxEdge || Mathf.Abs(samples[samples.Length - 1]) > MaxEdge)
                failures.Add($"{cue}: clip edges should fade to silence.");
        }

        if (failures.Count == 0)
        {
            Debug.Log($"Recorded SFX validation passed for {Cues.Length} clips.");
            return true;
        }

        Debug.LogError("Recorded SFX validation failed.\n" + string.Join("\n", failures));
        return false;
    }
}
