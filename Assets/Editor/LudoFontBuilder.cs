using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace LudoVibe.Editor
{
    /// <summary>
    /// Builds the rounded bold TMP SDF display font (matching ludo.html's Fredoka/Nunito style)
    /// and shared SDF outline/underlay material presets for crisp, smooth mobile-game text strokes.
    /// </summary>
    public static class LudoFontBuilder
    {
        private const string TtfPath = "Assets/Resources/Fonts/ArialRoundedBold.ttf";
        private const string FontAssetPath = "Assets/Resources/Fonts/LudoDisplay SDF.asset";
        private const string StrokeSmPath = "Assets/Resources/Fonts/LudoDisplay_StrokeSM.mat";
        private const string StrokeMdPath = "Assets/Resources/Fonts/LudoDisplay_StrokeMD.mat";
        private const string WarmStrokePath = "Assets/Resources/Fonts/LudoDisplay_WarmStroke.mat";

        [MenuItem("Ludo Vibe/Build Display Font & Stroke Materials")]
        public static void BuildDisplayFontAndMaterials()
        {
            AssetDatabase.ImportAsset(TtfPath, ImportAssetOptions.ForceUpdate);
            var sourceFont = AssetDatabase.LoadAssetAtPath<Font>(TtfPath);
            if (sourceFont == null)
            {
                Debug.LogError("[LudoVibe] Missing font at " + TtfPath);
                return;
            }

            // Delete existing generated assets so atlas & sub-assets stay completely clean
            DeleteIfExists(FontAssetPath);
            DeleteIfExists(StrokeSmPath);
            DeleteIfExists(StrokeMdPath);
            DeleteIfExists(WarmStrokePath);

            var fontAsset = TMP_FontAsset.CreateFontAsset(
                sourceFont,
                90,
                9,
                GlyphRenderMode.SDFAA,
                1024,
                1024,
                AtlasPopulationMode.Dynamic,
                true);

            if (fontAsset == null)
            {
                Debug.LogError("[LudoVibe] Failed to create TMP_FontAsset.");
                return;
            }

            fontAsset.name = "LudoDisplay SDF";

            // Pre-populate ASCII 32..126 + common symbols so builds have crisp glyphs immediately
            var chars = new System.Text.StringBuilder();
            for (int c = 32; c <= 126; c++) chars.Append((char)c);
            chars.Append("\u2014\u2013\u2022\u00D7\u2212"); // em-dash, en-dash, bullet, times, minus
            fontAsset.TryAddCharacters(chars.ToString(), out _);

            // Attach LiberationSans SDF fallback if present
            var fallback = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (fallback != null)
            {
                fontAsset.fallbackFontAssetTable = new List<TMP_FontAsset> { fallback };
            }

            AssetDatabase.CreateAsset(fontAsset, FontAssetPath);

            if (fontAsset.atlasTexture != null)
            {
                fontAsset.atlasTexture.name = "LudoDisplay SDF Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
            }

            if (fontAsset.material != null)
            {
                fontAsset.material.name = "LudoDisplay SDF Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            // Build 3 crisp SDF outline + shadow material presets matching ludo.html .stroke-sm, .stroke-md, .btn-gold-white
            CreateStrokePreset(fontAsset.material, StrokeSmPath,
                outlineColor: new Color(0f, 0f, 0f, 0.80f), outlineWidth: 0.14f,
                underlayColor: new Color(0f, 0f, 0f, 0.72f), underlayY: -0.45f, softness: 0.04f);

            CreateStrokePreset(fontAsset.material, StrokeMdPath,
                outlineColor: new Color(0f, 0f, 0f, 0.88f), outlineWidth: 0.22f,
                underlayColor: new Color(0f, 0f, 0f, 0.82f), underlayY: -0.62f, softness: 0.05f);

            CreateStrokePreset(fontAsset.material, WarmStrokePath,
                outlineColor: Palette.Hex("#6E2B00"), outlineWidth: 0.25f,
                underlayColor: Palette.Hex("#4D1C00"), underlayY: -0.68f, softness: 0.04f);

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[LudoVibe] Built LudoDisplay SDF font asset and 3 SDF stroke presets.");
        }

        private static void CreateStrokePreset(
            Material baseMat,
            string path,
            Color outlineColor,
            float outlineWidth,
            Color underlayColor,
            float underlayY,
            float softness)
        {
            var mat = new Material(baseMat);
            mat.EnableKeyword("OUTLINE_ON");
            mat.EnableKeyword("UNDERLAY_ON");
            mat.SetColor(ShaderUtilities.ID_OutlineColor, outlineColor);
            mat.SetFloat(ShaderUtilities.ID_OutlineWidth, outlineWidth);
            mat.SetFloat(ShaderUtilities.ID_OutlineSoftness, 0.02f);
            mat.SetColor(ShaderUtilities.ID_UnderlayColor, underlayColor);
            mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, underlayY);
            mat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.12f);
            mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, softness);
            AssetDatabase.CreateAsset(mat, path);
        }

        private static void DeleteIfExists(string path)
        {
            if (AssetDatabase.LoadMainAssetAtPath(path) != null)
                AssetDatabase.DeleteAsset(path);
        }
    }
}
