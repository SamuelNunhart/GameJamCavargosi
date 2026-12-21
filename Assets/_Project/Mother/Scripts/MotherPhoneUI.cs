using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Maria's phone as a screen overlay: lock screen with clock, alarm and notification cards, vibration.
/// The same phone later hosts the slot machine during her shift.</summary>
public sealed class MotherPhoneUI : MonoBehaviour
{
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private AudioClip alarmLoop;
    [SerializeField] private AudioClip notificationClip;
    [SerializeField] private int sortingOrder = 5;
    [SerializeField] private AudioClip reelTickClip;

    // Classic fruit-machine symbols. Index 0 must stay the seven (jackpot). The pictures are
    // Resources/MotherSlots/slot_N.png (+ slot_N_blur.png for the spinning reels).
    private static readonly string[] Symbols = { "7", "CHERRY", "LEMON", "ORANGE", "PLUM", "GRAPES", "MELON", "BELL" };
    private static readonly Color[] SymbolColors =
    {
        new Color(0.85f, 0.1f, 0.1f), new Color(0.8f, 0.05f, 0.1f), new Color(0.85f, 0.7f, 0.05f), new Color(0.95f, 0.5f, 0.05f),
        new Color(0.45f, 0.12f, 0.55f), new Color(0.38f, 0.14f, 0.52f), new Color(0.2f, 0.55f, 0.2f), new Color(0.85f, 0.6f, 0.1f)
    };
    private const int ReelCells = 5;
    private const float CellHeight = 84f;
    private const float ReelSpeed = 13f;
    private const float StopOvershoot = 1.25f;

    private sealed class Reel
    {
        public Image frame;
        public RawImage[] cells;
        public TMP_Text[] labels;
        public int[] symbols;
        public int[] laps;
        public float position;
        public int locked = -1;
        public bool blurred;
    }

    private RectTransform phone;
    private TMP_Text clockText;
    private TMP_Text dateText;
    private GameObject card;
    private Image cardAccent;
    private TMP_Text cardTitle;
    private TMP_Text cardBody;
    private TMP_Text cardAction;
    private AudioSource source;
    private GameObject slotsPanel;
    private Reel[] reels = new Reel[0];
    private Texture2D[] symbolTextures;
    private Texture2D[] blurTextures;
    private Image payline;
    private Coroutine flashing;
    private TMP_Text slotsCredit;
    private TMP_Text slotsMessage;
    private TMP_Text slotsHint;
    private Vector2 shownPosition = new Vector2(-90f, 50f);
    private Vector2 hiddenPosition = new Vector2(-90f, -800f);
    private Vector2 basePosition;
    private bool vibrating;
    private bool built;

    public bool IsShown { get; private set; }

    private void Awake()
    {
        Build();
    }

    public IEnumerator Show(string time, string date)
    {
        Build();
        clockText.text = time;
        dateText.text = date;
        phone.gameObject.SetActive(true);
        IsShown = true;
        yield return Slide(hiddenPosition, shownPosition, 0.45f);
    }

    public IEnumerator Hide()
    {
        Build();
        StopAlarm();
        IsShown = false;
        yield return Slide(basePosition, hiddenPosition, 0.35f);
        phone.gameObject.SetActive(false);
    }

    public void SetCard(string title, string body, string action, Color accent)
    {
        Build();
        card.SetActive(true);
        cardTitle.text = title;
        cardBody.text = body;
        cardAction.text = action;
        cardAccent.color = accent;
    }

    /// <summary>Switches the phone screen between the lock screen and the LUCKY SPINS slot app.</summary>
    public void ShowSlots(bool on)
    {
        Build();
        slotsPanel.SetActive(on);
        if (on)
            card.SetActive(false);
        clockText.gameObject.SetActive(!on);
        dateText.gameObject.SetActive(!on);
    }

    public bool SlotsVisible => slotsPanel != null && slotsPanel.activeSelf;

    public void SetSlotsInfo(string credit, string message, string hint)
    {
        Build();
        slotsCredit.text = credit;
        slotsMessage.text = message;
        slotsHint.text = hint;
    }

    public static int SymbolCount => Symbols.Length;

