using System.Collections;
using UnityEngine;

/// <summary>Mother's story, Day 1 morning. Continues right after the night scene in the same flat:
/// alarm on the phone (first slot-app notification) → split the money into the envelopes → the ghost → leave for work.</summary>
public sealed class MotherMorningDirector : MonoBehaviour
{
    [Header("Story")]
    [SerializeField] private StoryPlayerRig rig;
    [SerializeField] private MotherNightDirector night;
    [Tooltip("Optional: the shift at the shop. If empty, the demo ends with the end card.")]
    [SerializeField] private MotherShopDirector shop;

    [Header("Systems")]
    [SerializeField] private MotherScreenFx fx;
    [SerializeField] private MotherNightLighting lighting;
    [SerializeField] private MotherAmbience ambience;
    [SerializeField] private MotherWallClock wallClock;
    [SerializeField] private MotherPhoneUI phone;
    [SerializeField] private MotherEnvelopeUI envelopes;

    [Header("Wake up at the table")]
    [SerializeField] private Camera wakeCamera;
    [SerializeField] private Transform wakeLookTarget;
    [Tooltip("Where the player stands after waking up (first person).")]
    [SerializeField] private Transform standPoint;
    [Tooltip("Night-only objects hidden in the morning: Robert, his phone, Maria's model, the handbag...")]
    [SerializeField] private GameObject[] hideInMorning = new GameObject[0];

    [Header("Envelopes")]
    [SerializeField] private MotherActionInteractable envelopeSpot;
    [SerializeField] private MotherDrawer drawer;
    [SerializeField] private Camera drawerCamera;
    [SerializeField] private string[] envelopeNames = { "RENT", "FOOD", "SCHOOL", "SINK", "LOAN" };
    [SerializeField] private int[] envelopeNeeds = { 60, 35, 25, 20, 40 };
    [Tooltip("Stress added when an envelope gets nothing (scaled by how much is missing).")]
    [SerializeField] private float[] envelopeStress = { 14f, 10f, 8f, 5f, 12f };
    [SerializeField] private int envelopeStep = 5;

    [Header("Ghost and leaving")]
    [SerializeField] private MotherGhost ghost;
    [SerializeField] private Transform ghostMorningPoint;
    [SerializeField] private Camera ghostCamera;
    [SerializeField] private MotherActionInteractable doorSpot;
    [SerializeField] private AudioSource doorSource;
    [SerializeField] private AudioClip doorOpenClip;

    [Header("Dialogue")]
    [SerializeField] private DialogueData wakeLine;
    [SerializeField] private DialogueData envelopesLine;
    [SerializeField] private DialogueData ghostLine;

    [Header("Texts")]
    [SerializeField] private string title = "MORNING";
    [SerializeField] private string subtitle = "6:45. Day 1.";
    [SerializeField] private string notificationTitle = "LUCKY SPINS";
    [SerializeField] private string notificationBody = "Maria, your 50 FREE SPINS expire today! Don't miss your lucky day.";
    [SerializeField] private string envelopeObjective = "Split the money into the envelopes.";
    [SerializeField] private string leaveObjective = "Leave for work.";
    [SerializeField] private string endTitle = "THE SHOP";
    [SerializeField] private string endHint = "8:00. The shift begins.\nNext: the cash register, the customers, and the phone that won't stop.\n\nR - replay        Enter - main menu";

    public MotherShopDirector Shop => shop;

    private bool envelopeRequested;
    private bool doorRequested;

    private void OnEnable()
    {
        if (envelopeSpot != null) envelopeSpot.Used += OnEnvelopes;
        if (doorSpot != null) doorSpot.Used += OnDoor;
    }

    private void OnDisable()
    {
        if (envelopeSpot != null) envelopeSpot.Used -= OnEnvelopes;
        if (doorSpot != null) doorSpot.Used -= OnDoor;
    }

    private void OnEnvelopes() => envelopeRequested = true;
    private void OnDoor() => doorRequested = true;

