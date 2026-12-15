using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class MagicCatsFxAssetValidator
{
    private const string PalettePath = "Effects/CombatFxPalette";
    private const string ShaderPath = "Rendering/CombatParticle";

    [MenuItem("Tools/Magic Cats/Validate Combat FX Assets")]
    public static void Validate()
    {
        UnityEngine.Object palette = Resources.Load(PalettePath);
        if (palette == null)
            throw new InvalidOperationException("Combat FX palette is missing from Resources.");

        Shader shader = Resources.Load<Shader>(ShaderPath);
        if (shader == null || shader.name != "MagicCats/CombatParticle" ||
            (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null && !shader.isSupported))
            throw new InvalidOperationException("The Resources particle shader is missing or unsupported.");

        string[] effects =
        {
            "hit", "critical", "explosion", "heal", "fire", "water", "earth", "wood",
            "trap", "arcane", "ritual", "transformation"
        };
        var serializedPalette = new SerializedObject(palette);
        foreach (string effect in effects)
        {
            if (serializedPalette.FindProperty(effect)?.objectReferenceValue is not GameObject prefab)
                throw new InvalidOperationException($"Combat FX has no prefab for {effect}.");
            if (!prefab.GetComponentsInChildren<ParticleSystemRenderer>(true)
                .Any(renderer => renderer.sharedMaterials.Any(material => material != null)))
                throw new InvalidOperationException($"{prefab.name} has no authored particle renderer material.");
        }

        int sheets = ValidatePixelSheets();
        Debug.Log($"[Combat FX] Validated {effects.Length} runtime prefabs, {sheets} pixel sheets and the particle shader.");
    }

    // These textures are sliced by UnitSpriteCache at runtime, independently of the prefab palette.
    private static int ValidatePixelSheets()
    {
        int checkedSheets = 0;
        void Check(string prefix, int frames, int size, params string[] clips)
        {
            foreach (string clip in clips)
            {
                string path = "Effects/" + prefix + clip;
                Texture2D texture = Resources.Load<Texture2D>(path);
                if (texture == null || texture.width != size * frames || texture.height != size ||
                    texture.filterMode != FilterMode.Point || texture.mipmapCount != 1)
                    throw new InvalidOperationException(
                        $"{path} needs {frames} {size}px square frames, Point filtering and no mipmaps.");
                checkedSheets++;
            }
        }

        Check("", 6, 192, "PortraitSeals");
        Check("Eclipse", 8, 64, "Silver", "Umbral", "Ivory");
        Check("Eclipse", 16, 96, "NightCast", "DayCast", "Daymark", "MoonBreak", "Chain", "Seal",
            "Smite", "Mercy", "Grace", "Coronation", "ClawRise", "Slam", "WallCrash");
        Check("Eclipse", 1, 48, "WallRoute");
        foreach (string actor in new[] { "Eye", "Claw", "Marten" })
        {
            Check("Eclipse" + actor, 3, 64, "Cast");
            Check("Eclipse" + actor, 1, 64, "Hurt");
            Check("Eclipse" + actor, 12, 96, "Vanish");
        }
        Check("Astral", 8, 64, "Spark", "Comet", "Echo");
        Check("Astral", 16, 96, "SparkHit", "CometHit", "EchoHit", "Fold", "Unfold", "Pages");
        return checkedSheets;
    }
}
