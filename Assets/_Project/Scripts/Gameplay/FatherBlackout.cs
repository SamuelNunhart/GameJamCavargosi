using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Circuit = FatherPowerPuzzle.Circuit;

/// <summary>Handles Father's day progression, blackouts and chapter exit.</summary>
public sealed class FatherBlackout : MonoBehaviour
{
    [SerializeField] private FatherFridgeInteractable fridge;
    [SerializeField] private FatherSinkRepair sinkRepair;
    [SerializeField] private StoryPlayerRig playerRig;
    [SerializeField] private PlayerControlLocker controlLocker;
    [SerializeField, Min(0f)] private float wakeCameraDrop = 1.15f;
    [SerializeField] private TMP_Text dayCounter;
    [Header("Day 1 cutscene")]
    [SerializeField] private Transform fridgeShot;
    [SerializeField] private Transform sinkShot;
    [SerializeField] private FatherAlcoholIndicator alcoholIndicator;
    [SerializeField] private DialogueData openingAtStart;
    [SerializeField] private DialogueData openingAtFridge;
    [SerializeField] private DialogueData openingAtSink;
    [SerializeField] private DialogueData openingBeforeBlackout;
    [SerializeField] private DialogueData firstMorningDialogue;
    [SerializeField] private FatherOpeningPresentation scriptedOpening;
    [System.Serializable]
    private struct CircuitLight
    {
        public Light light;
        public Circuit circuit;
    }

    [Header("Demo power outage")]
    [SerializeField] private CircuitLight[] outageLights = System.Array.Empty<CircuitLight>();
    [SerializeField] private DialogueData powerOutageDialogue;
    [SerializeField] private Renderer powerRoomDoor;
    [SerializeField] private bool allowEarlyFuseControl;
    [SerializeField] private bool useBlackoutFall;
    [Header("End of day")]
    [SerializeField] private Renderer sleepDoor;
    [SerializeField] private Renderer sleepDoorBacking;
    [SerializeField] private bool allowSleepingWithoutWork;
    [SerializeField] private DialogueData timeToSleepDialogue;
    [SerializeField] private DialogueData[] sleepReminderVariations = System.Array.Empty<DialogueData>();
    [SerializeField] private DialogueData dishesReminderDialogue;
    [SerializeField] private DialogueData idleTaskNoteDialogue;
    [Header("Chapter ending")]
    [SerializeField] private DialogueData soberEnding;
    [SerializeField] private DialogueData soberUnfinishedEnding;
    [SerializeField] private DialogueData goodEnding;
    [SerializeField] private DialogueData mixedEnding;
    [SerializeField] private DialogueData roughEnding;

    public const int BlackoutBeerCount = 4;
    internal const int PowerOutageDay = 4;
    private const int OpeningBeerCount = 2;
    private const int FinalDay = 5;
    private const float SleepReminderDistance = .9f;
    private const float IdleHintSeconds = 30f;
    private const string MainMenuScene = "MainMenu";
    private CanvasGroup overlay;
    private TextMeshProUGUI caption;
    private Coroutine sequence;
    private Transform view;
    private Vector3 standingCameraPosition;
    private Quaternion standingCameraRotation;
    private float standingCameraHeight;
    private bool openingCameraMoved;
    private bool cameraLowered;
    private DialogueUI openingDialogueUI;
    private bool[] lightsBeforeOutage;
    private Light outageFill;
    private Circuit poweredCircuits = Circuit.All;
    private bool announcePowerOutage;
    private bool powerRoomDoorTargetOpen;
    private float powerRoomDoorProgress;
    private Pose closedPowerRoomDoorPose;
    private Vector3 powerRoomDoorHinge;
    private Pose closedSleepDoorPose;
    private Vector3? workFinishedPosition;
    private int sleepReminderIndex;
    private bool waitingForDishes;
    private int dishesReminderEndedFrame = -1;
    private float idleSeconds;
    private bool taskNoteHintSeen;
    private bool drankDuringPlayableDays;

    public int Day { get; private set; } = 1;
    internal bool ReadyToSleep { get; private set; }
    internal bool HasFinishedMainJob => ReadyToSleep || waitingForDishes;
    internal bool DishesReminderEndedThisFrame => dishesReminderEndedFrame == Time.frameCount;
    internal bool CanUseFuseBoxBeforeOutage => allowEarlyFuseControl && Day > 1 && Day < PowerOutageDay;
    internal bool CanGoToSleep => sleepDoor != null && Day > 1 &&
        (ReadyToSleep || allowSleepingWithoutWork);
    public int DaysRemaining => FinalDay - Day + 1;
    internal FatherOpeningPresentation WorkPresentation => scriptedOpening;

