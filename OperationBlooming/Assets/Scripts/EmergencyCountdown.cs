using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class EmergencyCountdown : MonoBehaviour
{
    [Min(0.1f)] public float durationSeconds = 30f;
    public TMP_Text timeLabel;
    public TMP_Text statusLabel;
    public Image progressFill;
    public Image warningLine;

    public float RemainingSeconds { get; private set; }
    public bool HasFinished => RemainingSeconds <= 0f;

    private void Awake()
    {
        RemainingSeconds = Mathf.Max(0.1f, durationSeconds);
        RefreshDisplay();
    }

    private void Update()
    {
        if (HasFinished)
            return;
        RemainingSeconds = Mathf.Max(0f, RemainingSeconds - Time.deltaTime);
        RefreshDisplay();
    }

    private void RefreshDisplay()
    {
        int seconds = Mathf.CeilToInt(RemainingSeconds);
        Color accent = RemainingSeconds <= 10f
            ? new Color(1f, .22f, .18f) : new Color(1f, .67f, .19f);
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
