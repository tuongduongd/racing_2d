using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RacingGame
{
    public sealed class MapTabWidgets
    {
        public string MapId;
        public Button Button;
        public Image Bg;
        public TMP_Text Label;
    }

    public sealed class SkinCardWidgets
    {
        public DriverBrandSkin Brand;
        public Image CardBg;
        public Image HeaderStrip;
        public Image PreviewIcon;
        public TMP_Text NameText;
        public TMP_Text TaglineText;
        public TMP_Text SelectBtnLabel;
        public Image SelectBtnImg;
        public Button SelectBtn;
    }

    public sealed class LeaderboardRowWidgets
    {
        public Image RowBg;
        public TMP_Text RowText;
        public TMP_Text NewBadgeText;
        public Image GradeBadgeBg;
        public TMP_Text GradeBadgeText;
    }

    public sealed class LeaderboardModalWidgets
    {
        public GameObject RootPanel;
        public TMP_InputField PlayerNameInput;
        public Button SavePlayerNameBtn;
        public TMP_Text RankLabelText;
        public TMP_Text RankTitleText;
        public TMP_Text RankPointsText;
        public Button ClassicModeBtn;
        public Image ClassicModeBtnImg;
        public TMP_Text ClassicModeBtnLabel;
        public Button PursuitModeBtn;
        public Image PursuitModeBtnImg;
        public TMP_Text PursuitModeBtnLabel;
        public RectTransform MapTabsContainer;
        public readonly List<MapTabWidgets> MapTabs = new List<MapTabWidgets>();
        public TMP_Text TableHeaderText;
        public TMP_Text EmptyStateText;
        public readonly List<LeaderboardRowWidgets> Rows = new List<LeaderboardRowWidgets>(10);
    }

    /// <summary>
    /// Shared uGUI + TextMeshPro UI kit for Lobby, Skin Selector, Garage, Pause, and HUD.
    /// Enforces a unified 4-tier Vietnamese typography hierarchy, restrained contrast-first palette,
    /// build-safe static Vietnamese SDF font loading, and clean low-noise 9-slice surfaces.
    /// </summary>
    public static class LobbyUiBuilder
    {
        // Restrained high-contrast racing palette (1 primary accent, 1 reward accent, semantic status only)
        public static readonly Color BgAsphalt = new Color(0.043f, 0.059f, 0.090f, 1.00f);       // #0B0F17
        public static readonly Color SurfaceModal = new Color(0.059f, 0.082f, 0.125f, 0.99f);    // #0F1520 (opaque modal surface)
        public static readonly Color SurfaceLowest = new Color(0.063f, 0.086f, 0.133f, 0.95f);   // #101622
        public static readonly Color SurfaceLow = new Color(0.082f, 0.114f, 0.169f, 0.95f);      // #151D2B
        public static readonly Color SurfaceContainer = new Color(0.106f, 0.145f, 0.212f, 0.96f);// #1B2536
        public static readonly Color SurfaceHigh = new Color(0.137f, 0.188f, 0.267f, 0.98f);     // #233044
        public static readonly Color OutlineVariant = new Color(0.204f, 0.267f, 0.357f, 0.72f);  // #34445B
        public static readonly Color ElectricCyan = new Color(0.094f, 0.784f, 0.831f, 1.00f);    // #18C8D4
        public static readonly Color OnCyan = new Color(0.024f, 0.094f, 0.110f, 1.00f);          // #06181C
        public static readonly Color SafetyAmber = new Color(0.949f, 0.714f, 0.196f, 1.00f);     // #F2B632
        public static readonly Color OnAmber = new Color(0.118f, 0.078f, 0.008f, 1.00f);         // #1E1402
        public static readonly Color TextPrimary = new Color(0.945f, 0.961f, 0.976f, 1.00f);     // #F1F5F9
        public static readonly Color TextMuted = new Color(0.647f, 0.714f, 0.788f, 1.00f);       // #A5B6C9
        public static readonly Color DangerRed = new Color(0.851f, 0.255f, 0.231f, 1.00f);       // #D9413B
        public static readonly Color SuccessGreen = new Color(0.122f, 0.745f, 0.478f, 1.00f);    // #1FBE7A

        // Unified 4-tier Typography Scale (minimum 14px across the entire UI)
        public const float FontDisplay = 38f;
        public const float FontModalTitle = 26f;
        public const float FontHeading = 19f;
        public const float FontBody = 15.5f;
        public const float FontCaption = 14f;
        public const float DefaultLineSpacing = 6f;

        public const string CustomVietnameseFontFolder = "Assets/Art/Fonts";
        public const string CustomVietnameseFontPath = "Assets/Art/Fonts/VietnameseFont.ttf";
        public const string FallbackLiberationFontPath = "Assets/TextMesh Pro/Fonts/LiberationSans.ttf";
        public const string BundledTmpFontResourcePath = "Fonts & Materials/VietnameseUI_SDF";
        public const string BundledSemiBoldFontResourcePath = "Fonts & Materials/VietnameseUI_SemiBold_SDF";
        public const string BundledHudShadowMatResourcePath = "Fonts & Materials/VietnameseUI_SDF - HUD Shadow";
        public const string BundledSemiBoldHudShadowMatResourcePath = "Fonts & Materials/VietnameseUI_SemiBold_SDF - HUD Shadow";

        private static Sprite _cyberPanelSprite;
        private static Sprite _cyberButtonSprite;
        private static Sprite _softDarkScrimSprite;
        private static Sprite _coinIconSprite;
        private static TMP_FontAsset _cachedTmpFont;
        private static TMP_FontAsset _cachedSemiBoldFont;
        private static Material _cachedHudShadowMat;
        private static Material _cachedSemiBoldHudShadowMat;
        private static string _cachedVietnameseCharset;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCaches()
        {
            _cyberPanelSprite = null;
            _cyberButtonSprite = null;
            _softDarkScrimSprite = null;
            _coinIconSprite = null;
            _cachedTmpFont = null;
            _cachedSemiBoldFont = null;
            _cachedHudShadowMat = null;
            _cachedSemiBoldHudShadowMat = null;
        }

        public static string GetVietnameseCharacterSet()
        {
            if (!string.IsNullOrEmpty(_cachedVietnameseCharset))
            {
                return _cachedVietnameseCharset;
            }

            var sb = new StringBuilder(1024);
            AppendUnicodeRange(sb, 0x0020, 0x007E); // Basic Latin
            AppendUnicodeRange(sb, 0x00A0, 0x00FF); // Latin-1 Supplement
            AppendUnicodeRange(sb, 0x0100, 0x017F); // Latin Extended-A (Ă/ă, Đ/đ, Ĩ/ĩ, Ũ/ũ)
            AppendUnicodeRange(sb, 0x0180, 0x024F); // Latin Extended-B (Ơ/ơ, Ư/ư)
            AppendUnicodeRange(sb, 0x1E00, 0x1EFF); // Latin Extended Additional (precomposed Vietnamese)
            sb.Append("←↑→↓•⚠✓►◀↻★☆●₫—∞…×°");

            _cachedVietnameseCharset = sb.ToString();
            return _cachedVietnameseCharset;
        }

        private static void AppendUnicodeRange(StringBuilder sb, int startCodePoint, int endCodePoint)
        {
            for (int cp = startCodePoint; cp <= endCodePoint; cp++)
            {
                sb.Append((char)cp);
            }
        }

        public static void EnsureVietnameseCharacters(TMP_FontAsset fontAsset)
        {
            if (fontAsset == null) return;
            if (fontAsset.atlasPopulationMode != AtlasPopulationMode.Static)
            {
                fontAsset.TryAddCharacters(GetVietnameseCharacterSet(), out _);
            }
        }

        public static bool HasFullVietnameseGlyphSupport(TMP_FontAsset fontAsset = null)
        {
            TMP_FontAsset font = fontAsset != null ? fontAsset : GetTmpFont();
            if (font == null) return false;

            EnsureVietnameseCharacters(font);
            const string vietnameseSample =
                "TỐC ĐỘ ĐƯỜNG PHỐ — CHIẾN THẦN GIAO HÀNG — TẠM DỪNG — NGƯỢC CHIỀU — ĐỘ BÁM ĐƯỜNG — " +
                "ẮẰẲẴẶ ắằẳẵặ ẤẦẨẪẬ ấầẩẫậ ẾỀỂỄỆ ếềểễệ ỐỒỔỖỘ ốồổỗộ ỚỜỞỠỢ ớờởỡợ ỨỪỬỮỰ ứừửữự ỲỶỸỴ ỳỷỹỵ đ ă â ê ô ơ ư";
            return font.HasCharacters(vietnameseSample, out uint[] missing, false, true) &&
                   (missing == null || missing.Length == 0);
        }

        public static TMP_FontAsset GetTmpFont(TMP_FontAsset customOverride = null)
        {
            if (customOverride != null)
            {
                EnsureVietnameseCharacters(customOverride);
                return customOverride;
            }
            if (_cachedTmpFont != null) return _cachedTmpFont;

            // 1. Build-safe pre-baked static Vietnamese SDF font asset in Resources
            try
            {
                _cachedTmpFont = Resources.Load<TMP_FontAsset>(BundledTmpFontResourcePath);
            }
            catch
            {
                _cachedTmpFont = null;
            }

            // 2. Project TMP Settings default font asset (also set to VietnameseUI_SDF)
            if (_cachedTmpFont == null)
            {
                try
                {
                    if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null)
                    {
                        _cachedTmpFont = TMP_Settings.defaultFontAsset;
                    }
                }
                catch
                {
                    _cachedTmpFont = null;
                }
            }

#if UNITY_EDITOR
            // 3. Editor fallback from Assets/Art/Fonts/VietnameseFont.ttf
            if (_cachedTmpFont == null)
            {
                try
                {
                    Font customFont = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>(CustomVietnameseFontPath);
                    if (customFont == null && UnityEditor.AssetDatabase.IsValidFolder(CustomVietnameseFontFolder))
                    {
                        string[] guids = UnityEditor.AssetDatabase.FindAssets("t:Font", new[] { CustomVietnameseFontFolder });
                        if (guids != null && guids.Length > 0)
                        {
                            string firstPath = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]);
                            customFont = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>(firstPath);
                        }
                    }

                    if (customFont != null)
                    {
                        _cachedTmpFont = TMP_FontAsset.CreateFontAsset(customFont);
                        _cachedTmpFont.name = "Runtime_Vietnamese_TMPFont";
                    }
                }
                catch
                {
                    _cachedTmpFont = null;
                }
            }
