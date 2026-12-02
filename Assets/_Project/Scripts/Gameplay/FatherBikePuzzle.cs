using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>A wheel-truing puzzle with six coupled spoke adjustments.</summary>
internal sealed class FatherBikePuzzle
{
    private const float SpinSeconds = 1.25f;
    private const float Radius = 109f;
    private static readonly int[] StartingWobble = { -3, 1, 4, 3, 1, -2 };
    private static readonly Color32 Panel = new Color32(36, 31, 27, 255);
    private static readonly Color32 Recess = new Color32(26, 23, 21, 255);
    private static readonly Color32 Metal = new Color32(139, 131, 115, 255);
    private static readonly Color32 Ink = new Color32(241, 227, 201, 255);
    private static readonly Color32 Muted = new Color32(195, 183, 161, 255);
    private static readonly Color32 Amber = new Color32(242, 187, 109, 255);
    private static readonly Color32 Fault = new Color32(244, 150, 119, 255);
    private static readonly Color32 Ready = new Color32(186, 216, 164, 255);

    private readonly GameObject overlay;
    private readonly RectTransform wheel;
    private readonly Image[] spokes = new Image[StartingWobble.Length];
    private readonly Image[] points = new Image[StartingWobble.Length];
    private readonly RectTransform[] trace = new RectTransform[StartingWobble.Length - 1];
    private readonly RectTransform guideBand;
    private readonly Image probe;
    private readonly TMP_Text instruction;
    private readonly TMP_Text status;
    private readonly TMP_Text controls;
    private readonly int[] wobble = new int[StartingWobble.Length];
    private int selection;
    private int tolerance;
    private float spinTime;
    private bool spinning;
    private bool inspecting;

    internal FatherBikePuzzle(Scene scene)
    {
        overlay = new GameObject("Father Bike Wheel Puzzle", typeof(Canvas), typeof(CanvasScaler));
        SceneManager.MoveGameObjectToScene(overlay, scene);
        var canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = .5f;

        Transform face = AddImage(overlay.transform, "Wheel truing panel", new Vector2(760f, 468f), Vector2.zero, Panel).transform;
        FatherStationPanel.DockToRight((RectTransform)face, .71f);
        AddLabel(face, "Straighten the wheel", 32f, 189f, Ink);
        instruction = AddLabel(face, string.Empty, 20f, 151f, Muted);
        AddImage(face, "Wheel background", new Vector2(302f, 254f), new Vector2(-193f, -2f), Recess);
        wheel = AddImage(face, "Wheel", Vector2.zero, new Vector2(-193f, -2f), Color.clear).rectTransform;

        const int rimSegments = 48;
        for (int i = 0; i < rimSegments; i++)
        {
            var edge = AddImage(wheel, "Rim", Vector2.zero, Vector2.zero, Metal);
            SetLine(edge.rectTransform, WheelPoint((float)i / rimSegments, Radius),
                WheelPoint((i + 1f) / rimSegments, Radius), 5f);
        }
        for (int i = 0; i < spokes.Length; i++)
        {
            Vector2 end = WheelPoint((float)i / spokes.Length, Radius);
            spokes[i] = AddImage(wheel, "Spoke", Vector2.zero, Vector2.zero, Metal);
            SetLine(spokes[i].rectTransform, Vector2.zero, end, 3f);
            AddImage(wheel, "Spoke tip", new Vector2(7f, 7f), end, Ink);
            var number = AddLabel(wheel, (i + 1).ToString(), 16f, 0f, Muted);
            number.rectTransform.sizeDelta = new Vector2(25f, 22f);
            number.rectTransform.anchoredPosition = WheelPoint((i + .21f) / spokes.Length, Radius - 13f);
        }
        AddImage(wheel, "Hub", new Vector2(15f, 15f), Vector2.zero, Ink);

        Transform graph = AddImage(face, "Rim trace background", new Vector2(365f, 254f),
            new Vector2(155f, -2f), Recess).transform;
        AddLabel(graph, "Rim movement between the guides", 16f, 104f, Muted);
        guideBand = AddImage(graph, "Allowed wobble", new Vector2(300f, 3f), Vector2.zero,
            new Color32(82, 97, 70, 255)).rectTransform;
        AddImage(graph, "Center line", new Vector2(308f, 1f), Vector2.zero, Metal);
        for (int i = 0; i < trace.Length; i++)
            trace[i] = AddImage(graph, "Rim trace", Vector2.zero, Vector2.zero, Metal).rectTransform;
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = AddImage(graph, "Rim sample", new Vector2(11f, 11f), Vector2.zero, Ink);
            var number = AddLabel(graph, (i + 1).ToString(), 16f, -104f, Muted);
            number.rectTransform.sizeDelta = new Vector2(35f, 22f);
            number.rectTransform.anchoredPosition = new Vector2(GraphX(i), -104f);
        }
        probe = AddImage(graph, "Spin indicator", new Vector2(16f, 16f), Vector2.zero, Ink);
        probe.gameObject.SetActive(false);

