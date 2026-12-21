using System.Collections;
using UnityEngine;

/// <summary>Robert asleep on the couch: snores, breathes (via MotherPose) and stirs when Maria is too loud.</summary>
public sealed class MotherSleepingFather : MonoBehaviour
{
    [SerializeField] private MotherPose pose;
    [SerializeField] private AudioSource snore;
    [SerializeField] private float snoreVolume = 0.3f;
    [SerializeField] private string[] mumbles =
    {
        "Robert: Mmh… Maria…?",
        "Robert: …two shots… just two…",
        "Robert mumbles something and goes still."
    };

    private int stirCount;

    public bool IsStirring { get; private set; }

    private void Start()
    {
        if (snore != null)
        {
            snore.volume = snoreVolume * MotherAmbience.SfxChannel;
            snore.loop = true;
            snore.Play();
        }
    }

    /// <summary>Turns over and mumbles. Never wakes up: the scene has no fail state.</summary>
    public void Stir()
    {
        if (!IsStirring && isActiveAndEnabled)
            StartCoroutine(StirRoutine());
    }

    private IEnumerator StirRoutine()
    {
        IsStirring = true;
        if (snore != null)
            snore.Pause();

        if (DialogueUI.Instance != null && mumbles.Length > 0)
            DialogueUI.Instance.ShowTemporaryCenterMessage(mumbles[Mathf.Min(stirCount, mumbles.Length - 1)], 2.6f);
        stirCount++;

        Transform body = pose != null ? pose.transform : transform;
        Vector3 pivot = pose != null ? pose.BonePosition("bip Pelvis") : body.position;
        Vector3 axis = body.up;
        Vector3 startPosition = body.position;
        Quaternion startRotation = body.rotation;

        yield return Roll(body, pivot, axis, startPosition, startRotation, 0f, 12f, 0.45f);
        yield return new WaitForSeconds(1.8f);
        yield return Roll(body, pivot, axis, startPosition, startRotation, 12f, 0f, 1.2f);

        if (snore != null)
        {
            snore.volume = snoreVolume * MotherAmbience.SfxChannel;
            snore.UnPause();
        }
        IsStirring = false;
    }

    private static IEnumerator Roll(Transform body, Vector3 pivot, Vector3 axis, Vector3 position, Quaternion rotation,
        float from, float to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float angle = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / duration));
            body.SetPositionAndRotation(position, rotation);
            body.RotateAround(pivot, axis, angle);
            yield return null;
        }
        body.SetPositionAndRotation(position, rotation);
        body.RotateAround(pivot, axis, to);
    }
}
