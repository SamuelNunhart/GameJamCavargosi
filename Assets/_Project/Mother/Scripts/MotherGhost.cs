using System.Collections;
using UnityEngine;

/// <summary>The hand-drawn ghost sprite used in the mother's scene: fades in with a flicker, hovers and always faces the active camera.</summary>
public sealed class MotherGhost : MonoBehaviour
{
    [SerializeField] private SpriteRenderer sprite;
    [SerializeField] private Light glow;
    [SerializeField] private float glowIntensity = 3f;
    [SerializeField] private float hoverHeight = 0.06f;
    [SerializeField] private float hoverSpeed = 0.9f;

    private float visibility;
    private Vector3 anchor;
    private Color baseColor = Color.white;

    private void Awake()
    {
        if (sprite != null)
            baseColor = sprite.color;
        anchor = transform.position;
        SetVisibility(0f);
    }

    /// <summary>Moves the ghost to a new resting point (used between shots).</summary>
    public void PlaceAt(Vector3 position)
    {
        anchor = position;
        transform.position = position;
    }

    public IEnumerator Appear(float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            // Flickers on like a failing bulb before it settles.
            float flicker = t < 0.7f ? (Mathf.PerlinNoise(Time.time * 25f, 3.1f) > 0.5f ? 1f : 0.15f) : 1f;
            SetVisibility(Mathf.Clamp01(t * 1.3f) * flicker);
            yield return null;
        }
        SetVisibility(1f);
    }

    public IEnumerator Vanish(float duration)
    {
        float start = visibility;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            SetVisibility(Mathf.Lerp(start, 0f, elapsed / duration));
            yield return null;
        }
        SetVisibility(0f);
    }

    private void LateUpdate()
    {
        if (visibility <= 0f)
            return;

        transform.position = anchor + Vector3.up * (Mathf.Sin(Time.time * hoverSpeed) * hoverHeight);

        Camera view = StoryPlayerRig.Instance != null ? StoryPlayerRig.Instance.ActiveCamera : Camera.main;
        if (view != null)
        {
            Vector3 toCamera = view.transform.position - transform.position;
            toCamera.y = 0f;
            if (toCamera.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(-toCamera.normalized, Vector3.up);
        }

        if (sprite != null)
        {
            float shimmer = 0.9f + 0.1f * Mathf.PerlinNoise(Time.time * 2f, 0.7f);
            sprite.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * visibility * shimmer);
        }
        if (glow != null)
            glow.intensity = glowIntensity * visibility * (0.85f + 0.15f * Mathf.Sin(Time.time * 1.7f));
    }

    private void SetVisibility(float value)
    {
        visibility = Mathf.Clamp01(value);
        if (sprite != null)
        {
            sprite.enabled = visibility > 0f;
            sprite.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * visibility);
        }
        if (glow != null)
        {
            glow.enabled = visibility > 0f;
            glow.intensity = glowIntensity * visibility;
        }
    }
}
