using System;

#if UNITY_5_3_OR_NEWER
using UnityEngine;
#endif

namespace Game.Presentation.UnityBridge
{
#if UNITY_5_3_OR_NEWER
    /// <summary>
    /// Procedural 9-slice Dark/Crystal Fantasy pixel-art UI theme and zero-GC style cache
    /// used by <see cref="DungeonUiOverlay"/>. Uses FilterMode.Point exclusively so every
    /// border, bevel, corner gem, and bar stays razor-sharp at any resolution.
    /// </summary>
    public sealed class PixelUiSkin
    {
        public static readonly Color ColorObsidian = new Color(0.06f, 0.08f, 0.14f, 0.94f);
        public static readonly Color ColorHudBg = new Color(0.05f, 0.07f, 0.12f, 0.88f);
        public static readonly Color ColorInsetBg = new Color(0.03f, 0.05f, 0.09f, 0.95f);
        public static readonly Color ColorOuterBorder = new Color(0.02f, 0.03f, 0.05f, 1.0f);
        public static readonly Color ColorBevelLight = new Color(0.24f, 0.34f, 0.52f, 1.0f);
        public static readonly Color ColorBevelDark = new Color(0.09f, 0.12f, 0.20f, 1.0f);
        public static readonly Color ColorCyanAccent = new Color(0.35f, 0.90f, 1.0f, 1.0f);
        public static readonly Color ColorGoldAccent = new Color(0.96f, 0.80f, 0.38f, 1.0f);
        public static readonly Color ColorCrimson = new Color(0.84f, 0.20f, 0.26f, 1.0f);
        public static readonly Color ColorCrimsonHi = new Color(1.0f, 0.48f, 0.50f, 1.0f);
        public static readonly Color ColorMana = new Color(0.18f, 0.48f, 0.90f, 1.0f);
        public static readonly Color ColorManaHi = new Color(0.48f, 0.76f, 1.0f, 1.0f);
        public static readonly Color ColorBossFill = new Color(0.68f, 0.14f, 0.60f, 1.0f);
        public static readonly Color ColorBossHi = new Color(0.96f, 0.44f, 0.88f, 1.0f);
        public static readonly Color ColorTrailGold = new Color(0.98f, 0.82f, 0.34f, 0.92f);
        public static readonly Color ColorUpgrade = new Color(0.38f, 0.96f, 0.56f, 1.0f);
        public static readonly Color ColorDowngrade = new Color(1.0f, 0.46f, 0.46f, 1.0f);
        public static readonly Color ColorMutedText = new Color(0.66f, 0.72f, 0.82f, 1.0f);

        private readonly Font _font;
        private bool _ready;

        public Texture2D PixelTex { get; private set; }
        public GUIStyle PanelStyle { get; private set; }
        public GUIStyle HudCardStyle { get; private set; }
        public GUIStyle InsetStyle { get; private set; }
        public GUIStyle ActiveSlotStyle { get; private set; }
        public GUIStyle ButtonStyle { get; private set; }
        public GUIStyle PrimaryButtonStyle { get; private set; }
        public GUIStyle DangerButtonStyle { get; private set; }
        public GUIStyle PillButtonStyle { get; private set; }
        public GUIStyle ToastStyle { get; private set; }

        public GUIStyle TitleStyle { get; private set; }
        public GUIStyle HeaderStyle { get; private set; }
        public GUIStyle SubtitleStyle { get; private set; }
        public GUIStyle LabelStyle { get; private set; }
        public GUIStyle LabelCenteredStyle { get; private set; }
        public GUIStyle LabelRightStyle { get; private set; }
        public GUIStyle LabelWrappedStyle { get; private set; }
        public GUIStyle SmallCenteredStyle { get; private set; }
        public GUIStyle SmallLeftStyle { get; private set; }
        public GUIStyle KeycapStyle { get; private set; }

        public PixelUiSkin(Font font)
        {
            _font = font;
        }

