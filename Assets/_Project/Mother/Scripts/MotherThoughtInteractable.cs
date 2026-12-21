using UnityEngine;

/// <summary>Optional object Maria can look at while sneaking through the flat (phone, bottle, sink).
/// Same reach rules as the father's interactions: distance, view direction and an unobstructed raycast.</summary>
public sealed class MotherThoughtInteractable : MonoBehaviour
{
    [Header("Story ownership")]
    [SerializeField] private StoryId story = StoryId.Mother;
    [SerializeField] private StoryPlayerRig playerRig;
    [SerializeField] private Transform focusPoint;
    [SerializeField] private DialogueData dialogue;
    [SerializeField] private float interactionDistance = 3.2f;
    [SerializeField] private string prompt = "E - Look";
    [SerializeField] private bool onlyOnce = true;

    private bool used;
    private int lastFinishedFrame = -1;

    private bool IsAvailable()
    {
        if (!isActiveAndEnabled || !StoryAccess.Allows(this, story) || (onlyOnce && used))
            return false;
        if (MotherNightDirector.Instance != null && !MotherNightDirector.Instance.IsFreeRoam)
            return false;
        DialogueUI ui = DialogueUI.Instance;
        if (ui == null || playerRig == null || Time.frameCount == lastFinishedFrame || !playerRig.CanInteract || ui.IsDialogueOpen)
            return false;
        Camera view = playerRig.ActiveCamera;
        if (view == null)
            return false;
        Vector3 target = focusPoint != null ? focusPoint.position : transform.position;
        Vector3 delta = target - view.transform.position;
        if (delta.sqrMagnitude > interactionDistance * interactionDistance ||
            Vector3.Dot(view.transform.forward, delta.normalized) < 0.5f)
            return false;
        if (Physics.Raycast(view.transform.position, delta.normalized, out RaycastHit hit, delta.magnitude,
                ~0, QueryTriggerInteraction.Ignore))
            return hit.transform == transform || hit.transform.IsChildOf(transform);
        return true;
    }

    private void LateUpdate()
    {
        if (DialogueUI.Instance == null)
            return;
        bool available = IsAvailable();
        DialogueUI.Instance.SetPromptVisible(this, available, prompt);
        if (available && Input.GetKeyDown(KeyCode.E) && !Input.GetKeyDown(KeyCode.Escape))
        {
            used = DialogueUI.Instance.StartDialogue(dialogue, true, () => lastFinishedFrame = Time.frameCount) || used;
        }
    }

    private void OnDisable()
    {
        if (DialogueUI.Instance != null)
            DialogueUI.Instance.SetPromptVisible(this, false);
    }
}