    private void Start()
    {
        UpdateDayCounter();
        if (fridge == null || playerRig == null || playerRig.GameplayCamera == null || controlLocker == null ||
            !StoryAccess.Allows(this, StoryId.Father)) return;

        view = playerRig.GameplayCamera.transform;
        standingCameraPosition = view.localPosition;
        standingCameraRotation = view.localRotation;
        standingCameraHeight = view.position.y;
        fridge.SetDrunkenness(OpeningBeerCount);
        if (scriptedOpening != null)
        {
            scriptedOpening.ShowCloggedSink();
            openingDialogueUI = DialogueUI.Instance;
            if (openingDialogueUI != null)
                openingDialogueUI.ContinuePressedWithoutDialogue += FastForwardOpening;
        }
        controlLocker.AcquireLock();
        sequence = StartCoroutine(PlayOpening());
    }

#if UNITY_EDITOR // DEBUG-ONLY: remove before release; see docs/debug-skips.md
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.BackQuote) && !DebugSkipOpening())
            DebugSkipDay();
    }

    private bool DebugSkipDay()
    {
        if (Day == 1 || sequence != null || view == null || gameObject.scene.name != "Demo Burzon" ||
            !StoryAccess.Allows(this, StoryId.Father) || !playerRig.CanInteract ||
            DialogueUI.Instance?.IsDialogueOpen == true)
            return false;

        controlLocker.AcquireLock();
        sequence = StartCoroutine(ShowNextDay(recordCompletion: false));
        return true;
    }

    public bool DebugSkipOpening()
    {
        if (sequence == null || AudioSettingsOverlay.IsOpen || (Day != 1 && !(Day == 2 && cameraLowered)))
            return false;

        StopCoroutine(sequence);
        fridge.DebugFinishOpeningPickups(fridgeShot != null ? fridgeShot.position : view.position,
            scriptedOpening != null ? 1 : BlackoutBeerCount - OpeningBeerCount);
        DialogueUI ui = DialogueUI.Instance;
        DialogueData dialogue = ui != null ? ui.CurrentDialogue : null;
        if (dialogue != null && (dialogue == openingAtStart || dialogue == openingAtFridge ||
                                 dialogue == openingAtSink || dialogue == openingBeforeBlackout ||
                                 (scriptedOpening != null && scriptedOpening.OwnsDialogue(dialogue))))
            ui.DebugFinishConversation();

        if (Day == 1) TryAdvanceDay();
        if (alcoholIndicator != null) alcoholIndicator.DebugResetAfterOpening();
        ReturnToStartingView();
        FinishWakeup(true);
        return true;
    }
