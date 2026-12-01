using System;
using System.Collections.Generic;

namespace Game.Presentation.CombatViews
{
    /// <summary>
    /// DTO bất biến mô tả một clip hoạt ảnh 2D theo chuẩn PPU = 32 và lưới 2x2 trong Atlas JSON.
    /// </summary>
    public sealed class SpriteClipInfo
    {
        public const int DefaultPixelsPerUnit = 32;

        public string EntityKey { get; }
        public string Facing { get; }
        public string Animation { get; }
        public string SheetRelativePath { get; }
        public int FrameWidth { get; }
        public int FrameHeight { get; }
        public int FrameCount { get; }
        public IReadOnlyList<int> FrameDurationsMs { get; }
        public bool MirrorForLeft { get; }
        public float AnchorX { get; }
        public float AnchorY { get; }
        public int PixelsPerUnit { get; }

        public SpriteClipInfo(
            string entityKey,
            string facing,
            string animation,
            string sheetRelativePath,
            int frameWidth,
            int frameHeight,
            int frameCount,
            IReadOnlyList<int> frameDurationsMs,
            bool mirrorForLeft = false,
            float anchorX = 0.5f,
            float anchorY = 0.075f,
            int pixelsPerUnit = DefaultPixelsPerUnit)
        {
            if (string.IsNullOrWhiteSpace(entityKey))
            {
                throw new ArgumentException("EntityKey không được để trống.", nameof(entityKey));
            }

            if (string.IsNullOrWhiteSpace(facing))
            {
                throw new ArgumentException("Facing không được để trống.", nameof(facing));
            }

            if (string.IsNullOrWhiteSpace(animation))
            {
                throw new ArgumentException("Animation không được để trống.", nameof(animation));
            }

            if (string.IsNullOrWhiteSpace(sheetRelativePath))
            {
                throw new ArgumentException("SheetRelativePath không được để trống.", nameof(sheetRelativePath));
            }

            if (frameWidth <= 0 || frameHeight <= 0 || frameCount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(frameCount), "Kích thước khung hình và số frame phải > 0.");
            }

            EntityKey = entityKey;
            Facing = facing;
            Animation = animation;
            SheetRelativePath = sheetRelativePath;
            FrameWidth = frameWidth;
            FrameHeight = frameHeight;
            FrameCount = frameCount;
            FrameDurationsMs = frameDurationsMs ?? Array.Empty<int>();
            MirrorForLeft = mirrorForLeft;
            AnchorX = anchorX;
            AnchorY = anchorY;
            PixelsPerUnit = pixelsPerUnit > 0 ? pixelsPerUnit : DefaultPixelsPerUnit;
        }

        public SpriteClipInfo WithMirrorForLeft(bool mirror)
        {
            return new SpriteClipInfo(
                EntityKey,
                "left",
                Animation,
                SheetRelativePath,
                FrameWidth,
                FrameHeight,
                FrameCount,
                FrameDurationsMs,
                mirror,
                AnchorX,
                AnchorY,
                PixelsPerUnit);
        }
    }
}
