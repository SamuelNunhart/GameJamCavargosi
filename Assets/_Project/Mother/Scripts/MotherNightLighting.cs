using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Turns the daytime apartment into night for the mother's story only.
/// Runtime-only: the scene file keeps its original lights.</summary>
public sealed class MotherNightLighting : MonoBehaviour
{
    [Tooltip("Lights under this root are kept; every other light in the scene is switched off.")]
    [SerializeField] private Transform ownedRoot;
    [SerializeField] private Color ambientColor = new Color(0.17f, 0.18f, 0.24f);
    [Tooltip("Multiplies the ambient and every light of the mother's scene. Can be changed live in Play mode.")]
    [SerializeField, Range(0.3f, 3f)] private float brightness = 1.4f;
    [SerializeField] private Color windowTint = new Color(0.07f, 0.09f, 0.17f);
    [Tooltip("Renderers whose object name starts with one of these are tinted as the night sky.")]
    [SerializeField] private string[] windowRendererPrefixes = { "outside", "win_outside" };
    [Tooltip("Lights that flicker when the ghost arrives.")]
    [SerializeField] private Light[] flickerLights;

    private readonly Dictionary<Light, float> baseIntensity = new Dictionary<Light, float>();
    private readonly Dictionary<Light, float> ownIntensity = new Dictionary<Light, float>();
    private readonly List<Light> switchedOff = new List<Light>();
    private readonly List<(Material material, string property, Color color)> windowOriginals = new List<(Material, string, Color)>();
    private AmbientMode originalAmbientMode;
    private Color originalAmbient;
    private float originalReflection;
    private float appliedBrightness = -1f;
    private bool applied;
    private bool appliedOnce;

    /// <summary>Switches off foreign lights, sets a dark ambient and tints windows.</summary>
    public void Apply()
    {
        appliedOnce = true;
        originalAmbientMode = RenderSettings.ambientMode;
        originalAmbient = RenderSettings.ambientLight;
        originalReflection = RenderSettings.reflectionIntensity;
        foreach (Light light in FindObjectsOfType<Light>(true))
        {
            if (light == null || light.gameObject.scene != gameObject.scene)
                continue;
            if (ownedRoot != null && light.transform.IsChildOf(ownedRoot))
                continue;
            if (light.enabled)
                switchedOff.Add(light);
            light.enabled = false;
        }

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.reflectionIntensity = 0.25f;
        if (ownedRoot != null)
            foreach (Light light in ownedRoot.GetComponentsInChildren<Light>(true))
                ownIntensity[light] = light.intensity;
        applied = true;
        ApplyBrightness();

        foreach (Renderer renderer in FindObjectsOfType<Renderer>(true))
        {
            if (renderer.gameObject.scene != gameObject.scene || !IsWindow(renderer.transform))
                continue;
            foreach (Material material in renderer.materials)
            {
                foreach (string property in new[] { "_BaseColor", "_Color", "_EmissionColor" })
                {
                    if (!material.HasProperty(property))
                        continue;
                    Color original = material.GetColor(property);
                    windowOriginals.Add((material, property, original));
                    material.SetColor(property, property == "_EmissionColor" ? Color.black : original * windowTint);
                }
            }
        }

        foreach (Light light in flickerLights)
            if (light != null)
                baseIntensity[light] = light.intensity;
    }

    /// <summary>Morning: the original daylight of the flat comes back and every night light of the mother's scene goes off.</summary>
    public void Restore()
    {
        applied = false;
        foreach (Light light in switchedOff)
            if (light != null)
                light.enabled = true;
        switchedOff.Clear();
        if (ownedRoot != null)
            foreach (Light light in ownedRoot.GetComponentsInChildren<Light>(true))
                light.enabled = false;
        // Started from a checkpoint after the night: the flat was never darkened, nothing else to undo.
        if (!appliedOnce)
            return;
        RenderSettings.ambientMode = originalAmbientMode;
        RenderSettings.ambientLight = originalAmbient;
        RenderSettings.reflectionIntensity = originalReflection;
        foreach ((Material material, string property, Color color) in windowOriginals)
            if (material != null)
                material.SetColor(property, color);
        windowOriginals.Clear();
    }

    private void Update()
    {
        if (applied && !Mathf.Approximately(appliedBrightness, brightness))
            ApplyBrightness();
    }

    /// <summary>Scales ambient and lights; lights animated by other scripts (hallway, ghost, phone) only get a fixed base.</summary>
    private void ApplyBrightness()
    {
        appliedBrightness = brightness;
        RenderSettings.ambientLight = ambientColor * brightness;
        var keys = new List<Light>(ownIntensity.Keys);
        foreach (Light light in keys)
        {
            if (light == null || light.GetComponentInParent<MotherGhost>() != null || light.GetComponent<MotherFlickerLight>() != null)
                continue;
            if (light.name == "Hallway light")
                continue;
            light.intensity = ownIntensity[light] * brightness;
        }
        foreach (Light light in new List<Light>(baseIntensity.Keys))
            if (light != null)
                baseIntensity[light] = light.intensity;
    }

    /// <summary>Uneasy flicker of the kitchen lights, used when the ghost speaks for the first time.</summary>
    public IEnumerator Flicker(float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            foreach (KeyValuePair<Light, float> pair in baseIntensity)
            {
                if (pair.Key == null)
                    continue;
                float n = Mathf.PerlinNoise(Time.time * 18f, pair.Key.GetInstanceID() * 0.13f);
                pair.Key.intensity = pair.Value * (n < 0.45f ? 0.08f : n);
            }
            yield return null;
        }
        foreach (KeyValuePair<Light, float> pair in baseIntensity)
            if (pair.Key != null)
                pair.Key.intensity = pair.Value;
    }

    /// <summary>The renderer or one of its two parents is named like a window / outside view.</summary>
    private bool IsWindow(Transform t)
    {
        for (int depth = 0; t != null && depth < 3; depth++, t = t.parent)
            if (MatchesWindow(t.name))
                return true;
        return false;
    }

    private bool MatchesWindow(string objectName)
    {
        foreach (string prefix in windowRendererPrefixes)
            if (!string.IsNullOrEmpty(prefix) && objectName.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }
}
