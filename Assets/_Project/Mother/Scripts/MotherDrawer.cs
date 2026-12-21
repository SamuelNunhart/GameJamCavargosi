using System;
using System.Collections;
using UnityEngine;

/// <summary>The kitchen drawer with the RENT, FOOD, SCHOOL, SINK and LOAN envelopes.
/// Free-roam interaction requests the drawer sequence; the director then drives Open, HideReceipt and ReturnCoins.</summary>
public sealed class MotherDrawer : MonoBehaviour
{
    [Header("Story ownership")]
    [SerializeField] private StoryId story = StoryId.Mother;
    [SerializeField] private StoryPlayerRig playerRig;
    [SerializeField] private Transform focusPoint;
    [SerializeField] private float interactionDistance = 3.4f;
    [SerializeField] private string prompt = "E - Put the money away";

    [Header("Drawer")]
    [SerializeField] private Transform slide;
    [SerializeField] private Vector3 openOffset = new Vector3(0f, 0f, 0.6f);
    [SerializeField] private float slideDuration = 0.9f;

    [Header("Contents")]
    [SerializeField] private Transform handPoint;
    [SerializeField] private Transform receipt;
    [SerializeField] private Transform receiptHiddenPoint;
    [SerializeField] private Transform[] coins = new Transform[0];
    [SerializeField] private Transform coinTarget;

    [Header("Audio")]
    [SerializeField] private AudioSource source;
    [SerializeField] private AudioClip slideClip;
    [SerializeField] private AudioClip paperClip;
    [SerializeField] private AudioClip[] coinClips = new AudioClip[0];

    private Vector3 closedLocal;
    private bool requested;

    /// <summary>Raised once when the player chooses to put the money away.</summary>
    public event Action Requested;

    private void Awake()
    {
        if (slide != null)
            closedLocal = slide.localPosition;
        if (receipt != null)
            receipt.gameObject.SetActive(false);
        foreach (Transform coin in coins)
            if (coin != null)
                coin.gameObject.SetActive(false);
    }

    private void Start()
    {
        if (source != null)
            AudioSettingsOverlay.RegisterSfxSource(source);
    }

    private bool CanReach()
    {
        if (requested || !isActiveAndEnabled || !StoryAccess.Allows(this, story) || playerRig == null || !playerRig.CanInteract)
            return false;
        if (MotherNightDirector.Instance != null && !MotherNightDirector.Instance.IsFreeRoam)
            return false;
        if (DialogueUI.Instance == null || DialogueUI.Instance.IsDialogueOpen)
            return false;
        Camera view = playerRig.ActiveCamera;
        if (view == null)
            return false;
        Vector3 target = focusPoint != null ? focusPoint.position : transform.position;
        Vector3 delta = target - view.transform.position;
        if (delta.sqrMagnitude > interactionDistance * interactionDistance ||
            Vector3.Dot(view.transform.forward, delta.normalized) < 0.45f)
            return false;
        if (Physics.Raycast(view.transform.position, delta.normalized, out RaycastHit hit, delta.magnitude,
                ~0, QueryTriggerInteraction.Ignore))
            return hit.transform == transform || hit.transform.IsChildOf(transform);
        return true;
    }

    private void LateUpdate()
    {
        if (DialogueUI.Instance == null || requested)
            return;
        bool available = CanReach();
        DialogueUI.Instance.SetPromptVisible(this, available, prompt);
        if (available && Input.GetKeyDown(KeyCode.E) && !Input.GetKeyDown(KeyCode.Escape))
        {
            requested = true;
            DialogueUI.Instance.SetPromptVisible(this, false);
            Requested?.Invoke();
        }
    }

    public IEnumerator Open()
    {
        Play(slideClip, 0.9f);
        yield return Slide(closedLocal, closedLocal + LocalOffset(), slideDuration);
    }

    public IEnumerator Close()
    {
        Play(slideClip, 0.6f);
        yield return Slide(slide != null ? slide.localPosition : closedLocal, closedLocal, slideDuration * 0.8f);
    }

    /// <summary>The crumpled receipt goes under the envelopes, where nobody looks.</summary>
    public IEnumerator HideReceipt()
    {
        if (receipt == null || receiptHiddenPoint == null)
            yield break;
        receipt.gameObject.SetActive(true);
        Play(paperClip, 1f);
        yield return Move(receipt, handPoint != null ? handPoint.position : receipt.position, receiptHiddenPoint.position,
            receiptHiddenPoint.rotation, 1.1f);
        receipt.SetParent(slide, true);
    }

    /// <summary>Coins drop one by one into the tin. There are far fewer than there should be.</summary>
    public IEnumerator ReturnCoins()
    {
        for (int i = 0; i < coins.Length; i++)
        {
            Transform coin = coins[i];
            if (coin == null || coinTarget == null)
                continue;
            coin.gameObject.SetActive(true);
            Vector3 jitter = new Vector3(UnityEngine.Random.Range(-0.04f, 0.04f), 0.012f * i, UnityEngine.Random.Range(-0.04f, 0.04f));
            Vector3 start = handPoint != null ? handPoint.position + jitter * 0.5f : coin.position;
            yield return Move(coin, start, coinTarget.position + jitter,
                Quaternion.Euler(UnityEngine.Random.Range(-8f, 8f), UnityEngine.Random.Range(0f, 360f), 0f), 0.28f);
            coin.SetParent(slide, true);
            if (coinClips.Length > 0)
                Play(coinClips[i % coinClips.Length], 0.8f);
            yield return new WaitForSeconds(i < 2 ? 0.45f : 0.25f);
        }
    }

    private Vector3 LocalOffset()
    {
        if (slide == null || slide.parent == null)
            return openOffset;
        return slide.parent.InverseTransformVector(openOffset);
    }

    private IEnumerator Slide(Vector3 from, Vector3 to, float duration)
    {
        if (slide == null)
            yield break;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            slide.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / duration));
            yield return null;
        }
        slide.localPosition = to;
    }

    private static IEnumerator Move(Transform item, Vector3 from, Vector3 to, Quaternion rotation, float duration)
    {
        Quaternion startRotation = item.rotation;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            item.position = Vector3.Lerp(from, to, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.06f;
            item.rotation = Quaternion.Slerp(startRotation, rotation, t);
            yield return null;
        }
        item.SetPositionAndRotation(to, rotation);
    }

    private void Play(AudioClip clip, float volume)
    {
        if (source != null && clip != null)
            source.PlayOneShot(clip, volume);
    }
}