        public void EnsureReady()
        {
            if (_ready)
            {
                return;
            }

            PixelTex = MakeSolidTexture(Color.white);

            Texture2D panelTex = BuildFrameTexture(
                ColorObsidian,
                ColorOuterBorder,
                new Color(0.28f, 0.46f, 0.68f, 1.0f),
                ColorBevelDark,
                ColorCyanAccent);

            Texture2D hudTex = BuildFrameTexture(
                ColorHudBg,
                ColorOuterBorder,
                ColorBevelLight,
                ColorBevelDark,
                new Color(0.32f, 0.78f, 0.96f, 0.95f));

            Texture2D insetTex = BuildFrameTexture(
                ColorInsetBg,
                ColorOuterBorder,
                ColorBevelDark,
                new Color(0.16f, 0.22f, 0.34f, 1.0f),
                new Color(0.18f, 0.25f, 0.38f, 1.0f));

            Texture2D activeSlotTex = BuildFrameTexture(
                new Color(0.10f, 0.16f, 0.26f, 0.96f),
                ColorOuterBorder,
                ColorGoldAccent,
                new Color(0.55f, 0.42f, 0.16f, 1.0f),
                ColorCyanAccent);

            Texture2D btnNormal = BuildFrameTexture(
                new Color(0.12f, 0.16f, 0.26f, 0.96f),
                ColorOuterBorder,
                new Color(0.30f, 0.40f, 0.58f, 1.0f),
                new Color(0.07f, 0.09f, 0.16f, 1.0f),
                new Color(0.45f, 0.62f, 0.85f, 1.0f));

            Texture2D btnHover = BuildFrameTexture(
                new Color(0.18f, 0.26f, 0.42f, 0.98f),
                ColorOuterBorder,
                ColorCyanAccent,
                new Color(0.12f, 0.18f, 0.30f, 1.0f),
                ColorGoldAccent);

            Texture2D btnActive = BuildFrameTexture(
                new Color(0.09f, 0.14f, 0.22f, 0.98f),
                ColorOuterBorder,
                ColorBevelDark,
                ColorCyanAccent,
                ColorGoldAccent);

            Texture2D primaryNormal = BuildFrameTexture(
                new Color(0.10f, 0.30f, 0.46f, 0.98f),
                ColorOuterBorder,
                ColorCyanAccent,
                new Color(0.06f, 0.18f, 0.30f, 1.0f),
                ColorGoldAccent);

            Texture2D primaryHover = BuildFrameTexture(
                new Color(0.15f, 0.42f, 0.62f, 1.0f),
                ColorOuterBorder,
                ColorGoldAccent,
                new Color(0.10f, 0.28f, 0.44f, 1.0f),
                Color.white);

            Texture2D dangerNormal = BuildFrameTexture(
                new Color(0.26f, 0.10f, 0.14f, 0.96f),
                ColorOuterBorder,
                new Color(0.68f, 0.26f, 0.32f, 1.0f),
                new Color(0.14f, 0.05f, 0.07f, 1.0f),
                ColorCrimsonHi);

            Texture2D dangerHover = BuildFrameTexture(
                new Color(0.38f, 0.14f, 0.18f, 0.98f),
                ColorOuterBorder,
                ColorCrimsonHi,
                new Color(0.20f, 0.07f, 0.09f, 1.0f),
                ColorGoldAccent);

            Texture2D toastTex = BuildFrameTexture(
                new Color(0.06f, 0.20f, 0.22f, 0.96f),
                ColorOuterBorder,
                new Color(0.32f, 0.88f, 0.78f, 1.0f),
                new Color(0.04f, 0.12f, 0.14f, 1.0f),
                ColorGoldAccent);

            PanelStyle = CreateNineSliceStyle(GUI.skin.box, panelTex, 4, new RectOffset(8, 8, 8, 8));
            HudCardStyle = CreateNineSliceStyle(GUI.skin.box, hudTex, 4, new RectOffset(6, 6, 6, 6));
            InsetStyle = CreateNineSliceStyle(GUI.skin.box, insetTex, 4, new RectOffset(6, 6, 6, 6));
            ActiveSlotStyle = CreateNineSliceStyle(GUI.skin.box, activeSlotTex, 4, new RectOffset(6, 6, 6, 6));

            ButtonStyle = CreateButtonStyle(btnNormal, btnHover, btnActive, Color.white, new Color(1.0f, 0.96f, 0.76f, 1.0f), 19);
            PrimaryButtonStyle = CreateButtonStyle(primaryNormal, primaryHover, btnActive, new Color(0.95f, 0.99f, 1.0f, 1.0f), Color.white, 21);
            DangerButtonStyle = CreateButtonStyle(dangerNormal, dangerHover, dangerNormal, new Color(1.0f, 0.88f, 0.88f, 1.0f), Color.white, 18);
            PillButtonStyle = CreateButtonStyle(btnNormal, btnHover, btnActive, new Color(0.92f, 0.96f, 1.0f, 1.0f), ColorGoldAccent, 15);

            ToastStyle = CreateNineSliceStyle(GUI.skin.box, toastTex, 4, new RectOffset(10, 10, 4, 4));
            ToastStyle.alignment = TextAnchor.MiddleCenter;
            ToastStyle.fontSize = 18;
            ToastStyle.normal.textColor = new Color(0.94f, 1.0f, 0.96f, 1.0f);

            TitleStyle = CreateLabelStyle(TextAnchor.MiddleCenter, 34, FontStyle.Bold, ColorCyanAccent);
            HeaderStyle = CreateLabelStyle(TextAnchor.MiddleCenter, 26, FontStyle.Bold, ColorCyanAccent);
            SubtitleStyle = CreateLabelStyle(TextAnchor.MiddleCenter, 19, FontStyle.Normal, ColorGoldAccent);
            LabelStyle = CreateLabelStyle(TextAnchor.MiddleLeft, 18, FontStyle.Normal, new Color(0.93f, 0.95f, 0.98f, 1.0f));
            LabelCenteredStyle = CreateLabelStyle(TextAnchor.MiddleCenter, 17, FontStyle.Normal, new Color(0.95f, 0.97f, 1.0f, 1.0f));
            LabelRightStyle = CreateLabelStyle(TextAnchor.MiddleRight, 18, FontStyle.Normal, new Color(0.93f, 0.95f, 0.98f, 1.0f));
            LabelWrappedStyle = CreateLabelStyle(TextAnchor.UpperLeft, 16, FontStyle.Normal, new Color(0.90f, 0.93f, 0.97f, 1.0f));
            LabelWrappedStyle.wordWrap = true;
            SmallCenteredStyle = CreateLabelStyle(TextAnchor.MiddleCenter, 14, FontStyle.Normal, new Color(0.92f, 0.95f, 1.0f, 1.0f));
            SmallLeftStyle = CreateLabelStyle(TextAnchor.MiddleLeft, 15, FontStyle.Normal, new Color(0.86f, 0.90f, 0.96f, 1.0f));
            KeycapStyle = CreateLabelStyle(TextAnchor.MiddleCenter, 13, FontStyle.Bold, ColorGoldAccent);

            if (_font != null)
            {
                TitleStyle.font = _font;
                HeaderStyle.font = _font;
                SubtitleStyle.font = _font;
                LabelStyle.font = _font;
                LabelCenteredStyle.font = _font;
                LabelRightStyle.font = _font;
                LabelWrappedStyle.font = _font;
                SmallCenteredStyle.font = _font;
                SmallLeftStyle.font = _font;
                KeycapStyle.font = _font;
                ButtonStyle.font = _font;
                PrimaryButtonStyle.font = _font;
                DangerButtonStyle.font = _font;
                PillButtonStyle.font = _font;
                ToastStyle.font = _font;
            }

            _ready = true;
        }

