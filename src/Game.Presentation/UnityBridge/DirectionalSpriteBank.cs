using System;
using System.Collections.Generic;

#if UNITY_5_3_OR_NEWER
using UnityEngine;
#endif

namespace Game.Presentation.UnityBridge
{
#if UNITY_5_3_OR_NEWER
    /// <summary>
    /// Stores normalized 4-direction (down, up, side + flipX) sprite strips across all combat actions
    /// (idle, walk, attack, dash, hurt, death) for a single character or creature.
    /// </summary>
    public sealed class ActorDirectionalClips
    {
        private readonly Dictionary<string, Sprite[]> _clips =
            new Dictionary<string, Sprite[]>(StringComparer.OrdinalIgnoreCase);

        public void AddClip(string direction, string action, Sprite[] frames)
        {
            if (frames == null || frames.Length == 0)
            {
                return;
            }

            _clips[MakeKey(direction, action)] = frames;
        }

        public Sprite[] GetFrames(string direction, string action)
        {
            string normalizedDir = NormalizeDirection(direction);
            if (_clips.TryGetValue(MakeKey(normalizedDir, action), out Sprite[] exact))
            {
                return exact;
            }

            if (_clips.TryGetValue(MakeKey(normalizedDir, "idle"), out Sprite[] dirIdle))
            {
                return dirIdle;
            }

            if (_clips.TryGetValue(MakeKey("down", action), out Sprite[] downAction))
            {
                return downAction;
            }

            if (_clips.TryGetValue(MakeKey("down", "idle"), out Sprite[] downIdle))
            {
                return downIdle;
            }

            return Array.Empty<Sprite>();
        }

        public static string NormalizeDirection(string facing)
        {
            if (string.Equals(facing, "up", StringComparison.OrdinalIgnoreCase)) return "up";
            if (string.Equals(facing, "side", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(facing, "left", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(facing, "right", StringComparison.OrdinalIgnoreCase))
            {
                return "side";
            }

            return "down";
        }

        private static string MakeKey(string direction, string action) => $"{direction}:{action}";
    }

    /// <summary>
    /// Loads and caches uniform 2x2 multi-direction, multi-action sprite sheets from Resources/Art.
    /// Keeps sprite-slicing and lookup logic cleanly separated from <see cref="DungeonRunController"/>.
    /// </summary>
    public sealed class DirectionalSpriteBank
    {
        private static readonly string[] Directions = { "down", "side", "up" };
        private static readonly string[] EnemyActions = { "idle", "walk", "attack", "hurt", "death" };
        private static readonly string[] HeroActions = { "idle", "walk", "attack", "dash", "cast", "interact", "guard", "hurt", "death" };

        private readonly Dictionary<string, ActorDirectionalClips> _bank =
            new Dictionary<string, ActorDirectionalClips>(StringComparer.OrdinalIgnoreCase);

        public ActorDirectionalClips LoadHero(string heroKey)
        {
            return LoadActor(heroKey, $"Art/Heroes/{heroKey}", HeroActions, pivotY: 0.15f);
        }

        public ActorDirectionalClips LoadEnemy(string enemyKey)
        {
            return LoadActor(enemyKey, $"Art/Enemies/{enemyKey}", EnemyActions, pivotY: 0.15f);
        }

        public ActorDirectionalClips Get(string entityKey)
        {
            if (string.IsNullOrWhiteSpace(entityKey))
            {
                return null;
            }

            return _bank.TryGetValue(entityKey, out ActorDirectionalClips clips) ? clips : null;
        }

        public static Sprite[] LoadStripSprites(string resourcePath, float pivotY = 0.15f)
        {
            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null)
            {
                return Array.Empty<Sprite>();
            }

            tex.filterMode = FilterMode.Point;
            int frameHeight = tex.height;
            int frameCount = Math.Max(1, tex.width / Math.Max(1, frameHeight));
            int frameWidth = tex.width / frameCount;
            float ppu = Mathf.Max(32.0f, frameWidth * 0.72f);

            var frames = new Sprite[frameCount];
            for (int i = 0; i < frameCount; i++)
            {
                frames[i] = Sprite.Create(
                    tex,
                    new Rect(i * frameWidth, 0, frameWidth, frameHeight),
                    new Vector2(0.5f, pivotY),
                    ppu);
            }

            return frames;
        }

        private ActorDirectionalClips LoadActor(string key, string folder, string[] actions, float pivotY)
        {
            var clips = new ActorDirectionalClips();
            for (int d = 0; d < Directions.Length; d++)
            {
                string dir = Directions[d];
                for (int a = 0; a < actions.Length; a++)
                {
                    string action = actions[a];
                    Sprite[] frames = LoadStripSprites($"{folder}/{key}_{dir}_{action}", pivotY);
                    if (frames.Length > 0)
                    {
                        clips.AddClip(dir, action, frames);
                    }
                }
            }

            _bank[key] = clips;
            return clips;
        }
    }
#endif
}
