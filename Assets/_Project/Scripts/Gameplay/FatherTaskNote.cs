using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shows Father's task list on the fridge and in a close-up.</summary>
[DefaultExecutionOrder(50)]
internal sealed class FatherTaskNote : MonoBehaviour
{
    [SerializeField] private FatherBlackout chapter;
    [SerializeField] private FatherSinkRepair sink;
    [SerializeField] private StoryPlayerRig player;
    [SerializeField] private PlayerControlLocker controls;

    private const float Reach = 2f;
    private const float PaperScale = .00085f;
    private static readonly Vector2 PaperSize = new Vector2(320f, 336f);
    private static readonly Color PaperColor = new Color32(240, 212, 126, 255);
    private static readonly Color InkColor = new Color32(60, 45, 34, 255);

    private FatherFridgeInteractable fridge;
    private Transform worldPaper;
    private Camera paperCamera;
    private RenderTexture paperTexture;
    private Material paperMaterial;
    private TextMeshProUGUI worldTasks;
    private TextMeshProUGUI closeTasks;
    private Canvas closeUp;
    private RectTransform closePaper;
    private int shownChecklistRevision = -1;
    private bool inspecting;
    private float zoomTime;

    private void Start()
    {
        if (!StoryAccess.Allows(this, StoryId.Father)) return;
        fridge = GetComponentInParent<FatherFridgeInteractable>();
        CreateWorldPaper();
        RefreshTasks();
    }

    private void CreateWorldPaper()
    {
        // Draw the checklist only when it changes, then light the whole sheet as one surface.
        var cameraRoot = new GameObject("Task Note Texture Camera", typeof(Camera));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraRoot, gameObject.scene);
        cameraRoot.transform.position = Vector3.down * 500f;
        paperCamera = cameraRoot.GetComponent<Camera>();
        paperCamera.enabled = false;
        paperCamera.orthographic = true;
        paperCamera.nearClipPlane = .1f;
        paperCamera.farClipPlane = 2f;
        int uiLayer = LayerMask.NameToLayer("UI");
        paperCamera.cullingMask = 1 << uiLayer;
        paperCamera.clearFlags = CameraClearFlags.SolidColor;
        paperCamera.backgroundColor = PaperColor;
        paperTexture = new RenderTexture((int)PaperSize.x, (int)PaperSize.y, 0)
        {
            name = "Task Note Texture",
            wrapMode = TextureWrapMode.Clamp
        };
        paperCamera.targetTexture = paperTexture;

