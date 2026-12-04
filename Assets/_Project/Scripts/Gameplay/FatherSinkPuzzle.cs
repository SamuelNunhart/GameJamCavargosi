using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Result = FatherSinkRepair.RepairResult;

internal sealed class FatherSinkPuzzle
{
    private static readonly string[] NutNames = { "Upper nut", "Bend nut", "Wall nut" };
    private const float TighteningWidthMultiplier = 1.2f;
    private const float EdgeGraceSeconds = .28f;
    private static readonly Color32 NeedleColor = new Color32(240, 228, 198, 255);
    private static readonly Color32 EdgeWarningColor = new Color32(223, 125, 86, 255);
    private static readonly float[] SafeWidths = { .13f, .18f, .24f, .32f };
    private static readonly float[] SeatTimes = { 2.35f, 2.1f, 1.8f, 1.55f };
    private readonly FatherOpeningPresentation presentation;
    private readonly Object promptOwner;
    private readonly DialogueData hint;
    private readonly float pullRamp;
    private readonly float pullStrength;
    private readonly float turnDurationMultiplier;
    private readonly bool[] removed = new bool[NutNames.Length];
    private readonly bool[] tightened = new bool[NutNames.Length];
    private readonly GameObject overlay;
    private readonly RectTransform safeBand;
    private readonly RectTransform needleMarker;
    private readonly Image needleInk;
    private readonly RectTransform seatedProgress;
    private Transform view;
    private int selected;
    private int beers;
    private bool turning;
    private bool waitingForHint;
    private float elapsed;
    private float nextPullChange;
    private float pullDirection;
    private float needle;
    private float pullSpeed;
    private float timeAtEdge;
    private float timeInBand;
    private float turnSafeWidth;
    private readonly int[] fittedWith = new int[NutNames.Length];
    private bool initialized;
    private bool hintPlayed;
    internal bool HasEdits { get; private set; }

    internal FatherSinkPuzzle(Scene scene, FatherOpeningPresentation presentation, Object promptOwner, DialogueData hint,
        float pullRamp, float pullStrength, float turnDurationMultiplier)
    {
        this.presentation = presentation;
        this.promptOwner = promptOwner;
        this.hint = hint;
        this.pullRamp = pullRamp;
        this.pullStrength = pullStrength;
        this.turnDurationMultiplier = turnDurationMultiplier;
        overlay = new GameObject("Sink Wrench Gauge", typeof(Canvas), typeof(CanvasScaler));
        SceneManager.MoveGameObjectToScene(overlay, scene);
        var canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;
        var scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = .5f;

        var track = Mark(overlay.transform, "Torque rail", new Vector2(300f, 12f), new Color32(32, 29, 24, 246));
        track.anchorMin = track.anchorMax = new Vector2(.5f, .24f);
        safeBand = Mark(track, "Center", new Vector2(55f, 9f), new Color32(170, 136, 78, 255));
        needleMarker = Mark(track, "Needle", new Vector2(4f, 21f), NeedleColor);
        needleInk = needleMarker.GetComponent<Image>();
        var progressTrack = Mark(track, "Progress rail", new Vector2(300f, 4f), new Color32(33, 30, 25, 230));
        progressTrack.anchoredPosition = new Vector2(0f, -13f);
        seatedProgress = Mark(progressTrack, "Thread seated", new Vector2(0f, 3f),
            new Color32(187, 165, 115, 255));
        seatedProgress.anchorMin = seatedProgress.anchorMax = new Vector2(0f, .5f);
        seatedProgress.pivot = new Vector2(0f, .5f);
        overlay.SetActive(false);
    }

    internal void Open(int beerCount, Transform workView)
    {
        beers = Mathf.Clamp(beerCount, 0, SafeWidths.Length - 1);
        view = workView;
        selected = 0;
        turning = false;
        if (!initialized)
        {
            for (int i = 0; i < tightened.Length; i++) tightened[i] = true;
            initialized = true;
        }
        presentation.BeginSinkPuzzle();
        ApplyNutPositions();
        Select(0);
        waitingForHint = !hintPlayed && beers < 3 && hint != null &&
            DialogueUI.Instance?.StartDialogue(new DialogueRequest(hint, autoAdvance: true, allowManualAdvance: true)) == true;
        hintPlayed |= waitingForHint;
    }

    internal bool IsHintPlaying => hint != null && DialogueUI.Instance?.CurrentDialogue == hint;

