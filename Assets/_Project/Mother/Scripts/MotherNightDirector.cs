using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Mother's story, Cutscene 01 ("Night"). Drives the whole demo:
/// door intro → sneaking past Robert → drawer with envelopes → the ghost → conversation at the table → ending.
/// Runs only when the scene's StoryPlayerRig belongs to the Mother story.</summary>
public sealed class MotherNightDirector : MonoBehaviour
{
    [Header("Story")]
    [SerializeField] private StoryId story = StoryId.Mother;
    [SerializeField] private StoryPlayerRig rig;

    [Header("Systems")]
    [SerializeField] private MotherScreenFx fx;
    [SerializeField] private MotherNightLighting lighting;
    [SerializeField] private MotherAmbience ambience;
    [SerializeField] private MotherNoiseMeter noise;
    [SerializeField] private MotherWallClock wallClock;

    [Header("Intro: the front door")]
    [SerializeField] private Camera introCamera;
    [SerializeField] private Transform introCameraEnd;
    [SerializeField] private MotherDoor frontDoor;
    [SerializeField] private Light hallwayLight;
    [SerializeField] private float hallwayIntensity = 6f;
    [SerializeField] private MotherPose motherModel;
    [Tooltip("Hidden when starting from the Shop checkpoint (Robert on the couch, Maria's model).")]
    [SerializeField] private GameObject father;
    [SerializeField] private GameObject maria;
    [Tooltip("Where Maria appears in the open doorway.")]
    [SerializeField] private Transform doorwayPoint;
    [Tooltip("Where she stops after walking in.")]
    [SerializeField] private Transform entryEndPoint;
    [SerializeField] private float entryWalkDuration = 2.8f;
    [SerializeField] private GameObject heldShoes;
    [SerializeField] private AudioSource doorSource;
    [SerializeField] private AudioClip doorOpenClip;
    [SerializeField] private AudioClip doorCloseClip;

    [Header("Drawer")]
    [SerializeField] private MotherDrawer drawer;
    [SerializeField] private Camera drawerCamera;

    [Header("Ghost")]
    [SerializeField] private MotherGhost ghost;
    [SerializeField] private Transform ghostAppearPoint;
    [SerializeField] private Transform ghostTablePoint;
    [SerializeField] private Camera turnCamera;
    [SerializeField] private AudioClip ghostAppearClip;

    [Header("Table")]
    [Tooltip("Where Maria's pelvis sits; its forward axis faces the table.")]
    [SerializeField] private Transform motherSeat;
    [SerializeField] private Camera tableWideCamera;
    [SerializeField] private Camera tableMotherCamera;
    [SerializeField] private Camera tableGhostCamera;

    [Header("Checkpoint")]
    [Tooltip("Where Play starts. Set it from Tools > The Visitor > Mother > Play from ...")]
    [SerializeField] private MotherCheckpoint startFrom = MotherCheckpoint.Night;

    [Header("Next")]
    [Tooltip("Optional: the morning after. If empty, the demo ends with the end card.")]
    [SerializeField] private MotherMorningDirector morning;
    [SerializeField] private MotherShoppingDirector shopping;
    [SerializeField] private MotherWalkHomeDirector wayHome;
    [SerializeField] private MotherDinnerDirector dinner;

    [Header("Dialogue")]
    [SerializeField] private DialogueData drawerLine;
    [SerializeField] private DialogueData ghostFirstLine;
    [SerializeField] private DialogueData ghostReveal;
    [SerializeField] private DialogueData tableTalk;
    [SerializeField] private DialogueData ending;

    [Header("Texts")]
    [SerializeField] private string title = "MARIA";
    [SerializeField] private string subtitle = "Night. Third time this week.";
    [SerializeField] private string objective = "Put the money back in the kitchen drawer.";
    [SerializeField] private string objectiveHint = "Don't wake him.  CTRL - sneak   E - interact";
    [SerializeField] private string moneyMessage = "€ 12.40 left in the tin. There should be € 380.";
    [SerializeField] private string endTitle = "To be continued…";
    [SerializeField] private string endHint = "Next: Day 1. The shop, the bills, and the casino on her way home.\n\nR - replay        Enter - main menu";
    [SerializeField] private string mainMenuScene = "MainMenu";

