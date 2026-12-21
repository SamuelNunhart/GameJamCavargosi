using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Fullscreen fade, title card, objective line and the noise meter for the mother's night scene.
/// Builds its own overlay canvas below DialogueUI, so dialogue stays readable over black.</summary>
public sealed class MotherScreenFx : MonoBehaviour
{
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private int sortingOrder = -5;

    private Image black;
    private CanvasGroup titleGroup;
    private TMP_Text titleText;
    private TMP_Text subtitleText;
    private CanvasGroup objectiveGroup;
    private TMP_Text objectiveText;
    private TMP_Text hintText;
    private CanvasGroup noiseGroup;
    private Image noiseFill;
    private TMP_Text noiseLabel;
    private CanvasGroup statusGroup;
    private Image stressFill;
    private TMP_Text moneyText;
    private CanvasGroup summaryGroup;
    private TMP_Text summaryBody;
    private bool built;

    public float BlackAlpha
    {
        get { Build(); return black.color.a; }
        set { Build(); black.color = new Color(0f, 0f, 0f, Mathf.Clamp01(value)); }
    }

    private void Awake()
    {
        Build();
    }

    /// <summary>Fades the black overlay to the target alpha.</summary>
    public IEnumerator Fade(float target, float duration)
    {
        Build();
        float start = BlackAlpha;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            BlackAlpha = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, elapsed / duration));
            yield return null;
        }
        BlackAlpha = target;
    }

    public void ShowTitle(string title, string subtitle)
    {
        Build();
        titleText.text = title;
        subtitleText.text = subtitle;
        StartCoroutine(FadeGroup(titleGroup, 1f, 1.2f));
    }

    public IEnumerator HideTitle(float duration)
    {
        yield return FadeGroup(titleGroup, 0f, duration);
    }

    /// <summary>Shows the current task in the top-left corner. Empty text hides it.</summary>
    public void SetObjective(string objective, string hint)
    {
        Build();
        bool visible = !string.IsNullOrEmpty(objective);
        if (visible)
        {
            objectiveText.text = objective;
            hintText.text = hint ?? string.Empty;
        }
        StartCoroutine(FadeGroup(objectiveGroup, visible ? 1f : 0f, 0.6f));
    }

    /// <summary>Noise in 0..1, visibility in 0..1 (the meter is only shown close to the sleeper).</summary>
    public void SetNoise(float noise, float visibility)
    {
        Build();
        noiseFill.fillAmount = Mathf.Clamp01(noise);
        noiseFill.color = Color.Lerp(new Color(0.85f, 0.85f, 0.8f, 0.9f), new Color(0.9f, 0.25f, 0.2f, 0.95f), noise);
        noiseGroup.alpha = Mathf.MoveTowards(noiseGroup.alpha, Mathf.Clamp01(visibility), Time.deltaTime * 3f);
    }

    /// <summary>The same bottom meter with another label (e.g. how hard the phone pulls on the way home).</summary>
    public void SetMeter(string label, float value, float visibility)
    {
        Build();
        noiseLabel.text = label;
        SetNoise(value, visibility);
    }

    /// <summary>Top-right status: stress bar (0..100) and cash. Shown from the morning on.</summary>
    public void SetStatus(float stress, float money, bool visible)
    {
        Build();
        float t = Mathf.Clamp01(stress / 100f);
        stressFill.fillAmount = t;
        stressFill.color = Color.Lerp(new Color(0.55f, 0.8f, 0.6f, 0.95f), new Color(0.9f, 0.22f, 0.2f, 0.95f), t);
        moneyText.text = $"€ {money:0.00}";
        if ((statusGroup.alpha > 0.5f) != visible)
            StartCoroutine(FadeGroup(statusGroup, visible ? 1f : 0f, 0.5f));
    }

    /// <summary>End-of-shift summary: plain white text like the game's centre messages, but at the bottom of the screen.</summary>
    public void ShowSummary(string body)
    {
        Build();
        if (toast != null)
        {
            StopCoroutine(toast);
            toast = null;
        }
        summaryBody.text = body;
        StartCoroutine(FadeGroup(summaryGroup, 1f, 0.4f));
    }

    /// <summary>Short message in the same place as the summary (bottom), hidden again after a while.</summary>
    public void ShowToast(string text, float seconds)
    {
        Build();
        if (toast != null)
            StopCoroutine(toast);
        toast = StartCoroutine(Toast(text, seconds));
    }

    private Coroutine toast;

    private IEnumerator Toast(string text, float seconds)
    {
        summaryBody.text = text;
        yield return FadeGroup(summaryGroup, 1f, 0.25f);
        yield return new WaitForSeconds(seconds);
        yield return FadeGroup(summaryGroup, 0f, 0.4f);
        toast = null;
    }

    public IEnumerator HideSummary(float duration)
    {
        Build();
        yield return FadeGroup(summaryGroup, 0f, duration);
    }

    private IEnumerator FadeGroup(CanvasGroup group, float target, float duration)
    {
        float start = group.alpha;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            group.alpha = Mathf.Lerp(start, target, elapsed / duration);
            yield return null;
        }
        group.alpha = target;
    }

    private void Build()
    {
        if (built)
            return;
        built = true;

        if (font == null)
            font = TMP_Settings.defaultFontAsset;

        var canvasObject = new GameObject("MotherScreenFx Canvas", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        black = CreateImage(canvasObject.transform, "Black", Color.black);
        Stretch(black.rectTransform);
        black.raycastTarget = false;

        titleGroup = CreateGroup(canvasObject.transform, "Title");
        Stretch((RectTransform)titleGroup.transform);
        // Title sits above the centre; the subtitle grows downwards from below it, so multi-line
        // subtitles (end cards) never overlap the title.
        titleText = CreateText(titleGroup.transform, "TitleText", 96, FontStyles.Normal, TextAlignmentOptions.Bottom);
        Place(titleText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(1600f, 140f), new Vector2(0.5f, 0f));
        titleText.characterSpacing = 18f;
        subtitleText = CreateText(titleGroup.transform, "SubtitleText", 34, FontStyles.Italic, TextAlignmentOptions.Top);
        Place(subtitleText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1500f, 420f), new Vector2(0.5f, 1f));
        subtitleText.lineSpacing = 12f;
        subtitleText.color = new Color(0.8f, 0.8f, 0.85f);
        titleGroup.alpha = 0f;

        objectiveGroup = CreateGroup(canvasObject.transform, "Objective");
        Stretch((RectTransform)objectiveGroup.transform);
        objectiveText = CreateText(objectiveGroup.transform, "ObjectiveText", 34, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        Place(objectiveText.rectTransform, new Vector2(0f, 1f), new Vector2(60f, -50f), new Vector2(1000f, 50f), new Vector2(0f, 1f));
        hintText = CreateText(objectiveGroup.transform, "HintText", 24, FontStyles.Italic, TextAlignmentOptions.TopLeft);
        Place(hintText.rectTransform, new Vector2(0f, 1f), new Vector2(60f, -100f), new Vector2(1000f, 80f), new Vector2(0f, 1f));
        hintText.color = new Color(0.75f, 0.75f, 0.78f, 0.9f);
        objectiveGroup.alpha = 0f;

        noiseGroup = CreateGroup(canvasObject.transform, "Noise");
        var noiseRoot = (RectTransform)noiseGroup.transform;
        Place(noiseRoot, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(360f, 60f));
        noiseLabel = CreateText(noiseRoot, "NoiseLabel", 22, FontStyles.Normal, TextAlignmentOptions.Center);
        noiseLabel.text = "NOISE";
        noiseLabel.characterSpacing = 12f;
        Place(noiseLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(360f, 28f), new Vector2(0.5f, 1f));
        Image track = CreateImage(noiseRoot, "Track", new Color(1f, 1f, 1f, 0.15f));
        Place(track.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(340f, 10f), new Vector2(0.5f, 0f));
        noiseFill = CreateImage(track.transform, "Fill", Color.white);
        Stretch(noiseFill.rectTransform);
        noiseFill.type = Image.Type.Filled;
        noiseFill.fillMethod = Image.FillMethod.Horizontal;
        noiseFill.fillAmount = 0f;
        noiseGroup.alpha = 0f;

        statusGroup = CreateGroup(canvasObject.transform, "Status");
        var statusRoot = (RectTransform)statusGroup.transform;
        Place(statusRoot, new Vector2(1f, 1f), new Vector2(-50f, -45f), new Vector2(380f, 110f), new Vector2(1f, 1f));
        TMP_Text stressLabel = CreateText(statusRoot, "StressLabel", 22, FontStyles.Normal, TextAlignmentOptions.TopRight);
        stressLabel.text = "STRESS";
        stressLabel.characterSpacing = 12f;
        Place(stressLabel.rectTransform, new Vector2(1f, 1f), Vector2.zero, new Vector2(380f, 28f), new Vector2(1f, 1f));
        Image stressTrack = CreateImage(statusRoot, "StressTrack", new Color(1f, 1f, 1f, 0.15f));
        Place(stressTrack.rectTransform, new Vector2(1f, 1f), new Vector2(0f, -34f), new Vector2(380f, 12f), new Vector2(1f, 1f));
        stressFill = CreateImage(stressTrack.transform, "Fill", Color.white);
        Stretch(stressFill.rectTransform);
        stressFill.type = Image.Type.Filled;
        stressFill.fillMethod = Image.FillMethod.Horizontal;
        moneyText = CreateText(statusRoot, "MoneyText", 34, FontStyles.Bold, TextAlignmentOptions.TopRight);
        Place(moneyText.rectTransform, new Vector2(1f, 1f), new Vector2(0f, -56f), new Vector2(380f, 46f), new Vector2(1f, 1f));
        statusGroup.alpha = 0f;

        summaryGroup = CreateGroup(canvasObject.transform, "Summary");
        var summaryRoot = (RectTransform)summaryGroup.transform;
        Place(summaryRoot, new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(1600f, 160f), new Vector2(0.5f, 0f));
        summaryBody = CreateText(summaryRoot, "Body", 48, FontStyles.Bold, TextAlignmentOptions.Bottom);
        summaryBody.color = Color.white;
        summaryBody.lineSpacing = 10f;
        Stretch(summaryBody.rectTransform);
        summaryGroup.alpha = 0f;
    }

    private static CanvasGroup CreateGroup(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var group = go.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        return group;
    }

    private static Image CreateImage(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private TMP_Text CreateText(Transform parent, string name, float size, FontStyles style, TextAlignmentOptions alignment)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshProUGUI>();
        if (font != null)
            text.font = font;
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = alignment;
        text.color = new Color(0.95f, 0.93f, 0.88f);
        text.raycastTarget = false;
        text.enableWordWrapping = true;
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot ?? new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