    /// <summary>Started by MotherNightDirector while the screen is black.</summary>
    public IEnumerator Run()
    {
        MotherDayState.Reset();

        // --- New day: daylight, Robert already gone, clock jumps to 6:45.
        if (lighting != null)
            lighting.Restore();
        foreach (GameObject go in hideInMorning)
            if (go != null)
                go.SetActive(false);
        if (wallClock != null)
            wallClock.SetTime(6, 44);
        if (ghost != null)
            StartCoroutine(ghost.Vanish(0.01f));

        fx.ShowTitle(title, subtitle);
        yield return new WaitForSeconds(2.6f);
        yield return fx.HideTitle(1f);

        // --- She wakes up at the table to the alarm. The first thing on the screen is the slot app.
        Vector3 wakeStart = wakeCamera != null ? wakeCamera.transform.position : Vector3.zero;
        Quaternion wakeStartRotation = wakeCamera != null ? wakeCamera.transform.rotation : Quaternion.identity;
        Shot(wakeCamera);
        StartCoroutine(phone.Show("6:45", "Friday"));
        phone.SetCard("ALARM", "Shift at 8:00", "E - Stop", new Color(0.55f, 0.75f, 1f));
        phone.StartAlarm();
        yield return fx.Fade(0f, 2f);
        yield return LiftCamera(wakeCamera, wakeStart, wakeStartRotation, 2.4f);

        yield return WaitForKey("E - Stop the alarm");
        phone.StopAlarm();
        phone.ClearCard();
        yield return phone.Hide(); // keep the dialogue box clear
        yield return PlayDialogue(wakeLine);

        // The phone buzzes again: the slot app.
        yield return new WaitForSeconds(0.4f);
        phone.SetCard(notificationTitle, notificationBody, "E - Dismiss", new Color(1f, 0.72f, 0.2f));
        StartCoroutine(phone.Show("6:46", "Friday"));
        phone.Ding();
        yield return new WaitForSeconds(0.9f);
        yield return WaitForKey("E - Dismiss");
        yield return phone.Hide();
        if (DialogueUI.Instance != null)
            DialogueUI.Instance.ShowTemporaryCenterMessage("Not now.", 1.8f);

        // --- On her feet. Status (stress / cash) appears for the rest of her day.
        MoveToStandPoint();
        EndShots();
        if (ambience != null)
        {
            ambience.ResumeHeartbeat(0.35f);
            ambience.Tension = MotherDayState.Stress / 100f * 0.6f;
        }
        fx.SetStatus(MotherDayState.Stress, MotherDayState.Money, true);
        fx.SetObjective(envelopeObjective, "E - interact");
        if (envelopeSpot != null)
            envelopeSpot.Armed = true;
        while (!envelopeRequested)
            yield return null;
        fx.SetObjective(null, null);

        // --- The envelopes. There is never enough for all of them.
        Shot(drawerCamera);
        if (drawer != null)
            yield return drawer.Open();
        int[] result = null;
        yield return envelopes.Run(MotherDayState.Money, envelopeNames, envelopeNeeds, envelopeStep, amounts => result = amounts);
        ApplyEnvelopes(result);
        fx.SetStatus(MotherDayState.Stress, MotherDayState.Money, true);
        if (ambience != null)
            ambience.Tension = MotherDayState.Stress / 100f * 0.6f;
        if (DialogueUI.Instance != null)
            DialogueUI.Instance.ShowTemporaryCenterMessage(Summary(), 3.6f);
        yield return new WaitForSeconds(3.8f);
        if (drawer != null)
            StartCoroutine(drawer.Close());
        yield return PlayDialogue(envelopesLine);

        // --- The ghost by the door: "Get through the day. Notice how much it pulls you."
        if (ghost != null && ghostMorningPoint != null)
        {
            ghost.PlaceAt(ghostMorningPoint.position);
            Shot(ghostCamera);
            yield return ghost.Appear(1.2f);
            yield return PlayDialogue(ghostLine);
            yield return ghost.Vanish(1.2f);
        }
        EndShots();

        // --- Leave for work.
        fx.SetObjective(leaveObjective, "E - interact");
        if (doorSpot != null)
            doorSpot.Armed = true;
        while (!doorRequested)
            yield return null;
        fx.SetObjective(null, null);
        if (doorSource != null && doorOpenClip != null)
            doorSource.PlayOneShot(doorOpenClip, 0.8f * MotherAmbience.SfxChannel);
        yield return fx.Fade(1f, 1.4f);
        fx.SetStatus(MotherDayState.Stress, MotherDayState.Money, false);
        if (ambience != null)
            yield return ambience.FadeEverything(1.5f);

        // --- The shift continues in the shop.
        if (shop != null)
        {
            yield return shop.Run();
            yield break;
        }
        if (night != null)
            night.ShowEndCard(endTitle, endHint);
    }

