using UnityEngine;

/// <summary>Uneven glow of a cracked phone screen lying on the floor.</summary>
[RequireComponent(typeof(Light))]
public sealed class MotherFlickerLight : MonoBehaviour
{
    [SerializeField] private float baseIntensity = 1f;
    [SerializeField] private float speed = 3f;
    [SerializeField] private float dropoutChance = 0.02f;

    private Light target;
    private float dropout;

    private void Awake()
    {
        target = GetComponent<Light>();
    }

    private void Update()
    {
        if (dropout > 0f)
        {
            dropout -= Time.deltaTime;
            target.intensity = baseIntensity * 0.1f;
            return;
        }
        if (Random.value < dropoutChance * Time.deltaTime * 60f * 0.05f)
            dropout = Random.Range(0.05f, 0.2f);
        target.intensity = baseIntensity * (0.75f + 0.25f * Mathf.PerlinNoise(Time.time * speed, 0.3f));
    }
}
