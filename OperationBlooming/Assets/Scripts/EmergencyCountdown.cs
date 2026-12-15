using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class EmergencyCountdown : MonoBehaviour
{
    private const float HurryAt = 30f;
    private const float AlmostOutAt = 15f;
    private const float WarningDuration = 6f;
    private const float CriticalDisplayAt = 10f;
    private const float ResultHold = 2f;
    private const float ResultFade = 4f;
    private static readonly Color Amber = new Color(1f, .67f, .19f);
    private static readonly Color Red = new Color(1f, .28f, .24f);
    private static readonly Color HurryColor = new Color(.49f, .91f, 1f);
    private static readonly Color AlmostOutColor = new Color(1f, .83f, .10f);
    private static readonly Color FailureColor = new Color(1f, .25f, .27f);
    private static readonly Color HudOutline = new Color(.012f, .018f, .032f);
    private const float HudOutlineWidth = .38f;
    private const float ResultTextScale = 2f;

    [Min(0.1f)] public float durationSeconds = 90f;
    public TMP_Text timeLabel;
    public TMP_Text statusLabel;
    public Image progressFill;
    public Image warningLine;
    [SerializeField] private Shader hudOverlayShader;

    private float finishedAt;
    private CanvasGroup playerHud;
    private TextMeshProUGUI playerMessage;
    private TextMeshProUGUI playerCaption;
    private Material hudTextMaterial;
    private Camera hudCamera;

    public float RemainingSeconds { get; private set; }
    public bool HasFinished => RemainingSeconds <= 0f;

    private void Awake()
    {
        RemainingSeconds = Mathf.Max(0.1f, durationSeconds);
        RefreshDisplay();
    }

    private void Update()
    {
        if (!HasFinished)
        {
            RemainingSeconds = Mathf.Max(0f, RemainingSeconds - Time.deltaTime);
            if (HasFinished)
                finishedAt = Time.unscaledTime;
            RefreshDisplay();
        }
    }

    private void LateUpdate()
    {
        if (HasFinished)
        {
            float alpha = 1f - Mathf.Clamp01((Time.unscaledTime - finishedAt - ResultHold) / ResultFade);
            ShowPlayerMessage("MISSION FAILED", FailureColor, alpha, true);
        }
        else if (InWarningWindow(AlmostOutAt))
        {
            ShowPlayerMessage("TIME IS ALMOST UP", AlmostOutColor, 1f, false);
        }
        else if (InWarningWindow(HurryAt))
        {
            ShowPlayerMessage("HURRY UP", HurryColor, 1f, false);
        }
        else if (playerHud != null)
        {
            playerHud.gameObject.SetActive(false);
        }
    }

    private bool InWarningWindow(float threshold) =>
        RemainingSeconds <= threshold && RemainingSeconds > threshold - WarningDuration;

    private void ShowPlayerMessage(string message, Color color, float alpha, bool centered)
    {
        if (alpha <= 0f)
        {
            if (playerHud != null)
                playerHud.gameObject.SetActive(false);
            return;
        }

        Camera camera = Camera.main;
        if (camera == null)
            return;

        if (playerHud == null)
            CreatePlayerHud(camera);
        else if (hudCamera != camera)
        {
            hudCamera = camera;
            playerHud.transform.SetParent(camera.transform, false);
            playerHud.GetComponent<Canvas>().worldCamera = camera;
        }

        // World space keeps the HUD visible to both eyes of the tracked camera.
        float distance = Mathf.Max(2f, camera.nearClipPlane + .1f);
        playerHud.transform.localPosition = new Vector3(0f, centered ? 0f : distance * .36f, distance);
        playerHud.transform.localScale = Vector3.one * (distance / 1500f);
        ((RectTransform)playerHud.transform).sizeDelta = centered
            ? new Vector2(1040f, 236f) * ResultTextScale
            : new Vector2(1540f, 168f);
        playerHud.alpha = alpha;
        playerMessage.rectTransform.anchorMax = new Vector2(1f, centered ? .67f : 1f);
        playerMessage.fontSize = centered ? 102f * ResultTextScale : 102f;
        playerMessage.characterSpacing = centered ? 1.4f : 1.8f;
        playerMessage.color = color;
        playerMessage.text = message;
        playerCaption.gameObject.SetActive(centered);
        playerHud.gameObject.SetActive(true);
    }

    private void CreatePlayerHud(Camera camera)
    {
        var root = new GameObject("Emergency Player HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        root.layer = camera.gameObject.layer;
        root.transform.SetParent(camera.transform, false);
        hudCamera = camera;
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = camera;
        canvas.sortingOrder = 100;
        playerHud = root.GetComponent<CanvasGroup>();
        playerHud.interactable = false;
        playerHud.blocksRaycasts = false;

        playerMessage = CreateHudText(root, "Message");
        hudTextMaterial = new Material(playerMessage.fontSharedMaterial) { name = "Emergency HUD Outline" };
        if (hudOverlayShader != null)
        {
            hudTextMaterial.shader = hudOverlayShader;
            hudTextMaterial.renderQueue = hudOverlayShader.renderQueue;
        }
        hudTextMaterial.SetColor(ShaderUtilities.ID_OutlineColor, HudOutline);
        hudTextMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, HudOutlineWidth);
        hudTextMaterial.EnableKeyword(ShaderUtilities.Keyword_Outline);
        playerMessage.fontSharedMaterial = hudTextMaterial;
        playerMessage.UpdateMeshPadding();

        playerCaption = CreateHudText(root, "Result caption");
        playerCaption.fontSharedMaterial = hudTextMaterial;
        playerCaption.UpdateMeshPadding();
        playerCaption.rectTransform.anchorMin = new Vector2(0f, .67f);
        playerCaption.rectTransform.anchorMax = new Vector2(1f, .97f);
        playerCaption.fontSize = 46f * ResultTextScale;
        playerCaption.characterSpacing = 4f;
        playerCaption.color = FailureColor;
        playerCaption.text = "TIME'S UP";
    }

    private TextMeshProUGUI CreateHudText(GameObject root, string name)
    {
        var child = new GameObject(name, typeof(RectTransform));
        child.layer = root.layer;
        var rect = (RectTransform)child.transform;
        rect.SetParent(root.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var label = child.AddComponent<TextMeshProUGUI>();
        if (timeLabel != null && timeLabel.font != null)
            label.font = timeLabel.font;
        label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = FontStyles.Bold;
        label.extraPadding = true;
        label.raycastTarget = false;
        return label;
    }

    private void OnDisable()
    {
        if (playerHud != null)
            playerHud.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (playerHud != null)
            Destroy(playerHud.gameObject);
        if (hudTextMaterial != null)
            Destroy(hudTextMaterial);
    }

    private void RefreshDisplay()
    {
        int seconds = Mathf.CeilToInt(RemainingSeconds);
        Color accent = RemainingSeconds <= CriticalDisplayAt ? Red : Amber;
        if (timeLabel != null)
        {
            timeLabel.text = $"{seconds / 60:00}:{seconds % 60:00}";
            timeLabel.color = Color.white;
        }
        if (statusLabel != null)
        {
            statusLabel.text = HasFinished ? "TIME EXPIRED" : "TIME REMAINING";
            statusLabel.color = accent;
        }
        if (progressFill != null)
        {
            progressFill.rectTransform.anchorMax = new Vector2(
                Mathf.Clamp01(RemainingSeconds / Mathf.Max(.1f, durationSeconds)), 1);
            progressFill.color = accent;
        }
        if (warningLine != null)
            warningLine.color = accent;
    }
}
