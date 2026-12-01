using System;
using System.Collections.Generic;
using Game.Core.Entities;

namespace Game.Presentation.CombatViews
{
    /// <summary>
    /// Immutable visual snapshot emitted by <see cref="ActorView"/> for Unity SpriteRenderer binding.
    /// </summary>
    public sealed class ActorRenderSnapshot
    {
        public string EntityKey { get; }
        public float PositionX { get; }
        public float PositionY { get; }
        public string Facing { get; }
        public string AnimationKey { get; }
        public SpriteClipInfo Clip { get; }
        public bool FlipX { get; }
        public bool IsInvulnerableFlash { get; }
        public float HealthRatio { get; }

        public ActorRenderSnapshot(
            string entityKey,
            float positionX,
            float positionY,
            string facing,
            string animationKey,
            SpriteClipInfo clip,
            bool flipX,
            bool isInvulnerableFlash,
            float healthRatio)
        {
            EntityKey = entityKey;
            PositionX = positionX;
            PositionY = positionY;
            Facing = facing;
            AnimationKey = animationKey;
            Clip = clip;
            FlipX = flipX;
            IsInvulnerableFlash = isInvulnerableFlash;
            HealthRatio = healthRatio;
        }
    }

    /// <summary>
    /// Thin presentation adapter mapping a <see cref="Game.Core.Entities.Actor"/> state
    /// to sprite clips provided by <see cref="ISpriteFrameProvider"/>.
    /// Contains zero gameplay rules and zero type-checking downcasts.
    /// </summary>
    public sealed class ActorView
    {
        private const float MovementEpsilon = 0.0001f;
        private const string DefaultFacing = "down";
        private const string DefaultAnimation = "idle";

        private static readonly Dictionary<string, string> StateToAnimationMap =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Idle", "idle" },
                { "Move", "walk" },
                { "Attack", "attack" },
                { "Hurt", "hurt" },
                { "Stunned", "stunned" },
                { "Dead", "death" }
            };

        private readonly Actor _actor;
        private readonly ISpriteFrameProvider _spriteProvider;

        private float _lastX;
        private float _lastY;
        private string _currentFacing = DefaultFacing;

        public string EntityKey { get; }
        public string CurrentFacing => _currentFacing;
        public ActorRenderSnapshot LastSnapshot { get; private set; }

        public ActorView(Actor actor, string entityKey, ISpriteFrameProvider spriteProvider)
        {
            _actor = actor ?? throw new ArgumentNullException(nameof(actor));
            _spriteProvider = spriteProvider ?? throw new ArgumentNullException(nameof(spriteProvider));

            if (string.IsNullOrWhiteSpace(entityKey))
            {
                throw new ArgumentException("EntityKey must not be empty.", nameof(entityKey));
            }

            EntityKey = entityKey;
            _lastX = actor.PositionX;
            _lastY = actor.PositionY;
        }

        /// <summary>
        /// Synchronizes visual state from the underlying <see cref="Actor"/> without mutating Core state.
        /// </summary>
        public ActorRenderSnapshot SyncView()
        {
            float dx = _actor.PositionX - _lastX;
            float dy = _actor.PositionY - _lastY;

            UpdateFacingFromDelta(dx, dy);
            _lastX = _actor.PositionX;
            _lastY = _actor.PositionY;

            string stateName = _actor.StateMachine.CurrentState.StateName;
            string animationKey = ResolveAnimationKey(stateName, dx, dy);

            _spriteProvider.TryGetClip(EntityKey, _currentFacing, animationKey, out SpriteClipInfo clip);
            if (clip == null && !string.Equals(animationKey, DefaultAnimation, StringComparison.OrdinalIgnoreCase))
            {
                _spriteProvider.TryGetClip(EntityKey, _currentFacing, DefaultAnimation, out clip);
            }

            bool flipX = clip != null && clip.MirrorForLeft;
            bool isInvulnerableFlash = !_actor.IsDead && !_actor.StateMachine.CanTakeDamage;
            float healthRatio = _actor.MaxHealth > 0
                ? (float)_actor.CurrentHealth / _actor.MaxHealth
                : 0.0f;

            LastSnapshot = new ActorRenderSnapshot(
                EntityKey,
                _actor.PositionX,
                _actor.PositionY,
                _currentFacing,
                animationKey,
                clip,
                flipX,
                isInvulnerableFlash,
                healthRatio);

            return LastSnapshot;
        }

        private void UpdateFacingFromDelta(float dx, float dy)
        {
            float absX = Math.Abs(dx);
            float absY = Math.Abs(dy);

            if (absX < MovementEpsilon && absY < MovementEpsilon)
            {
                return;
            }

            if (absX >= absY)
            {
                _currentFacing = dx < 0.0f ? "left" : "side";
            }
            else
            {
                _currentFacing = dy > 0.0f ? "up" : "down";
            }
        }

        private static string ResolveAnimationKey(string stateName, float dx, float dy)
        {
            if (string.Equals(stateName, "Idle", StringComparison.OrdinalIgnoreCase) &&
                (Math.Abs(dx) >= MovementEpsilon || Math.Abs(dy) >= MovementEpsilon))
            {
                return "walk";
            }

            if (StateToAnimationMap.TryGetValue(stateName ?? string.Empty, out string mapped))
            {
                return mapped;
            }

            return DefaultAnimation;
        }
    }
}