    private void ApplyEnvelopes(int[] amounts)
    {
        MotherDayState.Envelopes.Clear();
        MotherDayState.Unpaid.Clear();
        if (amounts == null)
            return;
        int total = 0;
        for (int i = 0; i < amounts.Length && i < envelopeNames.Length; i++)
        {
            total += amounts[i];
            MotherDayState.Envelopes[envelopeNames[i]] = amounts[i];
            float missing = envelopeNeeds[i] > 0 ? 1f - (float)amounts[i] / envelopeNeeds[i] : 0f;
            if (missing > 0.001f)
            {
                MotherDayState.Unpaid.Add(envelopeNames[i]);
                float weight = i < envelopeStress.Length ? envelopeStress[i] : 8f;
                MotherDayState.AddStress(missing * weight);
            }
        }
        MotherDayState.Money -= total;
    }

    private string Summary()
    {
        if (MotherDayState.Unpaid.Count == 0)
            return "Everything is covered. For once.";
        return "Not enough for: " + string.Join(", ", MotherDayState.Unpaid) + ".";
    }

    private void MoveToStandPoint()
    {
        if (rig == null || standPoint == null)
            return;
        var controller = rig.GetComponent<CharacterController>();
        if (controller != null)
            controller.enabled = false;
        rig.transform.SetPositionAndRotation(standPoint.position, Quaternion.Euler(0f, standPoint.eulerAngles.y, 0f));
        if (controller != null)
            controller.enabled = true;
    }

    private void Shot(Camera camera)
    {
        if (camera != null && rig != null)
            rig.BeginCutscene(camera);
    }

    private void EndShots()
    {
        if (rig != null)
            rig.EndCutscene();
    }

    /// <summary>From the tabletop (head on her arms) up to sitting, looking at the kitchen.</summary>
    private IEnumerator LiftCamera(Camera camera, Vector3 startPosition, Quaternion startRotation, float duration)
    {
        if (camera == null)
            yield break;
        Vector3 endPosition = startPosition + Vector3.up * 0.7f;
        Vector3 look = wakeLookTarget != null ? wakeLookTarget.position : endPosition + camera.transform.forward;
        Quaternion endRotation = Quaternion.LookRotation(look - endPosition, Vector3.up);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            camera.transform.SetPositionAndRotation(Vector3.Lerp(startPosition, endPosition, t),
                Quaternion.Slerp(startRotation, endRotation, t));
            yield return null;
        }
    }

    private IEnumerator WaitForKey(string promptText)
    {
        DialogueUI ui = DialogueUI.Instance;
        yield return null;
        if (ui != null)
            ui.SetPromptVisible(this, true, promptText);
        while (!(Input.GetKeyDown(KeyCode.E) && !AudioSettingsOverlay.IsOpen))
            yield return null;
        if (ui != null)
            ui.SetPromptVisible(this, false);
        yield return null;
    }

    private static IEnumerator PlayDialogue(DialogueData dialogue)
    {
        DialogueUI ui = DialogueUI.Instance;
        if (dialogue == null || ui == null)
            yield break;
        while (ui.IsDialogueOpen)
            yield return null;
        bool finished = false;
        if (!ui.StartDialogue(dialogue, true, () => finished = true))
            yield break;
        while (!finished)
            yield return null;
        yield return null;
    }
}
