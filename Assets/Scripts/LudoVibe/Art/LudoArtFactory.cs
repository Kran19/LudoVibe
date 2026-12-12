using System;
using System.Collections.Generic;
using UnityEngine;

namespace LudoVibe
{
    /// <summary>
    /// Procedural high-resolution anti-aliased Sprite/Texture2D factory implementing Ludo Vibe's exact ludo.html visual
    /// design 1:1: glossy 3D dome cards, folded red ribbons, circular badges, white-sticker hero logo, 4 mode artworks,
    /// all 18 token skins, all 5 dice skins, 4 Baroque-framed avatars, nav/meta icons, LiveOps heroes, and 5 emojis.
    /// </summary>
    public static class LudoArtFactory
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>(256);
        private static readonly Dictionary<string, Texture2D> TexCache = new Dictionary<string, Texture2D>(16);

        /// <summary>When true (during Editor PNG baking), skips Resources.Load and generates fresh textures.</summary>
        public static bool BypassBakedResources;

        /// <summary>Optional Editor hook invoked whenever a procedural texture/sprite is generated: (key, tex, border, isRepeatTexture).</summary>
        public static Action<string, Texture2D, Vector4, bool> OnTextureGenerated;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticsOnPlay()
        {
            BypassBakedResources = false;
            OnTextureGenerated = null;
            ResetCache();
        }

        public static void ResetCache()
        {
            Cache.Clear();
            TexCache.Clear();
        }

        private static bool TryGet(string key, out Sprite s)
        {
            if (Cache.TryGetValue(key, out s) && s != null && s.texture != null)
                return true;

            if (!BypassBakedResources)
            {
                s = Resources.Load<Sprite>("Art/LudoVibe/" + key);
                if (s != null)
                {
                    Cache[key] = s;
                    return true;
                }
            }

            s = null;
            return false;
        }

