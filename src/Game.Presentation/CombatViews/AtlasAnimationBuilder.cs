using System;
using System.Collections.Generic;

namespace Game.Presentation.CombatViews
{
    /// <summary>
    /// Immutable pixel rectangle describing one frame slice inside a horizontal sprite strip.
    /// </summary>
    public readonly struct SpriteFrameRect
    {
        public int X { get; }
        public int Y { get; }
        public int Width { get; }
        public int Height { get; }
        public int DurationMs { get; }

        public SpriteFrameRect(int x, int y, int width, int height, int durationMs)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
            DurationMs = durationMs;
        }
    }

    /// <summary>
    /// Deterministic animation clip specification produced by <see cref="AtlasAnimationBuilder"/>
    /// for consumption by Unity Editor AnimationClip generation or runtime sprite playback.
    /// </summary>
    public sealed class AnimationClipDescriptor
    {
        public string ClipName { get; }
        public string SheetRelativePath { get; }
        public float SampleRate { get; }
        public bool IsLooping { get; }
        public bool FlipX { get; }
        public int PixelsPerUnit { get; }
        public float PivotX { get; }
        public float PivotY { get; }
        public IReadOnlyList<SpriteFrameRect> Frames { get; }

        public AnimationClipDescriptor(
            string clipName,
            string sheetRelativePath,
            float sampleRate,
            bool isLooping,
            bool flipX,
            int pixelsPerUnit,
            float pivotX,
            float pivotY,
            IReadOnlyList<SpriteFrameRect> frames)
        {
            ClipName = clipName;
            SheetRelativePath = sheetRelativePath;
            SampleRate = sampleRate;
            IsLooping = isLooping;
            FlipX = flipX;
            PixelsPerUnit = pixelsPerUnit;
            PivotX = pivotX;
            PivotY = pivotY;
            Frames = frames ?? Array.Empty<SpriteFrameRect>();
        }
    }

    /// <summary>
    /// Builds deterministic <see cref="AnimationClipDescriptor"/> definitions from <see cref="SpriteClipInfo"/>
    /// metadata (PPU = 32, horizontal strip slicing, looping classification, left-facing mirroring).
    /// Designed to remain 100% testable in headless EditMode without requiring UnityEditor at test time.
    /// </summary>
    public sealed class AtlasAnimationBuilder
    {
        private const int DefaultFrameDurationMs = 125;
        private const float MillisecondsPerSecond = 1000.0f;

        private static readonly HashSet<string> LoopingAnimations =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "idle",
                "walk",
                "move",
                "run",
                "stunned",
                "loop"
            };

        /// <summary>
        /// Builds a single <see cref="AnimationClipDescriptor"/> from a validated <see cref="SpriteClipInfo"/>.
        /// </summary>
        public AnimationClipDescriptor BuildDescriptor(SpriteClipInfo clipInfo)
        {
            if (clipInfo == null)
            {
                throw new ArgumentNullException(nameof(clipInfo));
            }

            var frames = new List<SpriteFrameRect>(clipInfo.FrameCount);
            int totalDurationMs = 0;

            for (int i = 0; i < clipInfo.FrameCount; i++)
            {
                int durationMs = (clipInfo.FrameDurationsMs != null && i < clipInfo.FrameDurationsMs.Count && clipInfo.FrameDurationsMs[i] > 0)
                    ? clipInfo.FrameDurationsMs[i]
                    : DefaultFrameDurationMs;

                totalDurationMs += durationMs;
                frames.Add(new SpriteFrameRect(
                    x: i * clipInfo.FrameWidth,
                    y: 0,
                    width: clipInfo.FrameWidth,
                    height: clipInfo.FrameHeight,
                    durationMs: durationMs));
            }

            float averageDurationMs = (float)totalDurationMs / clipInfo.FrameCount;
            float sampleRate = MillisecondsPerSecond / averageDurationMs;
            bool isLooping = LoopingAnimations.Contains(clipInfo.Animation);
            string clipName = $"{clipInfo.EntityKey}_{clipInfo.Facing}_{clipInfo.Animation}".ToLowerInvariant();

            return new AnimationClipDescriptor(
                clipName,
                clipInfo.SheetRelativePath,
                sampleRate,
                isLooping,
                clipInfo.MirrorForLeft,
                clipInfo.PixelsPerUnit,
                clipInfo.AnchorX,
                clipInfo.AnchorY,
                frames);
        }

        /// <summary>
        /// Builds descriptors for a batch of clips, skipping null entries.
        /// </summary>
        public IReadOnlyList<AnimationClipDescriptor> BuildBatch(IEnumerable<SpriteClipInfo> clips)
        {
            if (clips == null)
            {
                throw new ArgumentNullException(nameof(clips));
            }

            var result = new List<AnimationClipDescriptor>();
            foreach (SpriteClipInfo clip in clips)
            {
                if (clip != null)
                {
                    result.Add(BuildDescriptor(clip));
                }
            }

            return result;
        }
    }
}
