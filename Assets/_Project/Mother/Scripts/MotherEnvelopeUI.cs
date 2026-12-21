using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Morning minigame: split the cash into the envelopes. Keyboard only (the cursor stays locked):
/// W/S choose an envelope, A/D take or add money, Enter or E confirms. There is never enough for everything.</summary>
public sealed class MotherEnvelopeUI : MonoBehaviour
{
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private int sortingOrder = 6;
    [SerializeField] private AudioClip addClip;
    [SerializeField] private AudioClip removeClip;

    private CanvasGroup group;
    private RectTransform rowsRoot;
    private TMP_Text cashText;
    private TMP_Text leftText;
    private TMP_Text hintText;
    private Row[] rows = new Row[0];
    private AudioSource source;
    private bool built;

    private sealed class Row
    {
        public Image Background;
        public TMP_Text Name;
        public TMP_Text Need;
        public TMP_Text Amount;
        public Image Fill;
    }

    private void Awake()
    {
        Build();
    }

    /// <summary>Runs until the player confirms. <paramref name="done"/> receives the euros put into each envelope.</summary>
    public IEnumerator Run(float cash, string[] names, int[] needs, int step, Action<int[]> done)
    {
        Build();
        CreateRows(names, needs);
        var amounts = new int[names.Length];
        int selected = 0;
        cashText.text = $"Cash: € {cash:0.00}";
        hintText.text = "W / S  choose        A / D  − / + € " + step + "        Enter  confirm";
        group.gameObject.SetActive(true);
        yield return Fade(1f, 0.35f);
        yield return null;

        while (true)
        {
            int total = 0;
            foreach (int a in amounts)
                total += a;
            float left = cash - total;
            Refresh(names, needs, amounts, selected, left);

            if (!AudioSettingsOverlay.IsOpen)
            {
                if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
                    selected = (selected + names.Length - 1) % names.Length;
                else if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
                    selected = (selected + 1) % names.Length;
                else if ((Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) && left >= step && amounts[selected] < needs[selected])
                {
                    amounts[selected] = Mathf.Min(needs[selected], amounts[selected] + step);
                    Play(addClip);
                }
                else if ((Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) && amounts[selected] > 0)
                {
                    amounts[selected] = Mathf.Max(0, amounts[selected] - step);
                    Play(removeClip);
                }
                else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.E))
                {
                    break;
                }
            }
            yield return null;
        }

        yield return Fade(0f, 0.3f);
        group.gameObject.SetActive(false);
        done?.Invoke(amounts);
    }

    private void Refresh(string[] names, int[] needs, int[] amounts, int selected, float left)
    {
        for (int i = 0; i < rows.Length; i++)
        {
            Row row = rows[i];
            bool full = amounts[i] >= needs[i];
            row.Background.color = i == selected ? new Color(1f, 1f, 1f, 0.12f) : new Color(1f, 1f, 1f, 0.03f);
            row.Name.text = (i == selected ? "›  " : "   ") + names[i];
            row.Amount.text = $"€ {amounts[i]}";
            row.Amount.color = full ? new Color(0.6f, 0.9f, 0.65f) : new Color(1f, 0.85f, 0.6f);
            row.Fill.fillAmount = needs[i] > 0 ? (float)amounts[i] / needs[i] : 1f;
            row.Fill.color = full ? new Color(0.45f, 0.8f, 0.5f, 0.9f) : new Color(0.95f, 0.65f, 0.3f, 0.9f);
        }
        leftText.text = $"Left to split: € {left:0.00}";
        leftText.color = left >= 5f ? new Color(1f, 0.9f, 0.6f) : new Color(0.8f, 0.8f, 0.85f);
    }

    private void CreateRows(string[] names, int[] needs)
    {
        foreach (Transform child in rowsRoot)
            Destroy(child.gameObject);
        rows = new Row[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            var row = new Row();
            row.Background = Img(rowsRoot, "Row " + names[i], Color.clear);
            Place(row.Background.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -i * 74f), new Vector2(880f, 64f));
            row.Name = Txt(row.Background.transform, "Name", 32, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            Place(row.Name.rectTransform, new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(250f, 60f), new Vector2(0f, 0.5f));
            row.Need = Txt(row.Background.transform, "Need", 24, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            Place(row.Need.rectTransform, new Vector2(0f, 0.5f), new Vector2(280f, 0f), new Vector2(160f, 60f), new Vector2(0f, 0.5f));
            row.Need.text = $"needs € {needs[i]}";
            row.Need.color = new Color(0.75f, 0.75f, 0.8f);
            Image track = Img(row.Background.transform, "Track", new Color(1f, 1f, 1f, 0.12f));
            Place(track.rectTransform, new Vector2(0f, 0.5f), new Vector2(460f, 0f), new Vector2(250f, 14f), new Vector2(0f, 0.5f));
            row.Fill = Img(track.transform, "Fill", Color.white);
            row.Fill.rectTransform.anchorMin = Vector2.zero;
            row.Fill.rectTransform.anchorMax = Vector2.one;
            row.Fill.rectTransform.offsetMin = row.Fill.rectTransform.offsetMax = Vector2.zero;
            row.Fill.type = Image.Type.Filled;
            row.Fill.fillMethod = Image.FillMethod.Horizontal;
            row.Amount = Txt(row.Background.transform, "Amount", 32, FontStyles.Bold, TextAlignmentOptions.MidlineRight);
            Place(row.Amount.rectTransform, new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(140f, 60f), new Vector2(1f, 0.5f));
            rows[i] = row;
        }
    }

    private IEnumerator Fade(float target, float duration)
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

    private void Play(AudioClip clip)
    {
        if (clip != null && source != null)
            source.PlayOneShot(clip, 0.6f * MotherAmbience.SfxChannel);
    }

    private void Build()
    {
        if (built)
            return;
        built = true;
        if (font == null)
            font = TMP_Settings.defaultFontAsset;

        var canvasObject = new GameObject("MotherEnvelopes Canvas", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        Image panel = Img(canvasObject.transform, "Panel", new Color(0.04f, 0.04f, 0.06f, 0.92f));
        Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(960f, 640f));
        group = panel.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        TMP_Text title = Txt(panel.transform, "Title", 44, FontStyles.Normal, TextAlignmentOptions.Center);
        title.text = "THIS WEEK";
        title.characterSpacing = 14f;
        Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(900f, 60f));
        cashText = Txt(panel.transform, "Cash", 28, FontStyles.Italic, TextAlignmentOptions.Center);
        Place(cashText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(900f, 40f));
        cashText.color = new Color(0.8f, 0.8f, 0.85f);

        var rowsObject = new GameObject("Rows", typeof(RectTransform));
        rowsObject.transform.SetParent(panel.transform, false);
        rowsRoot = (RectTransform)rowsObject.transform;
        Place(rowsRoot, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(880f, 380f));

        leftText = Txt(panel.transform, "Left", 32, FontStyles.Bold, TextAlignmentOptions.Center);
        Place(leftText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 80f), new Vector2(900f, 44f));
        hintText = Txt(panel.transform, "Hint", 22, FontStyles.Italic, TextAlignmentOptions.Center);
        Place(hintText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(900f, 34f));
        hintText.color = new Color(0.7f, 0.7f, 0.75f);

        panel.gameObject.SetActive(false);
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
        text.enableWordWrapping = false;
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
