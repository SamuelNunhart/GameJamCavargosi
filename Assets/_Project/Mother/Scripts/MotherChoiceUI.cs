using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Keyboard-only UI for the evening: the shopping list on the left and a numbered choice panel
/// (which product to take, what to say at dinner). Same look as the game's own bars: flat black, white text.</summary>
public sealed class MotherChoiceUI : MonoBehaviour
{
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private int sortingOrder = 4;
    [SerializeField] private AudioClip selectClip;

    private CanvasGroup listGroup;
    private TMP_Text listTitle;
    private TMP_Text listBody;
    private TMP_Text listFooter;
    private CanvasGroup choiceGroup;
    private TMP_Text choiceTitle;
    private TMP_Text choiceBody;
    private TMP_Text choiceHint;
    private AudioSource source;
    private bool built;

    public bool IsChoosing { get; private set; }

    public void SetList(string title, string body, string footer)
    {
        Build();
        listTitle.text = title;
        listBody.text = body;
        listFooter.text = footer;
    }

    public void ShowList(bool visible)
    {
        Build();
        listGroup.alpha = visible ? 1f : 0f;
    }

    /// <summary>Shows numbered options; the player presses 1..N. Disabled options are greyed and cannot be picked.</summary>
    public IEnumerator Choose(string title, string[] options, bool[] enabled, Action<int> done)
    {
        Build();
        IsChoosing = true;
        choiceTitle.text = title;
        var body = new System.Text.StringBuilder();
        for (int i = 0; i < options.Length; i++)
        {
            bool on = enabled == null || enabled[i];
            body.Append(on ? "<color=#ffffff>" : "<color=#7a7a7a>");
            body.Append($"<b>{i + 1}</b>   {options[i]}</color>");
            if (i < options.Length - 1)
                body.Append('\n');
        }
        choiceBody.text = body.ToString();
        choiceHint.text = options.Length == 2 ? "Press 1 or 2" : $"Press 1 - {options.Length}";
        choiceGroup.alpha = 1f;
        yield return null;

        int picked = -1;
        while (picked < 0)
        {
            if (!AudioSettingsOverlay.IsOpen)
            {
                for (int i = 0; i < options.Length && i < 9; i++)
                {
                    if ((Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) &&
                        (enabled == null || enabled[i]))
                    {
                        picked = i;
                        break;
                    }
                }
            }
            yield return null;
        }
        if (selectClip != null)
            source.PlayOneShot(selectClip, 0.7f * MotherAmbience.SfxChannel);
        choiceGroup.alpha = 0f;
        IsChoosing = false;
        done?.Invoke(picked);
    }

    private void Build()
    {
        if (built)
            return;
        built = true;
        if (font == null)
            font = TMP_Settings.defaultFontAsset;
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;

        var canvasObject = new GameObject("MotherChoice Canvas", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Shopping list: left side, below the objective.
        listGroup = Group(canvasObject.transform, "List");
        RectTransform listRoot = (RectTransform)listGroup.transform;
        Place(listRoot, new Vector2(0f, 1f), new Vector2(50f, -190f), new Vector2(520f, 420f), new Vector2(0f, 1f));
        Stretch(Panel(listRoot, "Panel").rectTransform);
        listTitle = Text(listRoot, "Title", 26, FontStyles.Bold, TextAlignmentOptions.TopLeft);
        listTitle.characterSpacing = 8f;
        Place(listTitle.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -18f), new Vector2(480f, 36f), new Vector2(0f, 1f));
        listBody = Text(listRoot, "Body", 24, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        listBody.lineSpacing = 14f;
        Place(listBody.rectTransform, new Vector2(0f, 1f), new Vector2(24f, -66f), new Vector2(480f, 270f), new Vector2(0f, 1f));
        listFooter = Text(listRoot, "Footer", 22, FontStyles.Normal, TextAlignmentOptions.BottomLeft);
        listFooter.color = new Color(0.85f, 0.85f, 0.85f);
        Place(listFooter.rectTransform, new Vector2(0f, 0f), new Vector2(24f, 16f), new Vector2(480f, 70f), new Vector2(0f, 0f));
        listGroup.alpha = 0f;

        // Choice panel: centre bottom, like the dialogue bar.
        choiceGroup = Group(canvasObject.transform, "Choice");
        RectTransform choiceRoot = (RectTransform)choiceGroup.transform;
        Place(choiceRoot, new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(980f, 260f), new Vector2(0.5f, 0f));
        Stretch(Panel(choiceRoot, "Panel").rectTransform);
        choiceTitle = Text(choiceRoot, "Title", 30, FontStyles.Bold, TextAlignmentOptions.Top);
        choiceTitle.characterSpacing = 8f;
        Place(choiceTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(920f, 40f), new Vector2(0.5f, 1f));
        choiceBody = Text(choiceRoot, "Body", 28, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        choiceBody.lineSpacing = 16f;
        Place(choiceBody.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(820f, 140f), new Vector2(0.5f, 1f));
        choiceHint = Text(choiceRoot, "Hint", 22, FontStyles.Italic, TextAlignmentOptions.Bottom);
        choiceHint.color = new Color(0.8f, 0.8f, 0.8f);
        Place(choiceHint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(920f, 30f), new Vector2(0.5f, 0f));
        choiceGroup.alpha = 0f;
    }

    private static CanvasGroup Group(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var group = go.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        return group;
    }

    private static Image Panel(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.color = new Color(0f, 0f, 0f, 0.78f);   // same as the game's TextBar / ItemBar
        image.raycastTarget = false;
        return image;
    }

    private TMP_Text Text(Transform parent, string name, float size, FontStyles style, TextAlignmentOptions alignment)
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

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
