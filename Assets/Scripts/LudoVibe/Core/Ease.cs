using System;
using System.Collections;
using UnityEngine;

namespace LudoVibe
{
    /// <summary>
    /// Zero-dependency easing and unscaled/scaled coroutine tween helpers.
    /// </summary>
    public static class Ease
    {
        public static float Linear(float t) => Mathf.Clamp01(t);

        public static float OutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float f = 1f - t;
            return 1f - f * f * f;
        }

        public static float InOutQuad(float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) * 0.5f;
        }

        public static float OutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }

        public static float OutElastic(float t)
        {
            t = Mathf.Clamp01(t);
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            const float c4 = (2f * Mathf.PI) / 3f;
            return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
        }

        public static IEnumerator Tween(
            float duration,
            Action<float> apply,
            Func<float, float> ease = null,
            bool unscaled = true)
        {
            ease ??= OutCubic;
            if (duration <= 0.0001f)
            {
                apply?.Invoke(ease(1f));
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                float dt = unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
                elapsed += dt;
                float u = Mathf.Clamp01(elapsed / duration);
                apply?.Invoke(ease(u));
                yield return null;
            }

            apply?.Invoke(ease(1f));
        }

        public static IEnumerator ScalePop(RectTransform rt, Vector3 baseScale, float peakMul = 1.2f, float dur = 0.18f, bool unscaled = true)
        {
            if (rt == null) yield break;
            float half = dur * 0.5f;
            yield return Tween(half, v =>
            {
                if (rt != null) rt.localScale = Vector3.LerpUnclamped(baseScale, baseScale * peakMul, v);
            }, OutCubic, unscaled);

            yield return Tween(half, v =>
            {
                if (rt != null) rt.localScale = Vector3.LerpUnclamped(baseScale * peakMul, baseScale, v);
            }, OutBack, unscaled);

            if (rt != null) rt.localScale = baseScale;
        }
    }
}
