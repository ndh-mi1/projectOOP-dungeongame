using System;
using Game.Core.Combat;
using Game.Core.Contracts;
using Game.Core.Events;
using Game.Core.Items;
using Game.Core.Storage;
using Game.Presentation.UI;

namespace Game.Presentation.Audio
{
    /// <summary>
    /// Low-level audio playback abstraction (DIP) implemented by Unity's AudioSource bridge.
    /// Allows <see cref="AudioManager"/> to be fully unit-tested without UnityEngine.
    /// </summary>
    public interface IAudioOutput
    {
        void PlayBgm(string trackKey, float volume);
        void StopBgm();
        void PlaySfx(string clipKey, float volume);
    }

    /// <summary>
    /// Observer-driven audio coordinator with persistent volume configuration (Checklist 2.1).
    /// Maps gameplay events from TV1 and TV2 onto the locked CC0 audio keys in <c>assets_src/_audio_cc0/</c>.
    /// </summary>
    public sealed class AudioManager : IDisposable
    {
        private readonly IAudioOutput _output;
        private readonly GameConfigLoader _configLoader;
        private readonly IGameEventBus _eventBus;
        private readonly GameConfig _config;
        private bool _disposed;

        public float MasterVolume => _config.MasterVolume;
        public float BgmVolume => _config.BgmVolume;
        public float SfxVolume => _config.SfxVolume;
        public float EffectiveBgmVolume => _config.MasterVolume * _config.BgmVolume;
        public float EffectiveSfxVolume => _config.MasterVolume * _config.SfxVolume;
        public string CurrentBgmTrack { get; private set; } = string.Empty;

        public AudioManager(
            IAudioOutput output,
            GameConfigLoader configLoader,
            IGameEventBus eventBus = null)
        {
            _output = output ?? throw new ArgumentNullException(nameof(output));
            _configLoader = configLoader ?? throw new ArgumentNullException(nameof(configLoader));
            _eventBus = eventBus;
            _config = _configLoader.LoadOrDefault();

            if (_eventBus != null)
            {
                _eventBus.Subscribe<EnemyKilledEvent>(HandleEnemyKilled);
                _eventBus.Subscribe<ReactionTriggeredEvent>(HandleReaction);
                _eventBus.Subscribe<ShopPurchaseEvent>(HandleShopPurchase);
                _eventBus.Subscribe<LootSpawnedEvent>(HandleLootSpawned);
                _eventBus.Subscribe<ScreenChangedEvent>(HandleScreenChanged);
            }
        }

        public void SetMasterVolume(float volume)
        {
            _config.MasterVolume = Clamp01(volume);
            PersistAndRefreshBgm();
        }

        public void SetBgmVolume(float volume)
        {
            _config.BgmVolume = Clamp01(volume);
            PersistAndRefreshBgm();
        }

        public void SetSfxVolume(float volume)
        {
            _config.SfxVolume = Clamp01(volume);
            _configLoader.Save(_config);
        }

        public void PlayBiomeBgm(string biome)
        {
            string track = MapBiomeToBgmKey(biome);
            CurrentBgmTrack = track;
            _output.PlayBgm(track, EffectiveBgmVolume);
        }

        public void StopBgm()
        {
            CurrentBgmTrack = string.Empty;
            _output.StopBgm();
        }

        public void PlaySfx(string clipKey)
        {
            if (string.IsNullOrWhiteSpace(clipKey)) return;
            _output.PlaySfx(clipKey, EffectiveSfxVolume);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_eventBus != null)
            {
                _eventBus.Unsubscribe<EnemyKilledEvent>(HandleEnemyKilled);
                _eventBus.Unsubscribe<ReactionTriggeredEvent>(HandleReaction);
                _eventBus.Unsubscribe<ShopPurchaseEvent>(HandleShopPurchase);
                _eventBus.Unsubscribe<LootSpawnedEvent>(HandleLootSpawned);
                _eventBus.Unsubscribe<ScreenChangedEvent>(HandleScreenChanged);
            }
        }

        private void PersistAndRefreshBgm()
        {
            _configLoader.Save(_config);
            if (!string.IsNullOrEmpty(CurrentBgmTrack))
            {
                _output.PlayBgm(CurrentBgmTrack, EffectiveBgmVolume);
            }
        }

        private void HandleEnemyKilled(EnemyKilledEvent evt) => PlaySfx("sfx_enemy_death");
        private void HandleShopPurchase(ShopPurchaseEvent evt) => PlaySfx("sfx_coin_pickup");
        private void HandleLootSpawned(LootSpawnedEvent evt) => PlaySfx("sfx_pickup");
        private void HandleScreenChanged(ScreenChangedEvent evt) => PlaySfx("sfx_button_click");

        private void HandleReaction(ReactionTriggeredEvent evt)
        {
            if (evt == null) return;

            switch (evt.Type)
            {
                case ReactionType.Extinguish:
                    PlaySfx("sfx_steam");
                    break;
                case ReactionType.Electrocute:
                    PlaySfx("sfx_lightning_zap");
                    break;
                case ReactionType.Shatter:
                    PlaySfx("sfx_ice_break");
                    break;
                case ReactionType.Combustion:
                    PlaySfx("sfx_explosion_boom");
                    break;
                case ReactionType.Solidify:
                    PlaySfx("sfx_heavy_impact");
                    break;
            }
        }

        private static string MapBiomeToBgmKey(string biome)
        {
            if (string.IsNullOrWhiteSpace(biome)) return "bgm_crypt";

            switch (biome.Trim().ToLowerInvariant())
            {
                case "forge":
                    return "bgm_forge";
                case "fungal":
                    return "bgm_fungal";
                case "boss":
                    return "bgm_boss";
                default:
                    return "bgm_crypt";
            }
        }

        private static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value < 0.0f) return 0.0f;
            if (value > 1.0f) return 1.0f;
            return value;
        }
    }
}
