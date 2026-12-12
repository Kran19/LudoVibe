using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LudoVibe
{
    /// <summary>
    /// Full-viewport screen fade transitions, milestone accent flash, and floating toast banner.
    /// All animations run on unscaled time so they never stall when paused.
    /// </summary>
    public sealed class ScreenTransitionOverlay : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Image _fadeImage;
        [SerializeField] private UnityEngine.UI.Image _flashImage;
        [SerializeField] private RectTransform _toastRect;
        [SerializeField] private TextMeshProUGUI _toastText;
        [SerializeField] private CanvasGroup _toastCg;

        private Coroutine _fadeCo;
        private Coroutine _flashCo;
        private Coroutine _toastCo;

        public bool IsTransitioning => _fadeCo != null;

        public void Build(RectTransform parent)
        {
            // Screen fade veil (Deep Navy from palette, never pure black)
            _fadeImage = UiKit.CreateImage("FadeVeil", parent, null, new Color(Palette.StageDark.r, Palette.StageDark.g, Palette.StageDark.b, 0f), false);
            UiKit.StretchFill(_fadeImage.rectTransform);
            _fadeImage.gameObject.SetActive(false);

            // Milestone accent flash
            _flashImage = UiKit.CreateImage("MilestoneFlash", parent, null, new Color(Palette.GoldBright.r, Palette.GoldBright.g, Palette.GoldBright.b, 0f), false);
            UiKit.StretchFill(_flashImage.rectTransform);
            _flashImage.gameObject.SetActive(false);

            // Floating Toast Pill (positioned cleanly below the avatar row, above the board edge)
            var toastPanel = UiKit.CreatePanel("ToastPill", parent, "navy", false);
            _toastRect = toastPanel.rectTransform;
            UiKit.SetAnchor(_toastRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -318f), new Vector2(880f, 78f));
            _toastCg = toastPanel.gameObject.AddComponent<CanvasGroup>();
            _toastCg.alpha = 0f;
            _toastCg.blocksRaycasts = false;

            _toastText = UiKit.CreateText("ToastText", _toastRect, string.Empty, 30f, Palette.TextGold);
            UiKit.StretchFill(_toastText.rectTransform, 24f, 24f, 8f, 12f);
            toastPanel.gameObject.SetActive(false);
        }

        public void CrossFade(Action onMidpoint, float halfDuration = 0.14f, bool blockInput = true)
        {
            if (_fadeCo != null) StopCoroutine(_fadeCo);
            _fadeCo = StartCoroutine(CrossFadeRoutine(onMidpoint, halfDuration, blockInput));
        }

        private IEnumerator CrossFadeRoutine(Action onMidpoint, float halfDuration, bool blockInput)
        {
            _fadeImage.raycastTarget = blockInput;
            _fadeImage.gameObject.SetActive(true);
            Color baseCol = Palette.StageDark;
            yield return Ease.Tween(halfDuration, v =>
            {
                baseCol.a = v;
                _fadeImage.color = baseCol;
            }, Ease.OutCubic, true);

            onMidpoint?.Invoke();

            yield return Ease.Tween(halfDuration, v =>
            {
                baseCol.a = 1f - v;
                _fadeImage.color = baseCol;
            }, Ease.OutCubic, true);

            _fadeImage.raycastTarget = false;
            _fadeImage.gameObject.SetActive(false);
            _fadeCo = null;
        }

        public void FlashAccent(Color color, float peakAlpha = 0.45f, float duration = 0.22f)
        {
            if (_flashCo != null) StopCoroutine(_flashCo);
            _flashCo = StartCoroutine(FlashRoutine(color, peakAlpha, duration));
        }

        private IEnumerator FlashRoutine(Color color, float peakAlpha, float duration)
        {
            _flashImage.gameObject.SetActive(true);
            yield return Ease.Tween(duration, v =>
            {
                Color c = color;
                c.a = Mathf.Lerp(peakAlpha, 0f, v);
                _flashImage.color = c;
            }, Ease.OutCubic, true);
            _flashImage.gameObject.SetActive(false);
            _flashCo = null;
        }

        public void ShowToast(string message, float holdSeconds = 2.2f)
        {
            if (_toastCo != null) StopCoroutine(_toastCo);
            _toastCo = StartCoroutine(ToastRoutine(message, holdSeconds));
        }

        private IEnumerator ToastRoutine(string message, float holdSeconds)
        {
            _toastText.text = message;
            _toastRect.gameObject.SetActive(true);
            _toastRect.anchoredPosition = new Vector2(0f, -290f);

            yield return Ease.Tween(0.2f, v =>
            {
                _toastCg.alpha = v;
                _toastRect.anchoredPosition = Vector2.Lerp(new Vector2(0f, -290f), new Vector2(0f, -322f), v);
            }, Ease.OutBack, true);

            yield return new WaitForSecondsRealtime(holdSeconds);

            yield return Ease.Tween(0.2f, v =>
            {
                _toastCg.alpha = 1f - v;
                _toastRect.anchoredPosition = Vector2.Lerp(new Vector2(0f, -322f), new Vector2(0f, -294f), v);
            }, Ease.OutCubic, true);

            _toastRect.gameObject.SetActive(false);
            _toastCo = null;
        }
    }
}