#endif

            // 4. Last-resort OS fallback
            if (_cachedTmpFont == null)
            {
                try
                {
                    string[] preferredFamilies = { "Segoe UI", "Arial", "Tahoma" };
                    for (int i = 0; i < preferredFamilies.Length && _cachedTmpFont == null; i++)
                    {
                        _cachedTmpFont = TMP_FontAsset.CreateFontAsset(preferredFamilies[i], "Regular", 72);
                    }
                }
                catch
                {
                    _cachedTmpFont = null;
                }
            }

            if (_cachedTmpFont != null)
            {
                EnsureVietnameseCharacters(_cachedTmpFont);
            }

            return _cachedTmpFont;
        }

        public static TMP_FontAsset GetSemiBoldTmpFont()
        {
            if (_cachedSemiBoldFont != null) return _cachedSemiBoldFont;
            try
            {
                _cachedSemiBoldFont = Resources.Load<TMP_FontAsset>(BundledSemiBoldFontResourcePath);
            }
            catch
            {
                _cachedSemiBoldFont = null;
            }
            return _cachedSemiBoldFont != null ? _cachedSemiBoldFont : GetTmpFont();
        }

        public static Material GetHudShadowMaterial(bool semiBold = false)
        {
            if (semiBold)
            {
                if (_cachedSemiBoldHudShadowMat == null)
                {
                    _cachedSemiBoldHudShadowMat = Resources.Load<Material>(BundledSemiBoldHudShadowMatResourcePath);
                }
                return _cachedSemiBoldHudShadowMat;
            }

            if (_cachedHudShadowMat == null)
            {
                _cachedHudShadowMat = Resources.Load<Material>(BundledHudShadowMatResourcePath);
            }
            return _cachedHudShadowMat;
        }

        public static void ApplyHudTextShadow(TMP_Text tmp)
        {
            if (tmp == null || tmp.font == null) return;

            bool isSemiBold = (tmp.fontStyle & FontStyles.Bold) != 0;
            if (isSemiBold)
            {
                TMP_FontAsset semiBoldFont = GetSemiBoldTmpFont();
                Material semiBoldMat = GetHudShadowMaterial(semiBold: true);
                if (semiBoldFont != null && semiBoldMat != null)
                {
                    tmp.font = semiBoldFont;
                    tmp.fontStyle &= ~FontStyles.Bold; // Already using SemiBold typeface directly
                    tmp.fontSharedMaterial = semiBoldMat;
                    return;
                }
            }

            Material regMat = GetHudShadowMaterial(semiBold: false);
            if (regMat != null && tmp.font == GetTmpFont())
            {
                tmp.fontSharedMaterial = regMat;
            }
        }

        public static Sprite GetCyberPanelSprite()
        {
            if (_cyberPanelSprite != null && _cyberPanelSprite.texture != null)
            {
                return _cyberPanelSprite;
            }

            const int size = 32;
            const float radius = 1.5f;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distEdge = RoundedRectSignedDistance(x + 0.5f, y + 0.5f, size, size, radius);
                    if (distEdge > 0.5f)
                    {
                        px[y * size + x] = Color.clear;
                    }
                    else if (distEdge > -1.0f)
                    {
                        float alpha = Mathf.Clamp01(0.5f - distEdge);
                        px[y * size + x] = new Color(0.84f, 0.90f, 0.96f, 0.28f * alpha);
                    }
                    else
                    {
                        px[y * size + x] = Color.white;
                    }
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            _cyberPanelSprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                32f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(4f, 4f, 4f, 4f));
            return _cyberPanelSprite;
        }

        public static Sprite GetCyberButtonSprite()
        {
            if (_cyberButtonSprite != null && _cyberButtonSprite.texture != null)
            {
                return _cyberButtonSprite;
            }

            const int size = 32;
            const float radius = 1.5f;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                float shade = Mathf.Lerp(0.95f, 1.0f, v);
                for (int x = 0; x < size; x++)
                {
                    float distEdge = RoundedRectSignedDistance(x + 0.5f, y + 0.5f, size, size, radius);
                    if (distEdge > 0.5f)
                    {
                        px[y * size + x] = Color.clear;
                    }
                    else if (distEdge > -1.0f)
                    {
                        float alpha = Mathf.Clamp01(0.5f - distEdge);
                        px[y * size + x] = new Color(1f, 1f, 1f, 0.72f * alpha);
                    }
                    else
                    {
                        px[y * size + x] = new Color(shade, shade, shade, 1f);
                    }
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            _cyberButtonSprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                32f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(4f, 4f, 4f, 4f));
            return _cyberButtonSprite;
        }

        public static Sprite GetCoinIconSprite()
        {
            if (_coinIconSprite != null && _coinIconSprite.texture != null)
            {
                return _coinIconSprite;
            }

            const int size = 32;
            float center = size * 0.5f;
            float outerRadius = 14.0f;
            float innerRingOuter = 11.2f;
            float innerRingInner = 9.6f;

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color rimCol = new Color(0.75f, 0.48f, 0.04f, 1f);
            Color faceBase = new Color(0.98f, 0.80f, 0.22f, 1f);
            Color faceHighlight = new Color(1.00f, 0.94f, 0.62f, 1f);
            Color faceShadow = new Color(0.84f, 0.56f, 0.06f, 1f);
            Color emblemCol = new Color(0.62f, 0.36f, 0.02f, 1f);

            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) - center;
                    float dy = (y + 0.5f) - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    if (dist > outerRadius + 0.6f)
                    {
                        px[y * size + x] = Color.clear;
                        continue;
                    }

                    float edgeAlpha = Mathf.Clamp01(outerRadius + 0.6f - dist);
                    Color col;
                    if (dist > innerRingOuter)
                    {
                        col = rimCol;
                    }
                    else if (dist > innerRingInner)
                    {
                        float topBias = Mathf.Clamp01((dy + outerRadius) / (2f * outerRadius));
                        col = Color.Lerp(faceShadow, faceHighlight, topBias * 0.8f);
                    }
                    else
                    {
                        // Subtle top-left metallic sheen
                        float sheen = Mathf.Clamp01((-dx + dy) / (2f * innerRingInner) * 0.5f + 0.5f);
                        col = Color.Lerp(faceBase, faceHighlight, sheen * 0.45f);

                        // Crisp centered vertical coin bar emblem (no language glyph)
                        if (Mathf.Abs(dx) <= 1.7f && Mathf.Abs(dy) <= 5.4f)
                        {
                            col = emblemCol;
                        }
                        else if (dx > 1.7f && dx <= 2.6f && Mathf.Abs(dy) <= 5.4f)
                        {
                            col = faceHighlight;
                        }
                    }

                    col.a *= edgeAlpha;
                    px[y * size + x] = col;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            _coinIconSprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                32f);
            return _coinIconSprite;
        }

        private static float RoundedRectSignedDistance(float px, float py, float w, float h, float r)
        {
            float qx = Mathf.Abs(px - w * 0.5f) - (w * 0.5f - r);
            float qy = Mathf.Abs(py - h * 0.5f) - (h * 0.5f - r);
            float outDist = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            float inDist = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outDist + inDist - r;
        }

        public static Sprite GetSoftDarkScrimSprite()
        {
            if (_softDarkScrimSprite != null && _softDarkScrimSprite.texture != null)
            {
                return _softDarkScrimSprite;
            }

            const int w = 64;
            const int h = 32;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                float vertDark = Mathf.Lerp(0.92f, 0.62f, v);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    float horizDark = Mathf.Lerp(0.92f, 0.70f, u);
                    float a = Mathf.Clamp01(Mathf.Max(vertDark, horizDark * 0.90f));
                    px[y * w + x] = new Color(0.043f, 0.059f, 0.090f, a);
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            _softDarkScrimSprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 64f);
            return _softDarkScrimSprite;
        }

        public static TMP_Text CreateTmpText(
            Transform parent,
            string name,
            string content,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft,
            FontStyles style = FontStyles.Bold,
            TMP_FontAsset fontOverride = null,
            bool wrap = false)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset resolvedFont = GetTmpFont(fontOverride);
            if (resolvedFont != null)
            {
                tmp.font = resolvedFont;
            }
            tmp.text = content ?? string.Empty;
            tmp.fontSize = Mathf.Max(FontCaption, fontSize);
            tmp.fontStyle = style;
            tmp.lineSpacing = DefaultLineSpacing;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static Image CreateCyberPanel(
            Transform parent,
            string name,
            Color fillColor,
            Color? accentTopColor = null,
            bool raycastTarget = false)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.sprite = GetCyberPanelSprite();
            img.type = Image.Type.Sliced;
            img.color = fillColor;
            img.raycastTarget = raycastTarget;

            if (accentTopColor.HasValue)
            {
                GameObject accent = new GameObject("TopAccentStrip");
                accent.transform.SetParent(go.transform, false);
                Image strip = accent.AddComponent<Image>();
                strip.color = accentTopColor.Value;
                strip.raycastTarget = false;
                RectTransform srt = strip.rectTransform;
                srt.anchorMin = new Vector2(0f, 1f);
                srt.anchorMax = new Vector2(1f, 1f);
                srt.pivot = new Vector2(0.5f, 1f);
                srt.offsetMin = new Vector2(1f, -3f);
                srt.offsetMax = new Vector2(-1f, 0f);
            }

            return img;
        }

        public static TMP_Text CreateWalletContent(
            Image walletPanel,
            string textName,
            string initialText,
            float fontSize,
            TMP_FontAsset fontOverride = null)
        {
            GameObject accent = new GameObject("WalletAccentStrip");
            accent.transform.SetParent(walletPanel.transform, false);
            Image strip = accent.AddComponent<Image>();
            strip.color = SafetyAmber;
            strip.raycastTarget = false;
            RectTransform srt = strip.rectTransform;
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(0f, 1f);
            srt.pivot = new Vector2(0f, 0.5f);
            srt.offsetMin = new Vector2(0f, 0f);
            srt.offsetMax = new Vector2(3f, 0f);

            GameObject iconObj = new GameObject("CoinIcon");
            iconObj.transform.SetParent(walletPanel.transform, false);
            Image coinImg = iconObj.AddComponent<Image>();
            coinImg.sprite = GetCoinIconSprite();
            coinImg.preserveAspect = true;
            coinImg.raycastTarget = false;
            RectTransform irt = coinImg.rectTransform;
            irt.anchorMin = new Vector2(0f, 0.5f);
            irt.anchorMax = new Vector2(0f, 0.5f);
            irt.pivot = new Vector2(0f, 0.5f);
            irt.anchoredPosition = new Vector2(12f, 0f);
            irt.sizeDelta = new Vector2(20f, 20f);

            TMP_Text moneyTxt = CreateTmpText(
                walletPanel.transform, textName, initialText,
                fontSize, SafetyAmber, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, fontOverride);
            RectTransform mrt = moneyTxt.rectTransform;
            mrt.anchorMin = new Vector2(0f, 0f);
            mrt.anchorMax = new Vector2(1f, 1f);
            mrt.offsetMin = new Vector2(38f, 2f);
            mrt.offsetMax = new Vector2(-10f, -2f);
            return moneyTxt;
        }

        public static Button CreateCyberButton(
            Transform parent,
            string name,
            string label,
            Color bgColor,
            Color labelColor,
            float fontSize,
            string subtitle = null,
            TMP_FontAsset fontOverride = null)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.sprite = GetCyberButtonSprite();
            img.type = Image.Type.Sliced;
            img.color = bgColor;

            Button btn = go.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.12f, 1.12f, 1.10f, 1f);
            cb.pressedColor = new Color(0.82f, 0.84f, 0.88f, 1f);
            cb.selectedColor = cb.highlightedColor;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;

            float safeSize = Mathf.Max(FontCaption, fontSize);
            if (string.IsNullOrEmpty(subtitle))
            {
                TMP_Text mainLbl = CreateTmpText(
                    go.transform,
                    "Label",
                    label,
                    safeSize,
                    labelColor,
                    TextAlignmentOptions.Center,
                    FontStyles.Bold,
                    fontOverride);
                StretchFill(mainLbl.rectTransform, 10f, 4f);
            }
            else
            {
                TMP_Text mainLbl = CreateTmpText(
                    go.transform,
                    "Label",
                    label,
                    safeSize,
                    labelColor,
                    TextAlignmentOptions.MidlineLeft,
                    FontStyles.Bold,
                    fontOverride);
                RectTransform mrt = mainLbl.rectTransform;
                mrt.anchorMin = new Vector2(0f, 0.44f);
                mrt.anchorMax = new Vector2(1f, 1f);
                mrt.offsetMin = new Vector2(16f, 0f);
                mrt.offsetMax = new Vector2(-14f, -4f);

                Color subCol = new Color(labelColor.r, labelColor.g, labelColor.b, 0.78f);
                TMP_Text subLbl = CreateTmpText(
                    go.transform,
                    "Subtitle",
                    subtitle,
                    FontCaption,
                    subCol,
                    TextAlignmentOptions.MidlineLeft,
                    FontStyles.Normal,
                    fontOverride);
                RectTransform srt = subLbl.rectTransform;
                srt.anchorMin = new Vector2(0f, 0f);
                srt.anchorMax = new Vector2(1f, 0.46f);
                srt.offsetMin = new Vector2(16f, 4f);
                srt.offsetMax = new Vector2(-14f, 0f);
            }

            return btn;
        }

        public static TMP_Text GetPrimaryLabel(Button btn)
        {
            if (btn == null) return null;
            Transform lblTr = btn.transform.Find("Label");
            if (lblTr != null)
            {
                TMP_Text direct = lblTr.GetComponent<TMP_Text>();
                if (direct != null) return direct;
            }
            return btn.GetComponentInChildren<TMP_Text>(true);
        }

        public static TMP_InputField CreateCyberInputField(
            Transform parent,
            string name,
            string initialValue,
            string placeholderText,
            float fontSize,
            int characterLimit,
            TMP_FontAsset fontOverride = null)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            UnityEngine.UI.Image bg = go.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = GetCyberPanelSprite();
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = SurfaceLowest;
            bg.raycastTarget = true;

            TMP_InputField input = go.AddComponent<TMP_InputField>();
            input.targetGraphic = bg;

            GameObject textArea = new GameObject("Text Area");
            textArea.transform.SetParent(go.transform, false);
            RectTransform textAreaRt = textArea.AddComponent<RectTransform>();
            StretchFill(textAreaRt, 10f, 3f);
            textArea.AddComponent<RectMask2D>();

            float safeSize = Mathf.Max(FontCaption, fontSize);
            TMP_FontAsset resolvedFont = GetTmpFont(fontOverride);

            TMP_Text placeholder = CreateTmpText(
                textArea.transform,
                "Placeholder",
                placeholderText,
                safeSize,
                TextMuted,
                TextAlignmentOptions.MidlineLeft,
                FontStyles.Normal,
                resolvedFont);
            StretchFill(placeholder.rectTransform, 0f, 0f);

            TMP_Text textComp = CreateTmpText(
                textArea.transform,
                "Text",
                string.Empty,
                safeSize,
                TextPrimary,
                TextAlignmentOptions.MidlineLeft,
                FontStyles.Bold,
                resolvedFont);
            StretchFill(textComp.rectTransform, 0f, 0f);

            input.textViewport = textAreaRt;
            input.textComponent = textComp;
            input.placeholder = placeholder;
            if (resolvedFont != null)
            {
                input.fontAsset = resolvedFont;
            }
            input.pointSize = safeSize;
            input.characterLimit = Mathf.Max(1, characterLimit);
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.contentType = TMP_InputField.ContentType.Standard;
            input.caretColor = ElectricCyan;
            input.customCaretColor = true;
            input.selectionColor = new Color(ElectricCyan.r, ElectricCyan.g, ElectricCyan.b, 0.30f);
            input.SetTextWithoutNotify(initialValue ?? string.Empty);

            return input;
        }

        public static SkinCardWidgets CreateSkinCard(
            Transform parent,
            DriverBrandSkin brand,
            float x,
            float y,
            float w,
            float h,
            Action<DriverBrandSkin> onSelect,
            TMP_FontAsset fontOverride = null)
        {
            Image cardBg = CreateCyberPanel(parent, $"SkinCard_{brand}", SurfaceContainer);
            PlaceTopLeft(cardBg.rectTransform, x, y, w, h);

            GameObject stripObj = new GameObject("BrandColorStrip");
            stripObj.transform.SetParent(cardBg.transform, false);
            Image stripImg = stripObj.AddComponent<Image>();
            stripImg.raycastTarget = false;
            PlaceTopLeft(stripImg.rectTransform, 4f, -8f, 5f, h - 16f);

            float thumbH = h - 22f;
            float thumbW = Mathf.Round(thumbH * 1.62f);
            Image thumbFrame = CreateCyberPanel(cardBg.transform, "PreviewFrame", SurfaceLowest);
            PlaceTopLeft(thumbFrame.rectTransform, 20f, -11f, thumbW, thumbH);

            GameObject iconObj = new GameObject("BikePreviewIcon");
            iconObj.transform.SetParent(thumbFrame.transform, false);
            Image iconImg = iconObj.AddComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            StretchFill(iconImg.rectTransform, 4f, 4f);

            float textX = 20f + thumbW + 18f;
            float textW = Mathf.Max(150f, w - textX - 164f);

            TMP_Text nameTxt = CreateTmpText(
                cardBg.transform, "BrandName", "Xe giao hàng", FontHeading, TextPrimary,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, fontOverride);
            PlaceTopLeft(nameTxt.rectTransform, textX, -24f, textW, 30f);

            TMP_Text tagTxt = CreateTmpText(
                cardBg.transform, "BrandTagline", "", FontCaption, TextMuted,
                TextAlignmentOptions.TopLeft, FontStyles.Normal, fontOverride, wrap: true);
            PlaceTopLeft(tagTxt.rectTransform, textX, -60f, textW, h - 72f);

            Button selectBtn = CreateCyberButton(
                cardBg.transform, $"SelectSkinBtn_{brand}", "Chọn xe",
                SurfaceHigh, TextPrimary, FontCaption, null, fontOverride);
            PlaceTopRight(selectBtn.GetComponent<RectTransform>(), -18f, -(h - 44f) * 0.5f, 134f, 44f);
            selectBtn.onClick.AddListener(() => onSelect?.Invoke(brand));

            return new SkinCardWidgets
            {
                Brand = brand,
                CardBg = cardBg,
                HeaderStrip = stripImg,
                PreviewIcon = iconImg,
                NameText = nameTxt,
                TaglineText = tagTxt,
                SelectBtnLabel = GetPrimaryLabel(selectBtn),
                SelectBtnImg = selectBtn.GetComponent<Image>(),
                SelectBtn = selectBtn
            };
        }

        public static MapTabWidgets CreateMapTab(
            Transform parent,
            int index,
            string mapId,
            string displayName,
            float x,
            float w,
            float h,
            Action<int> onClick,
            TMP_FontAsset fontOverride = null)
        {
            Button tabBtn = CreateCyberButton(
                parent, $"MapTab_{index}", displayName, SurfaceHigh, TextPrimary, FontCaption, null, fontOverride);
            PlaceTopLeft(tabBtn.GetComponent<RectTransform>(), x, 0f, w, h);
            tabBtn.onClick.AddListener(() => onClick?.Invoke(index));

            return new MapTabWidgets
            {
                MapId = mapId,
                Button = tabBtn,
                Bg = tabBtn.GetComponent<Image>(),
                Label = GetPrimaryLabel(tabBtn)
            };
        }

        public static LeaderboardModalWidgets BuildLeaderboardPanel(
            Transform canvasTransform,
            Action onClose,
            Action<LeaderboardMode> onSelectMode,
            TMP_FontAsset fontOverride = null)
        {
            GameObject root = new GameObject("LeaderboardPanel");
            root.transform.SetParent(canvasTransform, false);
            RectTransform rootRt = root.AddComponent<RectTransform>();
            StretchFill(rootRt);

            Image backdrop = root.AddComponent<Image>();
            backdrop.color = new Color(0.043f, 0.059f, 0.090f, 0.98f);

            var widgets = new LeaderboardModalWidgets
            {
                RootPanel = root
            };

            Image headerBar = CreateCyberPanel(root.transform, "LeaderboardHeaderBar", SurfaceLowest);
            PlaceTop(headerBar.rectTransform, 0f, 1280f, 64f);
            headerBar.rectTransform.anchorMin = new Vector2(0f, 1f);
            headerBar.rectTransform.anchorMax = new Vector2(1f, 1f);
            headerBar.rectTransform.sizeDelta = new Vector2(0f, 64f);

            RectTransform headerInner = CreateHeaderInnerContainer(headerBar.transform, "LeaderboardHeaderInner", 1280f, 64f);

            Button backBtn = CreateCyberButton(
                headerInner, "LeaderboardBackBtn", "← Quay lại",
                SurfaceHigh, TextPrimary, FontBody, null, fontOverride);
            PlaceTopLeft(backBtn.GetComponent<RectTransform>(), 32f, -11f, 156f, 42f);
            backBtn.onClick.AddListener(() => onClose?.Invoke());

            TMP_Text headerTitle = CreateTmpText(
                headerInner, "LeaderboardTitle", "Bảng xếp hạng",
                FontModalTitle, TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, fontOverride);
            PlaceTopLeft(headerTitle.rectTransform, 212f, -12f, 198f, 40f);

            Image namePill = CreateCyberPanel(headerInner, "LeaderboardPlayerNamePill", SurfaceContainer);
            PlaceTopLeft(namePill.rectTransform, 420f, -11f, 368f, 42f);

            TMP_Text nameLbl = CreateTmpText(
                namePill.transform, "LbPlayerNameLbl", "Tên:",
                FontCaption, TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, fontOverride);
            PlaceTopLeft(nameLbl.rectTransform, 12f, -9f, 42f, 24f);

            widgets.PlayerNameInput = CreateCyberInputField(
                namePill.transform,
                "LbPlayerNameInput",
                ProgressionRuleEngine.DefaultPlayerName,
                "Nhập tên...",
                FontCaption,
                ProgressionRuleEngine.MaxPlayerNameLength,
                fontOverride);
            PlaceTopLeft(widgets.PlayerNameInput.GetComponent<RectTransform>(), 56f, -5f, 214f, 32f);

            widgets.SavePlayerNameBtn = CreateCyberButton(
                namePill.transform, "LbSaveNameBtn", "Lưu",
                ElectricCyan, OnCyan, FontCaption, null, fontOverride);
            PlaceTopRight(widgets.SavePlayerNameBtn.GetComponent<RectTransform>(), -6f, -5f, 86f, 32f);

            Image rankPill = CreateCyberPanel(headerInner, "CareerRankPill", SurfaceContainer, SafetyAmber);
            PlaceTopRight(rankPill.rectTransform, -32f, -11f, 440f, 42f);

            widgets.RankLabelText = CreateTmpText(
                rankPill.transform, "CareerRankLbl", "Danh hiệu:",
                FontCaption, TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, fontOverride);
            PlaceTopLeft(widgets.RankLabelText.rectTransform, 14f, -9f, 84f, 24f);

            widgets.RankTitleText = CreateTmpText(
                rankPill.transform, "CareerRankTitle", "Tân Binh",
                FontBody, SafetyAmber, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, fontOverride);
            PlaceTopLeft(widgets.RankTitleText.rectTransform, 102f, -8f, 218f, 26f);

            widgets.RankPointsText = CreateTmpText(
                rankPill.transform, "CareerRankPts", "0 điểm",
                FontCaption, ElectricCyan, TextAlignmentOptions.MidlineRight, FontStyles.Bold, fontOverride);
            PlaceTopRight(widgets.RankPointsText.rectTransform, -14f, -9f, 106f, 24f);

            RectTransform safeFrame = CreateCenteredSafeFrame(root.transform, "LeaderboardSafeContent", 1280f, 720f);

            // Filter bar (Mode buttons left, Map tabs right)
            widgets.ClassicModeBtn = CreateCyberButton(
                safeFrame, "LbModeClassicBtn", "Đua cổ điển",
                ElectricCyan, OnCyan, FontBody, null, fontOverride);
            PlaceTopLeft(widgets.ClassicModeBtn.GetComponent<RectTransform>(), 32f, -80f, 184f, 42f);
            widgets.ClassicModeBtnImg = widgets.ClassicModeBtn.GetComponent<Image>();
            widgets.ClassicModeBtnLabel = GetPrimaryLabel(widgets.ClassicModeBtn);
            widgets.ClassicModeBtn.onClick.AddListener(() => onSelectMode?.Invoke(LeaderboardMode.ClassicRace));

            widgets.PursuitModeBtn = CreateCyberButton(
                safeFrame, "LbModePursuitBtn", "Truy nã đêm",
                SurfaceHigh, TextPrimary, FontBody, null, fontOverride);
            PlaceTopLeft(widgets.PursuitModeBtn.GetComponent<RectTransform>(), 226f, -80f, 184f, 42f);
            widgets.PursuitModeBtnImg = widgets.PursuitModeBtn.GetComponent<Image>();
            widgets.PursuitModeBtnLabel = GetPrimaryLabel(widgets.PursuitModeBtn);
            widgets.PursuitModeBtn.onClick.AddListener(() => onSelectMode?.Invoke(LeaderboardMode.WantedPursuit));

            GameObject mapTabsObj = new GameObject("LeaderboardMapTabs");
            mapTabsObj.transform.SetParent(safeFrame, false);
            widgets.MapTabsContainer = mapTabsObj.AddComponent<RectTransform>();
            PlaceTopRight(widgets.MapTabsContainer, -32f, -80f, 800f, 42f);

            // Leaderboard Table Container
            Image tableBox = CreateCyberPanel(safeFrame, "LeaderboardTableBox", SurfaceLow);
            PlaceTopLeft(tableBox.rectTransform, 32f, -134f, 1216f, 554f);

            Image tableHeaderBg = CreateCyberPanel(tableBox.transform, "LbTableHeader", SurfaceLowest);
            PlaceTopLeft(tableHeaderBg.rectTransform, 16f, -14f, 1184f, 34f);

            widgets.TableHeaderText = CreateTmpText(
                tableHeaderBg.transform, "LbTableHeaderTxt",
                "#<pos=6%>Tay đua<pos=34%>Tổng thời gian<pos=58%>Vòng nhanh<pos=89%>Xếp hạng",
                FontCaption, TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, fontOverride);
            StretchFill(widgets.TableHeaderText.rectTransform, 14f, 2f);

            widgets.EmptyStateText = CreateTmpText(
                tableBox.transform, "LbEmptyText",
                "Chưa có kỷ lục cho bản đồ này — hãy hoàn thành một chặng đua!",
                FontBody, TextMuted, TextAlignmentOptions.Center, FontStyles.Normal, fontOverride, wrap: true);
            PlaceTop(widgets.EmptyStateText.rectTransform, -240f, 820f, 60f);
            widgets.EmptyStateText.gameObject.SetActive(false);

            for (int i = 0; i < LeaderboardService.MaxEntriesPerMap; i++)
            {
                Image rowBg = CreateCyberPanel(tableBox.transform, $"LbRowBg_{i}", SurfaceContainer);
                PlaceTopLeft(rowBg.rectTransform, 16f, -56f - i * 48f, 1184f, 42f);

                TMP_Text rowTxt = CreateTmpText(
                    rowBg.transform, $"LbRowTxt_{i}", "",
                    FontCaption, TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, fontOverride);
                PlaceTopLeft(rowTxt.rectTransform, 14f, -6f, 960f, 30f);

                TMP_Text newBadgeTxt = CreateTmpText(
                    rowBg.transform, $"LbNewBadge_{i}", "★ MỚI",
                    FontCaption, SafetyAmber, TextAlignmentOptions.Center, FontStyles.Bold, fontOverride);
                PlaceTopRight(newBadgeTxt.rectTransform, -104f, -6f, 76f, 30f);
                newBadgeTxt.gameObject.SetActive(false);

                Image gradeBg = CreateCyberPanel(rowBg.transform, $"LbGradeBg_{i}", SurfaceHigh);
                PlaceTopRight(gradeBg.rectTransform, -14f, -6f, 82f, 30f);

                TMP_Text gradeTxt = CreateTmpText(
                    gradeBg.transform, $"LbGradeTxt_{i}", "",
                    FontCaption, ElectricCyan, TextAlignmentOptions.Center, FontStyles.Bold, fontOverride);
                StretchFill(gradeTxt.rectTransform, 4f, 2f);

                rowBg.gameObject.SetActive(false);
                widgets.Rows.Add(new LeaderboardRowWidgets
                {
                    RowBg = rowBg,
                    RowText = rowTxt,
                    NewBadgeText = newBadgeTxt,
                    GradeBadgeBg = gradeBg,
                    GradeBadgeText = gradeTxt
                });
            }

            root.SetActive(false);
            return widgets;
        }

        public static string FormatCleanMapTabLabel(string displayName)
        {
            if (string.IsNullOrWhiteSpace(displayName)) return "Đường đua";
            string clean = displayName
                .Replace(" Đêm Neon", " Đêm")
                .Replace(" Neon", string.Empty)
                .Replace("Neon", string.Empty)
                .Trim();
            if (clean.Length > 18)
            {
                clean = clean.Substring(0, 17) + "…";
            }
            return clean;
        }

        public static void StretchFill(RectTransform rt, float padX = 0f, float padY = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        public static void PlaceTop(RectTransform rt, float yOffset, float w, float h)
        {
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, yOffset);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static void PlaceTopLeft(RectTransform rt, float x, float yOffset, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, yOffset);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static void PlaceTopRight(RectTransform rt, float xOffset, float yOffset, float w, float h)
        {
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(xOffset, yOffset);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static void PlaceBottomStretch(RectTransform rt, float height)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = new Vector2(0f, height);
        }

        /// <summary>
        /// Tạo khung nội dung an toàn 1280x720 căn giữa màn hình để giao diện không bao giờ bị cắt
        /// hoặc đè lên thanh đáy trên màn hình siêu rộng (21:9) hay tỉ lệ 4:3.
        /// </summary>
        public static RectTransform CreateCenteredSafeFrame(Transform parent, string name, float width = 1280f, float height = 720f)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(width, height);
            return rt;
        }

        /// <summary>
        /// Tạo khung căn giữa bên trong thanh tiêu đề kéo dài toàn màn hình.
        /// </summary>
        public static RectTransform CreateHeaderInnerContainer(Transform headerParent, string name, float maxWidth = 1280f, float height = 64f)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(headerParent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(maxWidth, height);
            return rt;
        }

        /// <summary>
        /// Định dạng sao độ khó với sao rỗng màu xám trầm để phân biệt tức thì số sao đang bật.
        /// </summary>
        public static string FormatDifficultyStarsRich(int filledStars, int maxStars = 5)
        {
            int clampedMax = Mathf.Clamp(maxStars, 1, 5);
            int clampedFilled = Mathf.Clamp(filledStars, 0, clampedMax);
            int empty = clampedMax - clampedFilled;
            if (empty <= 0) return new string('★', clampedFilled);
            if (clampedFilled <= 0) return $"<color=#4A5A70>{new string('☆', empty)}</color>";
            return $"{new string('★', clampedFilled)}<color=#4A5A70>{new string('☆', empty)}</color>";
        }
    }
}
