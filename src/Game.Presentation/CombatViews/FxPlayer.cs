using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Contracts;
using Game.Core.Events;
using Game.Core.Loop;
using Game.Core.ValueObjects;

namespace Game.Presentation.CombatViews
{
    /// <summary>
    /// Reusable pooled VFX playback request (implements <see cref="IPoolable"/> for zero runtime GC spikes).
    /// </summary>
    public sealed class FxRequest : IPoolable
    {
        public string FxKey { get; private set; } = string.Empty;
        public float WorldX { get; private set; }
        public float WorldY { get; private set; }
        public float DurationSeconds { get; private set; }
        public float ElapsedSeconds { get; private set; }
        public bool IsActive { get; private set; }

        public bool IsFinished => !IsActive || ElapsedSeconds >= DurationSeconds;

        public void Configure(string fxKey, float worldX, float worldY, float durationSeconds)
        {
            if (string.IsNullOrWhiteSpace(fxKey))
            {
                throw new ArgumentException("FxKey must not be empty.", nameof(fxKey));
            }

            if (durationSeconds <= 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(durationSeconds), "Duration must be greater than 0.");
            }

            FxKey = fxKey;
            WorldX = worldX;
            WorldY = worldY;
            DurationSeconds = durationSeconds;
            ElapsedSeconds = 0.0f;
            IsActive = true;
        }

        public void Advance(float deltaTime)
        {
            if (!IsActive || deltaTime <= 0.0f)
            {
                return;
            }

            ElapsedSeconds += deltaTime;
        }

        public void OnSpawn()
        {
            ElapsedSeconds = 0.0f;
            IsActive = true;
        }

        public void OnDespawn()
        {
            FxKey = string.Empty;
            WorldX = 0.0f;
            WorldY = 0.0f;
            DurationSeconds = 0.0f;
            ElapsedSeconds = 0.0f;
            IsActive = false;
        }
    }

    /// <summary>
    /// Thin Game Feel & VFX coordinator (W4.18 — TV1).
    /// Subscribes to <see cref="IGameEventBus"/> for combat events, manages hit-stop timers,
    /// camera shake trauma decay, and recycles <see cref="FxRequest"/> via <see cref="ObjectPool{T}"/>.
    /// </summary>
    public sealed class FxPlayer : IDisposable
    {
        private const int DefaultPoolPrewarm = 16;
        private const int DefaultPoolMaxCapacity = 128;
        private const float DefaultShakeDecayPerSecond = 2.5f;
        private const float KillShakeTrauma = 0.35f;
        private const float KillHitStopSeconds = 0.05f;
        private const float KillFxDurationSeconds = 0.45f;
        private const float ReactionShakeTrauma = 0.55f;
        private const float ReactionHitStopSeconds = 0.08f;
        private const float ReactionFxDurationSeconds = 0.60f;
        private const float MaxTrauma = 1.0f;

        private readonly IGameEventBus _eventBus;
        private readonly ObjectPool<FxRequest> _fxPool;
        private readonly List<FxRequest> _activeEffects = new List<FxRequest>();
        private bool _disposed;

        public float HitStopRemainingSeconds { get; private set; }
        public bool IsHitStopActive => HitStopRemainingSeconds > 0.0f;
        public float CameraShakeTrauma { get; private set; }
        public float CameraShakeIntensity => CameraShakeTrauma * CameraShakeTrauma;
        public int ActiveFxCount => _activeEffects.Count;
        public int PooledIdleFxCount => _fxPool.AvailableCount;
        public int TotalPoolCreatedCount => _fxPool.TotalCreatedCount;
        public IReadOnlyList<FxRequest> ActiveEffects => _activeEffects;

        public FxPlayer(
            IGameEventBus eventBus,
            int poolPrewarm = DefaultPoolPrewarm,
            int poolMaxCapacity = DefaultPoolMaxCapacity)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _fxPool = ObjectPoolFactory.CreatePoolable(() => new FxRequest(), poolPrewarm, poolMaxCapacity);

            _eventBus.Subscribe<EnemyKilledEvent>(HandleEnemyKilled);
            _eventBus.Subscribe<ReactionTriggeredEvent>(HandleReactionTriggered);
        }

        /// <summary>
        /// Triggers an explicit combat hit feel cue (e.g. sword slash, critical impact).
        /// </summary>
        public FxRequest SpawnFx(
            string fxKey,
            float worldX,
            float worldY,
            float durationSeconds,
            float shakeTrauma = 0.0f,
            float hitStopSeconds = 0.0f)
        {
            if (_disposed)
            {
                return null;
            }

            FxRequest request = _fxPool.Rent();
            request.Configure(fxKey, worldX, worldY, durationSeconds);
            _activeEffects.Add(request);

            AddCameraShake(shakeTrauma);
            AddHitStop(hitStopSeconds);
            return request;
        }

        /// <summary>
        /// Advances hit-stop, camera shake decay, and active FX lifetimes; recycles finished FX into the pool.
        /// </summary>
        public void Update(float deltaTime)
        {
            if (_disposed || deltaTime <= 0.0f)
            {
                return;
            }

            if (HitStopRemainingSeconds > 0.0f)
            {
                HitStopRemainingSeconds = Math.Max(0.0f, HitStopRemainingSeconds - deltaTime);
            }

            if (CameraShakeTrauma > 0.0f)
            {
                CameraShakeTrauma = Math.Max(0.0f, CameraShakeTrauma - (DefaultShakeDecayPerSecond * deltaTime));
            }

            for (int i = _activeEffects.Count - 1; i >= 0; i--)
            {
                FxRequest fx = _activeEffects[i];
                fx.Advance(deltaTime);
                if (fx.IsFinished)
                {
                    _activeEffects.RemoveAt(i);
                    _fxPool.Return(fx);
                }
            }
        }

        private void AddCameraShake(float trauma)
        {
            if (trauma <= 0.0f)
            {
                return;
            }

            CameraShakeTrauma = Math.Min(MaxTrauma, CameraShakeTrauma + trauma);
        }

        private void AddHitStop(float seconds)
        {
            if (seconds <= 0.0f)
            {
                return;
            }

            HitStopRemainingSeconds = Math.Max(HitStopRemainingSeconds, seconds);
        }

        private void HandleEnemyKilled(EnemyKilledEvent killedEvent)
        {
            if (_disposed || killedEvent == null)
            {
                return;
            }

            GridPos pos = killedEvent.Position;
            SpawnFx("fx_enemy_death", pos.X + 0.5f, pos.Y + 0.5f, KillFxDurationSeconds, KillShakeTrauma, KillHitStopSeconds);
        }

        private void HandleReactionTriggered(ReactionTriggeredEvent reactionEvent)
        {
            if (_disposed || reactionEvent == null)
            {
                return;
            }

            string fxKey = $"fx_reaction_{reactionEvent.Type.ToString().ToLowerInvariant()}";
            GridPos origin = reactionEvent.Origin;
            SpawnFx(fxKey, origin.X + 0.5f, origin.Y + 0.5f, ReactionFxDurationSeconds, ReactionShakeTrauma, ReactionHitStopSeconds);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _eventBus.Unsubscribe<EnemyKilledEvent>(HandleEnemyKilled);
            _eventBus.Unsubscribe<ReactionTriggeredEvent>(HandleReactionTriggered);

            for (int i = _activeEffects.Count - 1; i >= 0; i--)
            {
                _fxPool.Return(_activeEffects[i]);
            }

            _activeEffects.Clear();
        }
    }
}