    private bool drawerRequested;
    private bool waitingForEndInput;
    private Camera currentShot;

    public static MotherNightDirector Instance { get; private set; }

    /// <summary>True while the player walks freely through the flat.</summary>
    public bool IsFreeRoam { get; private set; }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void OnEnable()
    {
        if (drawer != null)
            drawer.Requested += OnDrawerRequested;
    }

    private void OnDisable()
    {
        if (drawer != null)
            drawer.Requested -= OnDrawerRequested;
    }

    private void Start()
    {
        if (rig == null || !StoryAccess.Allows(this, story))
        {
            Debug.LogWarning("MotherNightDirector: scene is not running the Mother story, the night sequence is skipped.", this);
            return;
        }
        StartCoroutine(startFrom == MotherCheckpoint.Night ? Run() : RunFromCheckpoint(startFrom));
    }

    /// <summary>Skips straight to a later part of Maria's day with typical values for stress and money.</summary>
    private IEnumerator RunFromCheckpoint(MotherCheckpoint checkpoint)
    {
        fx.BlackAlpha = 1f;
        if (motherModel != null)
            motherModel.gameObject.SetActive(false);
        if (ambience != null)
        {
            ambience.Begin();
            StartCoroutine(ambience.FadeEverything(0.05f));
        }
        yield return null;
        Debug.Log($"Mother: starting from checkpoint {checkpoint}.", this);

        if (checkpoint == MotherCheckpoint.Morning && morning != null)
        {
            yield return morning.Run();
            yield break;
        }

        MotherShopDirector shop = morning != null ? morning.Shop : null;
        if (checkpoint == MotherCheckpoint.Shop && shop != null)
        {
            // State as after a typical morning: rent and loan paid in part, little cash, quite stressed.
            MotherDayState.Reset();
            MotherDayState.Stress = 66f;
            MotherDayState.Money = 12.40f;
            MotherDayState.Unpaid.AddRange(new[] { "SCHOOL", "SINK" });
            if (lighting != null)
                lighting.Restore();
            foreach (GameObject go in new[] { father, maria })
                if (go != null)
                    go.SetActive(false);
            yield return shop.Run();
            yield break;
        }
        if (checkpoint >= MotherCheckpoint.Shopping)
        {
            // State as after a typical shift: paid, a few spins, the FOOD envelope half full.
            MotherDayState.Reset();
            MotherDayState.Stress = 58f;
            MotherDayState.Money = 52.40f;
            MotherDayState.FoodEnvelope = 30;
            MotherDayState.Unpaid.AddRange(new[] { "SCHOOL", "SINK" });
            MotherDayState.Spins = 4;
            MotherDayState.FreeSpins = 0;
            MotherDayState.SpentOnSlots = 10f;
            MotherDayState.ShiftPay = 42f;
            if (lighting != null)
                lighting.Restore();
            foreach (GameObject go in new[] { father, maria })
                if (go != null)
                    go.SetActive(false);
            if (checkpoint >= MotherCheckpoint.WayHome)
            {
                MotherDayState.DinnerQuality = 6;
                MotherDayState.SpentOnFood = 14.5f;
                MotherDayState.FoodEnvelope = 16;
                MotherDayState.BoughtTreat = true;
            }
            if (checkpoint == MotherCheckpoint.Shopping && shopping != null)
            {
                yield return shopping.Run();
                yield break;
            }
            if (checkpoint == MotherCheckpoint.WayHome && wayHome != null)
            {
                yield return wayHome.Run();
                yield break;
            }
            if (checkpoint == MotherCheckpoint.Dinner && dinner != null)
            {
                MotherDayState.AtTable = true;
                yield return dinner.Run();
                yield break;
            }
        }
        Debug.LogWarning("Mother: checkpoint not available, starting from the night.", this);
        StartCoroutine(Run());
    }

    private void Update()
    {
        if (!waitingForEndInput || AudioSettingsOverlay.IsOpen)
            return;
        if (Input.GetKeyDown(KeyCode.R))
            Replay();
        else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            SceneManager.LoadScene(mainMenuScene);
    }

