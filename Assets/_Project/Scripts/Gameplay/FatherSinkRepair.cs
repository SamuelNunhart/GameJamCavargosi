using System;
using System.Collections.Generic;
#if UNITY_EDITOR
using System.Collections;
#endif
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Circuit = FatherPowerPuzzle.Circuit;

/// <summary>Runs Father's minigames and tracks the completed jobs.</summary>
public sealed class FatherSinkRepair : MonoBehaviour
{
    public enum RepairResult
    {
        Unfinished, Fixed, SlowDrip, Leaking, FixedAndDishes, BarelyDrains, BikeSlightWobble, BikeRoughRide,
        BikeScrape, DinnerMissingSide, DinnerScorched, DinnerLeftovers, PowerPartial
    }
    internal enum Job { Sink, Dinner, Power, Bike, Dishes }

    [Serializable]
    private sealed class JobStation
    {
        public Job job;
        public Transform geometry;
        public Collider target;
        public Renderer closeUp;
    }

    [SerializeField] private StoryId story = StoryId.Father;
    [SerializeField] private StoryPlayerRig playerRig;
    [SerializeField] private PlayerControlLocker controlLocker;
    [SerializeField] private FatherFridgeInteractable fridge;
    [SerializeField] private Collider aimTarget;
    [SerializeField] private Transform sinkGeometry;
    [SerializeField, Min(0.1f)] private float interactionReach = 1.8f;
    [SerializeField] private FatherBlackout chapter;
    [SerializeField] private Renderer dinnerTable;
    [SerializeField] private DialogueData sinkNutHint;
    [SerializeField] private JobStation[] extraStations = Array.Empty<JobStation>();

    private const float HitFeedbackTime = 0.24f;
    private const float RestartFeedbackTime = 0.65f;
    private const float PowerSuccessFeedbackTime = 0.45f;
    private const float BikeSuccessFeedbackTime = 0.8f;
    private const int MaxPowerNotes = 3;
    private const string PartialPowerNote = "Some rooms are still dark.";
    private const string OutageNote = "Power went out again.";
    private const float SoberHalfWidth = .0306667f;
    private const float SoberSweepSpeed = 1.584f;
    private static readonly float[] TargetCenters = { .5f, .67f, .36f, .57f, .43f, .63f };
    private static readonly float[] TargetHalfWidths =
        { SoberHalfWidth, SoberHalfWidth, SoberHalfWidth * 1.5f, SoberHalfWidth * 1.5f * 1.5f };
    private static readonly float[] SweepSpeeds =
        { SoberSweepSpeed, SoberSweepSpeed / 1.5f, SoberSweepSpeed / 1.5f, SoberSweepSpeed / (1.5f * 1.5f) };
    private static readonly Color32 Amber = new Color32(215, 158, 85, 255);
    private static readonly Color32 Ivory = new Color32(242, 226, 194, 255);

    private Canvas overlay;
    private RectTransform targetZone;
    private RectTransform marker;
    private TextMeshProUGUI feedback;
    private TextMeshProUGUI heading;
    private FatherPowerPuzzle powerPuzzle;
    private FatherBikePuzzle bikePuzzle;
    private FatherSinkPuzzle sinkPuzzle;
    private FatherDinnerPuzzle dinnerPuzzle;
    private Transform workView;
    private Light fuseInspectionLight;
    private Pose savedView;
    private readonly RepairResult[] results = new RepairResult[5];
    private int difficulty;
    private int hits;
    private int misses;
    private float halfWindow;
    private float sweepTime;
    private float sweepSpeed;
    private float feedbackTime;
    private bool isOpen;
    private bool isInspectingBike;
    public RepairResult Result => GetResult(Job.Sink);
    internal Job ActiveJob { get; private set; }
    internal bool HasChapterJobs => extraStations.Length > 0;
    internal int CompletedJobs { get; private set; }
    internal int ChecklistRevision { get; private set; }
    internal int CleanJobs => Array.FindAll(results,
        result => result is RepairResult.Fixed or RepairResult.FixedAndDishes).Length -
        (GetResult(Job.Dishes) == RepairResult.Fixed ? 1 : 0);
    private bool powerWasRestored;
    private readonly List<string> appendedChecklistLines = new List<string>();
    private int powerTaskLine = -1;
    private int dishesTaskLine = -1;
    private int pendingOutageLine = -1;
    private int pendingPartialPowerLine = -1;
    private int powerNotesWritten;
    public event Action RepairCompleted;
    private int RoundLimit => TargetCenters.Length - difficulty;
    private bool IsPowerJob => ActiveJob == Job.Power && HasChapterJobs;
    private bool IsBikeJob => ActiveJob == Job.Bike && HasChapterJobs;
    private bool HasWorkPresentation => HasChapterJobs && chapter != null && chapter.WorkPresentation != null;

#if UNITY_EDITOR // DEBUG-ONLY: remove before release; see docs/debug-skips.md
    private void Update()
    {
        if (playerRig != null && playerRig.UsesCenteredInteractions && Input.GetKeyDown(KeyCode.F9))
            StartCoroutine(CaptureAimAtEndOfFrame());
    }