        var canvasObject = new GameObject("Task Note Texture Canvas", typeof(RectTransform), typeof(Canvas));
        canvasObject.transform.SetParent(cameraRoot.transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = paperCamera;
        canvas.planeDistance = 1f;
        worldTasks = BuildPaper(canvas.transform, out _);
        foreach (Transform child in canvasObject.GetComponentsInChildren<Transform>())
            child.gameObject.layer = uiLayer;

        var sheet = GameObject.CreatePrimitive(PrimitiveType.Quad);
        sheet.name = "Paper Surface";
        var sheetCollider = sheet.GetComponent<Collider>();
        sheetCollider.enabled = false;
        Destroy(sheetCollider);
        worldPaper = sheet.transform;
        worldPaper.SetParent(transform, false);
        worldPaper.localScale = new Vector3(PaperSize.x * PaperScale, PaperSize.y * PaperScale, 1f);
        paperMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        paperMaterial.mainTexture = paperTexture;
        paperMaterial.SetFloat("_Smoothness", 0f);
        var renderer = sheet.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = paperMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void LateUpdate()
    {
        if (worldTasks == null) return;
        RefreshTasks();

        if (inspecting)
        {
            if (AudioSettingsOverlay.IsOpen || Input.GetKeyDown(KeyCode.Escape)) return;
            if (Input.GetKeyDown(KeyCode.R))
            {
                Close();
                return;
            }
            zoomTime += Time.unscaledDeltaTime;
            closePaper.localScale = Vector3.one * Mathf.SmoothStep(1.02f, 1.35f, zoomTime / .18f);
            return;
        }

        DialogueUI ui = DialogueUI.Instance;
        if (ui == null) return;
        bool canRead = player.CanInteract && !ui.IsDialogueOpen && !fridge.IsPickingUpBeer && IsAimingAtNote();
        ui.SetPromptVisible(this, canRead, "R - Read the task note");
        if (canRead && Input.GetKeyDown(KeyCode.R) && !Input.GetKeyDown(KeyCode.Escape))
            Open(ui);
    }

    internal bool IsAimingAtNote()
    {
        if (!isActiveAndEnabled || worldTasks == null ||
            !InteractionAim.TryCreate(player, Reach, out InteractionAim aim)) return false;

        Ray ray = aim.Ray;
        if (Vector3.Dot(transform.forward, ray.direction) <= 0f ||
            !new Plane(-transform.forward, transform.position).Raycast(ray, out float distance) ||
            !aim.Reaches(distance, transform.parent))
            return false;

        Vector3 local = worldPaper.InverseTransformPoint(ray.GetPoint(distance));
        return Mathf.Abs(local.x) <= .5f && Mathf.Abs(local.y) <= .5f;
    }

    private void RefreshTasks()
    {
        if (shownChecklistRevision == sink.ChecklistRevision) return;
        shownChecklistRevision = sink.ChecklistRevision;
        worldTasks.text = sink.BuildChecklist();
        Canvas.ForceUpdateCanvases();
        paperCamera.Render();
        if (closeTasks != null) closeTasks.text = worldTasks.text;
    }

    private void Open(DialogueUI ui)
    {
        if (closeUp == null)
        {
            var root = new GameObject("Task Note Close-up", typeof(Canvas), typeof(CanvasScaler));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, gameObject.scene);
            closeUp = root.GetComponent<Canvas>();
            closeUp.renderMode = RenderMode.ScreenSpaceOverlay;
            closeUp.sortingOrder = 110;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 1f;
            var shade = AddImage(root.transform, "Shade", new Color32(12, 10, 8, 190));
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
            shade.offsetMin = shade.offsetMax = Vector2.zero;
            closeTasks = BuildPaper(root.transform, out closePaper);
            AddText(root.transform, "R - Put the note back", 20f, new Vector2(0f, -265f),
                new Vector2(320f, 36f), TextAlignmentOptions.Center, PaperColor);
        }

        closeTasks.text = worldTasks.text;
        chapter.MarkTaskNoteRead();
        zoomTime = 0f;
        closePaper.localScale = Vector3.one * 1.02f;
        ui.SetPromptVisible(this, false);
        controls.AcquireLock();
        inspecting = true;
        closeUp.gameObject.SetActive(true);
    }

    private void Close()
    {
        if (!inspecting) return;
        inspecting = false;
        closeUp.gameObject.SetActive(false);
        controls.ReleaseLock();
    }

    private void OnDisable()
    {
        Close();
        if (DialogueUI.Instance != null) DialogueUI.Instance.SetPromptVisible(this, false);
    }

    private void OnDestroy()
    {
        if (closeUp != null) Destroy(closeUp.gameObject);
        if (paperCamera != null)
        {
            paperCamera.targetTexture = null;
            Destroy(paperCamera.gameObject);
        }
        if (paperTexture != null) Destroy(paperTexture);
        if (paperMaterial != null) Destroy(paperMaterial);
    }

    private static TextMeshProUGUI BuildPaper(Transform parent, out RectTransform paper)
    {
        paper = AddImage(parent, "Yellow Sticky Note", PaperColor);
        paper.sizeDelta = PaperSize;
        AddText(paper, "Things to do", 31f, new Vector2(0f, 116f), new Vector2(268f, 42f),
            TextAlignmentOptions.Left, InkColor).fontStyle = FontStyles.Bold;
        var rule = AddImage(paper, "Rule", new Color32(145, 102, 51, 155));
        rule.sizeDelta = new Vector2(267f, 1f);
        rule.anchoredPosition = new Vector2(0f, 87f);
        return AddText(paper, string.Empty, 22f, new Vector2(0f, -43f), new Vector2(268f, 236f),
            TextAlignmentOptions.TopLeft, InkColor);
    }

    private static RectTransform AddImage(Transform parent, string title, Color color)
    {
        var image = new GameObject(title, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        image.raycastTarget = false;
        return image.rectTransform;
    }

    private static TextMeshProUGUI AddText(Transform parent, string content, float size, Vector2 position,
        Vector2 dimensions, TextAlignmentOptions alignment, Color color)
    {
        var label = new GameObject("Note Text", typeof(RectTransform), typeof(TextMeshProUGUI))
            .GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        label.rectTransform.anchoredPosition = position;
        label.rectTransform.sizeDelta = dimensions;
        label.fontSize = size;
        label.alignment = alignment;
        label.color = color;
        label.text = content;
        label.raycastTarget = false;
        return label;
    }
}