        status = AddLabel(face, string.Empty, 19f, -153f, Ink);
        controls = AddLabel(face, string.Empty, 17f, -202f, Muted);
        Hide();
    }

    internal void Open(int beersDrunk)
    {
        StartingWobble.CopyTo(wobble, 0);
        tolerance = Mathf.Clamp(beersDrunk, 0, 3);
        selection = 0;
        inspecting = false;
        instruction.text = "Adjust a spoke to move its section of the rim and both neighbors.";
        controls.text = "W/S Select spoke   ·   A/D Adjust left/right   ·   Space Spin   ·   Q Leave";
        overlay.SetActive(true);
        FinishSpin();
        status.text = "Keep every section inside the guides, then spin the wheel.";
        status.color = Muted;
    }

    internal void Inspect()
    {
        inspecting = true;
        instruction.text = "Spin the repaired wheel to see how it runs.";
        controls.text = "Space Spin   ·   Q Leave";
        overlay.SetActive(true);
        BeginSpin();
    }

    internal bool HandleInput(float deltaTime)
    {
        if (spinning) return StepSpin(deltaTime);

        if (Input.GetKeyDown(KeyCode.Space))
        {
            BeginSpin();
            return false;
        }
        if (inspecting) return false;

        int previous = selection;
        if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
            selection = Wrap(selection - 1);
        else if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
            selection = Wrap(selection + 1);
        else if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow))
            Adjust(-1);
        else if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow))
            Adjust(1);
        if (selection != previous) Refresh();
        return false;
    }

    private void Adjust(int direction)
    {
        wobble[selection] += 2 * direction;
        wobble[Wrap(selection - 1)] += direction;
        wobble[Wrap(selection + 1)] += direction;
        Refresh();
        status.text = "Spin the wheel to check your work.";
        status.color = Muted;
    }

    private void BeginSpin()
    {
        spinTime = 0f;
        spinning = true;
        probe.gameObject.SetActive(true);
        status.text = "Checking the rim...";
        status.color = Muted;
        UpdateSpin(0f);
    }

    private bool StepSpin(float deltaTime)
    {
        spinTime += deltaTime;
        UpdateSpin(Mathf.Clamp01(spinTime / SpinSeconds));
        if (spinTime < SpinSeconds) return false;

        FinishSpin();
        int worst = MaxWobble();
        bool passes = worst <= tolerance;
        status.text = passes ? (worst == 0 ? "The wheel runs straight." :
            worst == 3 ? "It turns freely, but the rim still shakes." :
            worst == 2 ? "The rim still scrapes once a turn." : "It runs with a slight wobble.") :
            "The rim rubs the guides. Bring the outer points into the band.";
        status.color = passes ? Ready : Fault;
        return passes && !inspecting;
    }

    private void UpdateSpin(float progress)
    {
        float sample = progress * wobble.Length;
        int section = Mathf.FloorToInt(sample) % wobble.Length;
        Vector2 start = points[section].rectTransform.anchoredPosition;
        Vector2 end = points[Wrap(section + 1)].rectTransform.anchoredPosition;
        probe.rectTransform.anchoredPosition = section == wobble.Length - 1 ? start : Vector2.Lerp(start, end, sample - section);
        int deviation = Mathf.Abs(wobble[section]);
        probe.color = deviation > tolerance ? Fault : deviation >= 2 ? Amber : Ready;
    }

    private void FinishSpin()
    {
        spinning = false;
        probe.gameObject.SetActive(false);
        Refresh();
    }

    private void Refresh()
    {
        float scale = 78f / Mathf.Max(5, MaxWobble());
        guideBand.sizeDelta = new Vector2(300f, Mathf.Max(3f, tolerance * scale * 2f));
        for (int i = 0; i < wobble.Length; i++)
        {
            bool current = !inspecting && i == selection;
            spokes[i].color = current ? Amber : Metal;
            points[i].color = current ? Amber : Mathf.Abs(wobble[i]) <= tolerance ? Ready : Fault;
            points[i].rectTransform.anchoredPosition = new Vector2(GraphX(i), wobble[i] * scale);
            points[i].rectTransform.sizeDelta = current ? new Vector2(15f, 15f) : new Vector2(10f, 10f);
            if (i > 0)
                SetLine(trace[i - 1], points[i - 1].rectTransform.anchoredPosition,
                    points[i].rectTransform.anchoredPosition, 2f);
        }
    }

    internal int MaxWobble()
    {
        int worst = 0;
        foreach (int offset in wobble)
            worst = Mathf.Max(worst, Mathf.Abs(offset));
        return worst;
    }

    internal void Hide()
    {
        if (overlay != null) overlay.SetActive(false);
    }

    internal void Destroy() => Object.Destroy(overlay);

    private static int Wrap(int index) => (index + StartingWobble.Length) % StartingWobble.Length;

    private static float GraphX(int index) => -140f + index * 56f;

    private static Vector2 WheelPoint(float turn, float radius)
    {
        float angle = turn * Mathf.PI * 2f;
        return new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * radius;
    }

    private static void SetLine(RectTransform line, Vector2 start, Vector2 end, float width)
    {
        Vector2 delta = end - start;
        line.sizeDelta = new Vector2(delta.magnitude, width);
        line.anchoredPosition = (start + end) * .5f;
        line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
    }

    private static Image AddImage(Transform parent, string name, Vector2 dimensions, Vector2 position, Color32 color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.rectTransform.sizeDelta = dimensions;
        image.rectTransform.anchoredPosition = position;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TMP_Text AddLabel(Transform parent, string message, float size, float y, Color32 color)
    {
        var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        label.rectTransform.sizeDelta = new Vector2(700f, 32f);
        label.rectTransform.anchoredPosition = new Vector2(0f, y);
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = size;
        label.color = color;
        label.text = message;
        label.raycastTarget = false;
        return label;
    }
}
