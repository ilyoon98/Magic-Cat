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

        Debug.Log($"[Combat FX] Validated {effects.Length} runtime prefab references and the particle shader.");
    }
}