    /// <summary>Spins the three reels like a real fruit machine (the strips run down, blurred) and stops
    /// them one by one, left to right, with a small bounce, on the given symbol indices (middle row = payline).</summary>
    public IEnumerator Spin(int[] result, float duration)
    {
        Build();
        if (flashing != null)
        {
            StopCoroutine(flashing);
            flashing = null;
            ResetFlash();
        }
        int count = reels.Length;
        var stopAt = new float[count];
        var stopping = new bool[count];
        var done = new bool[count];
        var from = new float[count];
        var target = new float[count];
        var stopStart = new float[count];
        var stopDuration = new float[count];
        for (int i = 0; i < count; i++)
        {
            reels[i].locked = -1;
            stopAt[i] = duration * (0.45f + 0.22f * i);
        }

        float elapsed = 0f;
        float nextTick = 0f;
        int finished = 0;
        while (finished < count)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            for (int i = 0; i < count; i++)
            {
                if (done[i])
                    continue;
                Reel reel = reels[i];
                if (!stopping[i])
                {
                    reel.position += ReelSpeed * dt;
                    SetBlur(reel, true);
                    if (elapsed >= stopAt[i])
                    {
                        // Land exactly on a whole cell; the cell that will end in the middle is hidden
                        // below the window right now, so it can take the result without a visible pop.
                        stopping[i] = true;
                        from[i] = reel.position;
                        target[i] = Mathf.Floor(reel.position) + 3f;
                        stopStart[i] = elapsed;
                        stopDuration[i] = (target[i] - from[i]) * (StopOvershoot + 3f) / ReelSpeed;
                        int cell = Mod(2 - (int)target[i], ReelCells);
                        reel.locked = cell;
                        SetSymbol(reel, cell, result[i]);
                    }
                }
                else
                {
                    float t = Mathf.Clamp01((elapsed - stopStart[i]) / stopDuration[i]);
                    reel.position = from[i] + (target[i] - from[i]) * EaseOutBack(t);
                    SetBlur(reel, t < 0.3f);
                    if (t >= 1f)
                    {
                        reel.position = target[i];
                        done[i] = true;
                        finished++;
                        if (reelTickClip != null)
                            source.PlayOneShot(reelTickClip, 0.9f * MotherAmbience.SfxChannel);
                    }
                }
                Layout(reel);
            }
            if (elapsed >= nextTick && finished < count)
            {
                nextTick = elapsed + 0.075f;
                if (reelTickClip != null)
                    source.PlayOneShot(reelTickClip, 0.22f * MotherAmbience.SfxChannel);
            }
            yield return null;
        }
    }

    /// <summary>Blinks the reels that make the win (2 = first two, 3 = all three) and the payline.</summary>
    public void FlashWin(int matched)
    {
        Build();
        if (flashing != null)
            StopCoroutine(flashing);
        flashing = StartCoroutine(Flash(Mathf.Clamp(matched, 0, reels.Length)));
    }

    private IEnumerator Flash(int matched)
    {
        for (int k = 0; k < 8; k++)
        {
            bool on = k % 2 == 0;
            for (int i = 0; i < matched; i++)
                reels[i].frame.color = on ? new Color(1f, 0.95f, 0.45f) : new Color(1f, 0.55f, 0.1f);
            if (payline != null)
                payline.color = on ? new Color(1f, 0.95f, 0.3f) : new Color(0.9f, 0.1f, 0.1f, 0.85f);
            yield return new WaitForSeconds(0.16f);
        }
        ResetFlash();
        flashing = null;
    }

    private void ResetFlash()
    {
        foreach (Reel reel in reels)
            reel.frame.color = ReelFrameColor;
        if (payline != null)
            payline.color = new Color(0.9f, 0.1f, 0.1f, 0.85f);
    }

    private static readonly Color ReelFrameColor = new Color(0.55f, 0.38f, 0.08f);

    private static float EaseOutBack(float t)
    {
        float c = StopOvershoot;
        float u = t - 1f;
        return 1f + (c + 1f) * u * u * u + c * u * u;
    }

    private static int Mod(int a, int m) => ((a % m) + m) % m;

    /// <summary>Places the strip cells; a cell that wraps from the bottom to the top gets a new random symbol.</summary>
    private void Layout(Reel reel)
    {
        for (int c = 0; c < ReelCells; c++)
        {
            float raw = c + reel.position;
            int lap = Mathf.FloorToInt(raw / ReelCells);
            if (lap != reel.laps[c])
            {
                reel.laps[c] = lap;
                if (c != reel.locked)
                    SetSymbol(reel, c, Random.Range(0, Symbols.Length));
            }
            float y = raw - lap * ReelCells - 2f;                    // -2 .. 3, 0 = payline, + = lower
            reel.cells[c].rectTransform.anchoredPosition = new Vector2(0f, -y * CellHeight);
        }
    }

    private void SetSymbol(Reel reel, int cell, int symbol)
    {
        reel.symbols[cell] = symbol;
        ApplyCell(reel, cell);
    }

    private void SetBlur(Reel reel, bool on)
    {
        if (reel.blurred == on)
            return;
        reel.blurred = on;
        for (int c = 0; c < ReelCells; c++)
            ApplyCell(reel, c);
    }

    private void ApplyCell(Reel reel, int cell)
    {
        int symbol = reel.symbols[cell];
        Texture2D[] set = reel.blurred && blurTextures != null ? blurTextures : symbolTextures;
        Texture2D texture = set != null ? set[symbol] : null;
        reel.cells[cell].texture = texture;
        reel.cells[cell].color = texture != null ? Color.white : new Color(0f, 0f, 0f, 0f);
        reel.labels[cell].text = texture != null ? string.Empty : Symbols[symbol];
        reel.labels[cell].color = SymbolColors[symbol];
    }

    private static Texture2D[] LoadSymbols(string suffix)
    {
        var textures = new Texture2D[Symbols.Length];
        for (int i = 0; i < textures.Length; i++)
        {
            textures[i] = Resources.Load<Texture2D>("MotherSlots/slot_" + i + suffix);
            if (textures[i] == null)
                return null;
        }
        return textures;
    }

    public void PlayClip(AudioClip clip, float volume)
    {
        Build();
        if (clip != null)
            source.PlayOneShot(clip, volume * MotherAmbience.SfxChannel);
    }

    public void ClearCard()
    {
        Build();
        card.SetActive(false);
    }

    public void StartAlarm()
    {
        Build();
        vibrating = true;
        if (alarmLoop != null)
        {
            source.clip = alarmLoop;
            source.loop = true;
            source.volume = 0.55f * MotherAmbience.SfxChannel;
            source.Play();
        }
    }

    public void StopAlarm()
    {
        vibrating = false;
        if (source != null && source.loop)
        {
            source.Stop();
            source.loop = false;
        }
    }

    /// <summary>Short notification sound with one buzz.</summary>
    public void Ding()
    {
        Build();
        if (notificationClip != null)
            source.PlayOneShot(notificationClip, 0.7f * MotherAmbience.SfxChannel);
        StartCoroutine(Buzz(0.35f));
    }

    private IEnumerator Buzz(float duration)
    {
        bool previous = vibrating;
        vibrating = true;
        yield return new WaitForSeconds(duration);
        vibrating = previous;
    }

    private void Update()
    {
        if (phone == null || !IsShown)
            return;
        Vector2 shake = vibrating ? new Vector2(Mathf.Sin(Time.time * 90f) * 4f, Mathf.Cos(Time.time * 77f) * 2f) : Vector2.zero;
        phone.anchoredPosition = basePosition + shake;
    }

    private IEnumerator Slide(Vector2 from, Vector2 to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            basePosition = Vector2.Lerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / duration));
            phone.anchoredPosition = basePosition;
            yield return null;
        }
        basePosition = to;
        phone.anchoredPosition = to;
    }

    private void Build()
    {
        if (built)
            return;
        built = true;
        if (font == null)
            font = TMP_Settings.defaultFontAsset;

        var canvasObject = new GameObject("MotherPhone Canvas", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        Image bezel = Img(canvasObject.transform, "Phone", new Color(0.02f, 0.02f, 0.025f, 1f));
        phone = bezel.rectTransform;
        phone.anchorMin = phone.anchorMax = new Vector2(1f, 0f);
        phone.pivot = new Vector2(1f, 0f);
        phone.sizeDelta = new Vector2(390f, 740f);
        phone.anchoredPosition = hiddenPosition;
        basePosition = hiddenPosition;

        Image screen = Img(phone, "Screen", new Color(0.09f, 0.1f, 0.16f, 1f));
        Stretch(screen.rectTransform, 14f);
        Image glow = Img(screen.transform, "Wallpaper", new Color(0.25f, 0.18f, 0.35f, 0.35f));
        glow.rectTransform.anchorMin = new Vector2(0f, 0.55f);
        glow.rectTransform.anchorMax = Vector2.one;
        glow.rectTransform.offsetMin = glow.rectTransform.offsetMax = Vector2.zero;

        clockText = Txt(screen.transform, "Clock", 110, FontStyles.Normal, TextAlignmentOptions.Center);
        Place(clockText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(340f, 130f));
        dateText = Txt(screen.transform, "Date", 26, FontStyles.Normal, TextAlignmentOptions.Center);
        Place(dateText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(340f, 40f));
        dateText.color = new Color(0.85f, 0.85f, 0.9f, 0.85f);

        Image cardBackground = Img(screen.transform, "Card", new Color(1f, 1f, 1f, 0.12f));
        card = cardBackground.gameObject;
        Place(cardBackground.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -330f), new Vector2(330f, 190f));
        cardAccent = Img(cardBackground.transform, "Accent", new Color(1f, 0.75f, 0.2f));
        cardAccent.rectTransform.anchorMin = new Vector2(0f, 0f);
        cardAccent.rectTransform.anchorMax = new Vector2(0f, 1f);
        cardAccent.rectTransform.pivot = new Vector2(0f, 0.5f);
        cardAccent.rectTransform.sizeDelta = new Vector2(7f, 0f);
        cardAccent.rectTransform.anchoredPosition = Vector2.zero;
        cardTitle = Txt(cardBackground.transform, "Title", 24, FontStyles.Bold, TextAlignmentOptions.TopLeft);
        Place(cardTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(6f, -14f), new Vector2(290f, 34f));
        cardBody = Txt(cardBackground.transform, "Body", 22, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        Place(cardBody.rectTransform, new Vector2(0.5f, 1f), new Vector2(6f, -52f), new Vector2(290f, 90f));
        cardAction = Txt(cardBackground.transform, "Action", 20, FontStyles.Italic, TextAlignmentOptions.BottomRight);
        Place(cardAction.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(300f, 30f));
        cardAction.color = new Color(1f, 0.85f, 0.55f);
        card.SetActive(false);

        // Slot app: flashy, cheap colours, three reels, credit counter.
        Image slots = Img(screen.transform, "Slots", new Color(0.18f, 0.02f, 0.22f, 1f));
        Stretch(slots.rectTransform, 0f);
        slotsPanel = slots.gameObject;
        TMP_Text logo = Txt(slots.transform, "Logo", 40, FontStyles.Bold, TextAlignmentOptions.Center);
        logo.text = "LUCKY SPINS";
        logo.color = new Color(1f, 0.8f, 0.2f);
        Place(logo.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(340f, 60f));
        slotsCredit = Txt(slots.transform, "Credit", 24, FontStyles.Normal, TextAlignmentOptions.Center);
        Place(slotsCredit.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -95f), new Vector2(340f, 34f));
        // Cabinet: gold frame, three white reels behind glass, red payline across the middle row.
        symbolTextures = LoadSymbols(string.Empty);
        blurTextures = LoadSymbols("_blur");
        var shade = Resources.Load<Texture2D>("MotherSlots/reel_shade");
        float windowHeight = CellHeight * 3f;
        Image cabinet = Img(slots.transform, "Cabinet", new Color(0.86f, 0.64f, 0.16f));
        Place(cabinet.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -136f), new Vector2(344f, windowHeight + 28f));
        Image cabinetInner = Img(cabinet.transform, "Inner", new Color(0.1f, 0.02f, 0.06f));
        Stretch(cabinetInner.rectTransform, 5f);
        reels = new Reel[3];
        for (int i = 0; i < 3; i++)
        {
            var reel = new Reel
            {
                cells = new RawImage[ReelCells],
                labels = new TMP_Text[ReelCells],
                symbols = new int[ReelCells],
                laps = new int[ReelCells],
            };
            reel.frame = Img(cabinetInner.transform, "Reel " + i, ReelFrameColor);
            Place(reel.frame.rectTransform, new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 108f, 0f), new Vector2(104f, windowHeight + 8f));
            reel.frame.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            reel.frame.rectTransform.anchoredPosition = new Vector2((i - 1) * 108f, 0f);
            Image window = Img(reel.frame.transform, "Window", new Color(0.98f, 0.97f, 0.92f));
            Stretch(window.rectTransform, 4f);
            window.gameObject.AddComponent<RectMask2D>();
            for (int c = 0; c < ReelCells; c++)
            {
                var cellObject = new GameObject("Cell " + c, typeof(RectTransform));
                cellObject.transform.SetParent(window.transform, false);
                RawImage cell = cellObject.AddComponent<RawImage>();
                cell.raycastTarget = false;
                RectTransform rect = cell.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(80f, 80f);
                reel.cells[c] = cell;
                TMP_Text label = Txt(cellObject.transform, "Label", 20, FontStyles.Bold, TextAlignmentOptions.Center);
                Stretch(label.rectTransform, -10f);
                reel.labels[c] = label;
                reel.laps[c] = int.MinValue;
            }
            if (shade != null)
            {
                var shadeObject = new GameObject("Curve shade", typeof(RectTransform));
                shadeObject.transform.SetParent(window.transform, false);
                RawImage curve = shadeObject.AddComponent<RawImage>();
                curve.texture = shade;
                curve.raycastTarget = false;
                Stretch(curve.rectTransform, 0f);
            }
            reel.position = Random.Range(0, ReelCells);
            reels[i] = reel;
            Layout(reel);
        }
        payline = Img(cabinetInner.transform, "Payline", new Color(0.9f, 0.1f, 0.1f, 0.85f));
        payline.rectTransform.anchorMin = payline.rectTransform.anchorMax = payline.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        payline.rectTransform.sizeDelta = new Vector2(334f, 3f);
        payline.rectTransform.anchoredPosition = Vector2.zero;
        foreach (float side in new[] { -1f, 1f })
        {
            Image arrow = Img(cabinetInner.transform, "Payline marker", new Color(0.95f, 0.15f, 0.1f));
            arrow.rectTransform.anchorMin = arrow.rectTransform.anchorMax = arrow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            arrow.rectTransform.sizeDelta = new Vector2(10f, 10f);
            arrow.rectTransform.anchoredPosition = new Vector2(side * 163f, 0f);
            arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }
        TMP_Text paytable = Txt(slots.transform, "Paytable", 17, FontStyles.Normal, TextAlignmentOptions.Center);
        Place(paytable.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -432f), new Vector2(340f, 50f));
        paytable.text = "<color=#ff5050>7 7 7</color> = € 25     3 same = € 5     2 same = € 1";
        paytable.color = new Color(1f, 0.9f, 0.75f, 0.85f);
        slotsMessage = Txt(slots.transform, "Message", 28, FontStyles.Bold, TextAlignmentOptions.Center);
        Place(slotsMessage.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -478f), new Vector2(340f, 90f));
        slotsHint = Txt(slots.transform, "Hint", 22, FontStyles.Italic, TextAlignmentOptions.Center);
        Place(slotsHint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(340f, 70f));
        slotsHint.color = new Color(1f, 0.85f, 0.6f);
        slotsPanel.SetActive(false);

        phone.gameObject.SetActive(false);

        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
    }

    private static Image Img(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private TMP_Text Txt(Transform parent, string name, float size, FontStyles style, TextAlignmentOptions alignment)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshProUGUI>();
        if (font != null)
            text.font = font;
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        text.enableWordWrapping = true;
        return text;
    }

    private static void Stretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, anchor.y);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