#endif

    private void OnEnable()
    {
        if (fridge != null) fridge.BeerDrunk += OnBeerDrunk;
        if (sinkRepair != null) sinkRepair.RepairCompleted += OnWorkCompleted;
    }

    private void OnDisable()
    {
        if (fridge != null) fridge.BeerDrunk -= OnBeerDrunk;
        if (sinkRepair != null) sinkRepair.RepairCompleted -= OnWorkCompleted;
        RestorePower();
        SetReadyToSleep(false);
        DialogueUI.Instance?.SetPromptVisible(this, false);
        if (sequence == null) return;
        StopCoroutine(sequence);
        EndSequence();
    }

    private void OnDestroy()
    {
        if (overlay != null) Destroy(overlay.gameObject);
    }

    private void FastForwardOpening() => scriptedOpening.FastForward = true;

    private void OnBeerDrunk(int count)
    {
        if (Day > 1) drankDuringPlayableDays = true;
        if (sequence == null && scriptedOpening != null)
            scriptedOpening.SetGameplayDistortion(playerRig.GameplayCamera, count);
        if (count == BlackoutBeerCount) BeginBlackout();
    }

    private IEnumerator PlayOpening()
    {
        if (scriptedOpening != null)
        {
            yield return PlayScriptedOpening();
            yield break;
        }

        // Scenes without the revised opening use the original sequence.
        yield return WaitForBlackoutBeat(.65f);
        yield return PlayOpeningDialogue(openingAtStart);

        yield return CutTo(fridgeShot);
        yield return DrinkAtFridge();
        yield return PlayOpeningDialogue(openingAtFridge);

        yield return CutTo(sinkShot);
        if (sinkShot != null) yield return InspectSink();
        yield return PlayOpeningDialogue(openingAtSink);

        yield return CutTo(fridgeShot);
        yield return DrinkAtFridge();
        yield return PlayOpeningDialogue(openingBeforeBlackout);
        yield return BlackOut(0f);
    }

    private IEnumerator PlayScriptedOpening()
    {
        EnsureOverlay();
        overlay.gameObject.SetActive(true);
        overlay.alpha = 1f;
        yield return ShowDayCard();
        yield return CutTo(sinkShot, startFromBlack: true,
            onBlack: () => scriptedOpening.SetVision(playerRig.GameplayCamera, OpeningBeerCount));
        yield return PlayOpeningDialogue(openingAtStart);
        yield return PlaySinkRepairShot(firstAttempt: true);
        yield return PlayOpeningDialogue(scriptedOpening.FirstRepairReaction);
        yield return StandUpFromSink();

        scriptedOpening.CloseSinkDoors();
        yield return WalkToFridge();
        yield return DrinkAtFridge(DrinkBeerOnCamera, showBeer: beer => scriptedOpening.TakeBeer(beer, view));
        yield return PlayOpeningDialogue(openingAtFridge);

        yield return PlaySinkRepairShot(firstAttempt: false);
        yield return PlayOpeningDialogue(openingAtSink);

        yield return CutTo(fridgeShot, onBlack: scriptedOpening.CloseSinkDoors);
        yield return DrinkAtFridge(PourAndDrinkShot, () => scriptedOpening.TakeVodka(view));
        yield return PlayOpeningDialogue(openingBeforeBlackout);
        yield return CutTo(scriptedOpening.CouchShot, onBlack: () =>
        {
            scriptedOpening.ShowCouch();
            scriptedOpening.PositionForCollapse(view);
        });
        yield return scriptedOpening.CollapseOntoCouch(view);
        yield return WakeWithGhost();
        yield return PlayOpeningDialogue(scriptedOpening.GhostArrival);
        yield return scriptedOpening.ShowPhone(view);
        yield return scriptedOpening.FailPin();
        yield return PlayOpeningDialogue(scriptedOpening.FirstPinReply, scriptedOpening.FailPin(.7f));
        yield return scriptedOpening.DropPhone(view);
        yield return PlayOpeningDialogue(scriptedOpening.GhostConfrontation);
        yield return BlackOut(0f, scriptedNight: true);
    }

    private IEnumerator WakeWithGhost()
    {
        yield return Fade(0f, 1f, .45f);
        yield return WaitForBlackoutBeat(4f);
        scriptedOpening.SetNight(playerRig.GameplayCamera);
        yield return Fade(1f, .28f, .55f);
        yield return scriptedOpening.RevealGhost();
        yield return scriptedOpening.WakeOnCouch(view);
        yield return Fade(.28f, 0f, .35f);
    }

    private IEnumerator PlaySinkRepairShot(bool firstAttempt)
    {
        yield return CutTo(scriptedOpening.SinkRepairShot);
        yield return scriptedOpening.OpenSinkDoors();
        yield return scriptedOpening.TryRepairWithWrench(firstAttempt);
    }

    private IEnumerator StandUpFromSink()
    {
        if (sinkShot == null) yield break;
        Vector3 crouchingPosition = view.position;
        Quaternion crouchingRotation = view.rotation;
        Vector3 standingPosition = new Vector3(sinkShot.position.x, standingCameraHeight, sinkShot.position.z);
        const float duration = .85f;
        for (float elapsed = 0f; elapsed < duration && StepTime != float.MaxValue; elapsed += StepTime)
        {
            float blend = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            view.SetPositionAndRotation(Vector3.Lerp(crouchingPosition, standingPosition, blend),
                Quaternion.Slerp(crouchingRotation, sinkShot.rotation, blend));
            yield return null;
        }
        view.SetPositionAndRotation(standingPosition, sinkShot.rotation);
        yield return WaitForBlackoutBeat(.18f);
    }

    private IEnumerator WalkToFridge()
    {
        if (fridgeShot == null) yield break;

        Vector3 start = view.position;
        Vector3 destination = new Vector3(fridgeShot.position.x, start.y, fridgeShot.position.z);
        Quaternion fridgeFacing = Quaternion.LookRotation(Vector3.ProjectOnPlane(fridgeShot.forward, Vector3.up));
        Vector3 fridgeRight = fridgeFacing * Vector3.right;
        float sideOffset = Mathf.Clamp(Vector3.Dot(start - destination, fridgeRight), -.7f, .7f);
        Vector3 approachPoint = destination + fridgeRight * sideOffset;
        Quaternion startRotation = view.rotation;
        float walkTime = Vector3.Distance(start, approachPoint) / .95f;
        for (float elapsed = 0f; elapsed < walkTime && StepTime != float.MaxValue; elapsed += StepTime)
        {
            float progress = elapsed / walkTime;
            float turn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .8f, progress));
            view.SetPositionAndRotation(
                Vector3.Lerp(start, approachPoint, Mathf.SmoothStep(0f, 1f, progress)),
                Quaternion.Slerp(startRotation, fridgeFacing, turn));
            yield return null;
        }
        view.SetPositionAndRotation(approachPoint, fridgeFacing);

        float slideTime = Mathf.Abs(sideOffset) / 1.05f;
        for (float elapsed = 0f; elapsed < slideTime && StepTime != float.MaxValue; elapsed += StepTime)
        {
            view.position = Vector3.Lerp(approachPoint, destination, Mathf.SmoothStep(0f, 1f, elapsed / slideTime));
            yield return null;
        }
        view.SetPositionAndRotation(destination, fridgeFacing);

        const float lookDownTime = .65f;
        for (float elapsed = 0f; elapsed < lookDownTime && StepTime != float.MaxValue; elapsed += StepTime)
        {
            float blend = Mathf.SmoothStep(0f, 1f, elapsed / lookDownTime);
            view.SetPositionAndRotation(Vector3.Lerp(destination, fridgeShot.position, blend),
                Quaternion.Slerp(fridgeFacing, fridgeShot.rotation, blend));
            yield return null;
        }
        SnapTo(fridgeShot);
    }

    private IEnumerator PourAndDrinkShot()
    {
        yield return scriptedOpening.TakeCup(view);
        yield return RaiseCameraForDrink();
        yield return PlayOpeningDialogue(scriptedOpening.BeforeShot);
        yield return scriptedOpening.PourAndDrink(view);
    }

    private IEnumerator DrinkBeerOnCamera()
    {
        yield return RaiseCameraForDrink();
        yield return scriptedOpening.DrinkBeer(view);
    }

    private IEnumerator PlayOpeningDialogue(DialogueData dialogue, IEnumerator duringDialogue = null)
    {
        DialogueUI ui = DialogueUI.Instance;
        bool started = dialogue != null && ui != null &&
            ui.StartDialogue(new DialogueRequest(dialogue, autoAdvance: true, allowManualAdvance: scriptedOpening != null));

        if (started && scriptedOpening != null) scriptedOpening.FastForward = false;
        if (duringDialogue != null) yield return duringDialogue;
        if (!started) yield break;
        while (ui.CurrentDialogue == dialogue && ui.IsDialogueOpen) yield return null;
    }

    private IEnumerator CutTo(Transform shot, bool startFromBlack = false, System.Action onBlack = null)
    {
        if (shot == null) yield break;
        EnsureOverlay();
        overlay.gameObject.SetActive(true);
        if (!startFromBlack) yield return Fade(0f, 1f, .32f);
        else overlay.alpha = 1f;
        SnapTo(shot);
        onBlack?.Invoke();
        yield return Fade(1f, 0f, .35f);
    }

    private void SnapTo(Transform shot)
    {
        openingCameraMoved = true;
        view.SetPositionAndRotation(shot.position, shot.rotation);
    }

    private IEnumerator InspectSink()
    {
        Vector3 start = view.position;
        Vector3 lean = view.forward * .12f + Vector3.down * .04f;
        const float duration = 1.25f;
        for (float elapsed = 0f; elapsed < duration && StepTime != float.MaxValue; elapsed += StepTime)
        {
            view.position = start + lean * Mathf.Sin(Mathf.PI * elapsed / duration);
            yield return null;
        }
        view.position = start;
    }

    private IEnumerator DrinkAtFridge(System.Func<IEnumerator> beforeDrink = null,
        System.Func<IEnumerator> takeShotProps = null, System.Func<Transform, IEnumerator> showBeer = null)
    {
        int before = fridge.BeersDrunk;
        yield return fridge.DrinkForOpening(view, beforeDrink ?? RaiseCameraForDrink, takeShotProps, showBeer,
            scriptedOpening != null ? () => StepTime : null);
        if (fridge.BeersDrunk <= before) yield break;

        if (alcoholIndicator != null) alcoholIndicator.EmphasizeDrink();
        if (scriptedOpening != null)
            yield return scriptedOpening.EaseIntoVision(playerRig.GameplayCamera, fridge.BeersDrunk);
        else
            yield return WaitForBlackoutBeat(1.1f);
    }

    private IEnumerator RaiseCameraForDrink()
    {
        Vector3 start = view.position;
        Vector3 standing = new Vector3(start.x, standingCameraHeight, start.z);
        const float duration = .75f;
        for (float elapsed = 0f; elapsed < duration && StepTime != float.MaxValue; elapsed += StepTime)
        {
            view.position = Vector3.Lerp(start, standing, Mathf.SmoothStep(0f, 1f, elapsed / duration));
            yield return null;
        }
        view.position = standing;
        yield return WaitForBlackoutBeat(.2f);
    }

    private void BeginBlackout()
    {
        if (sequence != null || playerRig == null || controlLocker == null ||
            playerRig.GameplayCamera == null || !StoryAccess.Allows(this, StoryId.Father)) return;

        controlLocker.AcquireLock();
        if (sinkRepair != null) sinkRepair.InterruptRepair();
        sequence = StartCoroutine(BlackOut(useBlackoutFall ? .75f : 1.8f));
    }

    private void OnWorkCompleted()
    {
        if (sequence != null || controlLocker == null || !StoryAccess.Allows(this, StoryId.Father)) return;
        if (sinkRepair.ActiveJob == FatherSinkRepair.Job.Dishes && !waitingForDishes) return;
        if (sinkRepair.ActiveJob == FatherSinkRepair.Job.Sink && scriptedOpening != null)
            scriptedOpening.ApplySinkResult(sinkRepair.Result);
        if (sleepDoor != null)
        {
            waitingForDishes = dishesReminderDialogue != null && sinkRepair.HasPendingDishes;
            if (waitingForDishes)
            {
                DialogueUI.Instance?.StartDialogue(new DialogueRequest(dishesReminderDialogue,
                    onFinished: () => dishesReminderEndedFrame = Time.frameCount,
                    autoAdvance: true, allowManualAdvance: true));
                return;
            }

            SetReadyToSleep(true);
            workFinishedPosition = playerRig.transform.position;
            return;
        }

        if (scriptedOpening == null && TryAdvanceDay()) return;

        controlLocker.AcquireLock();
        sequence = StartCoroutine(scriptedOpening != null ? ShowNextDay() : ReturnToMenu());
    }

    private IEnumerator BlackOut(float leadIn, bool scriptedNight = false)
    {
        yield return WaitForBlackoutBeat(leadIn);
        EnsureOverlay();
        caption.text = string.Empty;
        overlay.alpha = 0f;
        overlay.gameObject.SetActive(true);
        if (useBlackoutFall && Day > 1 && !scriptedNight)
            yield return FallIntoBlackout();
        else
        {
            yield return Fade(0f, 1f, .65f);
            if (!scriptedNight) caption.text = "I drank too much.";
            yield return WaitForBlackoutBeat(1.8f);
        }

        bool openingBlackout = Day == 1;
        if (!TryAdvanceDay())
        {
            yield return ReturnToMenu();
            yield break;
        }

        if (scriptedNight) scriptedOpening.Clear();
        ReturnToStartingView();
        Vector3 drop = Vector3.down * wakeCameraDrop;
        if (view.parent != null) drop = view.parent.InverseTransformVector(drop);
        Vector3 wakingPosition = standingCameraPosition + drop;
        view.localPosition = wakingPosition;
        cameraLowered = true;

        if (scriptedOpening != null)
            yield return ShowDayCard();
        else
        {
            caption.text = $"Day {Day}\nI lost a day.";
            yield return WaitForBlackoutBeat(2.3f);
        }
        yield return Fade(1f, 0f, .7f);
        yield return WaitForBlackoutBeat(.45f);

        const float riseTime = 1.1f;
        for (float elapsed = 0f; elapsed < riseTime && StepTime != float.MaxValue; elapsed += StepTime)
        {
            view.localPosition = Vector3.Lerp(wakingPosition, standingCameraPosition,
                Mathf.SmoothStep(0f, 1f, elapsed / riseTime));
            yield return null;
        }

        if (announcePowerOutage) yield return PlayOpeningDialogue(powerOutageDialogue);
        FinishWakeup(openingBlackout);
    }

    private IEnumerator FallIntoBlackout()
    {
        Pose rest = new Pose(view.localPosition, view.localRotation);
        const float duration = 1.35f;
        for (float elapsed = 0f; elapsed < duration && StepTime != float.MaxValue; elapsed += StepTime)
        {
            float sag = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .96f, elapsed / duration));
            view.SetLocalPositionAndRotation(rest.position + new Vector3(.045f, -.55f, .08f) * sag,
                rest.rotation * Quaternion.Euler(13f * sag, 0f, -12f * sag));
            overlay.alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.23f, duration, elapsed));
            yield return null;
        }
        overlay.alpha = 1f;
        view.SetLocalPositionAndRotation(rest.position, rest.rotation);

        yield return WaitForBlackoutBeat(.32f);
        caption.alpha = 0f;
        caption.text = "I drank too much.";
        yield return FadeBlackoutCaption(0f, 1f, .45f);
        yield return WaitForBlackoutBeat(1.3f);
        yield return FadeBlackoutCaption(1f, 0f, .45f);
        caption.text = string.Empty;
        caption.alpha = 1f;
        yield return WaitForBlackoutBeat(.28f);
    }

    private IEnumerator FadeBlackoutCaption(float from, float to, float duration)
    {
        for (float elapsed = 0f; elapsed < duration && StepTime != float.MaxValue; elapsed += StepTime)
        {
            caption.alpha = Mathf.SmoothStep(from, to, elapsed / duration);
            yield return null;
        }
        caption.alpha = to;
    }

    private IEnumerator ShowNextDay(bool wakeAtStart = false, bool recordCompletion = true)
    {
        EnsureOverlay();
        caption.text = string.Empty;
        overlay.gameObject.SetActive(true);
        yield return Fade(0f, 1f, .5f);
        yield return null; // Render a fully black frame before changing the day or the lights.
        if (!TryAdvanceDay())
        {
            yield return ReturnToMenu(recordCompletion);
            yield break;
        }
        if (wakeAtStart) ReturnToStartingView();
        yield return ShowDayCard();
        yield return Fade(1f, 0f, .7f);
        if (announcePowerOutage) yield return PlayOpeningDialogue(powerOutageDialogue);
        EndSequence();
    }

    private IEnumerator ShowDayCard()
    {
        string remaining = Day == FinalDay ? "Last day" : $"{DaysRemaining} days remaining";
        caption.text = $"Day {Day}\n<size=70%>{remaining}</size>";
        yield return WaitForBlackoutBeat(2.3f);
        caption.text = string.Empty;
    }

    private void ReturnToStartingView()
    {
        RestoreOpeningCamera();
        playerRig.ReturnToStart();
        view = playerRig.GameplayCamera.transform;
    }

    private void FinishWakeup(bool openingBlackout)
    {
        if (openingBlackout && firstMorningDialogue != null)
            DialogueUI.Instance?.StartDialogue(new DialogueRequest(firstMorningDialogue,
                lockPlayerControls: true, autoAdvance: true, allowManualAdvance: true));
        EndSequence();
    }

    private bool TryAdvanceDay()
    {
        waitingForDishes = false;
        SetReadyToSleep(false);
        if (Day >= FinalDay) return false;

        Day++;
        announcePowerOutage = false;
        if (fridge != null) fridge.SetDrunkenness(0);
        if (scriptedOpening != null) scriptedOpening.ClearVision();
        if (Day == PowerOutageDay && sinkRepair != null && sinkRepair.HasChapterJobs)
        {
            announcePowerOutage = poweredCircuits != Circuit.None;
            sinkRepair.AddPowerTask();
            SetPoweredCircuits(Circuit.None);
        }
        sinkRepair?.UpdatePowerChecklist(poweredCircuits, startOfDay: true);
        UpdateDayCounter();
        return true;
    }

    private IEnumerator ReturnToMenu(bool recordCompletion = true)
    {
        EnsureOverlay();
        caption.text = string.Empty;
        overlay.gameObject.SetActive(true);
        if (overlay.alpha < 1f) yield return Fade(overlay.alpha, 1f, .55f);

        DialogueData ending = ChooseEnding();
        if (ending != null && scriptedOpening != null && scriptedOpening.CouchShot != null)
        {
            scriptedOpening.ClearVision();
            SnapTo(scriptedOpening.CouchShot);
            yield return Fade(1f, 0f, .8f);
            yield return PlayOpeningDialogue(ending);
            yield return Fade(0f, 1f, .85f);
        }

        if (recordCompletion) StoryChapterProgress.MarkCompleted(StoryId.Father);
        RestorePower();
        SceneManager.LoadScene(MainMenuScene);
    }

    private DialogueData ChooseEnding()
    {
        if (sinkRepair == null || !sinkRepair.HasChapterJobs) return null;

        bool goodWeek = sinkRepair.CompletedJobs == 4 && sinkRepair.CleanJobs >= 3;
        if (!drankDuringPlayableDays) return goodWeek ? soberEnding : soberUnfinishedEnding;
        if (goodWeek) return goodEnding;
        return sinkRepair.CompletedJobs >= 2 ? mixedEnding : roughEnding;
    }

    internal void SetPoweredCircuits(Circuit circuits)
    {
        CapturePowerBaseline();
        poweredCircuits = circuits;
        for (int i = 0; i < outageLights.Length; i++)
        {
            CircuitLight entry = outageLights[i];
            if (entry.light != null)
                entry.light.enabled = lightsBeforeOutage[i] && (circuits & entry.circuit) != 0;
        }
        if (outageFill != null) outageFill.enabled = circuits != Circuit.All;
        bool kitchenPowered = (circuits & Circuit.Kitchen) != 0;
        scriptedOpening?.SetSinkLighting(kitchenPowered);
        if (fridge != null) fridge.SetKitchenPower(kitchenPowered);
        sinkRepair?.UpdatePowerChecklist(circuits, startOfDay: false);
    }

    private void CapturePowerBaseline()
    {
        if (lightsBeforeOutage != null) return;
        lightsBeforeOutage = new bool[outageLights.Length];
        for (int i = 0; i < outageLights.Length; i++)
        {
            Light light = outageLights[i].light;
            if (light != null) lightsBeforeOutage[i] = light.enabled;
        }

        outageFill = new GameObject("Outage Ambient Fill").AddComponent<Light>();
        outageFill.transform.SetParent(transform, false);
        outageFill.transform.rotation = Quaternion.Euler(57f, 55f, 0f);
        outageFill.type = LightType.Directional;
        outageFill.color = new Color(.63f, .73f, .90f);
        outageFill.intensity = .18f;
    }

    private void LateUpdate()
    {
        if (powerRoomDoor == null && sleepDoor == null) return;
        MovePowerRoomDoor();
        DialogueUI ui = DialogueUI.Instance;
        if (ui == null) return;

        bool canInteract = sequence == null && playerRig.CanInteract && !ui.IsDialogueOpen &&
            (fridge == null || !fridge.IsPickingUpBeer);
        if (canInteract && !Input.GetKeyDown(KeyCode.E) && !Input.GetKeyDown(KeyCode.Escape) &&
            TryPlaySleepReminder(ui))
        {
            ui.SetPromptVisible(this, false);
            return;
        }

        if (TryPlayTaskNoteHint(ui, canInteract)) return;

        bool wantsSleep = false;
        bool wantsPowerRoom = false;
        if (canInteract && InteractionAim.TryCreate(playerRig, 2f, out InteractionAim aim))
        {
            wantsSleep = CanGoToSleep && IsAimingAtSleepDoor(aim);
            wantsPowerRoom = powerRoomDoor != null && aim.Sees(powerRoomDoor.transform);
        }

        ui.SetPromptVisible(this, wantsSleep || wantsPowerRoom,
            wantsSleep ? (ReadyToSleep ? "E - Go to sleep" : "E - Sleep and end the day") :
            powerRoomDoorTargetOpen ? "E - Close the power room" : "E - Open the power room");
        if ((!wantsSleep && !wantsPowerRoom) || !Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Escape))
            return;

        ui.SetPromptVisible(this, false);
        if (wantsSleep) GoToSleep();
        else TogglePowerRoomDoor();
    }

    private bool IsAimingAtSleepDoor(InteractionAim aim)
    {
        if (sleepDoor == null) return false;
        if (aim.Sees(sleepDoor.transform)) return true;

        // The black backing has no collider. Test its visible surface without blocking movement.
        return sleepDoorBacking != null && sleepDoorBacking.bounds.IntersectRay(aim.Ray, out float distance) &&
            aim.Reaches(distance);
    }

    internal void MarkTaskNoteRead() => taskNoteHintSeen = true;

    private bool TryPlayTaskNoteHint(DialogueUI ui, bool canInteract)
    {
        if (Day < 2 || taskNoteHintSeen || idleTaskNoteDialogue == null) return false;
        if (!canInteract || Input.anyKey || Input.GetAxisRaw("Mouse X") != 0f ||
            Input.GetAxisRaw("Mouse Y") != 0f)
        {
            idleSeconds = 0f;
            return false;
        }

        idleSeconds += Time.unscaledDeltaTime;
        if (idleSeconds < IdleHintSeconds) return false;

        taskNoteHintSeen = ui.StartDialogue(
            new DialogueRequest(idleTaskNoteDialogue, autoAdvance: true, allowManualAdvance: true));
        return taskNoteHintSeen;
    }

    private bool TryPlaySleepReminder(DialogueUI ui)
    {
        if (!workFinishedPosition.HasValue || timeToSleepDialogue == null) return false;

        Vector3 offset = playerRig.transform.position - workFinishedPosition.Value;
        offset.y = 0f;
        if (offset.sqrMagnitude < SleepReminderDistance * SleepReminderDistance) return false;

        DialogueData reminder = sleepReminderIndex == 0 ? timeToSleepDialogue :
            sleepReminderVariations[sleepReminderIndex - 1];
        if (!ui.StartDialogue(new DialogueRequest(reminder ?? timeToSleepDialogue,
                autoAdvance: true, allowManualAdvance: true))) return false;

        workFinishedPosition = null;
        sleepReminderIndex = (sleepReminderIndex + 1) % (sleepReminderVariations.Length + 1);
        return true;
    }

    private void GoToSleep()
    {
        if (!CanGoToSleep) return;
        controlLocker.AcquireLock();
        sequence = StartCoroutine(ShowNextDay(wakeAtStart: true));
    }

    private void SetReadyToSleep(bool ready)
    {
        if (ReadyToSleep == ready) return;
        ReadyToSleep = ready;
        if (sleepDoor == null) return;

        Transform leaf = sleepDoor.transform;
        if (!ready)
        {
            workFinishedPosition = null;
            leaf.SetPositionAndRotation(closedSleepDoorPose.position, closedSleepDoorPose.rotation);
            return;
        }

        closedSleepDoorPose = new Pose(leaf.position, leaf.rotation);
        Bounds bounds = sleepDoor.bounds;
        // The hinge stays on the +X edge. Swing toward +Z to clear the wall behind the door.
        Vector3 hinge = new Vector3(bounds.max.x, leaf.position.y, bounds.center.z);
        Quaternion swing = Quaternion.AngleAxis(34f, Vector3.up);
        leaf.SetPositionAndRotation(hinge + swing * (leaf.position - hinge), swing * leaf.rotation);
    }

    private void TogglePowerRoomDoor()
    {
        if (!powerRoomDoorTargetOpen && powerRoomDoorProgress == 0f)
        {
            Transform leaf = powerRoomDoor.transform;
            closedPowerRoomDoorPose = new Pose(leaf.position, leaf.rotation);
            Bounds bounds = powerRoomDoor.bounds;
            // Door 1 faces the hallway across X. Its hinge is on the +Z edge.
            powerRoomDoorHinge = new Vector3(bounds.center.x, leaf.position.y, bounds.max.z);
        }

        powerRoomDoorTargetOpen = !powerRoomDoorTargetOpen;
    }

    private void MovePowerRoomDoor()
    {
        float target = powerRoomDoorTargetOpen ? 1f : 0f;
        if (powerRoomDoor == null || powerRoomDoorProgress == target) return;

        const float duration = .7f;
        const float swingIntoHouse = 88f;
        powerRoomDoorProgress = Mathf.MoveTowards(powerRoomDoorProgress, target, StepTime / duration);
        float angle = Mathf.SmoothStep(0f, swingIntoHouse, powerRoomDoorProgress);
        Quaternion swing = Quaternion.AngleAxis(angle, Vector3.up);
        powerRoomDoor.transform.SetPositionAndRotation(
            powerRoomDoorHinge + swing * (closedPowerRoomDoorPose.position - powerRoomDoorHinge),
            swing * closedPowerRoomDoorPose.rotation);
    }

    private void RestorePower()
    {
        if (lightsBeforeOutage == null) return;
        for (int i = 0; i < outageLights.Length; i++)
            if (outageLights[i].light != null) outageLights[i].light.enabled = lightsBeforeOutage[i];
        lightsBeforeOutage = null;
        poweredCircuits = Circuit.All;
        if (outageFill != null)
        {
            outageFill.enabled = false;
            Destroy(outageFill.gameObject);
            outageFill = null;
        }
        scriptedOpening?.SetSinkLighting(powered: true);
        if (fridge != null) fridge.SetKitchenPower(true);
    }

    private void UpdateDayCounter()
    {
        if (dayCounter != null) dayCounter.text = $"Day {Day}";
    }

    private void EndSequence()
    {
        if (openingDialogueUI != null)
            openingDialogueUI.ContinuePressedWithoutDialogue -= FastForwardOpening;
        openingDialogueUI = null;
        if (scriptedOpening != null)
        {
            scriptedOpening.FastForward = false;
            scriptedOpening.Clear();
        }
        RestoreOpeningCamera();
        if (cameraLowered && view != null) view.localPosition = standingCameraPosition;
        cameraLowered = false;
        if (overlay != null) overlay.gameObject.SetActive(false);
        if (controlLocker != null) controlLocker.ReleaseLock();
        sequence = null;
    }

    private void RestoreOpeningCamera()
    {
        if (!openingCameraMoved || view == null) return;
        view.localPosition = standingCameraPosition;
        view.localRotation = standingCameraRotation;
        openingCameraMoved = false;
    }

    private float StepTime => AudioSettingsOverlay.IsOpen ? 0f :
        scriptedOpening != null && scriptedOpening.FastForward ? float.MaxValue : Time.unscaledDeltaTime;

    private IEnumerator WaitForBlackoutBeat(float seconds)
    {
        for (float elapsed = 0f; elapsed < seconds && StepTime != float.MaxValue; elapsed += StepTime) yield return null;
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        for (float elapsed = 0f; elapsed < duration && StepTime != float.MaxValue; elapsed += StepTime)
        {
            overlay.alpha = Mathf.SmoothStep(from, to, elapsed / duration);
            yield return null;
        }
        overlay.alpha = to;
    }

    private void EnsureOverlay()
    {
        if (overlay != null) return;
        var root = new GameObject("Father Blackout Overlay", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        SceneManager.MoveGameObjectToScene(root, gameObject.scene);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        overlay = root.GetComponent<CanvasGroup>();
        overlay.alpha = 0f;
        overlay.blocksRaycasts = false;
        overlay.interactable = false;

        var shade = new GameObject("Black Screen", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        shade.transform.SetParent(root.transform, false);
        shade.rectTransform.anchorMin = Vector2.zero;
        shade.rectTransform.anchorMax = Vector2.one;
        shade.rectTransform.offsetMin = Vector2.zero;
        shade.rectTransform.offsetMax = Vector2.zero;
        shade.color = Color.black;
        shade.raycastTarget = false;

        caption = new GameObject("Blackout Caption", typeof(RectTransform), typeof(TextMeshProUGUI))
            .GetComponent<TextMeshProUGUI>();
        caption.transform.SetParent(root.transform, false);
        caption.rectTransform.sizeDelta = new Vector2(940f, 168f);
        caption.fontSize = 38f;
        caption.lineSpacing = 16f;
        caption.alignment = TextAlignmentOptions.Center;
        caption.color = new Color32(242, 226, 194, 255);
        caption.raycastTarget = false;
    }
}
