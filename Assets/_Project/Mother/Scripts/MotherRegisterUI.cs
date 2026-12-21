using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One sale at the register: the receipt, what the customer pays, a typed answer for the change, a timer.
/// Stress makes the numbers swim: lines jitter and digits are briefly misread. Keyboard only.</summary>
public sealed class MotherRegisterUI : MonoBehaviour
{
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private int sortingOrder = 4;
    [SerializeField] private AudioClip keyClip;

    public sealed class Sale
    {
        public readonly List<(string name, int quantity, int priceCents)> Items = new List<(string, int, int)>();
        public int TotalCents;
        public int PaidCents;
        public int ChangeCents => PaidCents - TotalCents;
        /// <summary>Under heavy stress the register total cannot be read: the items have to be added up.</summary>
        public bool TotalUnreadable;
        /// <summary>Receipt shows the line totals in the right column (unit price moves next to the name),
        /// so a hidden total can still be added up.</summary>
        public bool ShowSubtotals;
        public string Header = "REGISTER 2";
        /// <summary>Null hides the "customer pays" line (closing count).</summary>
        public string PaidLabel = "Customer pays";
        public string AnswerLabel = "CHANGE";
        /// <summary>When set (>= 0) this is the expected answer instead of the change.</summary>
        public int AnswerOverride = -1;
        public int ExpectedCents => AnswerOverride >= 0 ? AnswerOverride : ChangeCents;
    }

    private CanvasGroup group;
    private RectTransform linesRoot;
    private readonly List<TMP_Text> lines = new List<TMP_Text>();
    private readonly List<string> lineText = new List<string>();
    private TMP_Text headerText;
    private TMP_Text totalText;
    private TMP_Text paidText;
    private TMP_Text answerText;
    private TMP_Text feedbackText;
    private TMP_Text hintText;
    private Image timerFill;
    private Image breathFill;
    private AudioSource source;
    private string typed = string.Empty;
    private Sale sale;
    private float timeLimit;
    private float timeLeft;
    private float misreadTimer;
    private int misreadLine = -1;
    private bool built;

    public bool Active { get; private set; }
    /// <summary>While true the customer's timer stands still (the phone has taken over the screen).</summary>
    public bool Paused { get; set; }
    public bool Finished { get; private set; }
    public bool Correct { get; private set; }
    public bool TimedOut { get; private set; }

    /// <summary>Typing is paused while the phone is open; the timer is not.</summary>
    public bool InputEnabled { get; set; } = true;

    /// <summary>0..100, set every frame by the director.</summary>
    public float Stress { get; set; }

    public float TimeLeft01 => timeLimit > 0f ? Mathf.Clamp01(timeLeft / timeLimit) : 0f;

    private void Awake()
    {
        Build();
    }

    public void Show(bool visible)
    {
        Build();
        group.gameObject.SetActive(visible);
        group.alpha = visible ? 1f : 0f;
    }

    public void SetHint(string hint)
    {
        Build();
        hintText.text = hint;
    }

    public void SetFeedback(string text, Color color)
    {
        Build();
        feedbackText.text = text;
        feedbackText.color = color;
    }

    /// <summary>Breathing progress 0..1 (hold SPACE); negative hides the ring.</summary>
    public void SetBreath(float progress)
    {
        Build();
        breathFill.transform.parent.gameObject.SetActive(progress >= 0f);
        breathFill.fillAmount = Mathf.Clamp01(progress);
    }

    public void Begin(Sale newSale, float seconds)
    {
        Build();
        sale = newSale;
        timeLimit = seconds;
        timeLeft = seconds;
        typed = string.Empty;
        Finished = false;
        Correct = false;
        TimedOut = false;
        Active = true;
        SetFeedback(string.Empty, Color.white);

        foreach (TMP_Text line in lines)
            Destroy(line.gameObject);
        lines.Clear();
        lineText.Clear();
        for (int i = 0; i < sale.Items.Count; i++)
        {
            (string name, int quantity, int price) = sale.Items[i];
            string left = quantity > 1 ? $"{quantity} × {name}" : name;
            string right = quantity > 1 ? $"{quantity} × {Euro(price)}" : Euro(price);
            if (sale.ShowSubtotals)
            {
                left = quantity > 1 ? $"{quantity} × {name} <size=80%>à {Euro(price)}</size>" : name;
                right = Euro(price * quantity);
            }
            string text = $"{left}<pos=62%>{right}";
            TMP_Text line = Txt(linesRoot, "Item " + i, 30, FontStyles.Normal, TextAlignmentOptions.Left);
            Place(line.rectTransform, new Vector2(0f, 1f), new Vector2(0f, -i * 44f), new Vector2(480f, 42f), new Vector2(0f, 1f));
            line.text = text;
            lines.Add(line);
            lineText.Add(text);
        }
        headerText.text = sale.Header;
        totalText.text = sale.TotalUnreadable ? "TOTAL<pos=62%>€ ##.##" : $"TOTAL<pos=62%>€ {Euro(sale.TotalCents)}";
        paidText.text = sale.PaidLabel != null ? $"{sale.PaidLabel}<pos=62%>€ {Euro(sale.PaidCents)}" : string.Empty;
        RefreshAnswer();
        Show(true);
    }