        public void DrawShadowedLabel(Rect rect, string text, GUIStyle style, Color color)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            Color prev = GUI.color;
            GUI.color = new Color(0.02f, 0.03f, 0.06f, 0.92f * prev.a);
            GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, style);
            GUI.color = new Color(color.r, color.g, color.b, color.a * prev.a);
            GUI.Label(rect, text, style);
            GUI.color = prev;
        }

        public void DrawCrystalBar(
            Rect rect,
            float ratio,
            float trailRatio,
            Color fillColor,
            Color highlightColor,
            string text,
            int segments = 0)
        {
            float clamped = Mathf.Clamp01(ratio);
            float clampedTrail = Mathf.Clamp01(Math.Max(clamped, trailRatio));

            Color prev = GUI.color;
            // Outer dark frame
            GUI.color = ColorOuterBorder;
            GUI.DrawTexture(new Rect(rect.x - 1, rect.y - 1, rect.width + 2, rect.height + 2), PixelTex);

            // Inner track background
            GUI.color = new Color(0.08f, 0.10f, 0.16f, 0.96f);
            GUI.DrawTexture(rect, PixelTex);

            // Trailing damage fill
            if (clampedTrail > clamped)
            {
                GUI.color = ColorTrailGold;
                GUI.DrawTexture(new Rect(rect.x + 1, rect.y + 1, (rect.width - 2) * clampedTrail, rect.height - 2), PixelTex);
            }

            // Active fill + top 2px specular pixel shine
            if (clamped > 0.0f)
            {
                float fillW = Math.Max(2.0f, (rect.width - 2) * clamped);
                GUI.color = fillColor;
                GUI.DrawTexture(new Rect(rect.x + 1, rect.y + 1, fillW, rect.height - 2), PixelTex);

                GUI.color = highlightColor;
                GUI.DrawTexture(new Rect(rect.x + 1, rect.y + 1, fillW, Math.Min(3.0f, rect.height * 0.25f)), PixelTex);
            }

            // Optional crisp vertical tick marks
            if (segments > 1)
            {
                GUI.color = new Color(0.02f, 0.03f, 0.06f, 0.42f);
                for (int s = 1; s < segments; s++)
                {
                    float tx = rect.x + (rect.width * s / segments);
                    GUI.DrawTexture(new Rect(tx, rect.y + 1, 1.0f, rect.height - 2), PixelTex);
                }
            }

            GUI.color = prev;

            if (!string.IsNullOrEmpty(text))
            {
                DrawShadowedLabel(rect, text, LabelCenteredStyle, Color.white);
            }
        }

        public void DrawDivider(float x, float y, float width, Color accent)
        {
            Color prev = GUI.color;
            GUI.color = new Color(accent.r, accent.g, accent.b, 0.35f);
            GUI.DrawTexture(new Rect(x, y, width, 1.0f), PixelTex);
            GUI.color = accent;
            GUI.DrawTexture(new Rect(x + (width * 0.5f) - 14.0f, y - 1.0f, 28.0f, 3.0f), PixelTex);
            GUI.color = prev;
        }

        public void DrawBorderRect(Rect rect, Color color, float thickness = 1.0f)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness), PixelTex);
            GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), PixelTex);
            GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height), PixelTex);
            GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), PixelTex);
            GUI.color = prev;
        }

        /// <summary>
        /// Renders a tactile pixel-art button with a quiet 2px hover lift micro-interaction
        /// and an optional full-colour bespoke PixelLab icon (replacing Unicode emoji).
        /// </summary>
        public bool DrawIconButton(Rect rect, Texture2D icon, string label, GUIStyle style)
        {
            bool hovered = GUI.enabled && rect.Contains(Event.current.mousePosition);
            Rect drawRect = hovered ? new Rect(rect.x, rect.y - 2.0f, rect.width, rect.height) : rect;
            bool clicked = GUI.Button(drawRect, icon != null ? string.Empty : label, style);

            if (icon != null)
            {
                float iconSize = Math.Min(24.0f, drawRect.height - 12.0f);
                Rect iconRect = new Rect(drawRect.x + 14.0f, drawRect.y + ((drawRect.height - iconSize) * 0.5f), iconSize, iconSize);
                GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit);
                Rect textRect = new Rect(drawRect.x + 44.0f, drawRect.y, drawRect.width - 56.0f, drawRect.height);
                DrawShadowedLabel(textRect, label, LabelStyle, hovered ? ColorGoldAccent : Color.white);
            }

            return clicked;
        }

        public Rect GetHoverLiftedCardRect(Rect card, out bool isHovered)
        {
            isHovered = card.Contains(Event.current.mousePosition);
            return isHovered ? new Rect(card.x, card.y - 3.0f, card.width, card.height) : card;
        }

        public void DrawCroppedStripFrame(Rect dest, Texture2D stripSheet, int frameIndex = 0)
        {
            if (stripSheet == null || stripSheet.height <= 0)
            {
                return;
            }

            int cols = Math.Max(1, Mathf.RoundToInt((float)stripSheet.width / stripSheet.height));
            int idx = Mathf.Clamp(frameIndex, 0, cols - 1);
            float uW = 1.0f / cols;
            Rect uv = new Rect(idx * uW, 0.0f, uW, 1.0f);
            GUI.DrawTextureWithTexCoords(dest, stripSheet, uv, true);
        }

        public static Color ResolveRarityColor(string rarity)
        {
            if (string.IsNullOrEmpty(rarity)) return new Color(0.68f, 0.74f, 0.84f, 1.0f);
            if (rarity.IndexOf("Legend", StringComparison.OrdinalIgnoreCase) >= 0) return new Color(1.0f, 0.78f, 0.22f, 1.0f);
            if (rarity.IndexOf("Epic", StringComparison.OrdinalIgnoreCase) >= 0) return new Color(0.78f, 0.44f, 1.0f, 1.0f);
            if (rarity.IndexOf("Rare", StringComparison.OrdinalIgnoreCase) >= 0) return new Color(0.32f, 0.76f, 1.0f, 1.0f);
            if (rarity.IndexOf("Uncommon", StringComparison.OrdinalIgnoreCase) >= 0) return new Color(0.42f, 0.92f, 0.56f, 1.0f);
            return new Color(0.68f, 0.74f, 0.84f, 1.0f);
        }

        private static GUIStyle CreateNineSliceStyle(GUIStyle baseStyle, Texture2D tex, int borderPx, RectOffset padding)
        {
            var s = new GUIStyle(baseStyle)
            {
                border = new RectOffset(borderPx, borderPx, borderPx, borderPx),
                padding = padding
            };
            s.normal.background = tex;
            return s;
        }

        private static GUIStyle CreateButtonStyle(
            Texture2D normalTex,
            Texture2D hoverTex,
            Texture2D activeTex,
            Color normalText,
            Color hoverText,
            int fontSize)
        {
            var s = new GUIStyle(GUI.skin.button)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = fontSize,
                border = new RectOffset(4, 4, 4, 4),
                padding = new RectOffset(8, 8, 4, 4)
            };
            s.normal.background = normalTex;
            s.hover.background = hoverTex;
            s.active.background = activeTex;
            s.normal.textColor = normalText;
            s.hover.textColor = hoverText;
            s.active.textColor = hoverText;
            return s;
        }

        private static GUIStyle CreateLabelStyle(TextAnchor anchor, int fontSize, FontStyle fontStyle, Color color)
        {
            var s = new GUIStyle(GUI.skin.label)
            {
                alignment = anchor,
                fontSize = fontSize,
                fontStyle = fontStyle
            };
            s.normal.textColor = color;
            return s;
        }

        private static Texture2D MakeSolidTexture(Color color)
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// Builds a 16x16 crisp pixel-art 9-slice frame with outer border, directional bevel,
        /// and 2x2 corner studs so panels and buttons scale cleanly without blur.
        /// </summary>
        private static Texture2D BuildFrameTexture(
            Color fill,
            Color outerBorder,
            Color bevelLight,
            Color bevelDark,
            Color cornerAccent)
        {
            const int size = 16;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isOuter = x == 0 || y == 0 || x == size - 1 || y == size - 1;
                    bool isCornerCut = (x == 0 || x == size - 1) && (y == 0 || y == size - 1);
                    bool isInner = !isOuter && (x == 1 || y == 1 || x == size - 2 || y == size - 2);
                    bool isCornerStud = (x == 1 || x == size - 2) && (y == 1 || y == size - 2);

                    Color c;
                    if (isCornerCut)
                    {
                        c = new Color(0.0f, 0.0f, 0.0f, 0.0f);
                    }
                    else if (isOuter)
                    {
                        c = outerBorder;
                    }
                    else if (isCornerStud)
                    {
                        c = cornerAccent;
                    }
                    else if (isInner)
                    {
                        // Unity Texture2D y=0 is bottom, y=size-1 is top
                        bool isTopOrLeft = y == size - 2 || x == 1;
                        c = isTopOrLeft ? bevelLight : bevelDark;
                    }
                    else
                    {
                        c = fill;
                    }

                    tex.SetPixel(x, y, c);
                }
            }

            tex.Apply();
            return tex;
        }
    }
#endif
}
