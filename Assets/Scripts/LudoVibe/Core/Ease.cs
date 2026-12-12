using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace LudoVibe
{
    /// <summary>
    /// Zero-dependency easing curves, 60fps physical dice shuffle, and smooth parabolic token hop coroutines.
    /// </summary>
    public static class Ease
    {
        public static float Linear(float t) => Mathf.Clamp01(t);

        public static float InOutSine(float t)
        {
            t = Mathf.Clamp01(t);
            return -0.5f * (Mathf.Cos(Mathf.PI * t) - 1f);
        }

        public static float OutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float f = 1f - t;
            return 1f - f * f * f;
        }

        public static float OutQuart(float t)
        {
            t = Mathf.Clamp01(t);
            float f = 1f - t;
            return 1f - f * f * f * f;
        }

        public static float InQuad(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t;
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

        public static float Damp(float speed, float dt)
        {
            return 1f - Mathf.Exp(-speed * Mathf.Max(0f, dt));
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

        /// <summary>
        /// Silky 60fps 3-phase physical dice shuffle: tactile anticipation squash -> smooth parabolic toss
        /// with continuous decelerating 720-deg spin, 3D flip squash/stretch, and non-repeating decelerating
        /// face swaps -> crisp elastic landing settle onto the exact final rolled face.
        /// </summary>
        public static IEnumerator AnimateDiceShuffle(
            RectTransform diceWrap,
            UnityEngine.UI.Image diceFace,
            string diceSkin,
            int finalValue)
        {
            if (diceFace == null) yield break;
            RectTransform faceRt = diceFace.rectTransform;
            Vector2 restPos = faceRt.anchoredPosition;

            // Phase 1: Quick anticipation wind-up squash (0.065s)
            const float windDur = 0.065f;
            float t = 0f;
            while (t < windDur)
            {
                t += Time.deltaTime;
                float u = OutCubic(Mathf.Clamp01(t / windDur));
                if (diceWrap != null)
                    diceWrap.localScale = Vector3.Lerp(Vector3.one, new Vector3(1.08f, 0.88f, 1f), u);
                faceRt.anchoredPosition = restPos + new Vector2(0f, -5f * u);
                faceRt.localRotation = Quaternion.Euler(0f, 0f, -10f * u);
                yield return null;
            }

            // Phase 2: Continuous 60fps parabolic toss & decelerating tumble (0.52s)
            const float tossDur = 0.52f;
            float[] swapTimes = { 0.03f, 0.08f, 0.14f, 0.21f, 0.295f, 0.395f };
            int swapCursor = 0;
            int shownFace = UnityEngine.Random.Range(1, 7);
            float spinDir = UnityEngine.Random.value < 0.5f ? 1f : -1f;

            t = 0f;
            while (t < tossDur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / tossDur);
                float easedSpin = OutQuart(u);

                // Smooth non-repeating face shuffle that slows organically toward landing
                if (swapCursor < swapTimes.Length && t >= swapTimes[swapCursor])
                {
                    swapCursor++;
                    int nextFace = UnityEngine.Random.Range(1, 7);
                    // Never repeat the exact same face back-to-back, and avoid showing finalValue right before landing
                    int guard = 0;
                    while ((nextFace == shownFace || (swapCursor == swapTimes.Length && nextFace == finalValue)) && guard++ < 8)
                        nextFace = ((nextFace) % 6) + 1;
                    shownFace = nextFace;
                    diceFace.sprite = LudoArtFactory.GetDiceSprite(diceSkin, shownFace);
                    SfxManager.Instance?.Play(SfxId.Tick, 0.08f);
                }

                // Parabolic height arc + damped horizontal tumble wobble
                float arc = Mathf.Sin(u * Mathf.PI);
                float liftY = arc * 34f;
                float wobbleX = Mathf.Sin(u * Mathf.PI * 5f) * (1f - u) * 8f;
                faceRt.anchoredPosition = restPos + new Vector2(wobbleX, liftY);

                // Continuous 720-degree decelerating spin landing perfectly upright (0 deg)
                float angle = Mathf.Lerp(-10f * spinDir, 720f * spinDir, easedSpin);
                faceRt.localRotation = Quaternion.Euler(0f, 0f, angle);

                // 3D tumble perspective squash-and-stretch + lift zoom toward camera
                float flipWave = Mathf.Sin(u * Mathf.PI * 6f) * (1f - u * 0.8f);
                float liftScale = 1f + arc * 0.20f;
                float sx = liftScale * (1f + flipWave * 0.16f);
                float sy = liftScale * (1f - flipWave * 0.14f);
                faceRt.localScale = new Vector3(sx, sy, 1f);

                if (diceWrap != null)
                {
                    float ws = 1f + arc * 0.08f;
                    diceWrap.localScale = Vector3.Lerp(diceWrap.localScale, new Vector3(ws, ws, 1f), Damp(18f, Time.deltaTime));
                }

                yield return null;
            }

            // Snap cleanly to the true rolled face at touchdown
            diceFace.sprite = LudoArtFactory.GetDiceSprite(diceSkin, finalValue);
            faceRt.anchoredPosition = restPos;
            faceRt.localRotation = Quaternion.identity;

            // Phase 3: Crisp landing squash -> elastic rebound settle (0.20s)
            const float squashDur = 0.065f;
            t = 0f;
            while (t < squashDur)
            {
                t += Time.deltaTime;
                float u = OutCubic(Mathf.Clamp01(t / squashDur));
                faceRt.localScale = Vector3.Lerp(Vector3.one, new Vector3(1.20f, 0.82f, 1f), u);
                if (diceWrap != null)
                    diceWrap.localScale = Vector3.Lerp(Vector3.one, new Vector3(1.10f, 0.92f, 1f), u);
                yield return null;
            }

            const float reboundDur = 0.145f;
            t = 0f;
            while (t < reboundDur)
            {
                t += Time.deltaTime;
                float u = OutBack(Mathf.Clamp01(t / reboundDur));
                faceRt.localScale = Vector3.LerpUnclamped(new Vector3(1.20f, 0.82f, 1f), Vector3.one, u);
                if (diceWrap != null)
                    diceWrap.localScale = Vector3.LerpUnclamped(new Vector3(1.10f, 0.92f, 1f), Vector3.one, u);
                yield return null;
            }

            faceRt.anchoredPosition = restPos;
            faceRt.localRotation = Quaternion.identity;
            faceRt.localScale = Vector3.one;
            if (diceWrap != null) diceWrap.localScale = Vector3.one;
        }

        /// <summary>
        /// Smooth 60fps tile-to-tile parabolic token hop with continuous XY glide, 3D apex lift,
        /// directional forward lean, and organic takeoff/landing squash-and-stretch.
        /// </summary>
        public static IEnumerator AnimateTokenHop(
            RectTransform rt,
            Vector2 fromPos,
            Vector2 toPos,
            Vector3 fromScale,
            Vector3 toScale,
            float duration = 0.165f,
            float hopHeight = 38f,
            float maxTiltDeg = 9f)
        {
            if (rt == null) yield break;
            float dirX = Mathf.Abs(toPos.x - fromPos.x) > 1f ? Mathf.Sign(toPos.x - fromPos.x) : 0f;

            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / duration);
                float moveT = InOutSine(u);

                Vector2 xy = Vector2.LerpUnclamped(fromPos, toPos, moveT);
                float arc = Mathf.Sin(u * Mathf.PI);
                rt.anchoredPosition = xy + new Vector2(0f, arc * hopHeight);

                // Subtle lean forward into travel direction while airborne
                rt.localRotation = Quaternion.Euler(0f, 0f, -dirX * maxTiltDeg * arc);

                // Organic takeoff stretch -> mid-air 3D lift -> cushioned landing squash
                Vector3 baseS = Vector3.Lerp(fromScale, toScale, moveT);
                float sxMul, syMul;
                if (u < 0.18f)
                {
                    float p = u / 0.18f;
                    sxMul = Mathf.Lerp(1.0f, 0.90f, p);
                    syMul = Mathf.Lerp(1.0f, 1.13f, p);
                }
                else if (u < 0.84f)
                {
                    float lift = Mathf.Sin(((u - 0.18f) / 0.66f) * Mathf.PI);
                    sxMul = Mathf.Lerp(0.95f, 1.14f, lift);
                    syMul = Mathf.Lerp(1.06f, 1.14f, lift);
                }
                else
                {
                    float p = (u - 0.84f) / 0.16f;
                    float cushion = Mathf.Sin(p * Mathf.PI);
                    sxMul = 1f + cushion * 0.11f;
                    syMul = 1f - cushion * 0.10f;
                }

                rt.localScale = new Vector3(baseS.x * sxMul, baseS.y * syMul, 1f);
                yield return null;
            }

            if (rt != null)
            {
                rt.anchoredPosition = toPos;
                rt.localRotation = Quaternion.identity;
                rt.localScale = toScale;
            }
        }
    }
}