    /// <summary>Reloads this scene. In the Editor it works even when Demo Kiko is not in Build Settings.</summary>
    private void Replay()
    {
#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(gameObject.scene.path,
            new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadScene(gameObject.scene.name);
#endif
    }

    private void OnDrawerRequested()
    {
        drawerRequested = true;
    }

    private IEnumerator Run()
    {
        // --- Setup: night, sounds, black screen.
        if (lighting != null)
            lighting.Apply();
        if (ambience != null)
        {
            ambience.Begin();
            ambience.Tension = 0.1f;
        }
        fx.BlackAlpha = 1f;
        if (hallwayLight != null)
            hallwayLight.intensity = 0f;
        if (frontDoor != null)
            frontDoor.SetOpen(0f);
        PlaceMotherInDoorway();
        Shot(introCamera);

        // --- Title card over black.
        yield return new WaitForSeconds(0.6f);
        fx.ShowTitle(title, subtitle);
        yield return new WaitForSeconds(3.2f);
        yield return fx.HideTitle(1.2f);

        // --- Dark kitchen. The clock, the sink, Robert snoring. Then the door opens slowly.
        Vector3 cameraStart = introCamera != null ? introCamera.transform.position : Vector3.zero;
        Quaternion cameraStartRotation = introCamera != null ? introCamera.transform.rotation : Quaternion.identity;
        StartCoroutine(PushCamera(introCamera, cameraStart, cameraStartRotation, introCameraEnd, 9.5f));
        yield return fx.Fade(0f, 2.5f);
        yield return new WaitForSeconds(1.3f);

        PlayDoor(doorOpenClip, 0.9f);
        if (frontDoor != null)
            StartCoroutine(frontDoor.Animate(1f, 3.4f));
        StartCoroutine(FadeLight(hallwayLight, hallwayIntensity, 2.4f));
        if (ambience != null)
            ambience.Tension = 0.3f;

        // She appears in the half-open doorway and steps in, shoes in one hand, coins in the other.
        // Wait until the door is almost fully open so its leaf does not cut through her.
        yield return new WaitForSeconds(2.9f);
        if (motherModel != null)
        {
            motherModel.gameObject.SetActive(true);
            motherModel.Apply(MotherPosePreset.StandingCountingCoins);
        }
        yield return new WaitForSeconds(0.3f);
        yield return WalkIn();
        yield return new WaitForSeconds(1.4f);

        // --- She steps in. Cut to her eyes; the door closes behind her as quietly as possible.
        yield return fx.Fade(1f, 0.9f);
        if (motherModel != null)
            motherModel.gameObject.SetActive(false);
        if (frontDoor != null)
            frontDoor.SetOpen(0f);
        if (hallwayLight != null)
            hallwayLight.intensity = 0f;
        PlayDoor(doorCloseClip, 0.35f);
        EndShots();
        yield return new WaitForSeconds(0.5f);
        yield return fx.Fade(0f, 1.2f);

        // --- Free roam: sneak to the drawer.
        fx.SetObjective(objective, objectiveHint);
        IsFreeRoam = true;
        if (noise != null)
            noise.Active = true;
        while (!drawerRequested)
            yield return null;
        IsFreeRoam = false;
        if (noise != null)
            noise.Active = false;
        fx.SetObjective(null, null);

        // --- The drawer: envelopes, the receipt underneath, the coins back. Far fewer than there should be.
        Shot(drawerCamera);
        if (drawer != null)
        {
            yield return drawer.Open();
            yield return WaitForInteract("E - Hide the receipt");
            yield return drawer.HideReceipt();
            yield return WaitForInteract("E - Put the coins back");
            yield return drawer.ReturnCoins();
        }
        if (ambience != null)
            ambience.Tension = 0.85f;
        if (wallClock != null)
            wallClock.Loud = true;
        if (DialogueUI.Instance != null)
            DialogueUI.Instance.ShowTemporaryCenterMessage(moneyMessage, 3.4f);
        yield return new WaitForSeconds(3.8f);
        yield return PlayDialogue(drawerLine);

        // --- "Third time this week. I counted."
        if (lighting != null)
            StartCoroutine(lighting.Flicker(1.6f));
        if (ambience != null)
            StartCoroutine(ambience.FadeDrone(1f, 2f));
        yield return PlayDialogue(ghostFirstLine);

        // --- She freezes and turns. The ghost is standing in her kitchen.
        if (turnCamera != null && drawerCamera != null)
            turnCamera.transform.SetPositionAndRotation(drawerCamera.transform.position, drawerCamera.transform.rotation);
        Shot(turnCamera);
        if (ghost != null && ghostAppearPoint != null)
            ghost.PlaceAt(ghostAppearPoint.position);
        if (ambience != null)
        {
            ambience.PlayOneShot(ghostAppearClip, 0.9f);
            ambience.Tension = 1f;
        }
        if (ghost != null)
            StartCoroutine(ghost.Appear(1.4f));
        // Ghost points mark the centre of the sprite; the face is a little above it.
        Vector3 ghostHead = ghostAppearPoint != null ? ghostAppearPoint.position + Vector3.up * 0.8f : Vector3.zero;
        yield return TurnCamera(turnCamera, ghostHead, 1.1f, 0.35f);
        yield return new WaitForSeconds(0.6f);
        yield return PlayDialogue(ghostReveal);

        // --- Mother says nothing. She sits down at the table.
        if (ambience != null)
            ambience.Tension = 0.45f;
        yield return fx.Fade(1f, 1.1f);
        if (wallClock != null)
            wallClock.Loud = false;
        if (drawer != null)
            StartCoroutine(drawer.Close());
        SitMotherAtTable();
        if (ghost != null && ghostTablePoint != null)
            ghost.PlaceAt(ghostTablePoint.position);
        if (ambience != null)
            StartCoroutine(ambience.FadeMusic(1f, 4f));
        Shot(tableWideCamera);
        yield return new WaitForSeconds(0.8f);
        yield return fx.Fade(0f, 1.4f);
        yield return new WaitForSeconds(1.2f);

        yield return PlayDialogue(tableTalk, followSpeakers: true);

        // --- She rests her head on her arms.
        Shot(tableWideCamera);
        if (motherModel != null)
            motherModel.BlendTo(MotherPosePreset.SittingSlumped, 2.6f);
        if (ambience != null)
            ambience.Tension = 0.2f;
        yield return new WaitForSeconds(2.8f);
        yield return PlayDialogue(ending);

        // --- Black. To be continued.
        if (ambience != null)
            StartCoroutine(ambience.FadeEverything(3f));
        if (ghost != null)
            StartCoroutine(ghost.Vanish(2f));
        yield return fx.Fade(1f, 2.6f);
        yield return new WaitForSeconds(0.8f);

        // --- The next morning continues in the same flat.
        if (morning != null)
        {
            yield return morning.Run();
            yield break;
        }
        ShowEndCard(endTitle, endHint);
    }

