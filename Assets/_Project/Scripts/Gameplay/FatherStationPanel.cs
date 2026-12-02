using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

internal sealed class FatherStationPanel
{
    private static readonly Color32 Ink = new Color32(241, 227, 201, 255);
    private static readonly Color32 Muted = new Color32(199, 186, 163, 255);
    private static readonly Color32 Idle = new Color32(60, 49, 40, 255);
    private static readonly Color32 Focus = new Color32(98, 76, 51, 255);

    private readonly GameObject overlay;
    private readonly Image[] rows;
    private readonly TMP_Text[] rowText;
    private readonly TMP_Text feedback;

    internal FatherStationPanel(Scene scene, string title, string instructions, string controls, int rowCount)
    {
        overlay = new GameObject(title, typeof(Canvas), typeof(CanvasScaler));
        SceneManager.MoveGameObjectToScene(overlay, scene);
        var canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = .3f;

        var panel = AddImage(overlay.transform, "Panel", new Vector2(480f, 400f), Vector2.zero,
            new Color32(34, 29, 25, 247));
        DockToRight(panel.rectTransform, 1f);
        AddText(panel.transform, title, 30f, 165f, 42f, Ink);
        AddText(panel.transform, instructions, 18f, 112f, 65f, Muted);
        rows = new Image[rowCount];
        rowText = new TMP_Text[rowCount];
        for (int i = 0; i < rowCount; i++)
        {
            rows[i] = AddImage(panel.transform, "Setting", new Vector2(426f, 31f),
                new Vector2(0f, 56f - 35f * i), Idle);
            rowText[i] = AddText(rows[i].transform, string.Empty, 18f, 0f, 31f, Ink);
            rowText[i].rectTransform.sizeDelta = new Vector2(400f, 31f);
        }
        feedback = AddText(panel.transform, string.Empty, 18f, -135f, 60f, Ink);
        AddText(panel.transform, controls, 16f, -178f, 32f, Muted);
        Hide();
    }

    internal static void DockToRight(RectTransform rect, float scale)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(1f, .5f);
        rect.pivot = new Vector2(1f, .5f);
        rect.anchoredPosition = new Vector2(-24f, 0f);
        rect.localScale = Vector3.one * scale;
    }

    internal void SetRow(int index, string content, bool selected)
    {
        rows[index].gameObject.SetActive(!string.IsNullOrEmpty(content));
        rows[index].color = selected ? Focus : Idle;
        rowText[index].text = content;
    }

    internal void SetFeedback(string content) => feedback.text = content;
    internal void Show() => overlay.SetActive(true);

    internal void Hide()
    {
        if (overlay != null) overlay.SetActive(false);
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

    private static TMP_Text AddText(Transform parent, string value, float size, float y, float height, Color color)
    {
        var text = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        text.transform.SetParent(parent, false);
        text.rectTransform.sizeDelta = new Vector2(426f, height);
        text.rectTransform.anchoredPosition = new Vector2(0f, y);
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.text = value;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }
}
