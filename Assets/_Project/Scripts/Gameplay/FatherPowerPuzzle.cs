using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>A fuse-box puzzle about routing five circuits between two feeds.</summary>
internal sealed class FatherPowerPuzzle
{
    private enum Route { Off, A, B }

    [System.Flags]
    internal enum Circuit { None = 0, Hall = 1, Kitchen = 2, Bedrooms = 4, Utility = 8, LivingRoom = 16, All = 31 }

    private const int CapacityA = 7;
    private const int CapacityB = 8;
    private const int KitchenIndex = 1;
    private static readonly string[] Circuits = { "Hall", "Kitchen", "Bedrooms", "Utility", "Living room" };
    private static readonly int[] Loads = { 2, 4, 3, 2, 4 };
    private static readonly Route[][] StartingRoutes =
    {
        new[] { Route.A, Route.A, Route.B, Route.Off, Route.A },
        new[] { Route.Off, Route.A, Route.Off, Route.Off, Route.A },
        new[] { Route.Off, Route.A, Route.Off, Route.Off, Route.A },
        new[] { Route.Off, Route.A, Route.Off, Route.Off, Route.Off }
    };

    private static readonly Color32 Face = new Color32(32, 35, 34, 255);
    private static readonly Color32 Rail = new Color32(53, 59, 55, 255);
    private static readonly Color32 Selected = new Color32(76, 87, 76, 255);
    private static readonly Color32 Ink = new Color32(236, 229, 209, 255);
    private static readonly Color32 Muted = new Color32(171, 180, 169, 255);
    private static readonly Color32 Fault = new Color32(240, 159, 127, 255);
    private static readonly Color32 Ready = new Color32(185, 217, 168, 255);

    private readonly GameObject overlay;
    private readonly Route[] routes = new Route[Circuits.Length];
    private readonly Route[] testedRoutes = new Route[Circuits.Length];
    private readonly Route[] preOutageRoutes = { Route.A, Route.B, Route.A, Route.A, Route.B };
    private readonly Image[] rows = new Image[Circuits.Length];
    private readonly TMP_Text[] routeLabels = new TMP_Text[Circuits.Length];
    private readonly TMP_Text feedA;
    private readonly TMP_Text feedB;
    private readonly TMP_Text status;
    private int selection;
    private int loadA;
    private int loadB;
    private Circuit poweredCircuits;
    private Circuit requiredCircuits;
    private bool revisiting;
    private bool beforeOutage;

    internal FatherPowerPuzzle(Scene scene)
    {
        overlay = new GameObject("Father Fuse Box Puzzle", typeof(Canvas), typeof(CanvasScaler));
        SceneManager.MoveGameObjectToScene(overlay, scene);
        var canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = .5f;

        Image panel = AddImage(overlay.transform, "Fuse box", new Vector2(650f, 438f), Vector2.zero, Face);
        AddLabel(panel.transform, "Fuse box", 33f, new Vector2(-287f, 184f), new Vector2(570f, 44f));
        FatherStationPanel.DockToRight(panel.rectTransform, .8f);
        AddLabel(panel.transform, "Balance both feeds. The kitchen must use Feed B.",
            19f, new Vector2(-287f, 146f), new Vector2(576f, 31f)).color = Muted;

        Image a = AddImage(panel.transform, "Feed A meter", new Vector2(274f, 38f), new Vector2(-149f, 102f), Rail);
        Image b = AddImage(panel.transform, "Feed B meter", new Vector2(274f, 38f), new Vector2(149f, 102f), Rail);
        feedA = AddLabel(a.transform, string.Empty, 18f, new Vector2(-120f, 0f), new Vector2(248f, 36f));
        feedB = AddLabel(b.transform, string.Empty, 18f, new Vector2(-120f, 0f), new Vector2(248f, 36f));
        AddLabel(panel.transform, "CIRCUIT", 15f, new Vector2(-271f, 65f), new Vector2(170f, 22f)).color = Muted;
        AddLabel(panel.transform, "LOAD", 15f, new Vector2(67f, 65f), new Vector2(70f, 22f)).color = Muted;
        AddLabel(panel.transform, "ROUTE", 15f, new Vector2(172f, 65f), new Vector2(100f, 22f)).color = Muted;

        for (int i = 0; i < Circuits.Length; i++)
        {
            rows[i] = AddImage(panel.transform, Circuits[i], new Vector2(574f, 33f),
                new Vector2(0f, 36f - i * 38f), Rail);
            Transform row = rows[i].transform;
            AddLabel(row, Circuits[i], 21f, new Vector2(-271f, 0f), new Vector2(300f, 30f));
            AddLabel(row, Loads[i].ToString(), 21f, new Vector2(67f, 0f), new Vector2(70f, 30f));
            routeLabels[i] = AddLabel(row, string.Empty, 20f, new Vector2(172f, 0f), new Vector2(100f, 30f));
        }

        status = AddLabel(panel.transform, string.Empty, 19f, new Vector2(-287f, -158f), new Vector2(574f, 30f));
        AddLabel(panel.transform, "W/S Select   ·   E Cycle   ·   Q Leave",
            17f, new Vector2(-287f, -196f), new Vector2(574f, 29f)).color = Muted;
        Hide();
    }