    private IEnumerator CaptureAimAtEndOfFrame()
    {
        yield return new WaitForEndOfFrame();
        Debug.Log(BuildAimReport(), this);
    }

    private string BuildAimReport()
    {
        if (!InteractionAim.TryCreate(playerRig, interactionReach, out InteractionAim aim))
            return "[Sink aim] No active player camera.";

        bool aimed = IsAimingAtSink();
        RaycastHit solid = aim.DebugSolidHit;
        string hit = solid.collider != null
            ? $"{solid.collider.name} at {solid.distance:F2} m (belongs to sink: {aim.Sees(sinkGeometry)})"
            : "none in reach";
        if (solid.collider == null)
        {
            RaycastHit distantHit = aim.DebugFindDistantSolid(playerRig.transform, 6f);
            if (distantHit.collider != null)
                hit += $"; next is {distantHit.collider.name} at {distantHit.distance:F2} m";
        }

        string top = aimTarget != null && aimTarget.enabled && aimTarget.Raycast(aim.Ray, out RaycastHit candidate, 6f)
            ? $"{candidate.distance:F2} m, usable={aim.Ray.direction.y < 0f && aim.HitsTrigger(aimTarget)}"
            : "miss";
        DialogueUI ui = DialogueUI.Instance;
        Debug.DrawRay(aim.Ray.origin, aim.Ray.direction * interactionReach, aimed ? Color.green : Color.red, 8f, false);
        return $"[Sink aim] {gameObject.scene.name}, eye={aim.Ray.origin:F3}, direction={aim.Ray.direction:F3}\n" +
            $"Reach={interactionReach:F2} m, solid={hit}, top={top}, aimed={aimed}\n" +
            $"Can interact={playerRig.CanInteract}, settings={AudioSettingsOverlay.IsOpen}, " +
            $"dialogue={ui != null && ui.IsDialogueOpen}, correct story={StoryAccess.Allows(this, story)}, " +
            $"repair open={isOpen}, result={Result}\n" +
            $"Prompt: {ui?.DebugDescribePrompt() ?? "no dialogue UI"}";
    }
#endif

    public void InterruptRepair()
    {
        if (GetResult(ActiveJob) == RepairResult.Unfinished) CloseRepair();
        if (DialogueUI.Instance != null) DialogueUI.Instance.SetPromptVisible(this, false);
    }