    internal void HandleInput(float deltaTime)
    {
        if (waitingForHint)
        {
            if (!IsHintPlaying)
            {
                waitingForHint = false;
                Select(selected);
            }
            return;
        }
        if (turning)
        {
            bool left = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow);
            bool right = Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow);
            StepTurn((right ? 1f : 0f) - (left ? 1f : 0f), deltaTime);
            return;
        }

        if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
            Select((selected + tightened.Length - 1) % tightened.Length);
        else if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
            Select((selected + 1) % tightened.Length);
        else if (Input.GetKeyDown(KeyCode.Space))
            BeginTurn();
    }

    private void Select(int index)
    {
        selected = index;
        presentation.FrameSinkNut(view, selected);
        presentation.PositionSinkWrench(selected, 0f);
        Hint($"{NutNames[selected]}{(tightened[selected] ? "   ·   Space Loosen" : "   ·   Space Tighten")}   ·   W/S Select");
    }

    private void BeginTurn()
    {
        elapsed = needle = pullSpeed = timeInBand = timeAtEdge = 0f;
        turnSafeWidth = SafeWidths[beers] * (tightened[selected] ? 1f : TighteningWidthMultiplier);
        safeBand.sizeDelta = new Vector2(turnSafeWidth * 300f, 9f);
        turning = true;
        pullDirection = Random.value < .5f ? -1f : 1f;
        nextPullChange = Random.Range(.95f, 1.45f);
        overlay.SetActive(true);
        UpdateGauge();
        Hint("A/D   ·   Hold the wrench steady");
    }

    private void StepTurn(float input, float deltaTime)
    {
        float step = Mathf.Min(.05f, deltaTime);
        elapsed += step;
        if (elapsed >= nextPullChange)
        {
            pullDirection = -pullDirection;
            nextPullChange = elapsed + Random.Range(.85f, 1.40f);
        }
        float phase = elapsed * (3.4f + selected * .52f) + selected * .8f;
        float resistance = pullDirection * (.63f + .27f * Mathf.Sin(phase) + .13f * Mathf.Sin(phase * 2f + .35f));
        resistance *= pullStrength * (1.18f - .15f * beers);
        // Smooth the wrench's pull independently so a counter-tap acts on the current frame.
        pullSpeed = Mathf.MoveTowards(pullSpeed, resistance, step * pullRamp);
        needle = Mathf.Clamp(needle + (pullSpeed + input * 1.3f) * step, -1f, 1f);
        timeAtEdge = Mathf.Abs(needle) >= 1f ? timeAtEdge + step : 0f;
        if (timeAtEdge >= EdgeGraceSeconds)
        {
            EndTurn(success: false);
            return;
        }

        if (Mathf.Abs(needle) <= turnSafeWidth)
            timeInBand += step;
        else
            timeInBand = Mathf.Max(0f, timeInBand - step * .4f);

        float seated = SeatingProgress;
        presentation.SetSinkNutSeat(selected, tightened[selected] ? 1f - seated : seated);
        presentation.PositionSinkWrench(selected, -25f * needle - 9f * seated);
        UpdateGauge();
        if (seated >= 1f) EndTurn(success: true);
    }

    private float SeatingProgress => Mathf.Clamp01(timeInBand / (SeatTimes[beers] * turnDurationMultiplier));

    private void EndTurn(bool success)
    {
        turning = false;
        if (success)
        {
            tightened[selected] = !tightened[selected];
            removed[selected] = true;
            HasEdits = true;
            if (tightened[selected]) fittedWith[selected] = beers;
        }
        presentation.SetSinkNutSeat(selected, tightened[selected] ? 1f : 0f);
        presentation.PositionSinkWrench(selected, 0f);
        overlay.SetActive(false);
        Hint(success ? $"{NutNames[selected]} {(tightened[selected] ? "refitted" : "removed")}.   Space {(tightened[selected] ? "Loosen" : "Tighten")}   ·   W/S Select"
            : "The wrench slipped.   Space Try again   ·   W/S Select");
    }

    internal Result InspectDrain()
    {
        int count = 0;
        int worstBeer = 0;
        for (int i = 0; i < tightened.Length; i++)
        {
            if (!tightened[i]) return Result.Unfinished;
            if (!removed[i]) continue;
            count++;
            worstBeer = Mathf.Max(worstBeer, fittedWith[i]);
        }

        if (count < 2) return Result.Unfinished;
        bool correctPair = removed[0] && removed[2] && !removed[1];
        if (worstBeer == 3 && !correctPair) return Result.Unfinished;
        if (worstBeer >= 2) return Result.BarelyDrains;
        return correctPair && worstBeer == 0 ? Result.Fixed : Result.Leaking;
    }

    private void ApplyNutPositions()
    {
        for (int i = 0; i < tightened.Length; i++)
            presentation.SetSinkNutSeat(i, tightened[i] ? 1f : 0f);
    }

    private void Hint(string message)
    {
        DialogueUI ui = DialogueUI.Instance;
        if (ui != null) ui.SetPromptVisible(promptOwner, true, message + "   ·   Q Leave");
    }

    private void UpdateGauge()
    {
        needleMarker.anchoredPosition = new Vector2(needle * 148f, 0f);
        needleInk.color = Color.Lerp(NeedleColor, EdgeWarningColor, Mathf.InverseLerp(.75f, 1f, Mathf.Abs(needle)));
        seatedProgress.sizeDelta = new Vector2(300f * SeatingProgress, 3f);
    }

    internal void Hide(bool keepRepair)
    {
        if (overlay != null) overlay.SetActive(false);
        DialogueUI.Instance?.SetPromptVisible(promptOwner, false);
        if (keepRepair) ApplyNutPositions();
        presentation.EndSinkPuzzle(keepRepair);
        view = null;
    }

    internal void Destroy() => Object.Destroy(overlay);

    private static RectTransform Mark(Transform parent, string name, Vector2 size, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.rectTransform.sizeDelta = size;
        image.color = color;
        image.raycastTarget = false;
        return image.rectTransform;
    }
}