    internal void Open(int beersDrunk, bool resume, bool beforeOutage = false)
    {
        this.beforeOutage = beforeOutage;
        Route[] initialRoutes = beforeOutage ? preOutageRoutes : resume ? testedRoutes :
            StartingRoutes[Mathf.Clamp(beersDrunk, 0, StartingRoutes.Length - 1)];
        initialRoutes.CopyTo(routes, 0);
        selection = 0;
        revisiting = resume;
        requiredCircuits = beersDrunk switch
        {
            0 => Circuit.All,
            1 => Circuit.All & ~Circuit.Hall,
            2 => Circuit.All & ~(Circuit.Hall | Circuit.Bedrooms),
            _ => Circuit.Kitchen
        };
        overlay.SetActive(true);
        RefreshPanel();
    }

    internal bool TryHandlePowerChange(out Circuit circuits)
    {
        circuits = Circuit.None;
        int previous = selection;
        if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
            selection = (selection + routes.Length - 1) % routes.Length;
        else if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
            selection = (selection + 1) % routes.Length;
        else if (Input.GetKeyDown(KeyCode.E))
        {
            circuits = CycleSelectedRoute();
            return true;
        }

        if (selection != previous)
        {
            rows[previous].color = Rail;
            rows[selection].color = Selected;
        }
        return false;
    }

    private Circuit CycleSelectedRoute()
    {
        routes[selection] = (Route)(((int)routes[selection] + 1) % 3);
        RefreshPanel();
        return EvaluateRoutes();
    }

    private void RefreshPanel()
    {
        loadA = loadB = 0;
        poweredCircuits = Circuit.None;
        for (int i = 0; i < routes.Length; i++)
        {
            rows[i].color = i == selection ? Selected : Rail;
            routeLabels[i].text = routes[i] == Route.Off ? "OFF" : $"Feed {routes[i]}";
            routeLabels[i].color = routes[i] == Route.Off ? Muted : Ink;
            if (routes[i] == Route.Off) continue;
            poweredCircuits |= (Circuit)(1 << i);
            if (routes[i] == Route.A) loadA += Loads[i];
            else loadB += Loads[i];
        }

        SetMeter(feedA, "A", loadA, CapacityA);
        SetMeter(feedB, "B", loadB, CapacityB);
        status.text = beforeOutage || revisiting ? "Switches change the house power immediately." :
            requiredCircuits switch
        {
            Circuit.All => "Bring all five circuits online.",
            Circuit.All & ~Circuit.Hall => "You can leave the hall off.",
            Circuit.Kitchen => "You can stop after restoring the kitchen.",
            _ => "You can leave the hall and bedrooms off."
        };
        status.color = Muted;
    }

    private static void SetMeter(TMP_Text meter, string feed, int load, int capacity)
    {
        bool overload = load > capacity;
        meter.text = $"Feed {feed}    {load} / {capacity}" + (overload ? "   OVERLOAD" : string.Empty);
        meter.color = overload ? Fault : Ink;
    }

    private Circuit EvaluateRoutes()
    {
        if (!beforeOutage) routes.CopyTo(testedRoutes, 0);
        bool kitchenMiswired = routes[KitchenIndex] == Route.A ||
            (!beforeOutage && routes[KitchenIndex] == Route.Off);
        string fault = kitchenMiswired ? "Kitchen must use Feed B."
            : loadA > CapacityA || loadB > CapacityB ? "A feed is overloaded. Move a circuit."
            : !beforeOutage && !revisiting && (poweredCircuits & requiredCircuits) != requiredCircuits
                ? "The circuits needed for this repair are still off." : null;
        if (beforeOutage)
            status.text = fault != null ? fault + " Breaker tripped." :
                poweredCircuits == Circuit.All ? "All circuits powered." : "Circuits marked OFF have no power.";
        else
            status.text = fault ?? (poweredCircuits == Circuit.All ? "All circuits restored." :
                "Power is back. The circuits marked OFF stay dark.");
        status.color = fault == null ? Ready : Fault;
        return fault == null ? poweredCircuits : Circuit.None;
    }

    internal void ShowTrippedBreaker()
    {
        status.text = "The breaker tripped. The house has no power.";
        status.color = Fault;
    }

    internal void Hide()
    {
        if (overlay == null || !overlay.activeSelf) return;

        if (beforeOutage) routes.CopyTo(preOutageRoutes, 0);
        overlay.SetActive(false);
    }
    internal void Destroy() => Object.Destroy(overlay);

    private static Image AddImage(Transform parent, string name, Vector2 size, Vector2 position, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.rectTransform.sizeDelta = size;
        image.rectTransform.anchoredPosition = position;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TMP_Text AddLabel(Transform parent, string text, float size, Vector2 position, Vector2 dimensions)
    {
        var label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        label.rectTransform.pivot = new Vector2(0f, .5f);
        label.rectTransform.sizeDelta = dimensions;
        label.rectTransform.anchoredPosition = position;
        label.fontSize = size;
        label.color = Ink;
        label.text = text;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.raycastTarget = false;
        return label;
    }
}
