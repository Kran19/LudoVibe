using System;
using System.Collections.Generic;
using UnityEngine;

namespace LudoVibe
{
    /// <summary>
    /// Procedural high-resolution anti-aliased Sprite/Texture2D factory implementing the full Ludo Vibe visual language:
    /// glossy 3D beveled panels/buttons, tilted Ludo tile background pattern, all 18 token skins, all 5 dice skins,
    /// 4 Baroque-framed avatars, hero logo, 4 mode cards, spin wheel, shop artwork, and Snake & Ladder overlay.
    /// </summary>
    public static class LudoArtFactory
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>(128);
        private static readonly Dictionary<string, Texture2D> TexCache = new Dictionary<string, Texture2D>(16);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetCache()
        {
            Cache.Clear();
            TexCache.Clear();
        }

        private static Sprite MakeSprite(Texture2D tex, Vector4 border = default, float ppu = 100f)
        {
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, border);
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
                    if (d < 1f)
                    {
                        float fa = Mathf.Clamp01(0.5f - d);
                        Color fc = fill; fc.a *= fa;
                        BlendPixel(px, w, h, x, y, fc);
                    }
                }
            }
        }

        private static void DrawEllipse(Color[] px, int w, int h, float cx, float cy, float rx, float ry, Color fill)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - rx - 2));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + rx + 2));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - ry - 2));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + ry + 2));
            float invRx = 1f / Mathf.Max(0.1f, rx);
            float invRy = 1f / Mathf.Max(0.1f, ry);
            float avgR = (rx + ry) * 0.5f;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float nx = (x - cx) * invRx;
                    float ny = (y - cy) * invRy;
                    float d = (Mathf.Sqrt(nx * nx + ny * ny) - 1f) * avgR;
                    if (d < 1f)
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
                    if (d < 1f)
                    {
                        Color fc = fill; fc.a *= Mathf.Clamp01(0.5f - d);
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
                    if (sd < 1f)
                    {
                        Color fc = fill; fc.a *= Mathf.Clamp01(0.5f - sd);
                        BlendPixel(px, w, h, x, y, fc);
                    }
                }
            }
        }

        // ==================== CORE UI & GLOSSY 3D BEVEL SPRITES ====================

        public static Sprite GetCircleSprite()
        {
            const string key = "circle_white";
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
            const int sz = 64;
            var px = BlankPixels(sz, sz);
            DrawCircle(px, sz, sz, 31.5f, 31.5f, 29f, Color.white);
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return Cache[key] = MakeSprite(tex);
        }

        public static Sprite GetRoundedPanelSprite(string key, Color top, Color bot, Color border, float radius = 16f, float borderW = 2.5f, float lipHeight = 6f, Color lipColor = default, bool glossy = true)
        {
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
            const int w = 96, h = 96;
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
                // Top glossy highlight band matching ludo.html's glossy 3D cards & buttons
                for (int y = (int)(h * 0.58f); y < h - 6; y++)
                {
                    float ny = (y - h * 0.58f) / (h * 0.36f);
                    float glossA = Mathf.Lerp(0.02f, 0.32f, ny * ny);
                    for (int x = 8; x < w - 8; x++)
                    {
                        float d = SdfRoundRect(x, y, w * 0.5f, bodyCy, w * 0.5f - pad - 3f, bodyHh - 3f, Mathf.Max(2f, radius - 3f));
                        if (d < 0f)
                            BlendPixel(px, w, h, x, y, new Color(1f, 1f, 1f, glossA));
                    }
                }
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            int b = Mathf.Clamp(Mathf.RoundToInt(radius + pad + lipHeight), 12, 34);
            return Cache[key] = MakeSprite(tex, new Vector4(b, b, b, b));
        }

        public static Sprite GetButtonSprite(string style)
        {
            switch (style)
            {
                case "blue":
                    return GetRoundedPanelSprite("btn_blue", Palette.Hex("#4BC3FF"), Palette.Hex("#0D61D9"), Palette.Hex("#82DAFF"), 16f, 2.5f, 7f, Palette.Hex("#0A4099"));
                case "gold":
                    return GetRoundedPanelSprite("btn_gold", Palette.Hex("#FFF159"), Palette.Hex("#FF9608"), Palette.Hex("#FFF7A8"), 16f, 2.5f, 7f, Palette.Hex("#C46200"));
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
                case "cream":
                    return GetRoundedPanelSprite("panel_cream", Palette.BrightCream, Palette.Hex("#FCE0AA"), Color.white, 16f, 2.5f, 4f, Palette.Hex("#C4944A"), false);
                case "navy":
                    return GetRoundedPanelSprite("panel_navy", Palette.Hex("#0A4099"), Palette.Hex("#062768"), Palette.NeonBlue, 18f, 2.5f, 4f, Palette.Hex("#03153B"), false);
                case "pill":
                    return GetRoundedPanelSprite("panel_pill", Palette.Hex("#08245E", 0.90f), Palette.Hex("#05173F", 0.92f), Palette.Hex("#48C2FF", 0.55f), 20f, 2f, 0f, default, false);
                case "ribbon":
                    return GetRoundedPanelSprite("panel_ribbon", Palette.Hex("#FF3B52"), Palette.Hex("#A8051A"), Palette.Hex("#FFD54F"), 14f, 3f, 5f, Palette.Hex("#730210"), true);
                case "diwali":
                    return GetRoundedPanelSprite("panel_diwali", Palette.Hex("#6A1FC9"), Palette.Hex("#230452"), Palette.Hex("#FFCF40"), 20f, 3f, 5f, Palette.Hex("#160236"), false);
                default:
                    return GetRoundedPanelSprite("btn_dark", Palette.Hex("#12367A"), Palette.Hex("#081C4A"), Palette.Hex("#48C2FF", 0.6f), 14f, 2f, 3f, Palette.Hex("#040D22"), false);
            }
        }

        public static Sprite GetRadialBgSprite(string key, Color center, Color mid, Color edge)
        {
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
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
            return Cache[key] = MakeSprite(tex);
        }

        public static Texture2D GetTilePatternTexture()
        {
            const string key = "ludo_tile_pattern";
            if (TexCache.TryGetValue(key, out var t) && t != null) return t;
            const int sz = 128;
            var px = BlankPixels(sz, sz);
            Color line = new Color(1f, 1f, 1f, 0.11f);

            // 4 mini yard squares + dots + cross lines (tilted when displayed)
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
            tex.SetPixels(px);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply(false, false);
            return TexCache[key] = tex;
        }

        public static Sprite GetSunburstSprite(string key, Color a, Color b, bool radialFade = false)
        {
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
            const int sz = 128;
            var px = new Color[sz * sz];
            float half = sz * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = x - half, dy = y - half;
                    float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg + 180f;
                    int slice = Mathf.FloorToInt(ang / 15f);
                    Color c = (slice % 2 == 0) ? a : b;
                    if (radialFade)
                    {
                        float r = Mathf.Sqrt(dx * dx + dy * dy) / half;
                        c.a *= Mathf.Clamp01(1f - Mathf.SmoothStep(0.32f, 0.96f, r));
                    }
                    px[y * sz + x] = c;
                }
            }
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return Cache[key] = MakeSprite(tex);
        }

        public static Sprite GetAwningSprite()
        {
            const string key = "shop_awning";
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
            const int w = 288, h = 36;
            var px = BlankPixels(w, h);
            int count = 9;
            float sw = w / (float)count;
            for (int i = 0; i < count; i++)
            {
                bool red = i % 2 == 1;
                Color top = red ? Palette.Hex("#FF4154") : Color.white;
                Color bot = red ? Palette.Hex("#AD0B1C") : Palette.Hex("#C9D0DE");
                float cx = (i + 0.5f) * sw;
                DrawRoundBox(px, w, h, cx, h * 0.62f, sw * 0.5f, h * 0.54f, sw * 0.45f, top, bot);
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return Cache[key] = MakeSprite(tex);
        }

        // ==================== ICONS & BADGES ====================

        public static Sprite GetCoinSprite()
        {
            const string key = "icon_coin";
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
            const int sz = 64;
            var px = BlankPixels(sz, sz);
            DrawCircle(px, sz, sz, 32, 30, 27, Palette.Hex("#A64B00"));
            DrawCircle(px, sz, sz, 32, 33, 27, Palette.Hex("#FFB818"), 2f, Palette.Hex("#FFF8B8"));
            DrawCircle(px, sz, sz, 32, 33, 19, Palette.Hex("#D95B00"));
            // Center hexagon die emblem
            var hex = new Vector2[6];
            for (int i = 0; i < 6; i++)
            {
                float a = (i * 60f + 90f) * Mathf.Deg2Rad;
                hex[i] = new Vector2(32 + Mathf.Cos(a) * 12f, 33 + Mathf.Sin(a) * 12f);
            }
            DrawPolygon(px, sz, sz, hex, Palette.Hex("#FFE652"), 1.5f, Palette.Hex("#8C3300"));
            DrawCircle(px, sz, sz, 32, 33, 2.2f, Palette.Hex("#8C3300"));
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return Cache[key] = MakeSprite(tex);
        }

        public static Sprite GetCoinStackSprite()
        {
            const string key = "icon_coinstack";
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
            const int sz = 96;
            var px = BlankPixels(sz, sz);
            float[] ys = { 22f, 34f, 46f, 58f };
            foreach (float y in ys)
            {
                DrawEllipse(px, sz, sz, 38, y - 3, 24, 10, Palette.Hex("#B85000"));
                DrawEllipse(px, sz, sz, 38, y + 2, 24, 10, Palette.Hex("#FFD42E"));
                DrawEllipse(px, sz, sz, 38, y + 2, 16, 6, Palette.Hex("#D95B00"));
            }
            DrawCircle(px, sz, sz, 62, 32, 21, Palette.Hex("#A64B00"));
            DrawCircle(px, sz, sz, 62, 35, 21, Palette.Hex("#FFD42E"), 2f, Palette.Hex("#FFF7A8"));
            DrawCircle(px, sz, sz, 62, 35, 14, Palette.Hex("#D95B00"));
            DrawCircle(px, sz, sz, 62, 35, 7, Palette.Hex("#FFF38A"));
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return Cache[key] = MakeSprite(tex);
        }

        public static Sprite GetNoAdsSprite()
        {
            const string key = "icon_noads";
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
            const int sz = 96;
            var px = BlankPixels(sz, sz);
            DrawCircle(px, sz, sz, 48, 45, 40, Palette.Hex("#8C0818"));
            DrawCircle(px, sz, sz, 48, 49, 39, Palette.Hex("#FF3D52"), 2.5f, Palette.Hex("#FFB8C0"));
            DrawCircle(px, sz, sz, 48, 49, 28, Palette.Hex("#2A0F24"));
            // Diagonal slash
            DrawThickLine(px, sz, sz, new Vector2(22, 74), new Vector2(74, 22), 6.5f, Palette.Hex("#FF2A42"));
            DrawThickLine(px, sz, sz, new Vector2(22, 74), new Vector2(74, 22), 2f, Palette.Hex("#FF9EA8"));
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return Cache[key] = MakeSprite(tex);
        }

        public static Sprite GetStarSprite()
        {
            const string key = "icon_star";
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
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
            return Cache[key] = MakeSprite(tex);
        }

        public static Sprite GetCenterFinishSprite()
        {
            const string key = "ludo_center_finish";
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
            const int sz = 128;
            var px = BlankPixels(sz, sz, Palette.BoardBorder);
            Vector2 c = new Vector2(64, 64);
            // Left = Green, Top = Yellow, Right = Blue, Bottom = Red (Unity y=0 bottom, y=128 top!)
            DrawPolygon(px, sz, sz, new[] { new Vector2(0, 0), c, new Vector2(0, sz) }, Palette.GreenMain, 2f, Palette.BoardBorder);
            DrawPolygon(px, sz, sz, new[] { new Vector2(0, sz), new Vector2(sz, sz), c }, Palette.YellowMain, 2f, Palette.BoardBorder);
            DrawPolygon(px, sz, sz, new[] { new Vector2(sz, sz), new Vector2(sz, 0), c }, Palette.BlueMain, 2f, Palette.BoardBorder);
            DrawPolygon(px, sz, sz, new[] { new Vector2(0, 0), new Vector2(sz, 0), c }, Palette.RedMain, 2f, Palette.BoardBorder);
            // Subtle central gold medallion
            DrawCircle(px, sz, sz, 64, 64, 14, Palette.GoldBright, 2.5f, Palette.BoardBorder);
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return Cache[key] = MakeSprite(tex);
        }

        public static Sprite GetGearSprite()
        {
            const string key = "icon_gear";
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
            const int sz = 64;
            var px = BlankPixels(sz, sz);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                DrawCircle(px, sz, sz, 32 + Mathf.Cos(a) * 20f, 32 + Mathf.Sin(a) * 20f, 6.2f, Color.white);
            }
            DrawCircle(px, sz, sz, 32, 32, 18.5f, Color.white);
            // Cut center hole
            for (int y = 0; y < sz; y++)
                for (int x = 0; x < sz; x++)
                    if ((x - 32) * (x - 32) + (y - 32) * (y - 32) < 81) px[y * sz + x].a = 0f;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return Cache[key] = MakeSprite(tex);
        }

        public static Sprite GetBackArrowSprite()
        {
            const string key = "icon_back";
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
            const int sz = 64;
            var px = BlankPixels(sz, sz);
            DrawThickLine(px, sz, sz, new Vector2(40, 50), new Vector2(20, 32), 5f, Color.white);
            DrawThickLine(px, sz, sz, new Vector2(20, 32), new Vector2(40, 14), 5f, Color.white);
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return Cache[key] = MakeSprite(tex);
        }

        public static Sprite GetTurnRingSprite()
        {
            const string key = "turn_ring";
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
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
            return Cache[key] = MakeSprite(tex);
        }

        public static Sprite GetSpinWheelSprite()
        {
            const string key = "spin_wheel_full";
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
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
                        // 0 deg at top (12 o'clock), going clockwise
                        float deg = (Mathf.Atan2(dx, dy) * Mathf.Rad2Deg + 360f + step * 0.5f) % 360f;
                        int slice = Mathf.FloorToInt(deg / step) % n;
                        float edgeDist = Mathf.Min(deg % step, step - (deg % step)) * Mathf.Deg2Rad * r;
                        Color c = edgeDist < 1.8f ? Palette.GoldSoft : prizes[slice].SliceColor;
                        px[y * sz + x] = c;
                    }
                }
            }
            // Decorative rim bulbs
            for (int i = 0; i < 16; i++)
            {
                float a = i * 22.5f * Mathf.Deg2Rad;
                DrawCircle(px, sz, sz, half + Mathf.Cos(a) * 117f, half + Mathf.Sin(a) * 117f, 3.2f, i % 2 == 0 ? Color.white : Palette.GoldBright);
            }
            DrawCircle(px, sz, sz, half, half, 24f, Palette.Hex("#FFE652"), 4f, Palette.Hex("#7A3100"));
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return Cache[key] = MakeSprite(tex);
        }

        public static Sprite GetHeroLogoSprite()
        {
            const string key = "hero_logo";
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
            const int w = 320, h = 220;
            var px = BlankPixels(w, h);

            // Mini 3D board base at bottom
            DrawPolygon(px, w, h, new[] { new Vector2(36, 20), new Vector2(68, 72), new Vector2(252, 72), new Vector2(284, 20) }, Palette.Hex("#C46610"), 4f, Palette.Hex("#5E2900"));
            DrawPolygon(px, w, h, new[] { new Vector2(44, 28), new Vector2(72, 68), new Vector2(248, 68), new Vector2(276, 28) }, Color.white);
            DrawPolygon(px, w, h, new[] { new Vector2(52, 31), new Vector2(76, 63), new Vector2(142, 63), new Vector2(134, 31) }, Palette.RedMain);
            DrawPolygon(px, w, h, new[] { new Vector2(178, 63), new Vector2(244, 63), new Vector2(268, 31), new Vector2(186, 31) }, Palette.BlueMain);

            // Top color crown orbs + red die
            DrawCircle(px, w, h, 96, 178, 22, Palette.Hex("#189BFF"), 3f, Palette.Hex("#084C9E"));
            DrawCircle(px, w, h, 134, 184, 20, Palette.GreenMain, 3f, Palette.GreenDark);
            DrawCircle(px, w, h, 228, 178, 22, Palette.YellowMain, 3f, Palette.YellowDark);
            DrawRoundBox(px, w, h, 180, 176, 26, 24, 8, Palette.RedMain, Palette.RedDark, 3f, Color.white);
            DrawCircle(px, w, h, 170, 184, 3.2f, Color.white);
            DrawCircle(px, w, h, 180, 184, 3.2f, Color.white);
            DrawCircle(px, w, h, 190, 184, 3.2f, Color.white);
            DrawCircle(px, w, h, 170, 168, 3.2f, Color.white);
            DrawCircle(px, w, h, 180, 168, 3.2f, Color.white);
            DrawCircle(px, w, h, 190, 168, 3.2f, Color.white);

            // 4 L-U-D-O white circles with colored borders
            Color[] ringCols = { Palette.YellowMain, Palette.RedMain, Palette.BlueMain, Palette.GreenMain };
            float[] xs = { 62, 127, 193, 258 };
            for (int i = 0; i < 4; i++)
            {
                DrawCircle(px, w, h, xs[i], 132, 31, Color.white, 6f, ringCols[i]);
            }

            // Golden VIBE banner plate
            DrawRoundBox(px, w, h, 160, 74, 108, 28, 14, Palette.Hex("#FFF35C"), Palette.Hex("#E67A00"), 4f, Palette.Hex("#632600"));

            // 3 cute pawns on the board
            DrawPawnMini(px, w, h, 64, 52, Palette.GreenMain, Palette.GreenDark);
            DrawPawnMini(px, w, h, 160, 36, Palette.BlueMain, Palette.BlueDark);
            DrawPawnMini(px, w, h, 256, 52, Palette.RedMain, Palette.RedDark);

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return Cache[key] = MakeSprite(tex);
        }

        private static void DrawPawnMini(Color[] px, int w, int h, float cx, float cy, Color main, Color dark)
        {
            DrawPolygon(px, w, h, new[] { new Vector2(cx - 11, cy - 12), new Vector2(cx + 11, cy - 12), new Vector2(cx + 5, cy + 8), new Vector2(cx - 5, cy + 8) }, main, 2f, dark);
            DrawCircle(px, w, h, cx, cy + 12, 9.5f, main, 2f, dark);
        }

        public static Sprite GetModeArtSprite(string modeKey)
        {
            string key = "mode_art_" + modeKey;
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
            const int w = 160, h = 136;
            var px = BlankPixels(w, h);

            // Mini isometric board base
            DrawPolygon(px, w, h, new[] { new Vector2(80, 14), new Vector2(146, 36), new Vector2(80, 58), new Vector2(14, 36) }, Palette.Hex("#8C3D0A"), 2.5f, Palette.Hex("#3E1700"));
            DrawPolygon(px, w, h, new[] { new Vector2(80, 18), new Vector2(140, 38), new Vector2(80, 58), new Vector2(20, 38) }, Color.white);
            DrawPolygon(px, w, h, new[] { new Vector2(80, 20), new Vector2(108, 30), new Vector2(80, 40), new Vector2(52, 30) }, Palette.BlueMain);
            DrawPolygon(px, w, h, new[] { new Vector2(80, 38), new Vector2(108, 48), new Vector2(80, 56), new Vector2(52, 48) }, Palette.GreenMain);

            if (modeKey == "ai")
            {
                // Cute glossy white AI robot
                DrawEllipse(px, w, h, 80, 44, 24, 8, new Color(0, 0, 0, 0.22f));
                DrawRoundBox(px, w, h, 80, 62, 24, 18, 12, Color.white, Palette.Hex("#DCE6F5"), 2.5f, Palette.Hex("#182C4D"));
                DrawRoundBox(px, w, h, 80, 100, 30, 21, 16, Color.white, Palette.Hex("#E6EFFA"), 2.8f, Palette.Hex("#182C4D"));
                DrawRoundBox(px, w, h, 80, 100, 22, 13, 9, Palette.Hex("#0A1B33"), Palette.Hex("#142C52"));
                DrawEllipse(px, w, h, 70, 102, 5.5f, 3.8f, Palette.Hex("#48E5FF"));
                DrawEllipse(px, w, h, 90, 102, 5.5f, 3.8f, Palette.Hex("#48E5FF"));
                DrawPawnMini(px, w, h, 34, 52, Palette.GreenMain, Palette.GreenDark);
                DrawPawnMini(px, w, h, 126, 52, Palette.YellowMain, Palette.YellowDark);
            }
            else if (modeKey == "local")
            {
                // Boy & Girl player avatars
                DrawRoundBox(px, w, h, 46, 52, 22, 18, 12, Palette.BlueMain, Palette.BlueDark, 2.5f, Palette.Hex("#0A2552"));
                DrawCircle(px, w, h, 46, 86, 18, Palette.Hex("#FFCA9E"), 2.5f, Palette.Hex("#5E2F12"));
                DrawEllipse(px, w, h, 46, 98, 17, 8, Palette.Hex("#212738"));

                DrawRoundBox(px, w, h, 114, 52, 22, 18, 12, Palette.GreenMain, Palette.GreenDark, 2.5f, Palette.Hex("#074F10"));
                DrawCircle(px, w, h, 114, 86, 18, Palette.Hex("#FFCA9E"), 2.5f, Palette.Hex("#5E2F12"));
                DrawEllipse(px, w, h, 114, 98, 18, 9, Palette.Hex("#1F2433"));
                // Offline badge top center
                DrawCircle(px, w, h, 80, 112, 13, Palette.Hex("#182C4D"), 2f, Color.white);
                DrawThickLine(px, w, h, new Vector2(70, 122), new Vector2(90, 102), 2.5f, Color.white);
            }
            else if (modeKey == "snake")
            {
                // Wooden ladder right
                DrawThickLine(px, w, h, new Vector2(92, 42), new Vector2(114, 116), 4f, Palette.Hex("#5C2D05"));
                DrawThickLine(px, w, h, new Vector2(92, 42), new Vector2(114, 116), 2.3f, Palette.Hex("#E39138"));
                DrawThickLine(px, w, h, new Vector2(114, 38), new Vector2(136, 112), 4f, Palette.Hex("#5C2D05"));
                DrawThickLine(px, w, h, new Vector2(114, 38), new Vector2(136, 112), 2.3f, Palette.Hex("#E39138"));
                for (int r = 1; r <= 4; r++)
                {
                    float t = r / 5f;
                    DrawThickLine(px, w, h, Vector2.Lerp(new Vector2(92, 42), new Vector2(114, 116), t),
                                            Vector2.Lerp(new Vector2(114, 38), new Vector2(136, 112), t), 2.4f, Palette.Hex("#F2A94B"));
                }
                // Cute cartoon green snake S-curve
                Vector2[] pts = { new(42, 40), new(30, 58), new(62, 72), new(76, 90), new(56, 106) };
                for (int i = 0; i < pts.Length - 1; i++)
                {
                    DrawThickLine(px, w, h, pts[i], pts[i + 1], 9.5f, Palette.Hex("#14540A"));
                    DrawThickLine(px, w, h, pts[i], pts[i + 1], 6.5f, Palette.Hex("#5CE826"));
                }
                DrawCircle(px, w, h, 56, 108, 14, Palette.Hex("#5CE826"), 2.5f, Palette.Hex("#14540A"));
                DrawCircle(px, w, h, 51, 112, 4.2f, Color.white); DrawCircle(px, w, h, 52, 112, 2f, Color.black);
                DrawCircle(px, w, h, 61, 112, 4.2f, Color.white); DrawCircle(px, w, h, 62, 112, 2f, Color.black);
            }
            else
            {
                // Online Globe + silhouettes
                DrawCircle(px, w, h, 80, 82, 34, Palette.Hex("#CBD5E1"), 3f, Palette.Hex("#475569"));
                DrawThickLine(px, w, h, new Vector2(46, 82), new Vector2(114, 82), 1.8f, Palette.Hex("#64748B"));
                DrawThickLine(px, w, h, new Vector2(80, 48), new Vector2(80, 116), 1.8f, Palette.Hex("#64748B"));
                DrawCircle(px, w, h, 42, 74, 13, Palette.Hex("#475569"), 2f, Color.white);
                DrawCircle(px, w, h, 118, 74, 13, Palette.Hex("#475569"), 2f, Color.white);
                DrawRoundBox(px, w, h, 80, 56, 16, 16, 5, Color.white, Palette.Hex("#DCE4EE"), 2.2f, Palette.Hex("#334155"));
                DrawCircle(px, w, h, 80, 56, 2.5f, Palette.Hex("#334155"));
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return Cache[key] = MakeSprite(tex);
        }

        // ==================== ALL 18 TOKEN SKINS × 4 COLORS ====================

        public static Sprite GetTokenSprite(string skinId, PlayerColor color)
        {
            string key = $"tok_{skinId}_{color}";
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
            const int sz = 96;
            var px = BlankPixels(sz, sz);

            Color main = Palette.PlayerMain(color);
            Color light = Palette.PlayerLight(color);
            Color dark = Palette.PlayerDark(color);

            switch (skinId)
            {
                case "pawn":
                    DrawPolygon(px, sz, sz, new[] { new Vector2(20, 12), new Vector2(76, 12), new Vector2(58, 56), new Vector2(38, 56) }, main, 3.5f, dark);
                    DrawEllipse(px, sz, sz, 48, 13, 28, 7, main);
                    DrawCircle(px, sz, sz, 48, 66, 22, main, 3.5f, dark);
                    DrawEllipse(px, sz, sz, 41, 73, 8, 5, light);
                    break;

                case "heart":
                    DrawCircle(px, sz, sz, 34, 62, 20, main, 3.5f, dark);
                    DrawCircle(px, sz, sz, 62, 62, 20, main, 3.5f, dark);
                    DrawPolygon(px, sz, sz, new[] { new Vector2(16, 56), new Vector2(80, 56), new Vector2(48, 14) }, main, 3.5f, dark);
                    DrawCircle(px, sz, sz, 34, 62, 18, main);
                    DrawCircle(px, sz, sz, 62, 62, 18, main);
                    DrawEllipse(px, sz, sz, 31, 68, 7, 4, light);
                    break;

                case "crown":
                    DrawCircle(px, sz, sz, 48, 48, 40, main, 4f, dark);
                    DrawCircle(px, sz, sz, 48, 48, 29, Color.white);
                    DrawPolygon(px, sz, sz, new[] { new Vector2(28, 34), new Vector2(32, 62), new Vector2(48, 48), new Vector2(64, 62), new Vector2(68, 34) }, main);
                    break;

                case "cat":
                    DrawPolygon(px, sz, sz, new[] { new Vector2(18, 58), new Vector2(16, 86), new Vector2(40, 72) }, main, 3f, dark);
                    DrawPolygon(px, sz, sz, new[] { new Vector2(78, 58), new Vector2(80, 86), new Vector2(56, 72) }, main, 3f, dark);
                    DrawEllipse(px, sz, sz, 48, 44, 34, 30, main);
                    DrawCircle(px, sz, sz, 35, 50, 7.5f, Color.white); DrawCircle(px, sz, sz, 36, 50, 3.8f, Color.black);
                    DrawCircle(px, sz, sz, 61, 50, 7.5f, Color.white); DrawCircle(px, sz, sz, 60, 50, 3.8f, Color.black);
                    DrawPolygon(px, sz, sz, new[] { new Vector2(43, 41), new Vector2(53, 41), new Vector2(48, 35) }, Palette.GoldBright);
                    break;

                case "doll":
                    DrawEllipse(px, sz, sz, 48, 34, 28, 26, main);
                    DrawCircle(px, sz, sz, 48, 66, 20, main, 3f, dark);
                    DrawCircle(px, sz, sz, 48, 65, 14, Palette.Hex("#FFD3B0"), 1.5f, dark);
                    DrawCircle(px, sz, sz, 43, 67, 2.4f, Color.black);
                    DrawCircle(px, sz, sz, 53, 67, 2.4f, Color.black);
                    DrawThickLine(px, sz, sz, new Vector2(28, 34), new Vector2(68, 34), 3.5f, Palette.GoldBright);
                    break;

                case "bear":
                    DrawCircle(px, sz, sz, 26, 76, 11, main, 3f, dark);
                    DrawCircle(px, sz, sz, 70, 76, 11, main, 3f, dark);
                    DrawEllipse(px, sz, sz, 48, 30, 26, 22, main);
                    DrawCircle(px, sz, sz, 48, 62, 23, main, 3f, dark);
                    DrawEllipse(px, sz, sz, 48, 56, 10, 7.5f, light);
                    DrawCircle(px, sz, sz, 39, 66, 3f, Color.black);
                    DrawCircle(px, sz, sz, 57, 66, 3f, Color.black);
                    DrawCircle(px, sz, sz, 48, 59, 3.5f, Palette.BoardBorder);
                    DrawRoundBox(px, sz, sz, 48, 42, 13, 4, 2, Palette.GoldBright, Palette.GoldYellow);
                    break;

                case "balloon":
                    DrawCircle(px, sz, sz, 48, 58, 31, main, 3.5f, dark);
                    DrawPolygon(px, sz, sz, new[] { new Vector2(25, 44), new Vector2(71, 44), new Vector2(58, 24), new Vector2(38, 24) }, main);
                    DrawEllipse(px, sz, sz, 48, 58, 12, 28, light);
                    DrawRoundBox(px, sz, sz, 48, 15, 10, 6, 2, Palette.Hex("#D9822B"), Palette.Hex("#7A3900"), 2f, Palette.Hex("#4F1E00"));
                    break;

                case "soccer":
                    DrawCircle(px, sz, sz, 48, 48, 40, main, 3.5f, dark);
                    DrawCircle(px, sz, sz, 48, 48, 30, Color.white);
                    var pent = new Vector2[5];
                    for (int i = 0; i < 5; i++)
                    {
                        float a = (90f + i * 72f) * Mathf.Deg2Rad;
                        pent[i] = new Vector2(48 + Mathf.Cos(a) * 14f, 48 + Mathf.Sin(a) * 14f);
                    }
                    DrawPolygon(px, sz, sz, pent, main);
                    break;

                case "lollipop":
                    DrawCircle(px, sz, sz, 48, 48, 40, main, 3.5f, dark);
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
                    DrawPolygon(px, sz, sz, new[] { new Vector2(48, 84), new Vector2(76, 52), new Vector2(48, 14), new Vector2(20, 52) }, main, 4f, Palette.GoldBright);
                    DrawPolygon(px, sz, sz, new[] { new Vector2(48, 74), new Vector2(62, 52), new Vector2(48, 24), new Vector2(34, 52) }, light);
                    DrawRoundBox(px, sz, sz, 48, 14, 15, 5, 2, Palette.GoldBright, Palette.GoldYellow);
                    break;

                case "diya":
                    DrawEllipse(px, sz, sz, 48, 68, 11, 20, Palette.GoldBright);
                    DrawEllipse(px, sz, sz, 48, 64, 5, 11, Palette.GoldSoft);
                    DrawPolygon(px, sz, sz, new[] { new Vector2(14, 44), new Vector2(82, 44), new Vector2(68, 18), new Vector2(28, 18) }, main, 3.5f, dark);
                    DrawThickLine(px, sz, sz, new Vector2(24, 34), new Vector2(72, 34), 3f, Palette.GoldBright);
                    break;

                case "flag_in":
                case "flag_ae":
                case "flag_pk":
                case "flag_sa":
                case "flag_bd":
                case "flag_qa":
                    DrawFlagCoin(px, sz, skinId, main, dark);
                    break;

                default: // "pin" — signature teardrop map-pin token
                    DrawPolygon(px, sz, sz, new[] { new Vector2(18, 56), new Vector2(78, 56), new Vector2(48, 8) }, Palette.Hex("#F2F6FA"), 3.5f, Palette.Hex("#223047"));
                    DrawCircle(px, sz, sz, 48, 58, 32, Palette.Hex("#F2F6FA"), 3.5f, Palette.Hex("#223047"));
                    DrawCircle(px, sz, sz, 48, 58, 23, main, 2.5f, dark);
                    DrawEllipse(px, sz, sz, 40, 66, 8, 5, light);
                    break;
            }

            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return Cache[key] = MakeSprite(tex);
        }

        private static void DrawFlagCoin(Color[] px, int sz, string flagId, Color ringMain, Color ringDark)
        {
            DrawCircle(px, sz, sz, 48, 48, 41, ringMain, 3.5f, ringDark);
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
            if (flagId == "flag_in") DrawCircle(px, sz, sz, 48, 48, 6.5f, Palette.Hex("#000080"));
            if (flagId == "flag_pk") { DrawCircle(px, sz, sz, 53, 48, 10, Color.white); DrawCircle(px, sz, sz, 57, 50, 8.5f, Palette.Hex("#01411C")); }
            if (flagId == "flag_sa") DrawThickLine(px, sz, sz, new Vector2(32, 38), new Vector2(64, 38), 2.5f, Color.white);
        }

        // ==================== ALL 5 DICE SKINS × FACES 1..6 ====================

        public static Sprite GetDiceSprite(string skinId, int value)
        {
            value = Mathf.Clamp(value, 1, 6);
            string key = $"dice_{skinId}_{value}";
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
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

            DrawRoundBox(px, sz, sz, 48, 48, 42, 42, 18, top, bot, 4f, stroke);

            if (ornate)
            {
                DrawCircle(px, sz, sz, 48, 48, 32, Color.clear, 2.5f, Palette.GoldBright);
            }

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
                        float r = (i % 2 == 0) ? 9.5f : 4.2f;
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
            return Cache[key] = MakeSprite(tex);
        }

        // ==================== 4 BAROQUE-FRAMED CHARACTER AVATARS ====================

        public static Sprite GetAvatarSprite(int idx, bool framed = true)
        {
            idx = ((idx % 4) + 4) % 4;
            string key = $"avatar_{idx}_{framed}";
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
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

            if (idx == 3) // Sunglasses guy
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
            DrawThickLine(px, sz, sz, new Vector2(56, 54), new Vector2(72, 54), 2.2f, Palette.Hex("#8C3B2B"));

            // Mask circle cleanly inside innerR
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
                // 4 Baroque corner jewels
                DrawPolygon(px, sz, sz, new[] { new Vector2(64, 122), new Vector2(74, 110), new Vector2(64, 102), new Vector2(54, 110) }, Palette.GoldBright, 2f, Palette.GoldDeep);
                DrawPolygon(px, sz, sz, new[] { new Vector2(64, 6),   new Vector2(74, 18),  new Vector2(64, 26),  new Vector2(54, 18)  }, Palette.NeonBlue, 2f, Palette.BlueDark);
                DrawPolygon(px, sz, sz, new[] { new Vector2(6, 64),   new Vector2(18, 74),  new Vector2(26, 64),  new Vector2(18, 54)  }, Palette.HighlightRed, 2f, Palette.RedDark);
                DrawPolygon(px, sz, sz, new[] { new Vector2(122, 64), new Vector2(110, 74), new Vector2(102, 64), new Vector2(110, 54) }, Palette.NeonBlue, 2f, Palette.BlueDark);
            }

            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return Cache[key] = MakeSprite(tex);
        }

        // ==================== SNAKE & LADDER BOARD OVERLAY (512x512) ====================

        public static Sprite GetSnakeBoardOverlaySprite()
        {
            const string key = "snake_ladder_overlay";
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
            const int sz = 512;
            var px = BlankPixels(sz, sz);

            Vector2 CellPx(int tile)
            {
                Vector2 n = SnakeLadderEngine.TileToNormalizedCenter(tile);
                return new Vector2(n.x * sz, n.y * sz);
            }

            // 1. Draw all 7 wooden ladders with rungs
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

            // 2. Draw all 7 colorful S-curve cartoon snakes with spots & eyes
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

                // Cute Snake Head with eyes
                DrawCircle(px, sz, sz, p0.x, p0.y, 11.5f, main, 2.5f, Palette.BoardBorder);
                DrawCircle(px, sz, sz, p0.x - 4f, p0.y + 3.5f, 3.3f, Color.white);
                DrawCircle(px, sz, sz, p0.x - 4f, p0.y + 3.5f, 1.6f, Color.black);
                DrawCircle(px, sz, sz, p0.x + 4f, p0.y + 3.5f, 3.3f, Color.white);
                DrawCircle(px, sz, sz, p0.x + 4f, p0.y + 3.5f, 1.6f, Color.black);
            }

            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return Cache[key] = MakeSprite(tex);
        }

        // ==================== LIVEOPS POPUP HERO ART ====================

        public static Sprite GetTreasureChestSprite()
        {
            const string key = "hero_chest";
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
            const int sz = 160;
            var px = BlankPixels(sz, sz);
            DrawEllipse(px, sz, sz, 80, 26, 62, 14, new Color(0, 0, 0, 0.35f));
            DrawEllipse(px, sz, sz, 80, 88, 52, 34, Palette.Hex("#475569"));
            DrawEllipse(px, sz, sz, 80, 82, 46, 18, Palette.GoldBright);
            DrawCircle(px, sz, sz, 54, 96, 12, Palette.GoldYellow, 2f, Palette.GoldSoft);
            DrawCircle(px, sz, sz, 80, 102, 14, Palette.GoldBright, 2f, Palette.GoldSoft);
            DrawCircle(px, sz, sz, 106, 94, 12, Palette.GoldYellow, 2f, Palette.GoldSoft);
            DrawRoundBox(px, sz, sz, 80, 52, 54, 28, 8, Palette.Hex("#3B4968"), Palette.Hex("#25304A"), 4f, Palette.GoldBright);
            DrawRoundBox(px, sz, sz, 80, 52, 54, 5, 2, Palette.GoldYellow, Palette.GoldDeep);
            DrawRoundBox(px, sz, sz, 80, 56, 10, 12, 4, Palette.GoldBright, Palette.GoldYellow, 2f, Palette.GoldDeep);
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return Cache[key] = MakeSprite(tex);
        }

        public static Sprite GetRetroTvSprite()
        {
            const string key = "hero_retrotv";
            if (Cache.TryGetValue(key, out var s) && s != null && s.texture != null) return s;
            const int w = 140, h = 104;
            var px = BlankPixels(w, h);
            DrawThickLine(px, w, h, new Vector2(56, 78), new Vector2(36, 96), 3.5f, Palette.HighlightRed);
            DrawCircle(px, w, h, 34, 96, 5.5f, Palette.ButtonRedTop, 1.5f, Palette.ButtonRedBot);
            DrawThickLine(px, w, h, new Vector2(84, 78), new Vector2(104, 96), 3.5f, Palette.HighlightRed);
            DrawCircle(px, w, h, 106, 96, 5.5f, Palette.ButtonRedTop, 1.5f, Palette.ButtonRedBot);
            DrawRoundBox(px, w, h, 70, 44, 54, 34, 16, Palette.GoldBright, Palette.GoldYellow, 3.5f, Palette.GoldDeep);
            DrawRoundBox(px, w, h, 59, 44, 35, 25, 10, Palette.NeonBlue, Palette.PrimaryBlue, 2.5f, Palette.BlueDark);
            DrawCircle(px, w, h, 109, 56, 6.5f, Palette.PurpleMid, 1.5f, Color.white);
            DrawCircle(px, w, h, 109, 36, 6.5f, Palette.HighlightRed, 1.5f, Color.white);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            return Cache[key] = MakeSprite(tex);
        }
    }
}