        private static Sprite MakeSprite(string key, Texture2D tex, Vector4 border = default, float ppu = 100f)
        {
            tex.name = key;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply(false, false);
            OnTextureGenerated?.Invoke(key, tex, border, false);
            var spr = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, border);
            spr.name = key;
            return Cache[key] = spr;
        }

        private static Color[] BlankPixels(int w, int h, Color c = default)
        {
            var px = new Color[w * h];
            if (c.a > 0f)
            {
                for (int i = 0; i < px.Length; i++) px[i] = c;
            }
            return px;
        }

        private static void BlendPixel(Color[] px, int w, int h, int x, int y, Color src)
        {
            if (x < 0 || y < 0 || x >= w || y >= h || src.a <= 0.001f) return;
            int idx = y * w + x;
            Color dst = px[idx];
            float outA = src.a + dst.a * (1f - src.a);
            if (outA <= 0.0001f) return;
            px[idx] = new Color(
                (src.r * src.a + dst.r * dst.a * (1f - src.a)) / outA,
                (src.g * src.a + dst.g * dst.a * (1f - src.a)) / outA,
                (src.b * src.a + dst.b * dst.a * (1f - src.a)) / outA,
                outA);
        }

        private static float SdfRoundRect(float px, float py, float cx, float cy, float hw, float hh, float r)
        {
            float qx = Mathf.Abs(px - cx) - (hw - r);
            float qy = Mathf.Abs(py - cy) - (hh - r);
            float outD = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            return outD + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        private static float SdfSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.0001f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude;
        }

        private static void DrawCircle(Color[] px, int w, int h, float cx, float cy, float r, Color fill, float strokeW = 0f, Color stroke = default)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r - strokeW - 2));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + r + strokeW + 2));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r - strokeW - 2));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + r + strokeW + 2));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;
                    if (strokeW > 0f)
                    {
                        float sd = d - strokeW;
                        if (sd < 1f)
                        {
                            float sa = Mathf.Clamp01(0.5f - sd);
                            Color sc = stroke; sc.a *= sa;
                            BlendPixel(px, w, h, x, y, sc);
                        }
                    }
                    if (d < 1f && fill.a > 0f)
                    {
                        float fa = Mathf.Clamp01(0.5f - d);
                        Color fc = fill; fc.a *= fa;
                        BlendPixel(px, w, h, x, y, fc);
                    }
                }
            }
        }

        private static void DrawRing(Color[] px, int w, int h, float cx, float cy, float r, float thickness, Color col)
        {
            float halfT = thickness * 0.5f;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r - halfT - 2));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + r + halfT + 2));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r - halfT - 2));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + r + halfT + 2));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dist = Mathf.Abs(Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r) - halfT;
                    if (dist < 1f)
                    {
                        Color c = col; c.a *= Mathf.Clamp01(0.5f - dist);
                        BlendPixel(px, w, h, x, y, c);
                    }
                }
            }
        }

        private static void DrawArc(Color[] px, int w, int h, float cx, float cy, float r, float startDeg, float endDeg, float thickness, Color col)
        {
            int steps = Mathf.Max(10, Mathf.CeilToInt(Mathf.Abs(endDeg - startDeg) / 6f));
            Vector2 prev = new Vector2(cx + Mathf.Cos(startDeg * Mathf.Deg2Rad) * r, cy + Mathf.Sin(startDeg * Mathf.Deg2Rad) * r);
            for (int i = 1; i <= steps; i++)
            {
                float a = Mathf.Lerp(startDeg, endDeg, i / (float)steps) * Mathf.Deg2Rad;
                Vector2 cur = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
                DrawThickLine(px, w, h, prev, cur, thickness * 0.5f, col);
                prev = cur;
            }
        }

        private static void DrawEllipse(Color[] px, int w, int h, float cx, float cy, float rx, float ry, Color fill, float angleDeg = 0f, float strokeW = 0f, Color stroke = default)
        {
            float maxR = Mathf.Max(rx, ry) + strokeW + 2f;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - maxR));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + maxR));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - maxR));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + maxR));
            float invRx = 1f / Mathf.Max(0.1f, rx);
            float invRy = 1f / Mathf.Max(0.1f, ry);
            float avgR = (rx + ry) * 0.5f;
            float rad = -angleDeg * Mathf.Deg2Rad;
            float ca = Mathf.Cos(rad), sa = Mathf.Sin(rad);

            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float lx = dx * ca - dy * sa;
                    float ly = dx * sa + dy * ca;
                    float nx = lx * invRx;
                    float ny = ly * invRy;
                    float d = (Mathf.Sqrt(nx * nx + ny * ny) - 1f) * avgR;
                    if (strokeW > 0f && d < strokeW + 1f)
                    {
                        Color sc = stroke; sc.a *= Mathf.Clamp01(0.5f - (d - strokeW));
                        BlendPixel(px, w, h, x, y, sc);
                    }
                    if (d < 1f && fill.a > 0f)
                    {
                        Color fc = fill; fc.a *= Mathf.Clamp01(0.5f - d);
                        BlendPixel(px, w, h, x, y, fc);
                    }
                }
            }
        }

        private static void DrawRoundBox(Color[] px, int w, int h, float cx, float cy, float hw, float hh, float r, Color topCol, Color botCol, float strokeW = 0f, Color strokeCol = default)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - hw - strokeW - 2));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + hw + strokeW + 2));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - hh - strokeW - 2));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + hh + strokeW + 2));
            for (int y = y0; y <= y1; y++)
            {
                float t = Mathf.Clamp01((y - (cy - hh)) / Mathf.Max(1f, hh * 2f));
                Color fill = Color.Lerp(botCol, topCol, t);
                for (int x = x0; x <= x1; x++)
                {
                    float d = SdfRoundRect(x, y, cx, cy, hw, hh, r);
                    if (strokeW > 0f && d < strokeW + 1f)
                    {
                        float sa = Mathf.Clamp01(0.5f - (d - strokeW));
                        Color sc = strokeCol; sc.a *= sa;
                        BlendPixel(px, w, h, x, y, sc);
                    }
                    if (d < 1f && fill.a > 0f)
                    {
                        Color fc = fill; fc.a *= Mathf.Clamp01(0.5f - d);
                        BlendPixel(px, w, h, x, y, fc);
                    }
                }
            }
        }

        private static void DrawRotatedRoundBox(Color[] px, int w, int h, float cx, float cy, float hw, float hh, float r, float angleDeg, Color topCol, Color botCol, float strokeW = 0f, Color strokeCol = default)
        {
            float maxR = Mathf.Sqrt(hw * hw + hh * hh) + strokeW + 3f;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - maxR));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + maxR));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - maxR));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + maxR));
            float rad = -angleDeg * Mathf.Deg2Rad;
            float ca = Mathf.Cos(rad), sa = Mathf.Sin(rad);

            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float lx = dx * ca - dy * sa;
                    float ly = dx * sa + dy * ca;
                    float d = SdfRoundRect(lx, ly, 0f, 0f, hw, hh, r);
                    if (strokeW > 0f && d < strokeW + 1f)
                    {
                        Color sc = strokeCol; sc.a *= Mathf.Clamp01(0.5f - (d - strokeW));
                        BlendPixel(px, w, h, x, y, sc);
                    }
                    if (d < 1f)
                    {
                        float t = Mathf.Clamp01((ly + hh) / Mathf.Max(1f, hh * 2f));
                        Color fc = Color.Lerp(botCol, topCol, t);
                        fc.a *= Mathf.Clamp01(0.5f - d);
                        BlendPixel(px, w, h, x, y, fc);
                    }
                }
            }
        }

        private static void DrawThickLine(Color[] px, int w, int h, Vector2 a, Vector2 b, float radius, Color col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - radius - 2));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + radius + 2));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - radius - 2));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + radius + 2));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float d = SdfSegment(new Vector2(x, y), a, b) - radius;
                    if (d < 1f)
                    {
                        Color fc = col; fc.a *= Mathf.Clamp01(0.5f - d);
                        BlendPixel(px, w, h, x, y, fc);
                    }
                }
            }
        }

        private static bool PointInPoly(Vector2 p, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if (((poly[i].y > p.y) != (poly[j].y > p.y)) &&
                    (p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y + 1e-6f) + poly[i].x))
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        private static void DrawPolygon(Color[] px, int w, int h, Vector2[] poly, Color fill, float strokeW = 0f, Color stroke = default)
        {
            float minX = w, minY = h, maxX = 0, maxY = 0;
            foreach (var v in poly)
            {
                if (v.x < minX) minX = v.x;
                if (v.y < minY) minY = v.y;
                if (v.x > maxX) maxX = v.x;
                if (v.y > maxY) maxY = v.y;
            }
            int x0 = Mathf.Max(0, Mathf.FloorToInt(minX - strokeW - 2));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(maxX + strokeW + 2));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(minY - strokeW - 2));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(maxY + strokeW + 2));

            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float minD = 9999f;
                    for (int i = 0; i < poly.Length; i++)
                    {
                        float d = SdfSegment(p, poly[i], poly[(i + 1) % poly.Length]);
                        if (d < minD) minD = d;
                    }
                    bool inside = PointInPoly(p, poly);
                    float sd = inside ? -minD : minD;
                    if (strokeW > 0f && sd < strokeW + 1f)
                    {
                        Color sc = stroke; sc.a *= Mathf.Clamp01(0.5f - (sd - strokeW));
                        BlendPixel(px, w, h, x, y, sc);
                    }
                    if (sd < 1f && fill.a > 0f)
                    {
                        Color fc = fill; fc.a *= Mathf.Clamp01(0.5f - sd);
                        BlendPixel(px, w, h, x, y, fc);
                    }
                }
            }
        }

        /// <summary>Draws crisp stroked vector letters "ADS" in two clean passes (outline first, then continuous fill).</summary>
        private static void DrawVectorAdsText(Color[] px, int w, int h, float cx, float cy, float scale, Color fill, float outlineW = 0f, Color outlineCol = default)
        {
            (float x1, float y1, float x2, float y2)[] segs =
            {
                // A (left)
                (-13.8f, -5.5f, -10.2f, 5.5f),
                (-10.2f, 5.5f, -6.6f, -5.5f),
                (-12.3f, -1.6f, -8.1f, -1.6f),
                // D (center)
                (-3.2f, -5.5f, -3.2f, 5.5f),
                (-3.2f, 5.5f, 1.0f, 5.5f),
                (1.0f, 5.5f, 3.2f, 2.8f),
                (3.2f, 2.8f, 3.2f, -2.8f),
                (3.2f, -2.8f, 1.0f, -5.5f),
                (1.0f, -5.5f, -3.2f, -5.5f),
                // S (right)
                (13.2f, 4.3f, 10.4f, 5.5f),
                (10.4f, 5.5f, 7.6f, 4.3f),
                (7.6f, 4.3f, 7.4f, 1.8f),
                (7.4f, 1.8f, 10.3f, 0.2f),
                (10.3f, 0.2f, 13.2f, -1.6f),
                (13.2f, -1.6f, 13.0f, -4.3f),
                (13.0f, -4.3f, 10.2f, -5.5f),
                (10.2f, -5.5f, 7.2f, -4.3f)
            };

            if (outlineW > 0f)
            {
                foreach (var s in segs)
                    DrawThickLine(px, w, h, new Vector2(cx + s.x1 * scale, cy + s.y1 * scale), new Vector2(cx + s.x2 * scale, cy + s.y2 * scale), (1.55f + outlineW) * scale, outlineCol);
            }
            foreach (var s in segs)
                DrawThickLine(px, w, h, new Vector2(cx + s.x1 * scale, cy + s.y1 * scale), new Vector2(cx + s.x2 * scale, cy + s.y2 * scale), 1.55f * scale, fill);
        }

        private static void DrawCrownShape(Color[] px, int w, int h, float cx, float cy, float size, Color fill, float strokeW = 0f, Color stroke = default)
        {
            float hw = size * 0.55f, hh = size * 0.42f;
            var poly = new[]
            {
                new Vector2(cx - hw, cy - hh),
                new Vector2(cx - hw * 1.1f, cy + hh * 0.7f),
                new Vector2(cx - hw * 0.45f, cy - hh * 0.05f),
                new Vector2(cx, cy + hh),
                new Vector2(cx + hw * 0.45f, cy - hh * 0.05f),
                new Vector2(cx + hw * 1.1f, cy + hh * 0.7f),
                new Vector2(cx + hw, cy - hh)
            };
            DrawPolygon(px, w, h, poly, fill, strokeW, stroke);
        }

        private static void ApplyStickerOutline(Color[] px, int w, int h, int radius, Color outlineCol)
        {
            var src = (Color[])px.Clone();
            int r2 = radius * radius;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (src[y * w + x].a >= 0.99f) continue;
                    float minD2 = r2 + 1f;
                    int y0 = Mathf.Max(0, y - radius);
                    int y1 = Mathf.Min(h - 1, y + radius);
                    int x0 = Mathf.Max(0, x - radius);
                    int x1 = Mathf.Min(w - 1, x + radius);
                    for (int ny = y0; ny <= y1; ny++)
                    {
                        int dy = ny - y;
                        int dy2 = dy * dy;
                        int row = ny * w;
                        for (int nx = x0; nx <= x1; nx++)
                        {
                            if (src[row + nx].a > 0.45f)
                            {
                                int dx = nx - x;
                                int d2 = dx * dx + dy2;
                                if (d2 < minD2) minD2 = d2;
                            }
                        }
                    }
                    if (minD2 <= r2)
                    {
                        float d = Mathf.Sqrt(minD2) - (radius - 1.1f);
                        float oa = Mathf.Clamp01(1f - Mathf.Max(0f, d));
                        Color baseCol = outlineCol;
                        baseCol.a *= oa;
                        Color fg = src[y * w + x];
                        // Composite fg over white sticker outline
                        float outA = fg.a + baseCol.a * (1f - fg.a);
                        if (outA > 0.001f)
                        {
                            px[y * w + x] = new Color(
                                (fg.r * fg.a + baseCol.r * baseCol.a * (1f - fg.a)) / outA,
                                (fg.g * fg.a + baseCol.g * baseCol.a * (1f - fg.a)) / outA,
                                (fg.b * fg.a + baseCol.b * baseCol.a * (1f - fg.a)) / outA,
                                outA);
                        }
                    }
                }
            }
        }

        // ==================== CORE UI & GLOSSY 3D BEVEL SPRITES ====================

        public static Sprite GetCircleSprite()
        {
            const string key = "circle_white";
            if (TryGet(key, out var s)) return s;
            const int sz = 64;
            var px = BlankPixels(sz, sz);
            DrawCircle(px, sz, sz, 31.5f, 31.5f, 29f, Color.white);
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetRoundedPanelSprite(
            string key,
            Color top,
            Color bot,
            Color border,
            float radius = 16f,
            float borderW = 2.5f,
            float lipHeight = 6f,
            Color lipColor = default,
            bool glossy = true,
            bool domeGloss = false)
        {
            if (TryGet(key, out var s)) return s;
            const int w = 112, h = 112;
            var px = BlankPixels(w, h);
            float pad = 4f;
            if (lipHeight > 0f)
            {
                DrawRoundBox(px, w, h, w * 0.5f, h * 0.5f - lipHeight * 0.5f, w * 0.5f - pad, h * 0.5f - pad - lipHeight * 0.5f, radius, lipColor, lipColor);
            }
            float bodyCy = h * 0.5f + lipHeight * 0.45f;
            float bodyHh = h * 0.5f - pad - lipHeight * 0.55f;
            DrawRoundBox(px, w, h, w * 0.5f, bodyCy, w * 0.5f - pad, bodyHh, radius, top, bot, borderW, border);

            if (glossy)
            {
                if (domeGloss)
                {
                    // Curved oval specular dome matching ludo.html .mode-card::after
                    for (int y = (int)(h * 0.54f); y < h - 5; y++)
                    {
                        float ny = (y - h * 0.54f) / (h * 0.41f);
                        for (int x = 8; x < w - 8; x++)
                        {
                            float nx = (x - w * 0.5f) / (w * 0.42f);
                            float dome = nx * nx + (1f - ny) * (1f - ny) * 0.85f;
                            if (dome < 1.0f)
                            {
                                float d = SdfRoundRect(x, y, w * 0.5f, bodyCy, w * 0.5f - pad - 3f, bodyHh - 3f, Mathf.Max(2f, radius - 3f));
                                if (d < 0f)
                                {
                                    float a = Mathf.Lerp(0.03f, 0.36f, ny * ny) * Mathf.Clamp01((1.0f - dome) * 4f);
                                    BlendPixel(px, w, h, x, y, new Color(1f, 1f, 1f, a));
                                }
                            }
                        }
                    }
                }
                else
                {
                    for (int y = (int)(h * 0.58f); y < h - 6; y++)
                    {
                        float ny = (y - h * 0.58f) / (h * 0.36f);
                        float glossA = Mathf.Lerp(0.02f, 0.30f, ny * ny);
                        for (int x = 8; x < w - 8; x++)
                        {
                            float d = SdfRoundRect(x, y, w * 0.5f, bodyCy, w * 0.5f - pad - 3f, bodyHh - 3f, Mathf.Max(2f, radius - 3f));
                            if (d < 0f)
                                BlendPixel(px, w, h, x, y, new Color(1f, 1f, 1f, glossA));
                        }
                    }
                }
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            int b = Mathf.Clamp(Mathf.RoundToInt(radius + pad + lipHeight + 2f), 14, 38);
            return MakeSprite(key, tex, new Vector4(b, b, b, b));
        }

        public static Sprite GetTopRoundedPanelSprite(string key, Color top, Color bot, Color border, float radius = 16f, float borderW = 2.5f)
        {
            if (TryGet(key, out var s)) return s;
            const int w = 96, h = 96;
            var px = BlankPixels(w, h);
            float pad = 3f;
            // Extend bottom below 0 so bottom corners stay flat square (for nav active tab & inventory folder tabs)
            DrawRoundBox(px, w, h, w * 0.5f, h * 0.5f - 14f, w * 0.5f - pad, h * 0.5f + 14f - pad, radius, top, bot, borderW, border);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            int b = Mathf.Clamp(Mathf.RoundToInt(radius + pad + 2f), 14, 30);
            return MakeSprite(key, tex, new Vector4(b, 8, b, b));
        }

        public static Sprite GetButtonSprite(string style)
        {
            switch (style)
            {
                case "blue":
                    return GetRoundedPanelSprite("btn_blue", Palette.Hex("#4BC3FF"), Palette.Hex("#0D61D9"), Palette.Hex("#82DAFF"), 16f, 2.5f, 7f, Palette.Hex("#0A4099"));
                case "gold":
                    return GetRoundedPanelSprite("btn_gold", Palette.Hex("#FFF159"), Palette.Hex("#FF9608"), Palette.Hex("#FFF7A8"), 16f, 2.5f, 7f, Palette.Hex("#C46200"));
                case "gold_white":
                    return GetRoundedPanelSprite("btn_gold_white", Palette.Hex("#FFE838"), Palette.Hex("#F27B00"), Palette.Hex("#FFF3A1"), 16f, 2.8f, 8f, Palette.Hex("#B85200"));
                case "green":
                    return GetRoundedPanelSprite("btn_green", Palette.Hex("#52FF4A"), Palette.Hex("#09A320"), Palette.Hex("#9BFF94"), 16f, 2.5f, 7f, Palette.Hex("#067315"));
                case "orange":
                    return GetRoundedPanelSprite("btn_orange", Palette.Hex("#FF9942"), Palette.Hex("#D94800"), Palette.Hex("#FFCA96"), 16f, 2.5f, 7f, Palette.Hex("#9E3000"));
                case "red":
                    return GetRoundedPanelSprite("btn_red", Palette.Hex("#FF596E"), Palette.Hex("#C40E2A"), Palette.Hex("#FF9EAB"), 16f, 2.5f, 7f, Palette.Hex("#8A0619"));
                case "purple":
                    return GetRoundedPanelSprite("btn_purple", Palette.Hex("#D578FF"), Palette.Hex("#6910DB"), Palette.Hex("#E7B5FF"), 16f, 2.5f, 7f, Palette.Hex("#47079E"));
                case "silver":
                    return GetRoundedPanelSprite("btn_silver", Palette.Hex("#DCE4EE"), Palette.Hex("#7C8898"), Palette.Hex("#EFF4FA"), 16f, 2.5f, 7f, Palette.Hex("#545F6E"));
                case "mode_ai":
                    return GetRoundedPanelSprite("mode_ai", Palette.Hex("#FFF35C"), Palette.Hex("#F28700"), Palette.Hex("#FFF6A3"), 22f, 3.2f, 10f, Palette.Hex("#BD5D00"), true, true);
                case "mode_local":
                    return GetRoundedPanelSprite("mode_local", Palette.Hex("#AEFF42"), Palette.Hex("#0AB015"), Palette.Hex("#C9FF87"), 22f, 3.2f, 10f, Palette.Hex("#077D0E"), true, true);
                case "mode_snake":
                    return GetRoundedPanelSprite("mode_snake", Palette.Hex("#D578FF"), Palette.Hex("#6910DB"), Palette.Hex("#E7B5FF"), 22f, 3.2f, 10f, Palette.Hex("#47079E"), true, true);
                case "mode_online":
                    return GetRoundedPanelSprite("mode_online", Palette.Hex("#DCE4EE"), Palette.Hex("#7C8898"), Palette.Hex("#EFF4FA"), 22f, 3.2f, 10f, Palette.Hex("#545F6E"), true, true);
                case "cream":
                    return GetRoundedPanelSprite("panel_cream", Palette.BrightCream, Palette.Hex("#FCE0AA"), Color.white, 18f, 2.5f, 4f, Palette.Hex("#C4944A"), false);
                case "navy":
                    return GetRoundedPanelSprite("panel_navy", Palette.Hex("#0A4099"), Palette.Hex("#062768"), Palette.NeonBlue, 20f, 3f, 4f, Palette.Hex("#03153B"), false);
                case "pill":
                    return GetRoundedPanelSprite("panel_pill", Palette.Hex("#061A4A", 0.84f), Palette.Hex("#05163E", 0.88f), Palette.Hex("#48C2FF", 0.42f), 18f, 2f, 0f, default, false);
                case "coin_pill":
                    return GetRoundedPanelSprite("panel_coin_pill", Palette.Hex("#05163E", 0.88f), Palette.Hex("#041130", 0.92f), Palette.Hex("#FFC629", 0.55f), 22f, 2.2f, 0f, default, false);
                case "ribbon":
                    return GetRoundedPanelSprite("panel_ribbon", Palette.Hex("#FF3B52"), Palette.Hex("#A8051A"), Palette.Hex("#FFD54F"), 14f, 3f, 5f, Palette.Hex("#730210"), true);
                case "diwali":
                    return GetRoundedPanelSprite("panel_diwali", Palette.Hex("#6A1FC9"), Palette.Hex("#230452"), Palette.Hex("#FFCF40"), 24f, 3.5f, 5f, Palette.Hex("#160236"), false);
                case "starter":
                    return GetRoundedPanelSprite("panel_starter", Palette.Hex("#9E30F2"), Palette.Hex("#4F13B8"), Palette.Hex("#FFD447"), 18f, 3f, 4f, Palette.Hex("#320880"), false);
                case "wood":
                    return GetRoundedPanelSprite("panel_wood", Palette.Hex("#4D210B"), Palette.Hex("#2B0F03"), Palette.Hex("#FFCC66"), 22f, 3f, 5f, Palette.Hex("#1A0801"), false);
                case "fb_card":
                    return GetRoundedPanelSprite("panel_fb_card", Palette.Hex("#2496FF"), Palette.Hex("#073399"), Palette.Hex("#FFE047"), 22f, 3.5f, 5f, Palette.Hex("#041C5C"), false);
                case "chest_card":
                    return GetRoundedPanelSprite("panel_chest_card", Palette.Hex("#A332F2"), Palette.Hex("#210754"), Palette.Hex("#FFD84D"), 22f, 3.5f, 5f, Palette.Hex("#120330"), false);
                case "renew_left":
                    return GetRoundedPanelSprite("panel_renew_left", Palette.Hex("#6EA3D6"), Palette.Hex("#4474A8"), Palette.Hex("#B5D9FA"), 16f, 2.5f, 0f, default, false);
                case "renew_right":
                    return GetRoundedPanelSprite("panel_renew_right", Palette.Hex("#FFB82E"), Palette.Hex("#E66400"), Palette.Hex("#FFF09E"), 16f, 2.5f, 0f, default, false);
                case "day_today":
                    return GetRoundedPanelSprite("day_today", Palette.Hex("#FFE45C"), Palette.Hex("#F2A818"), Palette.Hex("#FFF4A8"), 16f, 2.5f, 6f, Palette.Hex("#B36500"), true);
                case "day_tomorrow":
                    return GetRoundedPanelSprite("day_tomorrow", Palette.Hex("#BD45FF"), Palette.Hex("#7914DE"), Palette.Hex("#E2A8FF"), 16f, 2.5f, 6f, Palette.Hex("#4B0794"), true);
                case "day_blue":
                    return GetRoundedPanelSprite("day_blue", Palette.Hex("#35A6FF"), Palette.Hex("#1368DF"), Palette.Hex("#9CD6FF"), 16f, 2.5f, 6f, Palette.Hex("#0B3E94"), true);
                case "day7":
                    return GetRoundedPanelSprite("day7", Palette.Hex("#FFE47A"), Palette.Hex("#FFB82B"), Palette.Hex("#FFE680"), 18f, 3f, 7f, Palette.Hex("#B86500"), false);
                case "dice_slot":
                    return GetRoundedPanelSprite("dice_slot", Palette.Hex("#15223B"), Palette.Hex("#0B1324"), new Color(1f, 1f, 1f, 0.88f), 16f, 3f, 4f, Palette.Hex("#050912"), false);
                case "dice_slot_ready":
                    return GetRoundedPanelSprite("dice_slot_ready", Palette.Hex("#15223B"), Palette.Hex("#0B1324"), Palette.GoldBright, 16f, 4.5f, 4f, Palette.Hex("#B86500"), false);
                case "nav_active":
                    return GetTopRoundedPanelSprite("nav_active", Palette.Hex("#FFAD26"), Palette.Hex("#D95700"), Palette.Hex("#FFE27A"), 18f, 3f);
                case "nav_idle":
                    return GetTopRoundedPanelSprite("nav_idle", Palette.Hex("#2792FF"), Palette.Hex("#1262DC"), Palette.Hex("#4EB6FF", 0.35f), 2f, 1.5f);
                case "inv_tab_active":
                    return GetTopRoundedPanelSprite("inv_tab_active", Palette.Hex("#43BAFF"), Palette.Hex("#177DFC"), Palette.Hex("#59CAFF"), 16f, 2.5f);
                case "inv_tab_idle":
                    return GetTopRoundedPanelSprite("inv_tab_idle", Palette.Hex("#1B6FE0", 0.82f), Palette.Hex("#1049A6", 0.85f), Palette.Hex("#48C2FF", 0.72f), 16f, 2.2f);
                case "tag_free":
                    return GetRoundedPanelSprite("tag_free", Palette.Hex("#3BE846"), Palette.Hex("#0CA81A"), Palette.Hex("#C6FFC9"), 18f, 2f, 2f, Palette.Hex("#05660D"), false);
                case "tag_red":
                    return GetRoundedPanelSprite("tag_red", Palette.Hex("#FF4A62"), Palette.Hex("#D60D28"), Color.white, 10f, 2f, 2f, Palette.Hex("#8A0619"), false);
                case "speech_bubble":
                    return GetRoundedPanelSprite("speech_bubble", Color.white, Palette.Hex("#F2F6FA"), Palette.Hex("#222222"), 18f, 3.5f, 3f, new Color(0, 0, 0, 0.35f), false);
                default:
                    return GetRoundedPanelSprite("btn_dark", Palette.Hex("#092154", 0.84f), Palette.Hex("#06163B", 0.88f), new Color(1f, 1f, 1f, 0.25f), 14f, 2f, 2f, Palette.Hex("#030A1C"), false);
            }
        }

        public static Sprite GetFoldedRibbonSprite()
        {
            const string key = "folded_red_ribbon";
            if (TryGet(key, out var s)) return s;
            const int w = 440, h = 96;
            var px = BlankPixels(w, h);

            // Left notched tail (behind main ribbon)
            var leftTail = new[]
            {
                new Vector2(6, 12),
                new Vector2(66, 12),
                new Vector2(66, 66),
                new Vector2(6, 66),
                new Vector2(26, 39)
            };
            DrawPolygon(px, w, h, leftTail, Palette.Hex("#B8081C"), 3.2f, Palette.Hex("#FFB824"));
            // Left fold shadow triangle
            DrawPolygon(px, w, h, new[] { new Vector2(46, 14), new Vector2(68, 26), new Vector2(68, 12) }, Palette.Hex("#6E020E"));

            // Right notched tail
            var rightTail = new[]
            {
                new Vector2(w - 66, 12),
                new Vector2(w - 6, 12),
                new Vector2(w - 26, 39),
                new Vector2(w - 6, 66),
                new Vector2(w - 66, 66)
            };
            DrawPolygon(px, w, h, rightTail, Palette.Hex("#B8081C"), 3.2f, Palette.Hex("#FFB824"));
            DrawPolygon(px, w, h, new[] { new Vector2(w - 46, 14), new Vector2(w - 68, 26), new Vector2(w - 68, 12) }, Palette.Hex("#6E020E"));

            // Main front glossy gold-bordered red ribbon
            DrawRoundBox(px, w, h, w * 0.5f, 52f, w * 0.5f - 44f, 34f, 14f, Palette.Hex("#FF3B52"), Palette.Hex("#A8051A"), 3.8f, Palette.Hex("#FFD54F"));
            // Specular highlight across top half
            DrawRoundBox(px, w, h, w * 0.5f, 69f, w * 0.5f - 54f, 11f, 6f, new Color(1f, 1f, 1f, 0.28f), new Color(1f, 1f, 1f, 0.02f));

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetCloseCircleSprite()
        {
            const string key = "modal_close_circle";
            if (TryGet(key, out var s)) return s;
            const int sz = 96;
            var px = BlankPixels(sz, sz);
            DrawCircle(px, sz, sz, 48, 45, 40, new Color(0f, 0f, 0f, 0.35f));
            DrawCircle(px, sz, sz, 48, 48, 38, Palette.Hex("#D60C25"), 5.5f, Color.white);
            // Top gloss highlight
            DrawEllipse(px, sz, sz, 48, 64, 24, 13, new Color(1f, 0.55f, 0.62f, 0.55f));
            // Crisp white X
            DrawThickLine(px, sz, sz, new Vector2(33, 33), new Vector2(63, 63), 5.2f, Color.white);
            DrawThickLine(px, sz, sz, new Vector2(33, 63), new Vector2(63, 33), 5.2f, Color.white);
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetBadgeCircleSprite(bool goldRim)
        {
            string key = goldRim ? "badge_circle_gold" : "badge_circle_white";
            if (TryGet(key, out var s)) return s;
            const int sz = 96;
            var px = BlankPixels(sz, sz);
            Color rim = goldRim ? Palette.Hex("#FFE175") : Color.white;
            DrawCircle(px, sz, sz, 48, 45, 42, new Color(0, 0, 0, 0.35f));
            DrawCircle(px, sz, sz, 48, 48, 40, Palette.Hex("#CC0B23"), 4.8f, rim);
            DrawEllipse(px, sz, sz, 48, 66, 26, 12, new Color(1f, 0.45f, 0.52f, 0.45f));
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetNotchDownSprite(Color color)
        {
            string key = "notch_" + ColorUtility.ToHtmlStringRGB(color);
            if (TryGet(key, out var s)) return s;
            const int w = 36, h = 20;
            var px = BlankPixels(w, h);
            DrawPolygon(px, w, h, new[] { new Vector2(2, 19), new Vector2(34, 19), new Vector2(18, 2) }, color);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetRoundedSunburstSprite(string key, Color a, Color b, Color border, Color lip)
        {
            if (TryGet(key, out var s)) return s;
            const int w = 160, h = 180;
            var px = BlankPixels(w, h);
            float pad = 5f, lipH = 8f, rad = 20f;
            float cx = w * 0.5f;
            float bodyCy = h * 0.5f + lipH * 0.45f;
            float bodyHw = w * 0.5f - pad;
            float bodyHh = h * 0.5f - pad - lipH * 0.55f;

            // Bottom 3D lip
            DrawRoundBox(px, w, h, cx, h * 0.5f - lipH * 0.5f, bodyHw, h * 0.5f - pad - lipH * 0.5f, rad, lip, lip);

            // Conic sunburst clipped inside rounded rect + crisp border
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float d = SdfRoundRect(x, y, cx, bodyCy, bodyHw, bodyHh, rad);
                    if (d < 4f)
                    {
                        float ba = Mathf.Clamp01(0.5f - (d - 3.5f));
                        Color bc = border; bc.a *= ba;
                        BlendPixel(px, w, h, x, y, bc);
                    }
                    if (d < 1f)
                    {
                        float dx = x - cx, dy = y - bodyCy;
                        float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg + 180f;
                        int slice = Mathf.FloorToInt(ang / 15f);
                        Color fc = (slice % 2 == 0) ? a : b;
                        fc.a *= Mathf.Clamp01(0.5f - d);
                        BlendPixel(px, w, h, x, y, fc);
                    }
                }
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetRoundedMaskSprite(float radius = 24f)
        {
            string key = $"round_mask_{Mathf.RoundToInt(radius)}";
            if (TryGet(key, out var s)) return s;
            const int sz = 128;
            var px = BlankPixels(sz, sz);
            DrawRoundBox(px, sz, sz, 64f, 64f, 63f, 63f, radius, Color.white, Color.white);
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            int b = Mathf.Clamp(Mathf.RoundToInt(radius + 4f), 16, 40);
            return MakeSprite(key, tex, new Vector4(b, b, b, b));
        }

        public static Sprite GetRadialBgSprite(string key, Color center, Color mid, Color edge)
        {
            if (TryGet(key, out var s)) return s;
            const int w = 128, h = 256;
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1) - 0.58f) * 1.45f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1) - 0.5f) * 1.85f;
                    float d = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny));
                    px[y * w + x] = d < 0.55f
                        ? Color.Lerp(center, mid, d / 0.55f)
                        : Color.Lerp(mid, edge, (d - 0.55f) / 0.45f);
                }
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Texture2D GetTilePatternTexture()
        {
            const string key = "ludo_tile_pattern";
            if (TexCache.TryGetValue(key, out var t) && t != null) return t;
            if (!BypassBakedResources)
            {
                t = Resources.Load<Texture2D>("Art/LudoVibe/" + key);
                if (t != null) return TexCache[key] = t;
            }
            const int sz = 128;
            var px = BlankPixels(sz, sz);
            Color line = new Color(1f, 1f, 1f, 0.11f);

            int[] offsets = { 8, 72 };
            foreach (int ox in offsets)
            {
                foreach (int oy in offsets)
                {
                    DrawRoundBox(px, sz, sz, ox + 24, oy + 24, 22, 22, 6, Color.clear, Color.clear, 2f, line);
                    DrawCircle(px, sz, sz, ox + 15, oy + 15, 4.5f, line);
                    DrawCircle(px, sz, sz, ox + 33, oy + 15, 4.5f, line);
                    DrawCircle(px, sz, sz, ox + 15, oy + 33, 4.5f, line);
                    DrawCircle(px, sz, sz, ox + 33, oy + 33, 4.5f, line);
                }
            }
            DrawThickLine(px, sz, sz, new Vector2(60, 4), new Vector2(60, 124), 1.2f, line);
            DrawThickLine(px, sz, sz, new Vector2(68, 4), new Vector2(68, 124), 1.2f, line);
            DrawThickLine(px, sz, sz, new Vector2(4, 60), new Vector2(124, 60), 1.2f, line);
            DrawThickLine(px, sz, sz, new Vector2(4, 68), new Vector2(124, 68), 1.2f, line);

            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.name = key;
            tex.SetPixels(px);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply(false, false);
            OnTextureGenerated?.Invoke(key, tex, Vector4.zero, true);
            return TexCache[key] = tex;
        }

        public static Sprite GetSunburstSprite(string key, Color a, Color b, bool radialFade = false)
        {
            if (TryGet(key, out var s)) return s;
            const int sz = 160;
            var px = new Color[sz * sz];
            float half = sz * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = x - half, dy = y - half;
                    float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg + 180f;
                    int slice = Mathf.FloorToInt(ang / 14f);
                    Color c = (slice % 2 == 0) ? a : b;
                    if (radialFade)
                    {
                        float r = Mathf.Sqrt(dx * dx + dy * dy) / half;
                        c.a *= Mathf.Clamp01(1f - Mathf.SmoothStep(0.28f, 0.96f, r));
                    }
                    px[y * sz + x] = c;
                }
            }
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetAwningSprite()
        {
            const string key = "shop_awning";
            if (TryGet(key, out var s)) return s;
            const int w = 360, h = 48;
            var px = BlankPixels(w, h);
            int count = 9;
            float sw = w / (float)count;
            for (int i = 0; i < count; i++)
            {
                bool red = i % 2 == 1;
                Color top = red ? Palette.Hex("#FF4154") : Color.white;
                Color bot = red ? Palette.Hex("#AD0B1C") : Palette.Hex("#C9D0DE");
                float cx = (i + 0.5f) * sw;
                // Subtle drop shadow underneath
                DrawRoundBox(px, w, h, cx, h * 0.56f, sw * 0.49f, h * 0.48f, sw * 0.44f, new Color(0, 0, 0, 0.35f), new Color(0, 0, 0, 0.35f));
                DrawRoundBox(px, w, h, cx, h * 0.66f, sw * 0.50f, h * 0.50f, sw * 0.45f, top, bot);
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        // ==================== COINS, META, NAV & UTILITY ICONS ====================

        public static Sprite GetCoinSprite()
        {
            const string key = "icon_coin";
            if (TryGet(key, out var s)) return s;
            const int sz = 80;
            var px = BlankPixels(sz, sz);
            DrawCircle(px, sz, sz, 40, 37, 34, Palette.Hex("#A64B00"));
            DrawCircle(px, sz, sz, 40, 41, 34, Palette.Hex("#FFB818"), 2.6f, Palette.Hex("#FFF8B8"));
            DrawCircle(px, sz, sz, 40, 41, 24, Palette.Hex("#D95B00"));
            var hex = new Vector2[6];
            for (int i = 0; i < 6; i++)
            {
                float a = (i * 60f + 90f) * Mathf.Deg2Rad;
                hex[i] = new Vector2(40 + Mathf.Cos(a) * 15f, 41 + Mathf.Sin(a) * 15f);
            }
            DrawPolygon(px, sz, sz, hex, Palette.Hex("#FFE652"), 2f, Palette.Hex("#8C3300"));
            // Top bright facet of inner die
            DrawPolygon(px, sz, sz, new[] { hex[0], hex[1], new Vector2(40, 41), hex[5] }, Palette.Hex("#FFF7A8"));
            DrawCircle(px, sz, sz, 40, 49, 2.2f, Palette.Hex("#8C3300"));
            DrawCircle(px, sz, sz, 32, 38, 2.0f, Palette.Hex("#8C3300"));
            DrawCircle(px, sz, sz, 48, 38, 2.0f, Palette.Hex("#8C3300"));
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetCoinStackSprite()
        {
            const string key = "icon_coinstack";
            if (TryGet(key, out var s)) return s;
            const int sz = 112;
            var px = BlankPixels(sz, sz);
            float[] ys = { 24f, 40f, 56f, 72f };
            foreach (float y in ys)
            {
                DrawEllipse(px, sz, sz, 44, y - 4, 28, 12, Palette.Hex("#B85000"));
                DrawEllipse(px, sz, sz, 44, y + 3, 28, 12, Palette.Hex("#FFD42E"), 0f, 1.5f, Palette.Hex("#FFF7A8"));
                DrawEllipse(px, sz, sz, 44, y + 3, 18, 7, Palette.Hex("#D95B00"));
            }
            DrawCircle(px, sz, sz, 74, 38, 25, Palette.Hex("#A64B00"));
            DrawCircle(px, sz, sz, 74, 42, 25, Palette.Hex("#FFD42E"), 2.4f, Palette.Hex("#FFF7A8"));
            DrawCircle(px, sz, sz, 74, 42, 16, Palette.Hex("#D95B00"));
            DrawCircle(px, sz, sz, 74, 42, 8.5f, Palette.Hex("#FFF38A"));
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetNoAdsSprite()
        {
            const string key = "icon_noads_v3";
            if (TryGet(key, out var s)) return s;
            const int sz = 112;
            var px = BlankPixels(sz, sz);
            DrawCircle(px, sz, sz, 56, 52, 46, Palette.Hex("#8C0818"));
            DrawCircle(px, sz, sz, 56, 56, 45, Palette.Hex("#FF3D52"), 3f, Palette.Hex("#FFB8C0"));
            DrawCircle(px, sz, sz, 56, 56, 33, Palette.Hex("#2A0F24"));
            // Crisp white "ADS" letters inside dark circle
            DrawVectorAdsText(px, sz, sz, 56, 56, 1.85f, Color.white);
            // Glossy red diagonal slash across
            DrawThickLine(px, sz, sz, new Vector2(26, 86), new Vector2(86, 26), 6.0f, Palette.Hex("#FF2A42"));
            DrawThickLine(px, sz, sz, new Vector2(26, 86), new Vector2(86, 26), 1.8f, Palette.Hex("#FF9EA8"));
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetSpinMiniSprite()
        {
            const string key = "icon_spin_mini";
            if (TryGet(key, out var s)) return s;
            const int sz = 96;
            var px = BlankPixels(sz, sz);
            float half = sz * 0.5f;
            DrawCircle(px, sz, sz, half, half, 42f, Palette.Hex("#FFE047"), 4f, Palette.Hex("#8C3D00"));
            Color[] cols = { Palette.Hex("#FF3853"), Palette.Hex("#23D943"), Palette.Hex("#178BFF"), Palette.Hex("#FFA814") };
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = x - half, dy = y - half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r <= 36f && r >= 10f)
                    {
                        int q = (dx >= 0 && dy >= 0) ? 0 : (dx >= 0 && dy < 0) ? 1 : (dx < 0 && dy < 0) ? 2 : 3;
                        px[y * sz + x] = cols[q];
                    }
                }
            }
            DrawCircle(px, sz, sz, half, half, 11f, Color.white, 3f, Palette.Hex("#8C3D00"));
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetFbTileSprite()
        {
            const string key = "icon_fb_tile";
            if (TryGet(key, out var s)) return s;
            const int sz = 96;
            var px = BlankPixels(sz, sz);
            DrawRoundBox(px, sz, sz, 48, 48, 38, 38, 18, Palette.Hex("#2892FF"), Palette.Hex("#1360DC"), 4f, Palette.Hex("#90DAFF"));
            // Crisp white lowercase Facebook 'f'
            DrawThickLine(px, sz, sz, new Vector2(49, 16), new Vector2(49, 64), 6.2f, Color.white);
            DrawArc(px, sz, sz, 61, 64, 12, 90, 180, 12.2f, Color.white);
            DrawThickLine(px, sz, sz, new Vector2(61, 76), new Vector2(66, 76), 6.2f, Color.white);
            DrawThickLine(px, sz, sz, new Vector2(36, 48), new Vector2(64, 48), 5.2f, Color.white);
            // Red & Yellow reaction dots at bottom corners (matching ludo.html SVG)
            DrawCircle(px, sz, sz, 24, 24, 9f, Palette.Hex("#FF3B5C"), 1.5f, Color.white);
            DrawCircle(px, sz, sz, 73, 22, 8f, Palette.Hex("#FFE047"), 1.5f, Color.white);
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetNavLockSprite()
        {
            const string key = "nav_lock";
            if (TryGet(key, out var s)) return s;
            const int sz = 80;
            var px = BlankPixels(sz, sz);
            // U-shaped shackle
            DrawArc(px, sz, sz, 40, 48, 14, 0, 180, 7.5f, Palette.Hex("#E2E8F0"));
            DrawThickLine(px, sz, sz, new Vector2(26, 36), new Vector2(26, 48), 3.8f, Palette.Hex("#E2E8F0"));
            DrawThickLine(px, sz, sz, new Vector2(54, 36), new Vector2(54, 48), 3.8f, Palette.Hex("#E2E8F0"));
            // Lock body
            DrawRoundBox(px, sz, sz, 40, 26, 22, 16, 7, Palette.Hex("#E2E8F0"), Palette.Hex("#94A3B8"), 3.5f, Palette.Hex("#334155"));
            DrawCircle(px, sz, sz, 40, 28, 4.8f, Palette.Hex("#334155"));
            DrawThickLine(px, sz, sz, new Vector2(40, 28), new Vector2(40, 20), 2.5f, Palette.Hex("#334155"));
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetNavDiceSprite()
        {
            const string key = "nav_dice";
            if (TryGet(key, out var s)) return s;
            const int sz = 80;
            var px = BlankPixels(sz, sz);
            DrawRoundBox(px, sz, sz, 40, 40, 30, 30, 14, Palette.Hex("#EAF9FF"), Palette.Hex("#B8E6FF"), 4f, Palette.Hex("#084C9E"));
            Color pip = Palette.Hex("#0B3E8C");
            DrawCircle(px, sz, sz, 27, 53, 5.2f, pip);
            DrawCircle(px, sz, sz, 53, 53, 5.2f, pip);
            DrawCircle(px, sz, sz, 40, 40, 5.2f, pip);
            DrawCircle(px, sz, sz, 27, 27, 5.2f, pip);
            DrawCircle(px, sz, sz, 53, 27, 5.2f, pip);
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetNavHomeSprite()
        {
            const string key = "nav_home";
            if (TryGet(key, out var s)) return s;
            const int sz = 88;
            var px = BlankPixels(sz, sz);
            // Cream house walls
            DrawPolygon(px, sz, sz, new[]
            {
                new Vector2(18, 12), new Vector2(70, 12), new Vector2(70, 48), new Vector2(44, 72), new Vector2(18, 48)
            }, Palette.Hex("#FFF3C4"), 4f, Palette.Hex("#7A3100"));
            // Red pitched roof
            DrawPolygon(px, sz, sz, new[]
            {
                new Vector2(8, 44), new Vector2(44, 78), new Vector2(80, 44), new Vector2(70, 44), new Vector2(44, 67), new Vector2(18, 44)
            }, Palette.Hex("#FF5938"), 3.5f, Palette.Hex("#7A2200"));
            DrawPolygon(px, sz, sz, new[] { new Vector2(10, 46), new Vector2(44, 76), new Vector2(78, 46) }, Palette.Hex("#FF5938"), 3.5f, Palette.Hex("#7A2200"));
            // Door
            DrawRoundBox(px, sz, sz, 44, 24, 9, 12, 4, Palette.Hex("#A84C00"), Palette.Hex("#6B2A00"));
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetNavShopSprite()
        {
            const string key = "nav_shop";
            if (TryGet(key, out var s)) return s;
            const int sz = 88;
            var px = BlankPixels(sz, sz);
            // Cream stall walls
            DrawRoundBox(px, sz, sz, 44, 30, 28, 20, 6, Palette.BrightCream, Palette.Hex("#F5D89F"), 4f, Palette.Hex("#7A3100"));
            // Blue counter window
            DrawRoundBox(px, sz, sz, 44, 24, 13, 12, 3, Palette.Hex("#4BC3FF"), Palette.Hex("#1E6BE0"), 2f, Palette.Hex("#0D3D94"));
            // Red awning roof
            DrawPolygon(px, sz, sz, new[]
            {
                new Vector2(10, 50), new Vector2(18, 72), new Vector2(70, 72), new Vector2(78, 50)
            }, Palette.Hex("#FF3853"), 3.5f, Palette.Hex("#7A0818"));
            // White vertical awning stripes
            DrawPolygon(px, sz, sz, new[] { new Vector2(28, 52), new Vector2(31, 70), new Vector2(41, 70), new Vector2(40, 52) }, Color.white);
            DrawPolygon(px, sz, sz, new[] { new Vector2(54, 52), new Vector2(53, 70), new Vector2(63, 70), new Vector2(66, 52) }, Color.white);
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetEditPencilSprite()
        {
            const string key = "icon_pencil";
            if (TryGet(key, out var s)) return s;
            const int sz = 64;
            var px = BlankPixels(sz, sz);
            Color c = Palette.Hex("#9BD6FF");
            DrawThickLine(px, sz, sz, new Vector2(14, 16), new Vector2(46, 48), 5f, c);
            DrawPolygon(px, sz, sz, new[] { new Vector2(10, 12), new Vector2(21, 14), new Vector2(13, 22) }, c);
            DrawThickLine(px, sz, sz, new Vector2(30, 12), new Vector2(54, 12), 3f, c);
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetPlayTriangleSprite()
        {
            const string key = "icon_play_tri";
            if (TryGet(key, out var s)) return s;
            const int sz = 48;
            var px = BlankPixels(sz, sz);
            DrawPolygon(px, sz, sz, new[] { new Vector2(12, 8), new Vector2(40, 24), new Vector2(12, 40) }, Color.white);
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetCheckmarkSprite()
        {
            const string key = "icon_checkmark";
            if (TryGet(key, out var s)) return s;
            const int sz = 64;
            var px = BlankPixels(sz, sz);
            DrawThickLine(px, sz, sz, new Vector2(12, 32), new Vector2(26, 17), 5.2f, Color.white);
            DrawThickLine(px, sz, sz, new Vector2(26, 17), new Vector2(52, 47), 5.2f, Color.white);
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetCrownSprite()
        {
            const string key = "icon_gold_crown";
            if (TryGet(key, out var s)) return s;
            const int sz = 64;
            var px = BlankPixels(sz, sz);
            DrawCrownShape(px, sz, sz, 32, 33, 44, Palette.Hex("#FFE629"), 3f, Palette.Hex("#9E4B00"));
            DrawCircle(px, sz, sz, 32, 51, 3.8f, Palette.Hex("#FF4154"));
            DrawCircle(px, sz, sz, 12, 45, 3.2f, Palette.Hex("#48E5FF"));
            DrawCircle(px, sz, sz, 52, 45, 3.2f, Palette.Hex("#48E5FF"));
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetSilhouetteSprite()
        {
            const string key = "icon_player_silhouette";
            if (TryGet(key, out var s)) return s;
            const int sz = 64;
            var px = BlankPixels(sz, sz);
            DrawCircle(px, sz, sz, 32, 46, 12, Color.white);
            DrawEllipse(px, sz, sz, 32, 16, 22, 14, Color.white);
            // Trim bottom cleanly
            for (int y = 0; y < 12; y++)
                for (int x = 0; x < sz; x++) px[y * sz + x].a = 0f;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetWheelPointerSprite()
        {
            const string key = "wheel_pointer";
            if (TryGet(key, out var s)) return s;
            const int w = 72, h = 72;
            var px = BlankPixels(w, h);
            DrawPolygon(px, w, h, new[] { new Vector2(10, 62), new Vector2(62, 62), new Vector2(36, 8) }, Palette.Hex("#FF2E4C"), 4.5f, Palette.Hex("#FFE175"));
            DrawCircle(px, w, h, 36, 56, 7f, Color.white);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetStarSprite()
        {
            const string key = "icon_star";
            if (TryGet(key, out var s)) return s;
            const int sz = 64;
            var px = BlankPixels(sz, sz);
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float r = (i % 2 == 0) ? 26f : 11f;
                float a = (90f + i * 36f) * Mathf.Deg2Rad;
                pts[i] = new Vector2(32 + Mathf.Cos(a) * r, 32 + Mathf.Sin(a) * r);
            }
            DrawPolygon(px, sz, sz, pts, Color.white);
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetCenterFinishSprite()
        {
            // Exact 1:1 ludo.html SVG: 4 pure crisp finish triangles, NO extra center circle!
            const string key = "ludo_center_finish_v2";
            if (TryGet(key, out var s)) return s;
            const int sz = 160;
            var px = BlankPixels(sz, sz, Palette.BoardBorder);
            Vector2 c = new Vector2(80, 80);
            DrawPolygon(px, sz, sz, new[] { new Vector2(0, 0), c, new Vector2(0, sz) }, Palette.Hex("#039E1A"), 2.6f, Palette.Hex("#121212"));
            DrawPolygon(px, sz, sz, new[] { new Vector2(0, sz), new Vector2(sz, sz), c }, Palette.Hex("#FFB400"), 2.6f, Palette.Hex("#121212"));
            DrawPolygon(px, sz, sz, new[] { new Vector2(sz, sz), new Vector2(sz, 0), c }, Palette.Hex("#1189F5"), 2.6f, Palette.Hex("#121212"));
            DrawPolygon(px, sz, sz, new[] { new Vector2(0, 0), new Vector2(sz, 0), c }, Palette.Hex("#E00C0C"), 2.6f, Palette.Hex("#121212"));
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetGearSprite()
        {
            const string key = "icon_gear";
            if (TryGet(key, out var s)) return s;
            const int sz = 64;
            var px = BlankPixels(sz, sz);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                DrawCircle(px, sz, sz, 32 + Mathf.Cos(a) * 20f, 32 + Mathf.Sin(a) * 20f, 6.2f, Color.white);
            }
            DrawCircle(px, sz, sz, 32, 32, 18.5f, Color.white);
            for (int y = 0; y < sz; y++)
                for (int x = 0; x < sz; x++)
                    if ((x - 32) * (x - 32) + (y - 32) * (y - 32) < 81) px[y * sz + x].a = 0f;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetBackArrowSprite()
        {
            const string key = "icon_back";
            if (TryGet(key, out var s)) return s;
            const int sz = 64;
            var px = BlankPixels(sz, sz);
            DrawThickLine(px, sz, sz, new Vector2(40, 50), new Vector2(20, 32), 5f, Color.white);
            DrawThickLine(px, sz, sz, new Vector2(20, 32), new Vector2(40, 14), 5f, Color.white);
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetTurnRingSprite()
        {
            const string key = "turn_ring";
            if (TryGet(key, out var s)) return s;
            const int sz = 128;
            var px = BlankPixels(sz, sz);
            float half = sz * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = x - half, dy = y - half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float dist = Mathf.Abs(r - 58f);
                    if (dist < 4.5f)
                    {
                        float ang = (Mathf.Atan2(dy, dx) * Mathf.Rad2Deg + 360f) % 30f;
                        if (ang < 19f)
                        {
                            float a = Mathf.Clamp01(1f - dist / 4.5f);
                            Color c = Palette.GoldBright;
                            c.a = a;
                            BlendPixel(px, sz, sz, x, y, c);
                        }
                    }
                }
            }
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetSpinWheelSprite()
        {
            const string key = "spin_wheel_full";
            if (TryGet(key, out var s)) return s;
            const int sz = 256;
            var px = BlankPixels(sz, sz);
            float half = sz * 0.5f;
            DrawCircle(px, sz, sz, half, half, 122f, Palette.Hex("#FFB814"), 4f, Palette.Hex("#7A3100"));

            var prizes = GameCatalog.SpinWheelPrizes;
            int n = prizes.Length;
            float step = 360f / n;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = x - half, dy = y - half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r <= 112f && r >= 24f)
                    {
                        float deg = (Mathf.Atan2(dx, dy) * Mathf.Rad2Deg + 360f + step * 0.5f) % 360f;
                        int slice = Mathf.FloorToInt(deg / step) % n;
                        float edgeDist = Mathf.Min(deg % step, step - (deg % step)) * Mathf.Deg2Rad * r;
                        Color c = edgeDist < 1.8f ? Palette.GoldSoft : prizes[slice].SliceColor;
                        px[y * sz + x] = c;
                    }
                }
            }
            for (int i = 0; i < 16; i++)
            {
                float a = i * 22.5f * Mathf.Deg2Rad;
                DrawCircle(px, sz, sz, half + Mathf.Cos(a) * 117f, half + Mathf.Sin(a) * 117f, 3.2f, i % 2 == 0 ? Color.white : Palette.GoldBright);
            }
            DrawCircle(px, sz, sz, half, half, 24f, Palette.Hex("#FFE652"), 4f, Palette.Hex("#7A3100"));
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        // ==================== 1:1 HERO LOGO & 4 MODE ARTWORKS ====================

        public static Sprite GetHeroLogoSprite()
        {
            const string key = "hero_logo_v2";
            if (TryGet(key, out var s)) return s;
            // Exact match for SVG.heroLogo() (viewBox 240x185 scaled x2 -> 480x370)
            const int w = 480, h = 370;
            var px = BlankPixels(w, h);
            float Y(float svgY) => h - svgY * 2f;
            float X(float svgX) => svgX * 2f;

            // 1. Mini 3D board base at bottom
            DrawPolygon(px, w, h, new[] { new Vector2(X(22), Y(155)), new Vector2(X(46), Y(115)), new Vector2(X(194), Y(115)), new Vector2(X(218), Y(155)), new Vector2(X(206), Y(166)), new Vector2(X(34), Y(166)) }, Palette.Hex("#C46610"), 5f, Palette.Hex("#5E2900"));
            DrawPolygon(px, w, h, new[] { new Vector2(X(28), Y(151)), new Vector2(X(48), Y(118)), new Vector2(X(192), Y(118)), new Vector2(X(212), Y(151)), new Vector2(X(204), Y(158)), new Vector2(X(36), Y(158)) }, Palette.Hex("#F2F6FF"));
            DrawPolygon(px, w, h, new[] { new Vector2(X(34), Y(154)), new Vector2(X(52), Y(124)), new Vector2(X(108), Y(124)), new Vector2(X(102), Y(154)) }, Palette.Hex("#D91623"));
            DrawPolygon(px, w, h, new[] { new Vector2(X(132), Y(124)), new Vector2(X(188), Y(124)), new Vector2(X(206), Y(154)), new Vector2(X(138), Y(154)) }, Palette.Hex("#1785F5"));
            DrawPolygon(px, w, h, new[] { new Vector2(X(116), Y(144)), new Vector2(X(124), Y(144)), new Vector2(X(120), Y(136)) }, Palette.Hex("#D91623"));

            // 2. Top 3 Crown Orbs (with crisp white crowns inside!)
            DrawCircle(px, w, h, X(72), Y(40), 40f, Palette.Hex("#189BFF"), 6f, Palette.Hex("#084C9E"));
            DrawCrownShape(px, w, h, X(72), Y(40), 34f, Color.white);

            DrawCircle(px, w, h, X(102), Y(36), 36f, Palette.Hex("#14C42B"), 6f, Palette.Hex("#066B14"));
            DrawCrownShape(px, w, h, X(102), Y(36), 30f, Color.white);

            DrawCircle(px, w, h, X(174), Y(42), 40f, Palette.Hex("#FFC414"), 6f, Palette.Hex("#B36500"));
            DrawCrownShape(px, w, h, X(174), Y(42), 34f, Color.white);

            // 3. Tilted (-14 deg) Red 3D Die with 6 white pips
            float dcx = X(132), dcy = Y(38);
            DrawRotatedRoundBox(px, w, h, dcx, dcy, 44f, 40f, 18f, 14f, Palette.Hex("#FF3B49"), Palette.Hex("#C70E1B"), 6f, Palette.Hex("#7A0610"));
            float rad = 14f * Mathf.Deg2Rad;
            float ca = Mathf.Cos(rad), sa = Mathf.Sin(rad);
            Vector2[] dieOffsets = { new(-20, 14), new(0, 14), new(20, 14), new(-20, -14), new(0, -14), new(20, -14) };
            foreach (var o in dieOffsets)
            {
                float rx = o.x * ca - o.y * sa;
                float ry = o.x * sa + o.y * ca;
                DrawCircle(px, w, h, dcx + rx, dcy + ry, 6.8f, Color.white);
            }

            // 4. Four L-U-D-O White Circles with Thick Colored Rims
            Color[] ringCols = { Palette.Hex("#C98A00"), Palette.Hex("#B80C1C"), Palette.Hex("#0C62C9"), Palette.Hex("#088C1C") };
            float[] cxSvg = { 46f, 95f, 145f, 194f };
            for (int i = 0; i < 4; i++)
            {
                DrawCircle(px, w, h, X(cxSvg[i]), Y(74), 52f, Color.white, 10f, ringCols[i]);
            }

            // 5. Three Glossy Pawns on the tilted board (no flat VIBE box — Lobby renders chunky golden VIBE text!)
            DrawPawnMini(px, w, h, X(45), Y(144), Palette.Hex("#17C42D"), Palette.Hex("#3DF553"), Palette.Hex("#055C11"), 1.35f);
            DrawPawnMini(px, w, h, X(117), Y(160), Palette.Hex("#1A94FF"), Palette.Hex("#5CCBFF"), Palette.Hex("#06458C"), 1.50f);
            DrawPawnMini(px, w, h, X(194), Y(144), Palette.Hex("#E81726"), Palette.Hex("#FF5462"), Palette.Hex("#75060E"), 1.35f);

            // 6. White Sticker Dilation Halo around entire logo (matching SVG feMorphology dilate!)
            ApplyStickerOutline(px, w, h, 9, Color.white);

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        private static void DrawPawnMini(Color[] px, int w, int h, float cx, float cy, Color main, Color headCol, Color dark, float sc = 1f)
        {
            DrawPolygon(px, w, h, new[]
            {
                new Vector2(cx - 12f * sc, cy - 10f * sc),
                new Vector2(cx + 12f * sc, cy - 10f * sc),
                new Vector2(cx + 6f * sc, cy + 12f * sc),
                new Vector2(cx - 6f * sc, cy + 12f * sc)
            }, main, 2.8f * sc, dark);
            DrawCircle(px, w, h, cx, cy + 16f * sc, 10.5f * sc, headCol, 2.8f * sc, dark);
            DrawCircle(px, w, h, cx - 3.5f * sc, cy + 19f * sc, 3.2f * sc, new Color(1f, 1f, 1f, 0.7f));
        }

        public static Sprite GetModeArtSprite(string modeKey)
        {
            string key = "mode_art_v2_" + modeKey;
            if (TryGet(key, out var s)) return s;
            const int w = 260, h = 220;
            var px = BlankPixels(w, h);
            float X(float v) => v * 2f;
            float Y(float v) => h - v * 2f;

            if (modeKey == "ai")
            {
                // 4-color isometric Ludo board
                DrawPolygon(px, w, h, new[] { new Vector2(X(65), Y(64)), new Vector2(X(122), Y(84)), new Vector2(X(65), Y(104)), new Vector2(X(8), Y(84)) }, Palette.Hex("#B5560E"), 4.5f, Palette.Hex("#522200"));
                DrawPolygon(px, w, h, new[] { new Vector2(X(65), Y(60)), new Vector2(X(118), Y(79)), new Vector2(X(65), Y(98)), new Vector2(X(12), Y(79)) }, Color.white);
                DrawPolygon(px, w, h, new[] { new Vector2(X(65), Y(62)), new Vector2(X(90), Y(71)), new Vector2(X(65), Y(80)), new Vector2(X(40), Y(71)) }, Palette.Hex("#0CB823"));
                DrawPolygon(px, w, h, new[] { new Vector2(X(92), Y(72)), new Vector2(X(114), Y(79)), new Vector2(X(90), Y(88)), new Vector2(X(68), Y(80)) }, Palette.Hex("#FFB400"));
                DrawPolygon(px, w, h, new[] { new Vector2(X(16), Y(79)), new Vector2(X(40), Y(71)), new Vector2(X(62), Y(80)), new Vector2(X(38), Y(88)) }, Palette.Hex("#E81726"));
                DrawPolygon(px, w, h, new[] { new Vector2(X(65), Y(81)), new Vector2(X(88), Y(89)), new Vector2(X(65), Y(96)), new Vector2(X(42), Y(89)) }, Palette.Hex("#1189F5"));

                // Cute glossy white AI robot with arms, ears, smiling cyan visor
                DrawEllipse(px, w, h, X(65), Y(79), 44, 14, new Color(0, 0, 0, 0.22f));
                DrawEllipse(px, w, h, X(39), Y(63), 12, 24, Palette.Hex("#E6EEF9"), -18f, 4f, Palette.Hex("#182C4D"));
                DrawEllipse(px, w, h, X(91), Y(63), 12, 24, Palette.Hex("#E6EEF9"), 18f, 4f, Palette.Hex("#182C4D"));
                DrawRoundBox(px, w, h, X(65), Y(65), 40, 30, 22, Color.white, Palette.Hex("#DCE6F5"), 4.5f, Palette.Hex("#182C4D"));
                DrawCircle(px, w, h, X(37), Y(34), 8.5f, Palette.Hex("#D3E0F2"), 4f, Palette.Hex("#182C4D"));
                DrawCircle(px, w, h, X(93), Y(34), 8.5f, Palette.Hex("#D3E0F2"), 4f, Palette.Hex("#182C4D"));
                DrawRoundBox(px, w, h, X(65), Y(34), 50, 36, 30, Color.white, Palette.Hex("#E6EFFA"), 5f, Palette.Hex("#182C4D"));
                DrawRoundBox(px, w, h, X(65), Y(34), 38, 24, 18, Palette.Hex("#0A1B33"), Palette.Hex("#122B4E"));
                DrawEllipse(px, w, h, X(56), Y(33), 9f, 6.5f, Palette.Hex("#48E5FF"));
                DrawEllipse(px, w, h, X(74), Y(33), 9f, 6.5f, Palette.Hex("#48E5FF"));
                DrawArc(px, w, h, X(65), Y(36), 11f, 215f, 325f, 4.2f, Palette.Hex("#48E5FF"));

                DrawPawnMini(px, w, h, X(26), Y(74), Palette.Hex("#17C42D"), Palette.Hex("#52FF63"), Palette.Hex("#055C11"), 1.0f);
                DrawPawnMini(px, w, h, X(103), Y(74), Palette.Hex("#FFB400"), Palette.Hex("#FFE652"), Palette.Hex("#7A4400"), 1.0f);
            }
            else if (modeKey == "local")
            {
                DrawPolygon(px, w, h, new[] { new Vector2(X(65), Y(64)), new Vector2(X(122), Y(84)), new Vector2(X(65), Y(104)), new Vector2(X(8), Y(84)) }, Palette.Hex("#0B5E14"), 4.5f, Palette.Hex("#05380B"));
                DrawPolygon(px, w, h, new[] { new Vector2(X(65), Y(60)), new Vector2(X(118), Y(79)), new Vector2(X(65), Y(98)), new Vector2(X(12), Y(79)) }, Color.white);
                DrawPolygon(px, w, h, new[] { new Vector2(X(65), Y(62)), new Vector2(X(90), Y(71)), new Vector2(X(65), Y(80)), new Vector2(X(40), Y(71)) }, Palette.Hex("#FFB400"));
                DrawPolygon(px, w, h, new[] { new Vector2(X(92), Y(72)), new Vector2(X(114), Y(79)), new Vector2(X(90), Y(88)), new Vector2(X(68), Y(80)) }, Palette.Hex("#0CB823"));
                DrawPolygon(px, w, h, new[] { new Vector2(X(16), Y(79)), new Vector2(X(40), Y(71)), new Vector2(X(62), Y(80)), new Vector2(X(38), Y(88)) }, Palette.Hex("#1189F5"));
                DrawPolygon(px, w, h, new[] { new Vector2(X(65), Y(81)), new Vector2(X(88), Y(89)), new Vector2(X(65), Y(96)), new Vector2(X(42), Y(89)) }, Palette.Hex("#E81726"));

                // Crisp Wi-Fi Off icon (matching SVG.modeLocal)
                DrawArc(px, w, h, X(65), Y(35), 40f, 45f, 135f, 6.2f, Color.white);
                DrawArc(px, w, h, X(65), Y(35), 24f, 45f, 135f, 6.2f, Color.white);
                DrawCircle(px, w, h, X(65), Y(35), 5.2f, Color.white);
                DrawThickLine(px, w, h, new Vector2(X(50), Y(14)), new Vector2(X(80), Y(38)), 5.0f, Palette.Hex("#182C4D"));
                DrawThickLine(px, w, h, new Vector2(X(50), Y(14)), new Vector2(X(80), Y(38)), 2.6f, Color.white);

                // Boy Avatar Left
                DrawRoundBox(px, w, h, X(35), Y(77), 34, 22, 18, Palette.Hex("#188CFF"), Palette.Hex("#0C5CC4"), 4.2f, Palette.Hex("#0B2E5E"));
                DrawCircle(px, w, h, X(35), Y(56), 29f, Palette.Hex("#FFCA9E"), 4.2f, Palette.Hex("#5E2F12"));
                DrawEllipse(px, w, h, X(35), Y(40), 28f, 14f, Palette.Hex("#212738"));
                DrawCircle(px, w, h, X(28), Y(56), 3.6f, Palette.Hex("#1F1A17"));
                DrawCircle(px, w, h, X(42), Y(56), 3.6f, Palette.Hex("#1F1A17"));

                // Girl Avatar Right (with darker long hair backing)
                DrawCircle(px, w, h, X(95), Y(58), 35f, Palette.Hex("#1F2433"));
                DrawRoundBox(px, w, h, X(95), Y(77), 34, 22, 18, Palette.Hex("#17C42D"), Palette.Hex("#08851A"), 4.2f, Palette.Hex("#074F10"));
                DrawCircle(px, w, h, X(95), Y(56), 28f, Palette.Hex("#FFCA9E"), 4.2f, Palette.Hex("#5E2F12"));
                DrawEllipse(px, w, h, X(95), Y(41), 27f, 13f, Palette.Hex("#1F2433"));
                DrawCircle(px, w, h, X(88), Y(56), 3.6f, Palette.Hex("#1F1A17"));
                DrawCircle(px, w, h, X(102), Y(56), 3.6f, Palette.Hex("#1F1A17"));
            }
            else if (modeKey == "snake")
            {
                // Pink isometric board
                DrawPolygon(px, w, h, new[] { new Vector2(X(65), Y(64)), new Vector2(X(118), Y(82)), new Vector2(X(65), Y(102)), new Vector2(X(12), Y(82)) }, Palette.Hex("#E87A7A"), 4.5f, Palette.Hex("#7A1C1C"));
                DrawPolygon(px, w, h, new[] { new Vector2(X(65), Y(60)), new Vector2(X(114), Y(78)), new Vector2(X(65), Y(96)), new Vector2(X(16), Y(78)) }, Palette.Hex("#FFD9D9"));

                // Tilted Wooden Ladder
                Vector2 lA1 = new Vector2(X(82), Y(78)), lB1 = new Vector2(X(98), Y(16));
                Vector2 lA2 = new Vector2(X(102), Y(82)), lB2 = new Vector2(X(118), Y(20));
                for (int r = 1; r <= 4; r++)
                {
                    float t = r / 5f;
                    DrawThickLine(px, w, h, Vector2.Lerp(lA1, lB1, t), Vector2.Lerp(lA2, lB2, t), 5.2f, Palette.Hex("#5C2D05"));
                    DrawThickLine(px, w, h, Vector2.Lerp(lA1, lB1, t), Vector2.Lerp(lA2, lB2, t), 3.0f, Palette.Hex("#F2A94B"));
                }
                DrawThickLine(px, w, h, lA1, lB1, 6.2f, Palette.Hex("#5C2D05"));
                DrawThickLine(px, w, h, lA1, lB1, 3.6f, Palette.Hex("#D9822B"));
                DrawThickLine(px, w, h, lA2, lB2, 6.2f, Palette.Hex("#5C2D05"));
                DrawThickLine(px, w, h, lA2, lB2, 3.6f, Palette.Hex("#D9822B"));

                // Smooth Cartoon Green Snake
                Vector2[] sPts = { new(X(36), Y(82)), new(X(26), Y(66)), new(X(46), Y(56)), new(X(62), Y(48)), new(X(50), Y(35)), new(X(52), Y(24)) };
                for (int i = 0; i < sPts.Length - 1; i++)
                    DrawThickLine(px, w, h, sPts[i], sPts[i + 1], 14.5f, Palette.Hex("#186E0E"));
                for (int i = 0; i < sPts.Length - 1; i++)
                    DrawThickLine(px, w, h, sPts[i], sPts[i + 1], 10.2f, Palette.Hex("#5CE826"));
                DrawCircle(px, w, h, X(52), Y(24), 23f, Palette.Hex("#5CE826"), 4.2f, Palette.Hex("#186E0E"));
                DrawCircle(px, w, h, X(48), Y(20), 7.5f, Color.white); DrawCircle(px, w, h, X(49), Y(20), 3.8f, Color.black);
                DrawCircle(px, w, h, X(57), Y(20), 7.5f, Color.white); DrawCircle(px, w, h, X(58), Y(20), 3.8f, Color.black);
                DrawArc(px, w, h, X(52.5f), Y(25), 9f, 210f, 330f, 3.5f, Palette.Hex("#14540A"));

                // Mini White 5-Pip Die in foreground
                DrawRoundBox(px, w, h, X(71), Y(75), 22, 22, 9, Color.white, Palette.Hex("#E2E8F0"), 4f, Palette.Hex("#334155"));
                Color dp = Palette.Hex("#1E293B");
                DrawCircle(px, w, h, X(66), Y(70), 3.8f, dp); DrawCircle(px, w, h, X(76), Y(70), 3.8f, dp);
                DrawCircle(px, w, h, X(71), Y(75), 3.8f, dp);
                DrawCircle(px, w, h, X(66), Y(80), 3.8f, dp); DrawCircle(px, w, h, X(76), Y(80), 3.8f, dp);
            }
            else
            {
                // Online Globe + 3 Player Silhouettes + 5-Pip Die
                DrawCircle(px, w, h, X(65), Y(52), 56f, Palette.Hex("#CBD5E1"), 5f, Palette.Hex("#475569"));
                DrawEllipse(px, w, h, X(65), Y(52), 28f, 56f, Color.clear, 0f, 3.5f, Palette.Hex("#64748B"));
                DrawThickLine(px, w, h, new Vector2(X(37), Y(52)), new Vector2(X(93), Y(52)), 2f, Palette.Hex("#64748B"));

                void DrawSil(float sx, float sy, float rHead)
                {
                    DrawEllipse(px, w, h, X(sx), Y(sy + 26), rHead * 1.45f, rHead * 0.9f, Palette.Hex("#475569"), 0f, 4f, Palette.Hex("#F8FAFC"));
                    DrawCircle(px, w, h, X(sx), Y(sy), rHead, Palette.Hex("#475569"), 4f, Palette.Hex("#F8FAFC"));
                }
                DrawSil(32, 48, 22f);
                DrawSil(98, 48, 22f);
                DrawSil(65, 36, 25f);

                DrawRoundBox(px, w, h, X(65), Y(66), 24, 24, 10, Palette.Hex("#F8FAFC"), Palette.Hex("#DCE4EE"), 4.2f, Palette.Hex("#334155"));
                Color dp = Palette.Hex("#334155");
                DrawCircle(px, w, h, X(60), Y(61), 4.0f, dp); DrawCircle(px, w, h, X(70), Y(61), 4.0f, dp);
                DrawCircle(px, w, h, X(65), Y(66), 4.0f, dp);
                DrawCircle(px, w, h, X(60), Y(71), 4.0f, dp); DrawCircle(px, w, h, X(70), Y(71), 4.0f, dp);
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        // ==================== ALL 18 TOKEN SKINS x 4 COLORS ====================

        public static Sprite GetTokenSprite(string skinId, PlayerColor color)
        {
            string key = $"tok_v2_{skinId}_{color}";
            if (TryGet(key, out var s)) return s;
            const int sz = 96;
            var px = BlankPixels(sz, sz);

            Color main = Palette.PlayerMain(color);
            Color light = Palette.PlayerLight(color);
            Color dark = Palette.PlayerDark(color);

            switch (skinId)
            {
                case "pawn":
                    DrawPolygon(px, sz, sz, new[] { new Vector2(20, 12), new Vector2(76, 12), new Vector2(58, 56), new Vector2(38, 56) }, main, 3.8f, dark);
                    DrawEllipse(px, sz, sz, 48, 13, 28, 7, main);
                    DrawCircle(px, sz, sz, 48, 66, 22, main, 3.8f, dark);
                    DrawEllipse(px, sz, sz, 41, 73, 8, 5, light, -25f);
                    DrawThickLine(px, sz, sz, new Vector2(31, 22), new Vector2(39, 46), 2.5f, new Color(light.r, light.g, light.b, 0.7f));
                    break;

                case "heart":
                    DrawCircle(px, sz, sz, 34, 62, 20, main, 3.8f, dark);
                    DrawCircle(px, sz, sz, 62, 62, 20, main, 3.8f, dark);
                    DrawPolygon(px, sz, sz, new[] { new Vector2(16, 56), new Vector2(80, 56), new Vector2(48, 14) }, main, 3.8f, dark);
                    DrawCircle(px, sz, sz, 34, 62, 18, main);
                    DrawCircle(px, sz, sz, 62, 62, 18, main);
                    DrawEllipse(px, sz, sz, 30, 68, 8, 4.5f, light, -30f);
                    break;

                case "crown":
                    DrawCircle(px, sz, sz, 48, 48, 40, main, 4.2f, dark);
                    DrawCircle(px, sz, sz, 48, 48, 29, Color.white);
                    DrawCrownShape(px, sz, sz, 48, 49, 36, main);
                    break;

                case "cat":
                    DrawPolygon(px, sz, sz, new[] { new Vector2(18, 58), new Vector2(16, 86), new Vector2(40, 72) }, main, 3.5f, dark);
                    DrawPolygon(px, sz, sz, new[] { new Vector2(78, 58), new Vector2(80, 86), new Vector2(56, 72) }, main, 3.5f, dark);
                    DrawEllipse(px, sz, sz, 48, 44, 34, 30, main, 0f, 3.5f, dark);
                    DrawCircle(px, sz, sz, 35, 50, 7.5f, Color.white); DrawCircle(px, sz, sz, 36, 50, 3.8f, Color.black);
                    DrawCircle(px, sz, sz, 61, 50, 7.5f, Color.white); DrawCircle(px, sz, sz, 60, 50, 3.8f, Color.black);
                    DrawPolygon(px, sz, sz, new[] { new Vector2(43, 41), new Vector2(53, 41), new Vector2(48, 35) }, Palette.GoldBright);
                    DrawArc(px, sz, sz, 48, 36, 9, 210, 330, 3f, Color.white);
                    break;

                case "doll":
                    DrawEllipse(px, sz, sz, 48, 34, 28, 26, main, 0f, 3.5f, dark);
                    DrawCircle(px, sz, sz, 48, 66, 20, main, 3.5f, dark);
                    DrawCircle(px, sz, sz, 48, 65, 14, Palette.Hex("#FFD3B0"), 2f, dark);
                    DrawCircle(px, sz, sz, 43, 67, 2.5f, Color.black);
                    DrawCircle(px, sz, sz, 53, 67, 2.5f, Color.black);
                    DrawArc(px, sz, sz, 48, 63, 5, 210, 330, 2.4f, Palette.Hex("#C43B3B"));
                    DrawArc(px, sz, sz, 48, 48, 22, 220, 320, 4.5f, Palette.GoldBright);
                    break;

                case "bear":
                    DrawCircle(px, sz, sz, 26, 76, 11, main, 3.2f, dark);
                    DrawCircle(px, sz, sz, 70, 76, 11, main, 3.2f, dark);
                    DrawEllipse(px, sz, sz, 48, 30, 26, 22, main, 0f, 3.2f, dark);
                    DrawCircle(px, sz, sz, 48, 62, 23, main, 3.2f, dark);
                    DrawEllipse(px, sz, sz, 48, 56, 10, 7.5f, light);
                    DrawCircle(px, sz, sz, 39, 66, 3f, Color.black);
                    DrawCircle(px, sz, sz, 57, 66, 3f, Color.black);
                    DrawCircle(px, sz, sz, 48, 59, 3.5f, Palette.BoardBorder);
                    DrawRoundBox(px, sz, sz, 48, 42, 13, 4, 2, Palette.GoldBright, Palette.GoldYellow);
                    break;

                case "balloon":
                    DrawCircle(px, sz, sz, 48, 58, 31, main, 3.8f, dark);
                    DrawPolygon(px, sz, sz, new[] { new Vector2(25, 44), new Vector2(71, 44), new Vector2(58, 24), new Vector2(38, 24) }, main);
                    DrawEllipse(px, sz, sz, 48, 58, 12, 28, light);
                    DrawRoundBox(px, sz, sz, 48, 14, 10, 6, 2, Palette.Hex("#D9822B"), Palette.Hex("#7A3900"), 2.5f, Palette.Hex("#4F1E00"));
                    break;

                case "soccer":
                    DrawCircle(px, sz, sz, 48, 48, 40, main, 3.8f, dark);
                    DrawCircle(px, sz, sz, 48, 48, 30, Color.white);
                    var pent = new Vector2[5];
                    for (int i = 0; i < 5; i++)
                    {
                        float a = (90f + i * 72f) * Mathf.Deg2Rad;
                        pent[i] = new Vector2(48 + Mathf.Cos(a) * 14f, 48 + Mathf.Sin(a) * 14f);
                    }
                    DrawPolygon(px, sz, sz, pent, main);
                    DrawPolygon(px, sz, sz, new[] { new Vector2(48, 78), new Vector2(56, 70), new Vector2(40, 70) }, main);
                    DrawPolygon(px, sz, sz, new[] { new Vector2(76, 56), new Vector2(68, 46), new Vector2(70, 62) }, main);
                    DrawPolygon(px, sz, sz, new[] { new Vector2(20, 56), new Vector2(28, 46), new Vector2(26, 62) }, main);
                    break;

                case "lollipop":
                    DrawCircle(px, sz, sz, 48, 48, 40, main, 3.8f, dark);
                    for (int y = 0; y < sz; y++)
                    {
                        for (int x = 0; x < sz; x++)
                        {
                            float dx = x - 48, dy = y - 48;
                            float r = Mathf.Sqrt(dx * dx + dy * dy);
                            if (r < 36f)
                            {
                                float ang = Mathf.Atan2(dy, dx) + r * 0.08f;
                                if (Mathf.Sin(ang * 3f) > 0f)
                                    BlendPixel(px, sz, sz, x, y, new Color(light.r, light.g, light.b, 0.85f));
                            }
                        }
                    }
                    DrawCircle(px, sz, sz, 48, 48, 7, Color.white);
                    break;

                case "lantern":
                    DrawRing(px, sz, sz, 48, 86, 6f, 3.2f, Palette.GoldBright);
                    DrawPolygon(px, sz, sz, new[] { new Vector2(48, 80), new Vector2(76, 50), new Vector2(48, 14), new Vector2(20, 50) }, main, 4f, Palette.GoldBright);
                    DrawPolygon(px, sz, sz, new[] { new Vector2(48, 70), new Vector2(62, 50), new Vector2(48, 24), new Vector2(34, 50) }, light);
                    DrawRoundBox(px, sz, sz, 48, 14, 15, 5, 2, Palette.GoldBright, Palette.GoldYellow);
                    break;

                case "diya":
                    DrawEllipse(px, sz, sz, 48, 70, 11, 19, Palette.GoldBright, 0f, 2f, Palette.Hex("#FF8800"));
                    DrawEllipse(px, sz, sz, 48, 66, 5, 10, Palette.GoldSoft);
                    DrawPolygon(px, sz, sz, new[] { new Vector2(14, 46), new Vector2(82, 46), new Vector2(68, 18), new Vector2(28, 18) }, main, 3.8f, dark);
                    DrawArc(px, sz, sz, 48, 52, 24, 215, 325, 3.8f, Palette.GoldBright);
                    break;

                case "flag_in":
                case "flag_ae":
                case "flag_pk":
                case "flag_sa":
                case "flag_bd":
                case "flag_qa":
                    DrawFlagCoin(px, sz, skinId, main, dark);
                    break;

                default: // "pin" — signature glossy teardrop map-pin token
                    DrawPolygon(px, sz, sz, new[] { new Vector2(18, 56), new Vector2(78, 56), new Vector2(48, 8) }, Palette.Hex("#F2F6FA"), 3.8f, Palette.Hex("#223047"));
                    DrawCircle(px, sz, sz, 48, 58, 32, Palette.Hex("#F2F6FA"), 3.8f, Palette.Hex("#223047"));
                    DrawCircle(px, sz, sz, 48, 58, 23, main, 2.8f, dark);
                    DrawEllipse(px, sz, sz, 40, 66, 8.5f, 5f, light, -25f);
                    break;
            }

            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        private static void DrawFlagCoin(Color[] px, int sz, string flagId, Color ringMain, Color ringDark)
        {
            DrawCircle(px, sz, sz, 48, 48, 41, ringMain, 3.8f, ringDark);
            float r2 = 27f * 27f;
            for (int y = 18; y <= 78; y++)
            {
                for (int x = 18; x <= 78; x++)
                {
                    float dx = x - 48, dy = y - 48;
                    if (dx * dx + dy * dy > r2) continue;
                    Color c = Color.white;
                    if (flagId == "flag_in")
                        c = y > 57 ? Palette.Hex("#FF9933") : (y < 39 ? Palette.Hex("#138808") : Color.white);
                    else if (flagId == "flag_ae")
                        c = x < 36 ? Palette.Hex("#FF0000") : (y > 57 ? Palette.Hex("#00732F") : (y < 39 ? Color.black : Color.white));
                    else if (flagId == "flag_pk")
                        c = x < 36 ? Color.white : Palette.Hex("#01411C");
                    else if (flagId == "flag_sa")
                        c = Palette.Hex("#006C35");
                    else if (flagId == "flag_bd")
                        c = (dx * dx + dy * dy < 121f) ? Palette.Hex("#F42A41") : Palette.Hex("#006A4E");
                    else
                        c = x < 38 ? Color.white : Palette.Hex("#8A1538");
                    px[y * sz + x] = c;
                }
            }
            if (flagId == "flag_in") DrawRing(px, sz, sz, 48, 48, 6.2f, 2.2f, Palette.Hex("#000080"));
            if (flagId == "flag_pk") { DrawCircle(px, sz, sz, 53, 48, 10, Color.white); DrawCircle(px, sz, sz, 57, 50, 8.5f, Palette.Hex("#01411C")); }
            if (flagId == "flag_sa")
            {
                DrawThickLine(px, sz, sz, new Vector2(32, 38), new Vector2(64, 38), 2.5f, Color.white);
                DrawThickLine(px, sz, sz, new Vector2(34, 52), new Vector2(62, 52), 2.2f, Color.white);
            }
            DrawRing(px, sz, sz, 48, 48, 27f, 2f, new Color(1f, 1f, 1f, 0.5f));
        }

        // ==================== ALL 5 DICE SKINS x FACES 1..6 ====================

        public static Sprite GetDiceSprite(string skinId, int value)
        {
            value = Mathf.Clamp(value, 1, 6);
            string key = $"dice_v2_{skinId}_{value}";
            if (TryGet(key, out var s)) return s;
            const int sz = 96;
            var px = BlankPixels(sz, sz);

            Color top, bot, stroke, pip;
            bool starPip = false, ornate = false;
            switch (skinId)
            {
                case "star":
                    top = Palette.Hex("#FFF252"); bot = Palette.Hex("#FFB800"); stroke = Palette.Hex("#C27400"); pip = Palette.Hex("#D91424"); starPip = true; break;
                case "ruby":
                    top = Palette.Hex("#FF384C"); bot = Palette.Hex("#B80818"); stroke = Palette.Hex("#FF949E"); pip = Palette.Hex("#FFE44D"); break;
                case "citrus":
                    top = Palette.Hex("#FFB824"); bot = Palette.Hex("#E86800"); stroke = Palette.Hex("#FFE67A"); pip = Palette.Hex("#38E81E"); break;
                case "diwali":
                    top = Palette.Hex("#9C2BFF"); bot = Palette.Hex("#560EB8"); stroke = Palette.Hex("#FFD84D"); pip = Palette.Hex("#FFE852"); ornate = true; break;
                default:
                    top = Color.white; bot = Palette.Hex("#DCE4F2"); stroke = Palette.Hex("#94A3B8"); pip = Palette.Hex("#1B2433"); break;
            }

            DrawRoundBox(px, sz, sz, 48, 48, 42, 42, 18, top, bot, 4.2f, stroke);

            if (ornate)
                DrawRing(px, sz, sz, 48, 48, 32f, 2.8f, Palette.GoldBright);

            Vector2[] pips = value switch
            {
                1 => new[] { new Vector2(48, 48) },
                2 => new[] { new Vector2(28, 68), new Vector2(68, 28) },
                3 => new[] { new Vector2(28, 68), new Vector2(48, 48), new Vector2(68, 28) },
                4 => new[] { new Vector2(28, 68), new Vector2(68, 68), new Vector2(28, 28), new Vector2(68, 28) },
                5 => new[] { new Vector2(28, 68), new Vector2(68, 68), new Vector2(48, 48), new Vector2(28, 28), new Vector2(68, 28) },
                _ => new[] { new Vector2(28, 70), new Vector2(68, 70), new Vector2(28, 48), new Vector2(68, 48), new Vector2(28, 26), new Vector2(68, 26) }
            };

            foreach (var p in pips)
            {
                if (starPip)
                {
                    var st = new Vector2[10];
                    for (int i = 0; i < 10; i++)
                    {
                        float r = (i % 2 == 0) ? 9.8f : 4.3f;
                        float a = (90f + i * 36f) * Mathf.Deg2Rad;
                        st[i] = new Vector2(p.x + Mathf.Cos(a) * r, p.y + Mathf.Sin(a) * r);
                    }
                    DrawPolygon(px, sz, sz, st, pip);
                }
                else
                {
                    DrawCircle(px, sz, sz, p.x, p.y, 8.2f, pip);
                }
            }

            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        // ==================== 4 BAROQUE-FRAMED CHARACTER AVATARS ====================

        public static Sprite GetAvatarSprite(int idx, bool framed = true)
        {
            idx = ((idx % 4) + 4) % 4;
            string key = $"avatar_v2_{idx}_{framed}";
            if (TryGet(key, out var s)) return s;
            const int sz = 128;
            var px = BlankPixels(sz, sz);

            Color[] bgs    = { Palette.Hex("#5C1B2E"), Palette.Hex("#1A3466"), Palette.Hex("#3B285E"), Palette.Hex("#164538") };
            Color[] shirts = { Palette.Hex("#D91E41"), Palette.Hex("#1E293B"), Palette.Hex("#FFB829"), Palette.Hex("#0F766E") };
            Color[] skins  = { Palette.Hex("#F5C4A0"), Palette.Hex("#EAB58E"), Palette.Hex("#F2BF99"), Palette.Hex("#E5AE86") };
            Color[] hairs  = { Palette.Hex("#1B141A"), Palette.Hex("#1A1614"), Palette.Hex("#2B1A12"), Palette.Hex("#241B15") };

            if (framed)
                DrawCircle(px, sz, sz, 64, 64, 52, Palette.Hex("#FFA614"), 3.5f, Palette.Hex("#6E2E00"));

            float innerR = framed ? 44f : 56f;
            DrawCircle(px, sz, sz, 64, 64, innerR, bgs[idx]);
            DrawEllipse(px, sz, sz, 64, 24, 34, 24, shirts[idx]);
            DrawCircle(px, sz, sz, 64, 70, 25, hairs[idx]);
            DrawCircle(px, sz, sz, 64, 66, 21, skins[idx]);
            DrawEllipse(px, sz, sz, 64, 83, 21, 9, hairs[idx]);

            if (idx == 3)
            {
                DrawRoundBox(px, sz, sz, 54, 67, 8, 5, 3, Palette.BoardBorder, Palette.BoardBorder);
                DrawRoundBox(px, sz, sz, 74, 67, 8, 5, 3, Palette.BoardBorder, Palette.BoardBorder);
                DrawThickLine(px, sz, sz, new Vector2(62, 68), new Vector2(66, 68), 2f, Palette.BoardBorder);
            }
            else
            {
                DrawCircle(px, sz, sz, 55, 67, 3.2f, Palette.BoardBorder);
                DrawCircle(px, sz, sz, 73, 67, 3.2f, Palette.BoardBorder);
            }
            DrawArc(px, sz, sz, 64, 58, 9f, 215f, 325f, 3.2f, Palette.Hex("#8C3B2B"));

            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float d = Mathf.Sqrt((x - 64) * (x - 64) + (y - 64) * (y - 64));
                    if (!framed && d > innerR) px[y * sz + x].a = 0f;
                    if (framed && d > 44f && d < 52f)
                        px[y * sz + x] = Color.Lerp(Palette.Hex("#B85600"), Palette.Hex("#FFF282"), y / (float)sz);
                }
            }

            if (framed)
            {
                DrawPolygon(px, sz, sz, new[] { new Vector2(64, 122), new Vector2(74, 110), new Vector2(64, 102), new Vector2(54, 110) }, Palette.GoldBright, 2f, Palette.GoldDeep);
                DrawPolygon(px, sz, sz, new[] { new Vector2(64, 6),   new Vector2(74, 18),  new Vector2(64, 26),  new Vector2(54, 18)  }, Palette.NeonBlue, 2f, Palette.BlueDark);
                DrawPolygon(px, sz, sz, new[] { new Vector2(6, 64),   new Vector2(18, 74),  new Vector2(26, 64),  new Vector2(18, 54)  }, Palette.HighlightRed, 2f, Palette.RedDark);
                DrawPolygon(px, sz, sz, new[] { new Vector2(122, 64), new Vector2(110, 74), new Vector2(102, 64), new Vector2(110, 54) }, Palette.NeonBlue, 2f, Palette.BlueDark);
            }

            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        // ==================== 5 CARTOON EMOJI REACTION SPRITES (ludo.html) ====================

        /// <summary>0: Heart Eyes, 1: Joy Laughing, 2: Cool Shades, 3: Robot, 4: Angry Red</summary>
        public static Sprite GetEmojiSprite(int idx)
        {
            idx = ((idx % 5) + 5) % 5;
            string key = $"emoji_{idx}";
            if (TryGet(key, out var s)) return s;
            const int sz = 96;
            var px = BlankPixels(sz, sz);

            if (idx == 3) // Cute Robot emoji
            {
                DrawThickLine(px, sz, sz, new Vector2(48, 78), new Vector2(48, 90), 3.2f, Palette.Hex("#64748B"));
                DrawCircle(px, sz, sz, 48, 90, 5f, Palette.Hex("#FF4B64"));
                DrawRoundBox(px, sz, sz, 48, 46, 36, 30, 14, Palette.Hex("#CBD5E1"), Palette.Hex("#94A3B8"), 3.5f, Palette.Hex("#334155"));
                DrawRoundBox(px, sz, sz, 48, 52, 26, 13, 6, Palette.Hex("#0F172A"), Palette.Hex("#1E293B"));
                DrawCircle(px, sz, sz, 36, 52, 6.2f, Palette.Hex("#48E5FF"));
                DrawCircle(px, sz, sz, 60, 52, 6.2f, Palette.Hex("#48E5FF"));
                DrawRoundBox(px, sz, sz, 48, 28, 18, 5.5f, 3, Color.white, Palette.Hex("#CBD5E1"), 2f, Palette.Hex("#334155"));
            }
            else
            {
                Color faceTop = idx == 4 ? Palette.Hex("#FF6642") : Palette.Hex("#FFF05A");
                Color faceBot = idx == 4 ? Palette.Hex("#D91826") : Palette.Hex("#FFB014");
                Color faceStroke = idx == 4 ? Palette.Hex("#7A0610") : Palette.Hex("#B86200");
                DrawCircle(px, sz, sz, 48, 48, 39, faceBot, 3.8f, faceStroke);
                DrawEllipse(px, sz, sz, 48, 60, 30, 22, faceTop);

                if (idx == 0) // Heart eyes 😍
                {
                    void MiniHeart(float hx, float hy)
                    {
                        DrawCircle(px, sz, sz, hx - 5, hy + 3, 6.5f, Palette.Hex("#E81726"));
                        DrawCircle(px, sz, sz, hx + 5, hy + 3, 6.5f, Palette.Hex("#E81726"));
                        DrawPolygon(px, sz, sz, new[] { new Vector2(hx - 11, hy + 1), new Vector2(hx + 11, hy + 1), new Vector2(hx, hy - 11) }, Palette.Hex("#E81726"));
                    }
                    MiniHeart(33, 56);
                    MiniHeart(63, 56);
                    DrawArc(px, sz, sz, 48, 41, 16f, 200f, 340f, 5.5f, Palette.Hex("#5C2200"));
                }
                else if (idx == 1) // Crying laughing 😂
                {
                    DrawThickLine(px, sz, sz, new Vector2(26, 54), new Vector2(36, 62), 3.6f, Palette.Hex("#5C2200"));
                    DrawThickLine(px, sz, sz, new Vector2(36, 62), new Vector2(40, 52), 3.6f, Palette.Hex("#5C2200"));
                    DrawThickLine(px, sz, sz, new Vector2(70, 54), new Vector2(60, 62), 3.6f, Palette.Hex("#5C2200"));
                    DrawThickLine(px, sz, sz, new Vector2(60, 62), new Vector2(56, 52), 3.6f, Palette.Hex("#5C2200"));
                    // Tears
                    DrawEllipse(px, sz, sz, 18, 44, 7, 11, Palette.Hex("#38BDF8"), 28f);
                    DrawEllipse(px, sz, sz, 78, 44, 7, 11, Palette.Hex("#38BDF8"), -28f);
                    // Open laughing mouth
                    DrawEllipse(px, sz, sz, 48, 30, 19, 12, Palette.Hex("#5C2200"));
                    DrawRoundBox(px, sz, sz, 48, 37, 15, 4, 2, Color.white, Color.white);
                }
                else if (idx == 2) // Cool sunglasses 😎
                {
                    DrawRoundBox(px, sz, sz, 33, 55, 14, 10, 5, Palette.Hex("#1E293B"), Palette.Hex("#0B1120"), 2f, Color.black);
                    DrawRoundBox(px, sz, sz, 63, 55, 14, 10, 5, Palette.Hex("#1E293B"), Palette.Hex("#0B1120"), 2f, Color.black);
                    DrawThickLine(px, sz, sz, new Vector2(45, 58), new Vector2(51, 58), 3f, Color.black);
                    DrawThickLine(px, sz, sz, new Vector2(24, 59), new Vector2(32, 51), 2f, new Color(1, 1, 1, 0.45f));
                    DrawThickLine(px, sz, sz, new Vector2(54, 59), new Vector2(62, 51), 2f, new Color(1, 1, 1, 0.45f));
                    DrawArc(px, sz, sz, 48, 40, 15f, 210f, 330f, 5f, Palette.Hex("#5C2200"));
                }
                else // Angry 😡
                {
                    DrawCircle(px, sz, sz, 34, 52, 5.2f, Palette.Hex("#240505"));
                    DrawCircle(px, sz, sz, 62, 52, 5.2f, Palette.Hex("#240505"));
                    DrawThickLine(px, sz, sz, new Vector2(24, 65), new Vector2(42, 57), 4.2f, Palette.Hex("#240505"));
                    DrawThickLine(px, sz, sz, new Vector2(72, 65), new Vector2(54, 57), 4.2f, Palette.Hex("#240505"));
                    DrawArc(px, sz, sz, 48, 22, 14f, 35f, 145f, 5f, Palette.Hex("#240505"));
                }
            }

            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        // ==================== SNAKE & LADDER BOARD OVERLAY (512x512) ====================

        public static Sprite GetSnakeBoardOverlaySprite()
        {
            const string key = "snake_ladder_overlay";
            if (TryGet(key, out var s)) return s;
            const int sz = 512;
            var px = BlankPixels(sz, sz);

            Vector2 CellPx(int tile)
            {
                Vector2 n = SnakeLadderEngine.TileToNormalizedCenter(tile);
                return new Vector2(n.x * sz, n.y * sz);
            }

            foreach (var kv in SnakeLadderEngine.Ladders)
            {
                Vector2 a = CellPx(kv.Key);
                Vector2 b = CellPx(kv.Value);
                Vector2 dir = b - a;
                float len = dir.magnitude;
                Vector2 perp = new Vector2(-dir.y, dir.x).normalized * 9f;

                int rungs = Mathf.Max(3, Mathf.FloorToInt(len / 26f));
                for (int i = 1; i < rungs; i++)
                {
                    Vector2 p = Vector2.Lerp(a, b, i / (float)rungs);
                    DrawThickLine(px, sz, sz, p - perp, p + perp, 4.2f, Palette.Hex("#592804"));
                    DrawThickLine(px, sz, sz, p - perp, p + perp, 2.3f, Palette.Hex("#F0A848"));
                }

                DrawThickLine(px, sz, sz, a - perp, b - perp, 5.2f, Palette.Hex("#4F2103"));
                DrawThickLine(px, sz, sz, a - perp, b - perp, 2.9f, Palette.Hex("#CC7622"));
                DrawThickLine(px, sz, sz, a + perp, b + perp, 5.2f, Palette.Hex("#4F2103"));
                DrawThickLine(px, sz, sz, a + perp, b + perp, 2.9f, Palette.Hex("#CC7622"));
            }

            (Color main, Color spot)[] snakeCols =
            {
                (Palette.Hex("#E81726"), Palette.Hex("#FF8F96")),
                (Palette.Hex("#1E88E5"), Palette.Hex("#8CD4FF")),
                (Palette.Hex("#00A878"), Palette.Hex("#7FFFD4")),
                (Palette.Hex("#FFB400"), Palette.Hex("#FFF282"))
            };

            int sIdx = 0;
            foreach (var kv in SnakeLadderEngine.Snakes)
            {
                Vector2 p0 = CellPx(kv.Key);
                Vector2 p3 = CellPx(kv.Value);
                Vector2 d = p3 - p0;
                Vector2 p1 = p0 + d * 0.25f + new Vector2(-d.y, d.x) * 0.24f;
                Vector2 p2 = p0 + d * 0.75f + new Vector2(d.y, -d.x) * 0.24f;
                var (main, spot) = snakeCols[sIdx++ % snakeCols.Length];

                const int segs = 28;
                Vector2 prev = p0;
                for (int i = 1; i <= segs; i++)
                {
                    float t = i / (float)segs;
                    float omt = 1f - t;
                    Vector2 cur = omt * omt * omt * p0 + 3f * omt * omt * t * p1 + 3f * omt * t * t * p2 + t * t * t * p3;
                    float widthMul = Mathf.Lerp(1.0f, 0.52f, t);
                    DrawThickLine(px, sz, sz, prev, cur, 10.5f * widthMul, Palette.BoardBorder);
                    DrawThickLine(px, sz, sz, prev, cur, 7.2f * widthMul, main);
                    if (i % 3 == 1)
                        DrawCircle(px, sz, sz, cur.x, cur.y, 3.2f * widthMul, spot);
                    prev = cur;
                }

                DrawCircle(px, sz, sz, p0.x, p0.y, 11.5f, main, 2.5f, Palette.BoardBorder);
                DrawCircle(px, sz, sz, p0.x - 4f, p0.y + 3.5f, 3.3f, Color.white);
                DrawCircle(px, sz, sz, p0.x - 4f, p0.y + 3.5f, 1.6f, Color.black);
                DrawCircle(px, sz, sz, p0.x + 4f, p0.y + 3.5f, 3.3f, Color.white);
                DrawCircle(px, sz, sz, p0.x + 4f, p0.y + 3.5f, 1.6f, Color.black);
            }

            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        // ==================== LIVEOPS POPUP HERO ARTWORKS ====================

        public static Sprite GetClapperCoinsHeroSprite()
        {
            const string key = "hero_clapper_coins";
            if (TryGet(key, out var s)) return s;
            const int w = 240, h = 132;
            var px = BlankPixels(w, h);
            // Warm glow ellipse behind coins
            DrawEllipse(px, w, h, 120, 34, 92, 24, new Color(1f, 0.77f, 0.14f, 0.35f));
            // Clapperboard tilted slightly
            DrawRotatedRoundBox(px, w, h, 120, 74, 46, 34, 10, 5f, Palette.Hex("#C45D18"), Palette.Hex("#9E430A"), 3.5f, Palette.Hex("#4F1E00"));
            DrawRotatedRoundBox(px, w, h, 118, 106, 46, 9, 5, 5f, Palette.Hex("#E88635"), Palette.Hex("#C76316"), 3f, Palette.Hex("#4F1E00"));
            // Play triangle inside clapper
            DrawPolygon(px, w, h, new[] { new Vector2(108, 56), new Vector2(108, 90), new Vector2(138, 73) }, Palette.Hex("#FFE652"), 2.5f, Palette.Hex("#5C2200"));

            // 4 fanned coins along the bottom
            void MiniCoin(float cx, float cy, float r)
            {
                DrawCircle(px, w, h, cx, cy - 2, r, Palette.Hex("#A64B00"));
                DrawCircle(px, w, h, cx, cy + 1, r, Palette.Hex("#FFD42E"), 2.2f, Palette.Hex("#FFF7A8"));
                DrawCircle(px, w, h, cx, cy + 1, r * 0.65f, Palette.Hex("#D95B00"));
                DrawCircle(px, w, h, cx, cy + 1, r * 0.35f, Palette.Hex("#FFE652"));
            }
            MiniCoin(52, 40, 19);
            MiniCoin(94, 30, 22);
            MiniCoin(142, 33, 23);
            MiniCoin(188, 38, 19);

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetFbHeroSprite()
        {
            const string key = "hero_fb_group";
            if (TryGet(key, out var s)) return s;
            const int w = 240, h = 148;
            var px = BlankPixels(w, h);
            // Tilted smartphone left
            DrawRotatedRoundBox(px, w, h, 62, 74, 36, 58, 12, 8f, Palette.Hex("#1E293B"), Palette.Hex("#0F172A"), 3.5f, Palette.Hex("#94A3B8"));
            DrawRotatedRoundBox(px, w, h, 62, 74, 29, 47, 6, 8f, Palette.Hex("#1E6EE6"), Palette.Hex("#1145A6"));
            DrawRotatedRoundBox(px, w, h, 66, 98, 22, 14, 5, 8f, Palette.Hex("#23D943"), Palette.Hex("#12A82A"));
            DrawRotatedRoundBox(px, w, h, 61, 68, 22, 4.5f, 3, 8f, new Color(1, 1, 1, 0.7f), new Color(1, 1, 1, 0.7f));
            DrawRotatedRoundBox(px, w, h, 57, 54, 16, 4f, 3, 8f, new Color(1, 1, 1, 0.45f), new Color(1, 1, 1, 0.45f));

            // Big glossy Facebook 'f' tile center
            DrawRoundBox(px, w, h, 136, 84, 38, 38, 16, Palette.Hex("#2892FF"), Palette.Hex("#1462DC"), 4.2f, Palette.Hex("#8CD4FF"));
            DrawThickLine(px, w, h, new Vector2(138, 52), new Vector2(138, 100), 6.2f, Color.white);
            DrawArc(px, w, h, 150, 100, 12, 90, 180, 12.2f, Color.white);
            DrawThickLine(px, w, h, new Vector2(150, 112), new Vector2(155, 112), 6.2f, Color.white);
            DrawThickLine(px, w, h, new Vector2(125, 84), new Vector2(153, 84), 5.2f, Color.white);

            // Mini coin stack bottom-right
            float[] ys = { 24f, 36f, 48f };
            foreach (float y in ys)
            {
                DrawEllipse(px, w, h, 188, y - 3, 22, 9, Palette.Hex("#B85000"));
                DrawEllipse(px, w, h, 188, y + 2, 22, 9, Palette.Hex("#FFD42E"), 0f, 1.5f, Palette.Hex("#FFF7A8"));
            }
            // Heart badge top-left
            DrawCircle(px, w, h, 98, 124, 11, Palette.Hex("#FF3B5C"), 2f, Color.white);
            DrawCircle(px, w, h, 184, 118, 11, Palette.Hex("#FFE047"), 2f, Color.white);

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetTreasureChestSprite()
        {
            const string key = "hero_chest_v2";
            if (TryGet(key, out var s)) return s;
            const int sz = 200;
            var px = BlankPixels(sz, sz);
            DrawEllipse(px, sz, sz, 100, 32, 74, 16, new Color(0, 0, 0, 0.35f));
            // Open domed lid
            DrawEllipse(px, sz, sz, 100, 106, 62, 42, Palette.Hex("#475569"), 0f, 5f, Palette.Hex("#FFD233"));
            // Overflowing gold glow & coins
            DrawEllipse(px, sz, sz, 100, 98, 56, 22, Palette.GoldBright);
            void MiniCoin(float cx, float cy, float r)
            {
                DrawCircle(px, sz, sz, cx, cy - 2, r, Palette.Hex("#A64B00"));
                DrawCircle(px, sz, sz, cx, cy + 1, r, Palette.Hex("#FFD42E"), 2.2f, Palette.Hex("#FFF7A8"));
                DrawCircle(px, sz, sz, cx, cy + 1, r * 0.6f, Palette.Hex("#D95B00"));
            }
            MiniCoin(66, 112, 14); MiniCoin(100, 120, 17); MiniCoin(134, 114, 15);
            MiniCoin(82, 98, 14); MiniCoin(118, 98, 14);
            // Floating sparkle coins above chest
            MiniCoin(42, 162, 12); MiniCoin(102, 174, 12); MiniCoin(160, 164, 13);

            // Chest Body
            DrawRoundBox(px, sz, sz, 100, 62, 64, 32, 10, Palette.Hex("#3B4968"), Palette.Hex("#25304A"), 5f, Palette.Hex("#FFD233"));
            DrawRoundBox(px, sz, sz, 100, 62, 64, 6, 2, Palette.GoldYellow, Palette.GoldDeep);
            DrawPolygon(px, sz, sz, new[] { new Vector2(90, 76), new Vector2(110, 76), new Vector2(107, 52), new Vector2(100, 44), new Vector2(93, 52) }, Palette.Hex("#FFE047"), 3f, Palette.Hex("#7A3900"));
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }

        public static Sprite GetRetroTvSprite()
        {
            const string key = "hero_retrotv_v3";
            if (TryGet(key, out var s)) return s;
            const int w = 200, h = 148;
            var px = BlankPixels(w, h);
            DrawThickLine(px, w, h, new Vector2(80, 112), new Vector2(50, 136), 4.5f, Palette.HighlightRed);
            DrawCircle(px, w, h, 48, 136, 7.5f, Palette.ButtonRedTop, 2.2f, Palette.ButtonRedBot);
            DrawThickLine(px, w, h, new Vector2(120, 112), new Vector2(150, 136), 4.5f, Palette.HighlightRed);
            DrawCircle(px, w, h, 152, 136, 7.5f, Palette.ButtonRedTop, 2.2f, Palette.ButtonRedBot);

            DrawRoundBox(px, w, h, 100, 62, 76, 48, 22, Palette.GoldBright, Palette.GoldYellow, 5f, Palette.GoldDeep);
            DrawRoundBox(px, w, h, 84, 62, 50, 36, 14, Palette.Hex("#3DB5FF"), Palette.Hex("#1878E8"), 3.8f, Palette.BlueDark);
            // Crisp continuous white/red-outlined "ADS" text on the retro TV screen
            DrawVectorAdsText(px, w, h, 84, 62, 2.85f, Color.white, 1.0f, Palette.Hex("#B80C1C"));

            DrawCircle(px, w, h, 155, 78, 9f, Palette.Hex("#8C38FF"), 2.5f, Color.white);
            DrawCircle(px, w, h, 155, 52, 9f, Palette.Hex("#FF4B64"), 2.5f, Color.white);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return MakeSprite(key, tex);
        }
    }
}
