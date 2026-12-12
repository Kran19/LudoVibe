using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LudoVibe.Editor
{
    /// <summary>
    /// Bakes every procedural sprite and repeating tile texture from LudoArtFactory into real PNG assets
    /// under Assets/Resources/Art/LudoVibe/ with exact 9-slice Sprite borders so Main.unity can serialize
    /// real Sprite references and render the complete Ludo Vibe UI directly in Unity Edit Mode.
    /// </summary>
    public static class LudoArtBaker
    {
        public const string OutputDir = "Assets/Resources/Art/LudoVibe";

        /// <summary>Custom high-res 3D PNG icons &amp; mode illustrations in OutputDir that must never be overwritten by procedural fallbacks.</summary>
        private static readonly HashSet<string> PreservedCustomArtKeys = new HashSet<string>
        {
            "nav_lock",
            "nav_dice",
            "nav_home",
            "nav_shop",
            "icon_spin_mini",
            "icon_fb_tile",
            "icon_coinstack",
            "icon_noads_v3",
            "icon_coin",
            "mode_art_v2_ai",
            "mode_art_v2_local",
            "mode_art_v2_snake",
            "mode_art_v2_online"
        };

        private static bool IsPreservedCustomArt(string key) =>
            PreservedCustomArtKeys.Contains(key) ||
            key.StartsWith("tok_v2_", StringComparison.Ordinal) ||
            key.StartsWith("dice_v2_", StringComparison.Ordinal);

        private struct BakedEntry
        {
            public string Key;
            public byte[] PngBytes;
            public Vector4 Border;
            public bool IsRepeatTexture;
        }

        [MenuItem("Ludo Vibe/Bake All Sprites to PNG Assets")]
        public static void BakeAllSpritesToAssets()
        {
            Directory.CreateDirectory(OutputDir);

            var entries = new Dictionary<string, BakedEntry>(256);

            void OnGenerated(string key, Texture2D tex, Vector4 border, bool isRepeat)
            {
                if (string.IsNullOrEmpty(key) || tex == null || entries.ContainsKey(key)) return;
                byte[] png = tex.EncodeToPNG();
                if (png == null || png.Length == 0) return;
                entries[key] = new BakedEntry
                {
                    Key = key,
                    PngBytes = png,
                    Border = border,
                    IsRepeatTexture = isRepeat
                };
            }

            try
            {
                LudoArtFactory.BypassBakedResources = true;
                LudoArtFactory.ResetCache();
                LudoArtFactory.OnTextureGenerated = OnGenerated;

                GenerateAllUsedArt();
            }
            finally
            {
                LudoArtFactory.OnTextureGenerated = null;
                LudoArtFactory.BypassBakedResources = false;
                LudoArtFactory.ResetCache();
            }

            // 1. Write PNG files to disk (skip preserved custom 3D art if already on disk; otherwise write when changed)
            int written = 0;
            int preserved = 0;
            foreach (var entry in entries.Values)
            {
                string path = $"{OutputDir}/{entry.Key}.png";
                if (IsPreservedCustomArt(entry.Key) && File.Exists(path))
                {
                    preserved++;
                    continue;
                }
                bool needsWrite = true;
                if (File.Exists(path))
                {
                    byte[] existing = File.ReadAllBytes(path);
                    if (existing.Length == entry.PngBytes.Length)
                    {
                        needsWrite = false;
                        for (int i = 0; i < existing.Length; i++)
                        {
                            if (existing[i] != entry.PngBytes[i]) { needsWrite = true; break; }
                        }
                    }
                }
                if (needsWrite)
                {
                    File.WriteAllBytes(path, entry.PngBytes);
                    written++;
                }
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 2. Configure TextureImporters with exact Sprite / 9-slice borders & Repeat wrap mode
            int configured = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var entry in entries.Values)
                {
                    string assetPath = $"{OutputDir}/{entry.Key}.png";
                    var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    if (ti == null) continue;

                    bool dirty = false;

                    if (entry.IsRepeatTexture)
                    {
                        if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; dirty = true; }
                        if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; dirty = true; }
                        if (ti.filterMode != FilterMode.Bilinear) { ti.filterMode = FilterMode.Bilinear; dirty = true; }
                        if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                        if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                        if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; dirty = true; }
                        if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                    }
                    else
                    {
                        if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; dirty = true; }
                        if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                        if (!Mathf.Approximately(ti.spritePixelsPerUnit, 100f)) { ti.spritePixelsPerUnit = 100f; dirty = true; }
                        if ((ti.spriteBorder - entry.Border).sqrMagnitude > 0.001f) { ti.spriteBorder = entry.Border; dirty = true; }
                        if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                        if (ti.filterMode != FilterMode.Bilinear) { ti.filterMode = FilterMode.Bilinear; dirty = true; }
                        if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                        if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                        if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; dirty = true; }
                        if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }

                        var settings = new TextureImporterSettings();
                        ti.ReadTextureSettings(settings);
                        if (settings.spriteMeshType != SpriteMeshType.FullRect || settings.spriteAlignment != (int)SpriteAlignment.Center)
                        {
                            settings.spriteMeshType = SpriteMeshType.FullRect;
                            settings.spriteAlignment = (int)SpriteAlignment.Center;
                            settings.spritePivot = new Vector2(0.5f, 0.5f);
                            ti.SetTextureSettings(settings);
                            dirty = true;
                        }
                    }

                    if (dirty)
                    {
                        ti.SaveAndReimport();
                        configured++;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            LudoArtFactory.ResetCache();

            Debug.Log($"[LudoVibe] Baked {entries.Count} art assets to {OutputDir} ({written} PNGs written, {preserved} custom 3D icons preserved, {configured} importers configured).");
        }

        private static void GenerateAllUsedArt()
        {
            // Core circle & tile pattern
            LudoArtFactory.GetCircleSprite();
            LudoArtFactory.GetTilePatternTexture();

            // Every glossy button / panel style
            string[] buttonStyles =
            {
                "blue", "gold", "gold_white", "green", "orange", "red", "purple", "silver",
                "mode_ai", "mode_local", "mode_snake", "mode_online",
                "cream", "navy", "pill", "coin_pill", "ribbon", "diwali", "starter",
                "wood", "fb_card", "chest_card", "renew_left", "renew_right",
                "day_today", "day_tomorrow", "day_blue", "day7",
                "dice_slot", "dice_slot_ready", "nav_active", "nav_idle",
                "inv_tab_active", "inv_tab_idle", "tag_free", "tag_red", "speech_bubble", "dark"
            };
            foreach (string s in buttonStyles)
                LudoArtFactory.GetButtonSprite(s);

            // Radial backgrounds
            LudoArtFactory.GetRadialBgSprite("bg_stage", Palette.Hex("#15347A"), Palette.Hex("#071638"), Palette.StageDark);
            var (lc, lm, le) = Palette.LobbyGradient;
            LudoArtFactory.GetRadialBgSprite("bg_lobby", lc, lm, le);
            foreach (ArenaTheme theme in Enum.GetValues(typeof(ArenaTheme)))
            {
                var (c, m, e) = Palette.GetArenaGradient(theme);
                LudoArtFactory.GetRadialBgSprite($"bg_arena_{theme}", c, m, e);
            }
            LudoArtFactory.GetRadialBgSprite("inv_panel_bg", Palette.Hex("#1463D4"), Palette.Hex("#104EB5"), Palette.Hex("#0D3D94"));
            LudoArtFactory.GetRadialBgSprite("shop_purple_band", Palette.Hex("#C74BFF"), Palette.Hex("#9B26F2"), Palette.Hex("#8214E0"));

            // Inline custom rounded panels
            LudoArtFactory.GetRoundedPanelSprite("ludo_board_frame", Palette.BoardBorder, Palette.BoardBorder, new Color(1f, 1f, 1f, 0.22f), 26f, 3f, 0f, default, false);
            LudoArtFactory.GetRoundedPanelSprite("snake_board_frame", Palette.SnakeBorderGold, Palette.Hex("#E0A800"), Palette.Hex("#FFF3A1"), 22f, 3f, 0f, default, false);
            LudoArtFactory.GetRoundedPanelSprite("quick_pill_bg", Palette.Hex("#051028", 0.66f), Palette.Hex("#040D20", 0.72f), new Color(1f, 1f, 1f, 0.22f), 22f, 2f, 0f, default, false);
            LudoArtFactory.GetRoundedPanelSprite("yard_white_v2", Color.white, Palette.Hex("#F6F9FE"), Color.clear, 26f, 0f, 0f, default, false);
            LudoArtFactory.GetRoundedPanelSprite("inv_eq_glow", Palette.HighlightGreen, Palette.HighlightGreen, Palette.HighlightGreen, 22f, 0f, 0f, default, false);
            LudoArtFactory.GetRoundedPanelSprite("inv_prog_track", Palette.Hex("#381500", 0.55f), Palette.Hex("#2B1000", 0.65f), Color.clear, 12f, 0f, 0f, default, false);
            LudoArtFactory.GetRoundedPanelSprite("inv_prog_fill", Palette.Hex("#FFE44D"), Palette.Hex("#FFAE00"), Color.clear, 10f, 0f, 0f, default, false);
            LudoArtFactory.GetRoundedPanelSprite("rr_chip_ready", Palette.Hex("#23E63C"), Palette.Hex("#0E9E1F"), Palette.Hex("#9BFF94"), 10f, 2f, 2f, Palette.Hex("#361B0E"), false);
            LudoArtFactory.GetRoundedPanelSprite("rr_chip_brown", Palette.Hex("#7A4B33"), Palette.Hex("#5E3520"), Palette.Hex("#522E1B"), 10f, 2f, 2f, Palette.Hex("#361B0E"), false);
            LudoArtFactory.GetRoundedPanelSprite("diwali_bonus_card", Palette.Hex("#280A66", 0.85f), Palette.Hex("#1E0652", 0.90f), Palette.Hex("#FFC438", 0.55f), 16f, 2.5f, 0f, default, false);
            LudoArtFactory.GetRoundedPanelSprite("slider_bg", Palette.StageDark, Palette.StageDark, Palette.NeonBlue, 12f, 2f, 0f, default, false);
            LudoArtFactory.GetRoundedPanelSprite("slider_fill", Palette.GoldBright, Palette.GoldYellow, Palette.GoldSoft, 10f, 1f, 0f, default, false);

            // Top-rounded panels & header notches
            LudoArtFactory.GetTopRoundedPanelSprite("inv_hdr_Orange", Palette.Hex("#FFA229"), Palette.Hex("#F2720C"), Palette.Hex("#FFA229"), 14f, 0f);
            LudoArtFactory.GetTopRoundedPanelSprite("inv_hdr_Green", Palette.Hex("#5CE026"), Palette.Hex("#2FB50E"), Palette.Hex("#5CE026"), 14f, 0f);
            LudoArtFactory.GetTopRoundedPanelSprite("inv_hdr_Purple", Palette.Hex("#D95EFF"), Palette.Hex("#9E26EB"), Palette.Hex("#D95EFF"), 14f, 0f);
            LudoArtFactory.GetTopRoundedPanelSprite("d7_hdr", Palette.Hex("#F08F00"), Palette.Hex("#D97400"), Palette.Hex("#FFE680"), 14f, 0f);
            LudoArtFactory.GetNotchDownSprite(Palette.Hex("#F2720C"));
            LudoArtFactory.GetNotchDownSprite(Palette.Hex("#2FB50E"));
            LudoArtFactory.GetNotchDownSprite(Palette.Hex("#9E26EB"));

            // Masks & Sunbursts
            LudoArtFactory.GetRoundedMaskSprite(22f);
            LudoArtFactory.GetRoundedMaskSprite(18f);
            LudoArtFactory.GetRoundedSunburstSprite("sun_remove_ads", Palette.Hex("#FFE42B"), Palette.Hex("#FFB80A"), Palette.Hex("#FFE873"), Palette.Hex("#B86500"));
            LudoArtFactory.GetSunburstSprite("sun_congrats", new Color(1f, 0.9f, 0.36f, 0.38f), Color.clear, true);

            // Ribbons, badges, awning, icons
            LudoArtFactory.GetFoldedRibbonSprite();
            LudoArtFactory.GetCloseCircleSprite();
            LudoArtFactory.GetBadgeCircleSprite(true);
            LudoArtFactory.GetBadgeCircleSprite(false);
            LudoArtFactory.GetAwningSprite();

            LudoArtFactory.GetCoinSprite();
            LudoArtFactory.GetCoinStackSprite();
            LudoArtFactory.GetNoAdsSprite();
            LudoArtFactory.GetSpinMiniSprite();
            LudoArtFactory.GetFbTileSprite();
            LudoArtFactory.GetNavLockSprite();
            LudoArtFactory.GetNavDiceSprite();
            LudoArtFactory.GetNavHomeSprite();
            LudoArtFactory.GetNavShopSprite();
            LudoArtFactory.GetEditPencilSprite();
            LudoArtFactory.GetPlayTriangleSprite();
            LudoArtFactory.GetCheckmarkSprite();
            LudoArtFactory.GetCrownSprite();
            LudoArtFactory.GetSilhouetteSprite();
            LudoArtFactory.GetWheelPointerSprite();
            LudoArtFactory.GetStarSprite();
            LudoArtFactory.GetCenterFinishSprite();
            LudoArtFactory.GetGearSprite();
            LudoArtFactory.GetBackArrowSprite();
            LudoArtFactory.GetTurnRingSprite();
            LudoArtFactory.GetSpinWheelSprite();

            // Hero logo & 4 mode arts
            LudoArtFactory.GetHeroLogoSprite();
            LudoArtFactory.GetModeArtSprite("ai");
            LudoArtFactory.GetModeArtSprite("local");
            LudoArtFactory.GetModeArtSprite("snake");
            LudoArtFactory.GetModeArtSprite("online");

            // All 18 token skins x 4 colors
            foreach (var sk in GameCatalog.TokenSkins)
            {
                foreach (PlayerColor pc in Enum.GetValues(typeof(PlayerColor)))
                    LudoArtFactory.GetTokenSprite(sk.Id, pc);
            }

            // All 5 dice skins x 6 faces
            foreach (var dk in GameCatalog.DiceSkins)
            {
                for (int v = 1; v <= 6; v++)
                    LudoArtFactory.GetDiceSprite(dk.Id, v);
            }

            // All 4 avatars (framed & unframed)
            for (int i = 0; i < 4; i++)
            {
                LudoArtFactory.GetAvatarSprite(i, false);
                LudoArtFactory.GetAvatarSprite(i, true);
            }

            // All 5 emojis
            for (int i = 0; i < 5; i++)
                LudoArtFactory.GetEmojiSprite(i);

            // Board overlay & LiveOps heroes
            LudoArtFactory.GetSnakeBoardOverlaySprite();
            LudoArtFactory.GetClapperCoinsHeroSprite();
            LudoArtFactory.GetFbHeroSprite();
            LudoArtFactory.GetTreasureChestSprite();
            LudoArtFactory.GetRetroTvSprite();
        }
    }
}