    /// <summary>Final card of the demo; R replays, Enter goes to the main menu.</summary>
    public void ShowEndCard(string cardTitle, string cardHint)
    {
        fx.ShowTitle(cardTitle, cardHint);
        waitingForEndInput = true;
    }

    /// <summary>Puts Maria in the doorway, hidden until the door has opened.</summary>
    private void PlaceMotherInDoorway()
    {
        if (motherModel == null)
            return;
        if (doorwayPoint != null)
            motherModel.transform.SetPositionAndRotation(doorwayPoint.position, doorwayPoint.rotation);
        if (heldShoes != null)
            heldShoes.SetActive(true);
        motherModel.gameObject.SetActive(false);
    }

    private IEnumerator WalkIn()
    {
        if (motherModel == null || doorwayPoint == null || entryEndPoint == null)
            yield break;
        Transform body = motherModel.transform;
        Vector3 start = doorwayPoint.position;
        Vector3 end = entryEndPoint.position;
        if (frontDoor != null)
        {
            // Step a little away from the hinge side, where the open door leaf stands.
            Vector3 lateral = Vector3.ProjectOnPlane(start - frontDoor.Hinge, end - start);
            lateral.y = 0f;
            if (lateral.sqrMagnitude > 0.0001f)
            {
                start += lateral.normalized * 0.15f;
                end += lateral.normalized * 0.15f;
            }
        }
        body.position = start;
        float elapsed = 0f;
        while (elapsed < entryWalkDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / entryWalkDuration;
            // Ease in and out so the steps start and stop softly.
            motherModel.WalkAmount = Mathf.Clamp01(Mathf.Min(t * 5f, (1f - t) * 4f));
            body.position = Vector3.Lerp(start, end, Mathf.SmoothStep(0f, 1f, t))
                + Vector3.up * (Mathf.Abs(Mathf.Sin(t * entryWalkDuration * Mathf.PI * 1.6f)) * 0.03f * motherModel.WalkAmount);
            yield return null;
        }
        motherModel.WalkAmount = 0f;
        body.position = end;
    }

