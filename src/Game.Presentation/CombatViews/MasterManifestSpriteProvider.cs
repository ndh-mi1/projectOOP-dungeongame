using System;
using System.Collections.Generic;

namespace Game.Presentation.CombatViews
{
    /// <summary>
    /// Adapter chuẩn hóa việc tra cứu clip hoạt ảnh từ bộ manifest 2x2 hợp nhất (ASSET_MASTER_MANIFEST.json).
    /// Tự động ánh xạ hướng "left" sang "side" kèm cờ MirrorForLeft = true theo quy ước 3 hướng D/S/U.
    /// </summary>
    public sealed class MasterManifestSpriteProvider : ISpriteFrameProvider
    {
        private readonly Dictionary<string, SpriteClipInfo> _clipsByCompositeKey;
        private readonly HashSet<string> _entityKeys;

        public int RegisteredClipCount => _clipsByCompositeKey.Count;

        public MasterManifestSpriteProvider(IEnumerable<SpriteClipInfo> clips)
        {
            if (clips == null)
            {
                throw new ArgumentNullException(nameof(clips));
            }

            _clipsByCompositeKey = new Dictionary<string, SpriteClipInfo>(StringComparer.OrdinalIgnoreCase);
            _entityKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (SpriteClipInfo clip in clips)
            {
                if (clip == null)
                {
                    continue;
                }

                string compositeKey = BuildKey(clip.EntityKey, clip.Facing, clip.Animation);
                _clipsByCompositeKey[compositeKey] = clip;
                _entityKeys.Add(clip.EntityKey);
            }
        }

        public bool HasEntity(string entityKey)
        {
            return !string.IsNullOrWhiteSpace(entityKey) && _entityKeys.Contains(entityKey);
        }

        public bool TryGetClip(string entityKey, string facing, string animation, out SpriteClipInfo clipInfo)
        {
            clipInfo = null;
            if (string.IsNullOrWhiteSpace(entityKey) ||
                string.IsNullOrWhiteSpace(facing) ||
                string.IsNullOrWhiteSpace(animation))
            {
                return false;
            }

            string normalizedFacing = facing.Trim().ToLowerInvariant();
            if (normalizedFacing == "left")
            {
                if (_clipsByCompositeKey.TryGetValue(BuildKey(entityKey, "side", animation), out SpriteClipInfo sideClip))
                {
                    clipInfo = sideClip.WithMirrorForLeft(true);
                    return true;
                }

                return false;
            }

            return _clipsByCompositeKey.TryGetValue(BuildKey(entityKey, normalizedFacing, animation), out clipInfo);
        }

        private static string BuildKey(string entityKey, string facing, string animation)
        {
            return $"{entityKey.Trim().ToLowerInvariant()}::{facing.Trim().ToLowerInvariant()}::{animation.Trim().ToLowerInvariant()}";
        }
    }
}
