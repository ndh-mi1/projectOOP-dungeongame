using System;
using System.Collections.Generic;
using Game.Presentation.CombatViews;

#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
#endif

namespace Game.Presentation.UnityBridge
{
    /// <summary>
    /// Immutable summary returned after validating or importing animation clips via <see cref="AtlasAnimationBuilder"/>.
    /// </summary>
    public sealed class AtlasImportSummary
    {
        public int DescriptorCount { get; }
        public int TotalFrameCount { get; }
        public int LoopingClipCount { get; }
        public int OneShotClipCount { get; }

        public AtlasImportSummary(int descriptorCount, int totalFrameCount, int loopingClipCount, int oneShotClipCount)
        {
            DescriptorCount = descriptorCount;
            TotalFrameCount = totalFrameCount;
            LoopingClipCount = loopingClipCount;
            OneShotClipCount = oneShotClipCount;
        }
    }

    /// <summary>
    /// Pipeline runner bridging <see cref="AtlasAnimationBuilder"/> to Unity Editor MenuItem generation (W4.10).
    /// Pure summary builder remains 100% testable in headless EditMode without UnityEditor references.
    /// </summary>
    public static class AtlasAnimationImporter
    {
        public static AtlasImportSummary SummarizeDescriptors(IEnumerable<SpriteClipInfo> clips)
        {
            if (clips == null)
            {
                throw new ArgumentNullException(nameof(clips));
            }

            var builder = new AtlasAnimationBuilder();
            IReadOnlyList<AnimationClipDescriptor> descriptors = builder.BuildBatch(clips);

            int totalFrames = 0;
            int loopingCount = 0;
            int oneShotCount = 0;

            for (int i = 0; i < descriptors.Count; i++)
            {
                AnimationClipDescriptor descriptor = descriptors[i];
                totalFrames += descriptor.Frames.Count;
                if (descriptor.IsLooping)
                {
                    loopingCount++;
                }
                else
                {
                    oneShotCount++;
                }
            }

            return new AtlasImportSummary(descriptors.Count, totalFrames, loopingCount, oneShotCount);
        }

#if UNITY_EDITOR
        [MenuItem("Crystal Depths/Validate Atlas Animation Pipeline")]
        public static void ValidatePipelineMenu()
        {
            var sampleClips = new List<SpriteClipInfo>
            {
                new SpriteClipInfo("knight", "down", "idle", "heroes/knight_down_idle.png", 64, 64, 4, new[] { 150, 150, 150, 150 }),
                new SpriteClipInfo("knight", "side", "walk", "heroes/knight_side_walk.png", 64, 64, 6, new[] { 100, 100, 100, 100, 100, 100 }),
                new SpriteClipInfo("knight", "down", "attack", "heroes/knight_down_attack.png", 64, 64, 4, new[] { 80, 80, 80, 80 })
            };

            AtlasImportSummary summary = SummarizeDescriptors(sampleClips);
            Debug.Log($"[Crystal Depths] AtlasAnimationPipeline validated: {summary.DescriptorCount} clips, {summary.TotalFrameCount} frames ({summary.LoopingClipCount} loop / {summary.OneShotClipCount} one-shot).");
        }
#endif
    }
}
