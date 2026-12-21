using System;
using UnityEngine;

/// <summary>A one-shot "E - do something" spot that a director arms when it is needed
/// (the envelopes in the morning, the front door when leaving for work).</summary>
public sealed class MotherActionInteractable : MonoBehaviour
{
    [Header("Story ownership")]
    [SerializeField] private StoryId story = StoryId.Mother;
    [SerializeField] private StoryPlayerRig playerRig;
    [SerializeField] private Transform focusPoint;
    [SerializeField] private float interactionDistance = 3.4f;
    [SerializeField] private string prompt = "E - Interact";
    [Tooltip("How directly the player must look at the spot (dot of view and direction, 1 = straight at it).")]
    [SerializeField] private float minFacingDot = 0.45f;
    [Tooltip("If > 0: the player must stand in front of the spot (its forward side), at most this far to the left/right.")]
    [SerializeField] private float frontHalfWidth;

    private Collider[] colliders = new Collider[0];
    private bool armed;

    /// <summary>Only an armed spot shows its prompt and reacts to E. Using it disarms it.
    /// Its colliders exist only while armed, so a disarmed spot never blocks other interactions
    /// (the morning envelope spot sits right in front of the night drawer).</summary>
    public bool Armed
    {
        get => armed;
        set
        {
            armed = value;
            foreach (Collider c in colliders)
                if (c != null)
                    c.enabled = value;
        }
    }

    private void Awake()
    {
        colliders = GetComponentsInChildren<Collider>(true);
        Armed = false;
    }

    public event Action Used;

    private bool CanReach()
    {
        if (!Armed || !isActiveAndEnabled || !StoryAccess.Allows(this, story) || playerRig == null || !playerRig.CanInteract)
            return false;
        if (DialogueUI.Instance == null || DialogueUI.Instance.IsDialogueOpen)
            return false;
        Camera view = playerRig.ActiveCamera;
        if (view == null)
            return false;
        Vector3 target = focusPoint != null ? focusPoint.position : transform.position;
        Vector3 delta = target - view.transform.position;
        if (delta.sqrMagnitude > interactionDistance * interactionDistance ||
            Vector3.Dot(view.transform.forward, delta.normalized) < minFacingDot)
            return false;
        if (frontHalfWidth > 0f)
        {
            // Shelf signs: only when she stands right in front of this one, not from the side.
            Vector3 local = transform.InverseTransformPoint(view.transform.position);
            if (local.z < 0.2f || Mathf.Abs(local.x) > frontHalfWidth)
                return false;
        }
        if (Physics.Raycast(view.transform.position, delta.normalized, out RaycastHit hit, delta.magnitude + 0.1f,
                ~0, QueryTriggerInteraction.Ignore))
            return hit.transform == transform || hit.transform.IsChildOf(transform);
        return true;
    }

    private void LateUpdate()
    {
        if (DialogueUI.Instance == null)
            return;
        bool available = CanReach();
        DialogueUI.Instance.SetPromptVisible(this, available, prompt);
        if (available && Input.GetKeyDown(KeyCode.E) && !AudioSettingsOverlay.IsOpen)
        {
            Armed = false;
            DialogueUI.Instance.SetPromptVisible(this, false);
            Used?.Invoke();
        }
    }

    private void OnDisable()
    {
        if (DialogueUI.Instance != null)
            DialogueUI.Instance.SetPromptVisible(this, false);
    }
}