    private void SitMotherAtTable()
    {
        if (motherModel == null || motherSeat == null)
            return;
        motherModel.gameObject.SetActive(true);
        if (heldShoes != null)
            heldShoes.SetActive(false);
        motherModel.transform.SetPositionAndRotation(motherSeat.position, motherSeat.rotation);
        motherModel.Apply(MotherPosePreset.Sitting);
        // Move the whole body so that the pelvis lands on the seat point.
        Vector3 offset = motherSeat.position - motherModel.BonePosition("bip Pelvis");
        motherModel.transform.position += offset;
    }

    private void Shot(Camera camera)
    {
        if (camera == null || rig == null)
            return;
        currentShot = camera;
        rig.BeginCutscene(camera);
    }

    private void EndShots()
    {
        currentShot = null;
        if (rig != null)
            rig.EndCutscene();
    }

    private IEnumerator PlayDialogue(DialogueData dialogue, bool followSpeakers = false)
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
        {
            if (followSpeakers)
                FollowSpeaker(ui);
            yield return null;
        }
        // Let the key press that closed the dialogue pass before the next prompt reads E.
        yield return null;
    }

    /// <summary>Shot / reverse shot during the table conversation.</summary>
    private void FollowSpeaker(DialogueUI ui)
    {
        DialogueData data = ui.CurrentDialogue;
        int index = ui.CurrentLineIndex;
        if (data == null || data.lines == null || index < 0 || index >= data.lines.Length)
            return;
        bool ghostSpeaks = data.lines[index].speakerName == "Ghost";
        Camera wanted = ghostSpeaks ? tableGhostCamera : tableMotherCamera;
        if (wanted != null && wanted != currentShot)
            Shot(wanted);
    }

    private IEnumerator WaitForInteract(string promptText)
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

    private void PlayDoor(AudioClip clip, float volume)
    {
        if (doorSource != null && clip != null)
            doorSource.PlayOneShot(clip, volume * MotherAmbience.SfxChannel);
    }

    private static IEnumerator FadeLight(Light light, float target, float duration)
    {
        if (light == null)
            yield break;
        float start = light.intensity;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            light.intensity = Mathf.Lerp(start, target, elapsed / duration);
            yield return null;
        }
        light.intensity = target;
    }

    private static IEnumerator PushCamera(Camera camera, Vector3 startPosition, Quaternion startRotation, Transform end, float duration)
    {
        if (camera == null || end == null)
            yield break;
        float elapsed = 0f;
        while (elapsed < duration && camera.enabled)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            camera.transform.SetPositionAndRotation(Vector3.Lerp(startPosition, end.position, t),
                Quaternion.Slerp(startRotation, end.rotation, t));
            yield return null;
        }
    }

    private static IEnumerator TurnCamera(Camera camera, Vector3 target, float duration, float rise)
    {
        if (camera == null)
            yield break;
        Transform view = camera.transform;
        Vector3 startPosition = view.position;
        Vector3 endPosition = startPosition + Vector3.up * rise;
        Quaternion startRotation = view.rotation;
        Quaternion endRotation = Quaternion.LookRotation(target - endPosition, Vector3.up);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            view.SetPositionAndRotation(Vector3.Lerp(startPosition, endPosition, t), Quaternion.Slerp(startRotation, endRotation, t));
            yield return null;
        }
    }
}