    private void LateUpdate()
    {
        if (isOpen)
        {
            UpdateRepair(Time.deltaTime);
            return;
        }

        DialogueUI ui = DialogueUI.Instance;
        if (ui == null) return;
        if (!StoryAccess.Allows(this, story) || playerRig == null || !playerRig.CanInteract ||
            (HasChapterJobs && fridge != null && fridge.IsPickingUpBeer) ||
            controlLocker == null || ui.IsDialogueOpen || !TryGetAimedJob(out Job job))
        {
            ui.SetPromptVisible(this, false);
            return;
        }

        if (job == Job.Sink && dishesTaskLine >= 0 && GetResult(Job.Dishes) == RepairResult.Unfinished)
            job = Job.Dishes;

        bool available = GetResult(job) == RepairResult.Unfinished;
        bool workFinished = chapter != null && chapter.ReadyToSleep;
        bool canInspect = !available && job == Job.Bike && bikePuzzle != null;
        bool canReturnToFuses = job == Job.Power && powerWasRestored;
        ui.SetPromptVisible(this, true, canInspect ? "E - Spin the wheel" :
            canReturnToFuses ? "E - Use the fuse box" : !available ? ResultText(job) :
            workFinished && job != Job.Dishes ? "Work is done for today." : $"E - {JobName(job)}");
        if (!Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Escape)) return;
        if (canInspect) BeginBikeInspection();
        else if (canReturnToFuses || (available && (!workFinished || job == Job.Dishes))) BeginRepair(job);
    }

    private void LeaveSinkWork()
    {
        RepairResult result = sinkPuzzle.InspectDrain();
        CloseRepair();
        if (result == RepairResult.Unfinished)
        {
            chapter.WorkPresentation.PreviewSinkWater(result);
            return;
        }

        RecordJobCompletion(result);
        RepairCompleted?.Invoke();
    }

    private void BeginBikeInspection()
    {
        DialogueUI.Instance.SetPromptVisible(this, false);
        controlLocker.AcquireLock();
        isOpen = isInspectingBike = true;
        if (HasWorkPresentation) FocusWorkStation(Job.Bike);
        bikePuzzle.Inspect();
    }

    private bool TryGetAimedJob(out Job job)
    {
        job = Job.Sink;
        if (!playerRig.UsesCenteredInteractions) return IsAimingAtSink();
        if (!InteractionAim.TryCreate(playerRig, interactionReach, out InteractionAim aim)) return false;
        if (AimHitsSink(aim)) return true;
        foreach (JobStation station in extraStations)
        {
            if (station.job == Job.Power && (chapter == null || chapter.Day < FatherBlackout.PowerOutageDay)) continue;
            if (!aim.Sees(station.geometry) && !aim.HitsTrigger(station.target)) continue;
            job = station.job;
            return true;
        }
        return false;
    }

    private bool AimHitsSink(InteractionAim aim) =>
        aim.Sees(sinkGeometry) || (aim.Ray.direction.y < 0f && aim.HitsTrigger(aimTarget));

    private bool IsAimingAtSink()
    {
        // The open basin has no solid surface at the rim for a downward ray to hit.
        if (playerRig.UsesCenteredInteractions)
            return InteractionAim.TryCreate(playerRig, interactionReach, out InteractionAim aim) && AimHitsSink(aim);

        Camera view = playerRig.ActiveCamera;
        if (view == null || aimTarget == null || !aimTarget.enabled) return false;
        var ray = new Ray(view.transform.position, view.transform.forward);

        // Collider.Raycast misses when the camera has already moved inside the trigger.
        if (aimTarget.ClosestPoint(ray.origin) == ray.origin)
            return Vector3.Dot(ray.direction, aimTarget.bounds.center - ray.origin) > 0f;

        if (!aimTarget.Raycast(ray, out RaycastHit target, interactionReach)) return false;

        // The sink's solid cabinet and basin can sit just in front of the interaction trigger.
        return !Physics.Raycast(ray, out RaycastHit obstacle, target.distance,
                   Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
               (sinkGeometry != null && obstacle.collider.transform.IsChildOf(sinkGeometry));
    }

    private void BeginRepair(Job job)
    {
        ActiveJob = job;
        // Snapshot the modifier once per attempt.
        difficulty = Mathf.Min(fridge != null ? fridge.BeersDrunk : 0, SweepSpeeds.Length - 1);
        feedbackTime = 0f;
        DialogueUI.Instance.SetPromptVisible(this, false);
        controlLocker.AcquireLock();
        isOpen = true;
        Bounds station = HasWorkPresentation ? FocusWorkStation(job) : default;
        if (IsPowerJob)
        {
            powerPuzzle ??= new FatherPowerPuzzle(gameObject.scene);
            powerPuzzle.Open(difficulty, resume: powerWasRestored);
        }
        else if (IsBikeJob)
        {
            bikePuzzle ??= new FatherBikePuzzle(gameObject.scene);
            bikePuzzle.Open(difficulty);
        }
        else if (HasWorkPresentation && job == Job.Sink && chapter.WorkPresentation.HasSinkNuts)
        {
            sinkPuzzle ??= new FatherSinkPuzzle(gameObject.scene, chapter.WorkPresentation, this, sinkNutHint);
            sinkPuzzle.Open(difficulty, workView);
        }
        else if (HasWorkPresentation && job == Job.Dinner)
        {
            chapter.WorkPresentation.BeginDinnerPuzzle(station);
            dinnerPuzzle ??= new FatherDinnerPuzzle(gameObject.scene, chapter.WorkPresentation.SetDinnerKnobs);
            dinnerPuzzle.Open(difficulty);
        }
        else
        {
            halfWindow = TargetHalfWidths[difficulty];
            sweepSpeed = SweepSpeeds[difficulty];
            EnsureOverlay();
            heading.text = JobName(job);
            ResetRound();
            feedback.text = ProgressText();
            overlay.gameObject.SetActive(true);
        }
    }

    private Bounds FocusWorkStation(Job job)
    {
        Transform camera = playerRig.ActiveCamera != null ? playerRig.ActiveCamera.transform : null;
        if (camera == null) return default;
        if (job == Job.Sink)
        {
            Transform shot = chapter.WorkPresentation.SinkRepairShot;
            if (shot != null)
            {
                workView = camera;
                savedView = new Pose(camera.localPosition, camera.localRotation);
                camera.SetPositionAndRotation(shot.position, shot.rotation);
            }
            return default;
        }

        JobStation station = Array.Find(extraStations, item => item.job == job);
        if (station == null) return default;
        Renderer model = station.geometry != null ? station.geometry.GetComponentInChildren<Renderer>() : null;
        Bounds bounds = station.target != null ? station.target.bounds : model != null ? model.bounds : default;
        if (bounds.size == Vector3.zero) return bounds;

        Vector3 subject = station.closeUp != null ? station.closeUp.bounds.center : bounds.center;
        if (job == Job.Dinner) subject.y = bounds.max.y - .07f;

        // Frame the wheel from its open side. Approach other stations from the existing line of sight.
        Vector3 offset = camera.position - subject;
        if (job == Job.Bike && station.closeUp != null)
            offset = Vector3.ProjectOnPlane(station.geometry.right, Vector3.up).normalized * 1.42f + Vector3.up * .32f;
        if (offset.sqrMagnitude < .04f) return bounds;

        workView = camera;
        savedView = new Pose(camera.localPosition, camera.localRotation);
        float distance = job == Job.Bike ? 1.46f : job == Job.Dinner ? 1.25f : .95f;
        Vector3 close = subject + Vector3.ClampMagnitude(offset, distance);
        Quaternion look = Quaternion.LookRotation(subject - close);
        if (job == Job.Power || job == Job.Bike)
        {
            Vector3 right = look * Vector3.right;
            float margin = job == Job.Bike ? .26f : .12f;
            look = Quaternion.LookRotation(subject + right * margin - close);
        }
        camera.SetPositionAndRotation(close, look);
        if (job == Job.Power) AddFuseInspectionLight(camera);
        return bounds;
    }

    private void AddFuseInspectionLight(Transform camera)
    {
        fuseInspectionLight = new GameObject("Fuse Box Inspection Light").AddComponent<Light>();
        fuseInspectionLight.transform.SetParent(camera, false);
        fuseInspectionLight.type = LightType.Spot;
        fuseInspectionLight.spotAngle = 65f;
        fuseInspectionLight.range = 2f;
        fuseInspectionLight.intensity = 2f;
        fuseInspectionLight.color = new Color(.92f, .88f, .77f);
    }

    private void UpdateRepair(float deltaTime)
    {
        // Settings owns Escape and its own control lock. Resume the same timing state after it closes.
        if (AudioSettingsOverlay.IsOpen || Input.GetKeyDown(KeyCode.Escape)) return;
        if (ActiveJob == Job.Sink && sinkPuzzle?.IsHintPlaying == true) return;
        if (isInspectingBike)
        {
            if (Input.GetKeyDown(KeyCode.Q)) CloseRepair();
            else bikePuzzle.HandleInput(deltaTime);
            return;
        }
        if (GetResult(ActiveJob) != RepairResult.Unfinished && feedbackTime > 0f)
        {
            feedbackTime -= deltaTime;
            if (feedbackTime <= 0f)
            {
                CloseRepair();
                if (ActiveJob != Job.Dishes) RepairCompleted?.Invoke();
            }
            return;
        }

        if (Input.GetKeyDown(KeyCode.Q))
        {
            if (ActiveJob == Job.Sink && sinkPuzzle != null) LeaveSinkWork();
            else CloseRepair();
            return;
        }

        if (IsPowerJob)
        {
            if (powerPuzzle.TryHandleTest(out Circuit circuits)) HandlePowerTest(circuits);
            return;
        }
        if (IsBikeJob)
        {
            if (bikePuzzle.HandleInput(deltaTime)) RecordJobCompletion(BikeResult());
            return;
        }
        if (ActiveJob == Job.Sink && sinkPuzzle != null)
        {
            sinkPuzzle.HandleInput(deltaTime);
            return;
        }
        if (ActiveJob == Job.Dinner && dinnerPuzzle != null)
        {
            RepairResult result = dinnerPuzzle.HandleInput();
            if (result != RepairResult.Unfinished) RecordJobCompletion(result);
            return;
        }

        if (feedbackTime > 0f)
        {
            feedbackTime -= deltaTime;
            if (feedbackTime <= 0f) feedback.text = ProgressText();
            return;
        }

        // Judge the position the player actually saw on the previous frame.
        if (Input.GetKeyDown(KeyCode.E))
        {
            TryHit(Mathf.PingPong(sweepTime, 1f));
            return;
        }

        sweepTime += deltaTime * sweepSpeed;
        MoveMarker(Mathf.PingPong(sweepTime, 1f));
    }

    private void TryHit(float position)
    {
        if (Mathf.Abs(position - TargetCenters[hits]) > halfWindow)
        {
            misses++;
            if (misses == RoundLimit)
            {
                ResetRound();
                feedback.text = $"{RoundLimit} misses. Starting over.";
                feedbackTime = RestartFeedbackTime;
            }
            else
            {
                feedback.text = ProgressText();
                feedbackTime = HitFeedbackTime;
            }
            return;
        }

        hits++;
        if (hits == RoundLimit)
        {
            if (ActiveJob == Job.Dishes) FinishDishes();
            else RecordJobCompletion(FinishTimingRepair());
            feedback.text = ResultText(ActiveJob);
            return;
        }

        feedback.text = ProgressText();
        feedbackTime = HitFeedbackTime;
        RefreshTarget();
    }

    private void FinishDishes()
    {
        results[(int)Job.Dishes] = RepairResult.Fixed;
        if (Result == RepairResult.Fixed) results[(int)Job.Sink] = RepairResult.FixedAndDishes;
        appendedChecklistLines[dishesTaskLine] = $"<s>{JobName(Job.Dishes)}</s>";
        ChecklistRevision++;
        chapter.WorkPresentation.ShowCleanDishes();
        feedbackTime = 1.15f;
    }

    private void RecordJobCompletion(RepairResult result)
    {
        results[(int)ActiveJob] = result;
        CompletedJobs++;
        ChecklistRevision++;
        if (IsPowerJob)
        {
            powerWasRestored = true;
            if (powerTaskLine >= 0) appendedChecklistLines[powerTaskLine] = $"<s>{JobName(Job.Power)}</s>";
            if (result == RepairResult.PowerPartial) pendingPartialPowerLine = AppendPowerNote(PartialPowerNote);
        }
        else if (HasChapterJobs)
        {
            string note = GetResult(ActiveJob) switch
            {
                RepairResult.SlowDrip or RepairResult.Leaking or RepairResult.BarelyDrains or
                    RepairResult.BikeSlightWobble or RepairResult.BikeScrape or RepairResult.BikeRoughRide or
                    RepairResult.DinnerMissingSide or RepairResult.DinnerScorched or RepairResult.DinnerLeftovers
                    => ResultText(ActiveJob),
                _ => null
            };
            if (note != null) appendedChecklistLines.Add(SmallNote(note));
            if (ActiveJob == Job.Sink && sinkPuzzle != null)
            {
                dishesTaskLine = appendedChecklistLines.Count;
                appendedChecklistLines.Add(JobName(Job.Dishes));
            }
        }
        if (HasWorkPresentation && ActiveJob == Job.Dinner)
            chapter.WorkPresentation.ServeDinner(dinnerTable, result);
        feedbackTime = IsPowerJob ? PowerSuccessFeedbackTime :
            IsBikeJob || HasWorkPresentation ? BikeSuccessFeedbackTime : 1.7f;
    }

    private void HandlePowerTest(Circuit circuits)
    {
        if (powerWasRestored)
        {
            ApplyPowerTest(circuits);
            return;
        }

        if (circuits == Circuit.None) return;
        RecordJobCompletion(PowerResult(circuits));
        if (chapter != null) chapter.SetPoweredCircuits(circuits);
    }

    private void ApplyPowerTest(Circuit circuits)
    {
        RepairResult previous = GetResult(Job.Power);
        RepairResult result = PowerResult(circuits);
        if (chapter != null) chapter.SetPoweredCircuits(circuits);
        if (previous == result) return;

        results[(int)Job.Power] = result;
        if (result == RepairResult.Unfinished)
        {
            CompletedJobs--;
            pendingOutageLine = AppendPowerNote(OutageNote);
            powerPuzzle.ShowTrippedBreaker();
        }
        else
        {
            if (previous == RepairResult.Unfinished) CompletedJobs++;
            CrossOutPowerNote(ref pendingOutageLine, OutageNote);
            if (result == RepairResult.Fixed) CrossOutPowerNote(ref pendingPartialPowerLine, PartialPowerNote);
            else if (pendingPartialPowerLine < 0) pendingPartialPowerLine = AppendPowerNote(PartialPowerNote);
        }
        ChecklistRevision++;
    }

    private int AppendPowerNote(string note)
    {
        if (powerNotesWritten >= MaxPowerNotes) return -1;
        powerNotesWritten++;
        int index = appendedChecklistLines.Count;
        appendedChecklistLines.Add(SmallNote(note));
        return index;
    }

    private void CrossOutPowerNote(ref int index, string note)
    {
        if (index < 0) return;
        appendedChecklistLines[index] = SmallNote($"<s>{note}</s>");
        index = -1;
    }

    private static RepairResult PowerResult(Circuit circuits) => circuits switch
    {
        Circuit.None => RepairResult.Unfinished,
        Circuit.All => RepairResult.Fixed,
        _ => RepairResult.PowerPartial
    };

    private string ProgressText() => $"Hits {hits}/{RoundLimit}   ·   Misses {misses}/{RoundLimit}";

    private void ResetRound()
    {
        hits = 0;
        misses = 0;
        sweepTime = 0f;
        RefreshTarget();
        MoveMarker(0f);
    }

    internal RepairResult GetResult(Job job) => results[(int)job];

    private RepairResult BikeResult() => bikePuzzle.MaxWobble() switch
    {
        0 => RepairResult.Fixed,
        1 => RepairResult.BikeSlightWobble,
        2 => RepairResult.BikeScrape,
        _ => RepairResult.BikeRoughRide
    };

    private RepairResult FinishTimingRepair()
    {
        if (!HasChapterJobs)
            return difficulty == 0 ? RepairResult.Fixed : difficulty == 1 ? RepairResult.SlowDrip : RepairResult.Leaking;

        if (ActiveJob != Job.Sink) return RepairResult.Fixed;
        return difficulty switch
        {
            0 => RepairResult.FixedAndDishes,
            1 => RepairResult.Fixed,
            2 => RepairResult.Leaking,
            _ => RepairResult.BarelyDrains
        };
    }

    internal static string JobName(Job job) => job switch
    {
        Job.Sink => "Fix the sink",
        Job.Dinner => "Cook dinner",
        Job.Power => "Restore the power",
        Job.Bike => "Repair the bike",
        Job.Dishes => "Wash the dishes",
        _ => string.Empty
    };

    internal string ResultText(Job job)
    {
        if (GetResult(job) == RepairResult.Unfinished) return string.Empty;
        return job switch
        {
            Job.Dishes => "The dishes are clean.",
            Job.Dinner => GetResult(job) switch
            {
                RepairResult.DinnerMissingSide => "Soup served without toast.",
                RepairResult.DinnerScorched => "The soup scorched.",
                RepairResult.DinnerLeftovers => "Reheated leftovers.",
                _ => "Dinner is ready."
            },
            Job.Power => GetResult(job) == RepairResult.PowerPartial ? PartialPowerNote : "The lights are back on.",
            Job.Bike => GetResult(job) switch
            {
                RepairResult.BikeSlightWobble => "The wheel still wobbles a little.",
                RepairResult.BikeScrape => "The rim still scrapes.",
                RepairResult.BikeRoughRide => "The rim still shakes.",
                _ => "The wheel runs straight."
            },
            _ => SinkResultText()
        };
    }

    internal void AddPowerTask()
    {
        if (powerTaskLine >= 0) return;

        powerTaskLine = appendedChecklistLines.Count;
        appendedChecklistLines.Add(JobName(Job.Power));
        appendedChecklistLines.Add(SmallNote("Fuse box out back."));
        ChecklistRevision++;
    }

    internal string BuildChecklist()
    {
        string tasks = $"{ChecklistLine(Job.Sink)}\n{ChecklistLine(Job.Dinner)}\n{ChecklistLine(Job.Bike)}";
        return appendedChecklistLines.Count == 0 ? tasks : $"{tasks}\n{string.Join("\n", appendedChecklistLines)}";
    }

    private string ChecklistLine(Job job) => GetResult(job) is RepairResult.Fixed or RepairResult.FixedAndDishes
        ? $"<s>{JobName(job)}</s>" : JobName(job);

    private static string SmallNote(string text) => $"<size=72%>{text}</size>";

    private string SinkResultText() => Result switch
    {
        RepairResult.FixedAndDishes => "The sink drains. The dishes are clean.",
        RepairResult.Fixed => HasChapterJobs ? "The sink drains. The dishes are still dirty." : "The sink drains properly.",
        RepairResult.SlowDrip => "The sink drains, but it drips.",
        RepairResult.Leaking => "The sink drains, but water leaks below.",
        RepairResult.BarelyDrains => "The sink only partially drains.",
        _ => string.Empty
    };

    private void CloseRepair()
    {
        if (!isOpen) return;
        isOpen = isInspectingBike = false;
        if (overlay != null) overlay.gameObject.SetActive(false);
        powerPuzzle?.Hide();
        bikePuzzle?.Hide();
        if (ActiveJob == Job.Sink) sinkPuzzle?.Hide(keepRepair: sinkPuzzle.HasEdits);
        if (ActiveJob == Job.Dinner && dinnerPuzzle != null)
        {
            dinnerPuzzle.Hide();
            if (HasWorkPresentation) chapter.WorkPresentation.EndDinnerPuzzle();
        }
        if (fuseInspectionLight != null)
        {
            fuseInspectionLight.enabled = false;
            Destroy(fuseInspectionLight.gameObject);
            fuseInspectionLight = null;
        }
        if (workView != null)
        {
            workView.SetLocalPositionAndRotation(savedView.position, savedView.rotation);
            workView = null;
        }
        if (controlLocker != null) controlLocker.ReleaseLock();
    }

    private void OnDisable()
    {
        CloseRepair();
        if (DialogueUI.Instance != null) DialogueUI.Instance.SetPromptVisible(this, false);
    }

    private void OnDestroy()
    {
        if (overlay != null) Destroy(overlay.gameObject);
        powerPuzzle?.Destroy();
        bikePuzzle?.Destroy();
        sinkPuzzle?.Destroy();
        dinnerPuzzle?.Destroy();
    }

    private void RefreshTarget()
    {
        float center = TargetCenters[hits];
        targetZone.anchorMin = new Vector2(center - halfWindow, 0f);
        targetZone.anchorMax = new Vector2(center + halfWindow, 1f);
    }

    private void MoveMarker(float position)
    {
        marker.anchorMin = new Vector2(position, 0f);
        marker.anchorMax = new Vector2(position, 1f);
    }

    private void EnsureOverlay()
    {
        if (overlay != null) return;
        var root = new GameObject("Father Timing Minigame", typeof(Canvas), typeof(CanvasScaler));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, gameObject.scene);
        overlay = root.GetComponent<Canvas>();
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        overlay.sortingOrder = 100;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0f;

        RectTransform panel = MakeImage(root.transform, "Panel", new Color32(29, 24, 20, 244));
        panel.sizeDelta = new Vector2(540f, 176f);
        heading = MakeLabel(panel, string.Empty, 29f, 58f);
        RectTransform track = MakeImage(panel, "Timing track", new Color32(65, 57, 48, 255));
        track.sizeDelta = new Vector2(442f, 20f);
        track.anchoredPosition = new Vector2(0f, 17f);
        targetZone = MakeImage(track, "Target zone", Amber);
        marker = MakeImage(track, "Marker", Ivory);
        marker.sizeDelta = new Vector2(5f, 8f);
        feedback = MakeLabel(panel, string.Empty, 23f, -22f);
        MakeLabel(panel, "E in the amber band   ·   Q to leave", 21f, -59f);
    }

    private static RectTransform MakeImage(Transform parent, string name, Color32 color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        image.raycastTarget = false;
        image.rectTransform.sizeDelta = Vector2.zero;
        return image.rectTransform;
    }

    private static TextMeshProUGUI MakeLabel(Transform parent, string message, float size, float y)
    {
        var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        label.rectTransform.sizeDelta = new Vector2(505f, 32f);
        label.rectTransform.anchoredPosition = new Vector2(0f, y);
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = size;
        label.color = Ivory;
        label.text = message;
        label.raycastTarget = false;
        return label;
    }
}