    public void End()
    {
        Active = false;
    }

    private void Update()
    {
        if (!Active || Finished)
            return;

        if (!Paused)
            timeLeft -= Time.deltaTime;
        timerFill.fillAmount = TimeLeft01;
        timerFill.color = TimeLeft01 > 0.3f ? new Color(0.55f, 0.8f, 0.6f) :
            Color.Lerp(new Color(0.9f, 0.2f, 0.2f), new Color(1f, 0.6f, 0.3f), Mathf.PingPong(Time.time * 4f, 1f));
        if (timeLeft <= 0f)
        {
            Finished = true;
            TimedOut = true;
            Correct = false;
            return;
        }

        Distort();

        if (!InputEnabled || AudioSettingsOverlay.IsOpen)
            return;

        foreach (char c in Input.inputString)
        {
            if (char.IsDigit(c) && typed.Length < 7)
                Type(typed + c);
            else if ((c == ',' || c == '.') && !typed.Contains("."))
                Type(typed + ".");
            else if (c == '\b' && typed.Length > 0)
                Type(typed.Substring(0, typed.Length - 1));
        }
        if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) && typed.Length > 0)
        {
            Finished = true;
            Correct = TryCents(typed, out int cents) && cents == sale.ExpectedCents;
        }
    }

    private void Type(string value)
    {
        typed = value;
        RefreshAnswer();
        if (keyClip != null)
            source.PlayOneShot(keyClip, 0.35f * MotherAmbience.SfxChannel);
    }

    private void RefreshAnswer()
    {
        bool caret = Mathf.Repeat(Time.time, 1f) < 0.5f;
        string label = sale != null ? sale.AnswerLabel : "CHANGE";
        answerText.text = $"{label}<pos=62%>€ {typed}{(caret ? "_" : " ")}";
    }

    /// <summary>The higher the stress, the more the receipt swims and digits are misread for a moment.</summary>
    private void Distort()
    {
        RefreshAnswer();
        float amount = Mathf.Clamp01((Stress - 45f) / 55f);
        for (int i = 0; i < lines.Count; i++)
        {
            float jitter = amount * 5f;
            lines[i].rectTransform.anchoredPosition = new Vector2(
                (Mathf.PerlinNoise(Time.time * 3f, i * 1.7f) - 0.5f) * jitter * 2f, -i * 44f + (Mathf.PerlinNoise(i * 2.3f, Time.time * 3f) - 0.5f) * jitter);
        }

        misreadTimer -= Time.deltaTime;
        if (misreadTimer > 0f)
            return;
        if (misreadLine >= 0 && misreadLine < lines.Count)
            lines[misreadLine].text = lineText[misreadLine];
        misreadLine = -1;
        if (amount > 0f && lines.Count > 0 && Random.value < amount * 0.6f)
        {
            misreadLine = Random.Range(0, lines.Count);
            lines[misreadLine].text = Misread(lineText[misreadLine]);
            misreadTimer = Random.Range(0.12f, 0.3f);
        }
        else
        {
            misreadTimer = Random.Range(0.4f, 1.1f);
        }
    }

    private static string Misread(string text)
    {
        var builder = new StringBuilder(text);
        int marker = text.IndexOf("<pos", System.StringComparison.Ordinal);
        int start = marker >= 0 ? text.IndexOf('>', marker) + 1 : 0;
        for (int i = start; i < builder.Length; i++)
            if (char.IsDigit(builder[i]) && Random.value < 0.5f)
                builder[i] = (char)('0' + Random.Range(0, 10));
        return builder.ToString();
    }

    public static string Euro(int cents)
    {
        return (cents / 100f).ToString("0.00", CultureInfo.InvariantCulture);
    }

    private static bool TryCents(string value, out int cents)
    {
        cents = 0;
        if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float euros))
            return false;
        cents = Mathf.RoundToInt(euros * 100f);
        return true;
    }

    private void Build()
    {
        if (built)
            return;
        built = true;
        if (font == null)
            font = TMP_Settings.defaultFontAsset;

        var canvasObject = new GameObject("MotherRegister Canvas", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Paper receipt on the left side of the screen.
        Image paper = Img(canvasObject.transform, "Receipt", new Color(0.95f, 0.94f, 0.9f, 0.96f));
        Place(paper.rectTransform, new Vector2(0f, 0.5f), new Vector2(70f, 40f), new Vector2(560f, 760f), new Vector2(0f, 0.5f));
        group = paper.gameObject.AddComponent<CanvasGroup>();

        headerText = Txt(paper.transform, "Header", 30, FontStyles.Bold, TextAlignmentOptions.Center);
        headerText.text = "REGISTER 2";
        headerText.characterSpacing = 10f;
        Place(headerText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(500f, 40f));

        var linesObject = new GameObject("Lines", typeof(RectTransform));
        linesObject.transform.SetParent(paper.transform, false);
        linesRoot = (RectTransform)linesObject.transform;
        Place(linesRoot, new Vector2(0.5f, 1f), new Vector2(0f, -84f), new Vector2(480f, 240f));

        Image rule = Img(paper.transform, "Rule", new Color(0.2f, 0.2f, 0.2f, 0.6f));
        Place(rule.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -340f), new Vector2(480f, 2f));
        totalText = Txt(paper.transform, "Total", 34, FontStyles.Bold, TextAlignmentOptions.Left);
        Place(totalText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -352f), new Vector2(480f, 46f));
        paidText = Txt(paper.transform, "Paid", 30, FontStyles.Normal, TextAlignmentOptions.Left);
        Place(paidText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -404f), new Vector2(480f, 42f));

        Image answerBox = Img(paper.transform, "AnswerBox", new Color(0.1f, 0.12f, 0.1f, 0.95f));
        Place(answerBox.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -466f), new Vector2(500f, 64f));
        answerText = Txt(answerBox.transform, "Answer", 36, FontStyles.Bold, TextAlignmentOptions.Left);
        answerText.color = new Color(0.55f, 1f, 0.6f);
        Place(answerText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(470f, 60f));

        Image timerTrack = Img(paper.transform, "TimerTrack", new Color(0f, 0f, 0f, 0.15f));
        Place(timerTrack.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -546f), new Vector2(500f, 14f));
        timerFill = Img(timerTrack.transform, "Fill", Color.green);
        timerFill.rectTransform.anchorMin = Vector2.zero;
        timerFill.rectTransform.anchorMax = Vector2.one;
        timerFill.rectTransform.offsetMin = timerFill.rectTransform.offsetMax = Vector2.zero;
        timerFill.type = Image.Type.Filled;
        timerFill.fillMethod = Image.FillMethod.Horizontal;

        feedbackText = Txt(paper.transform, "Feedback", 28, FontStyles.Bold, TextAlignmentOptions.Center);
        Place(feedbackText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -576f), new Vector2(500f, 80f));
        hintText = Txt(paper.transform, "Hint", 20, FontStyles.Italic, TextAlignmentOptions.Center);
        hintText.color = new Color(0.3f, 0.3f, 0.32f);
        Place(hintText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(520f, 60f));

        Image breathTrack = Img(canvasObject.transform, "Breath", new Color(1f, 1f, 1f, 0.15f));
        Place(breathTrack.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 140f), new Vector2(140f, 140f));
        breathFill = Img(breathTrack.transform, "Fill", new Color(0.6f, 0.85f, 1f, 0.85f));
        breathFill.rectTransform.anchorMin = Vector2.zero;
        breathFill.rectTransform.anchorMax = Vector2.one;
        breathFill.rectTransform.offsetMin = breathFill.rectTransform.offsetMax = Vector2.zero;
        breathFill.type = Image.Type.Filled;
        breathFill.fillMethod = Image.FillMethod.Radial360;
        TMP_Text breathLabel = Txt(breathTrack.transform, "Label", 24, FontStyles.Bold, TextAlignmentOptions.Center);
        breathLabel.text = "breathe";
        breathLabel.color = Color.white;
        breathLabel.rectTransform.anchorMin = Vector2.zero;
        breathLabel.rectTransform.anchorMax = Vector2.one;
        breathLabel.rectTransform.offsetMin = breathLabel.rectTransform.offsetMax = Vector2.zero;
        breathTrack.gameObject.SetActive(false);

        paper.gameObject.SetActive(false);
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
        text.color = new Color(0.12f, 0.12f, 0.12f);
        text.raycastTarget = false;
        text.enableWordWrapping = false;
        text.richText = true;
        return text;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot ?? new Vector2(0.5f, anchor.y);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
