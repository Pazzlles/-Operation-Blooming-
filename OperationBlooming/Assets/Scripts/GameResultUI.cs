using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public sealed class GameResultUI : MonoBehaviour
{
    [SerializeField] private Shader blurShader;
    [SerializeField, Min(0f)] private float fadeSeconds = .7f;
    private Material blurMaterial;
    private RenderTexture snapshot;
    private GameObject backdrop;

    public void Show(GameResultController.Outcome outcome, EmergencyCountdown timer, Action onCovered)
    {
        StartCoroutine(Reveal(outcome, timer, onCovered));
    }

    // Capture once before adding the result HUD. Head tracking stays live behind the frozen view.
    private void Capture(Camera player)
    {
        int width = Mathf.Clamp(Mathf.RoundToInt(320 * player.aspect), 256, 768);
        snapshot = new RenderTexture(width, 320, 0, RenderTextureFormat.ARGB32)
        {
            name = "Result snapshot",
            useMipMap = true,
            autoGenerateMips = false,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var capture = new GameObject("Result camera").AddComponent<Camera>();
        capture.enabled = false;
        var target = RenderTexture.GetTemporary(width, 320, 24, RenderTextureFormat.ARGB32);
        try
        {
            capture.CopyFrom(player);
            capture.transform.SetPositionAndRotation(player.transform.position, player.transform.rotation);
            capture.GetUniversalAdditionalCameraData().allowXRRendering = false;
            capture.targetTexture = target;
            capture.ResetProjectionMatrix();
            RenderPipeline.SubmitRenderRequest(capture, new RenderPipeline.StandardRequest { destination = target });
            Graphics.Blit(target, snapshot);
            snapshot.GenerateMips();
        }
        finally
        {
            capture.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            Destroy(capture.gameObject);
        }
    }

    private IEnumerator Reveal(GameResultController.Outcome outcome, EmergencyCountdown timer, Action onCovered)
    {
        while (Camera.main == null) yield return null;
        var camera = Camera.main;
        Capture(camera);
        backdrop = new GameObject("Result blur", typeof(RectTransform), typeof(Canvas), typeof(RawImage));
        backdrop.layer = camera.gameObject.layer;
        var rect = (RectTransform)backdrop.transform;
        rect.SetParent(camera.transform, false);
        float distance = Mathf.Max(1f, camera.nearClipPlane + .1f);
        rect.localPosition = Vector3.forward * distance;
        rect.sizeDelta = Vector2.one * (distance * 16f);
        var canvas = backdrop.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = camera;
        canvas.sortingOrder = 99;
        var image = backdrop.GetComponent<RawImage>();
        image.raycastTarget = false;
        image.texture = snapshot;
        blurMaterial = new Material(blurShader);
        image.material = blurMaterial;
        float start = Time.unscaledTime;
        while (Time.unscaledTime - start < fadeSeconds)
        {
            image.color = new Color(1, 1, 1, Mathf.SmoothStep(0, 1, (Time.unscaledTime - start) / fadeSeconds));
            yield return null;
        }
        image.color = Color.white;
        onCovered();

        bool won = outcome == GameResultController.Outcome.Won;
        string title = won ? "MISSION COMPLETE" : "MISSION FAILED";
        string caption = won ? "The flower has been saved" :
            outcome == GameResultController.Outcome.LostByRecipe ? "Incorrect mixture" : "Time has run out";
        Color color = won ? new Color(.35f, 1f, .58f) : new Color(1f, .25f, .27f);
        start = Time.unscaledTime;
        float alpha;
        do
        {
            alpha = Mathf.Clamp01((Time.unscaledTime - start) / .25f);
            timer.ShowResult(title, caption, color, alpha);
            yield return null;
        } while (alpha < 1f);
    }

    private void OnDestroy()
    {
        if (backdrop != null) Destroy(backdrop);
        if (blurMaterial != null) Destroy(blurMaterial);
        if (snapshot != null) Destroy(snapshot);
    }
}
