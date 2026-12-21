using UnityEngine;

/// <summary>"Trying not to make a sound": walking near the sleeping father fills a noise meter, sneaking (Ctrl) barely does.
/// A full meter makes him stir. Also plays Maria's footsteps and drives the heartbeat tension.</summary>
public sealed class MotherNoiseMeter : MonoBehaviour
{
    [SerializeField] private CharacterController player;
    [SerializeField] private MotherSleepingFather father;
    [SerializeField] private MotherScreenFx fx;
    [SerializeField] private MotherAmbience ambience;

    [Header("Noise")]
    [SerializeField] private float hearingRadius = 7f;
    [SerializeField] private float walkNoisePerSecond = 0.45f;
    [SerializeField] private float sneakNoisePerSecond = 0.06f;
    [SerializeField] private float quietDecayPerSecond = 0.3f;
    [SerializeField] private KeyCode sneakKey = KeyCode.LeftControl;

    [Header("Footsteps")]
    [SerializeField] private AudioClip[] footsteps;
    [SerializeField] private float walkStride = 1.3f;
    [SerializeField] private float sneakStride = 0.9f;
    [SerializeField] private float walkStepVolume = 0.4f;
    [SerializeField] private float sneakStepVolume = 0.08f;

    private AudioSource steps;
    private float noise;
    private float travelled;
    private Vector3 lastPosition;
    private bool active;

    public bool Active
    {
        get => active;
        set
        {
            active = value;
            if (player != null)
                lastPosition = player.transform.position;
            if (!active && fx != null)
                fx.SetNoise(noise, 0f);
        }
    }

    private void Awake()
    {
        var stepObject = new GameObject("Audio Footsteps");
        stepObject.transform.SetParent(transform, false);
        steps = stepObject.AddComponent<AudioSource>();
        steps.playOnAwake = false;
        steps.spatialBlend = 0f;
        AudioSettingsOverlay.RegisterSfxSource(steps);
    }

    private void Update()
    {
        if (!active || player == null)
        {
            if (fx != null)
                fx.SetNoise(noise, 0f);
            return;
        }

        Vector3 position = player.transform.position;
        Vector3 delta = position - lastPosition;
        delta.y = 0f;
        lastPosition = position;
        float speed = Time.deltaTime > 0f ? delta.magnitude / Time.deltaTime : 0f;
        bool moving = speed > 0.4f;
        bool sneaking = Input.GetKey(sneakKey);

        if (moving)
        {
            travelled += delta.magnitude;
            if (travelled >= (sneaking ? sneakStride : walkStride))
            {
                travelled = 0f;
                PlayStep(sneaking ? sneakStepVolume : walkStepVolume);
            }
        }

        float proximity = 0f;
        if (father != null)
        {
            Vector3 toFather = father.transform.position - position;
            toFather.y = 0f;
            proximity = 1f - Mathf.Clamp01((toFather.magnitude - 1.5f) / Mathf.Max(0.1f, hearingRadius - 1.5f));
        }

        if (moving)
            noise += (sneaking ? sneakNoisePerSecond : walkNoisePerSecond) * proximity * Time.deltaTime;
        else
            noise -= quietDecayPerSecond * Time.deltaTime;
        noise = Mathf.Clamp01(noise);

        if (noise >= 1f && father != null && !father.IsStirring)
        {
            father.Stir();
            if (ambience != null)
                ambience.Spike(0.6f);
            noise = 0.35f;
        }

        if (fx != null)
            fx.SetNoise(noise, proximity > 0.05f ? 1f : 0f);
        if (ambience != null)
            ambience.Tension = 0.12f + 0.55f * noise + 0.15f * proximity;
    }

    private void PlayStep(float volume)
    {
        if (footsteps == null || footsteps.Length == 0)
            return;
        AudioClip clip = footsteps[Random.Range(0, footsteps.Length)];
        if (clip == null)
            return;
        steps.pitch = Random.Range(0.92f, 1.06f);
        steps.PlayOneShot(clip, volume);
    }
}
