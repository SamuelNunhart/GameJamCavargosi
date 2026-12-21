using System.Collections;
using UnityEngine;

/// <summary>2D sound layers of the mother's night: room tone, heartbeat driven by tension, the ghost drone and music.
/// These layers change volume every frame, so they are not registered with the settings overlay (it would
/// overwrite the fades); instead each layer multiplies its level by the saved channel volume itself.</summary>
public sealed class MotherAmbience : MonoBehaviour
{
    [Header("Clips")]
    [SerializeField] private AudioClip nightLoop;
    [SerializeField] private AudioClip heartbeatLoop;
    [SerializeField] private AudioClip droneLoop;
    [SerializeField] private AudioClip musicLoop;

    [Header("Levels")]
    [SerializeField] private float nightVolume = 0.25f;
    [SerializeField] private float heartbeatMaxVolume = 0.6f;
    [SerializeField] private float droneVolume = 0.22f;
    [SerializeField] private float musicVolume = 0.45f;

    private Layer night;
    private Layer heartbeat;
    private Layer drone;
    private Layer music;
    private AudioSource oneShot;
    private float tension;
    private float targetTension;
    private float spike;
    private bool started;

    private sealed class Layer
    {
        public AudioSource Source;
        public float Level;
        public bool IsMusic;
    }

    /// <summary>Saved SFX slider value (same PlayerPrefs key as AudioSettingsOverlay).</summary>
    public static float SfxChannel => Mathf.Clamp01(PlayerPrefs.GetFloat("AudioSettings.SfxVolume", 1f));

    /// <summary>0 = calm, 1 = panic. Controls heartbeat speed and loudness.</summary>
    public float Tension
    {
        get => targetTension;
        set => targetTension = Mathf.Clamp01(value);
    }

    public void Begin()
    {
        if (started)
            return;
        started = true;
        night = Create("Night", nightLoop, false);
        heartbeat = Create("Heartbeat", heartbeatLoop, false);
        drone = Create("Drone", droneLoop, false);
        music = Create("Music", musicLoop, true);

        var oneShotObject = new GameObject("Audio OneShot");
        oneShotObject.transform.SetParent(transform, false);
        oneShot = oneShotObject.AddComponent<AudioSource>();
        oneShot.playOnAwake = false;
        oneShot.spatialBlend = 0f;
        AudioSettingsOverlay.RegisterSfxSource(oneShot);

        night.Level = nightVolume;
        Play(night);
        Play(heartbeat);
    }

    /// <summary>Starts the heartbeat again after FadeEverything (new day, new stress).</summary>
    public void ResumeHeartbeat(float maxVolume)
    {
        heartbeatMaxVolume = maxVolume;
        Play(heartbeat);
    }

    /// <summary>Short jolt of the heart, e.g. when the father stirs.</summary>
    public void Spike(float amount)
    {
        spike = Mathf.Max(spike, amount);
    }

    public void PlayOneShot(AudioClip clip, float volume = 1f)
    {
        if (clip != null && oneShot != null)
            oneShot.PlayOneShot(clip, volume);
    }

    public IEnumerator FadeDrone(float target, float duration)
    {
        yield return FadeLayer(drone, target * droneVolume, duration);
    }

    public IEnumerator FadeMusic(float target, float duration)
    {
        yield return FadeLayer(music, target * musicVolume, duration);
    }

    public IEnumerator FadeEverything(float duration)
    {
        StartCoroutine(FadeLayer(night, 0f, duration));
        StartCoroutine(FadeLayer(drone, 0f, duration));
        StartCoroutine(FadeLayer(music, 0f, duration));
        targetTension = 0f;
        float start = heartbeat != null ? heartbeatMaxVolume : 0f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            heartbeatMaxVolume = Mathf.Lerp(start, 0f, elapsed / duration);
            yield return null;
        }
        if (heartbeat != null && heartbeat.Source != null)
            heartbeat.Source.Stop();
    }

    private void Update()
    {
        // After a script reload during Play mode the layers are gone (they are not serialized): stay quiet.
        if (!started || heartbeat == null)
            return;
        spike = Mathf.MoveTowards(spike, 0f, Time.deltaTime * 0.35f);
        tension = Mathf.MoveTowards(tension, Mathf.Clamp01(targetTension + spike), Time.deltaTime * 0.5f);
        if (heartbeat.Source != null)
        {
            heartbeat.Source.pitch = Mathf.Lerp(0.85f, 1.65f, tension);
            heartbeat.Level = Mathf.Lerp(0.04f, 1f, tension) * heartbeatMaxVolume;
        }

        Apply(night);
        Apply(heartbeat);
        Apply(drone);
        Apply(music);
    }

    private static void Apply(Layer layer)
    {
        if (layer == null || layer.Source == null)
            return;
        float channel = layer.IsMusic ? AudioSettingsOverlay.MusicChannelVolume : SfxChannel;
        layer.Source.volume = layer.Level * channel;
    }

    private Layer Create(string layerName, AudioClip clip, bool isMusic)
    {
        var go = new GameObject("Audio " + layerName);
        go.transform.SetParent(transform, false);
        var source = go.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = 0f;
        return new Layer { Source = source, IsMusic = isMusic };
    }

    private static void Play(Layer layer)
    {
        if (layer?.Source != null && layer.Source.clip != null && !layer.Source.isPlaying)
            layer.Source.Play();
    }

    private static IEnumerator FadeLayer(Layer layer, float target, float duration)
    {
        if (layer == null || layer.Source == null || layer.Source.clip == null)
            yield break;
        if (target > 0f)
            Play(layer);
        float start = layer.Level;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            layer.Level = Mathf.Lerp(start, target, elapsed / duration);
            yield return null;
        }
        layer.Level = target;
        if (target <= 0f)
            layer.Source.Stop();
    }
}
