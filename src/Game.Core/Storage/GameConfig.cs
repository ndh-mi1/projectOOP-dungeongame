using System;
using System.Runtime.Serialization;
using Game.Core.Contracts;
using Game.Core.Exceptions;

namespace Game.Core.Storage
{
    /// <summary>
    /// Externalized game configuration shared across TV1 and TV2 (Checklist 2.3).
    /// Uses relative data paths only — zero hard-coded machine paths.
    /// </summary>
    [DataContract]
    public sealed class GameConfig
    {
        [DataMember] public float MasterVolume { get; set; } = 0.8f;
        [DataMember] public float BgmVolume { get; set; } = 0.7f;
        [DataMember] public float SfxVolume { get; set; } = 0.9f;
        [DataMember] public int InventoryCapacity { get; set; } = 12;
        [DataMember] public int DefaultFloorWidth { get; set; } = 60;
        [DataMember] public int DefaultFloorHeight { get; set; } = 60;
        [DataMember] public int PlayerStartMaxHp { get; set; } = 100;
        [DataMember] public int PlayerStartMaxMana { get; set; } = 50;
        [DataMember] public float PlayerBaseSpeed { get; set; } = 5.0f;
        [DataMember] public string DataRelativePath { get; set; } = "StreamingAssets/Data";

        public static GameConfig CreateDefault() => new GameConfig();

        public void Validate()
        {
            ValidateVolume(MasterVolume, nameof(MasterVolume));
            ValidateVolume(BgmVolume, nameof(BgmVolume));
            ValidateVolume(SfxVolume, nameof(SfxVolume));

            if (InventoryCapacity < 1)
            {
                throw new InvalidConfigDataException("InventoryCapacity must be at least 1.");
            }

            if (DefaultFloorWidth < 15 || DefaultFloorHeight < 15)
            {
                throw new InvalidConfigDataException("Default floor dimensions must be at least 15x15.");
            }

            if (PlayerStartMaxHp < 1 || PlayerStartMaxMana < 1 || PlayerBaseSpeed <= 0.0f)
            {
                throw new InvalidConfigDataException("Player starting stats must be positive.");
            }

            if (string.IsNullOrWhiteSpace(DataRelativePath) ||
                DataRelativePath.Contains("..") ||
                DataRelativePath.Contains(":"))
            {
                throw new InvalidConfigDataException("DataRelativePath must be a valid relative path without drive letters or '..'.");
            }
        }

        private static void ValidateVolume(float volume, string fieldName)
        {
            if (float.IsNaN(volume) || volume < 0.0f || volume > 1.0f)
            {
                throw new InvalidConfigDataException($"{fieldName} must be in range [0.0, 1.0].");
            }
        }
    }

    /// <summary>
    /// Loads and persists <see cref="GameConfig"/> through <see cref="ISaveStorage"/>.
    /// </summary>
    public sealed class GameConfigLoader
    {
        public const string StorageKey = "config";

        private readonly ISaveStorage _storage;
        private readonly ISaveSerializer _serializer;

        public GameConfigLoader(ISaveStorage storage, ISaveSerializer serializer)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        }

        public GameConfig LoadOrDefault()
        {
            if (!_storage.Exists(StorageKey))
            {
                return GameConfig.CreateDefault();
            }

            string payload = _storage.Read(StorageKey);
            if (string.IsNullOrWhiteSpace(payload))
            {
                throw new InvalidConfigDataException("Configuration payload is empty.");
            }

            GameConfig config;
            try
            {
                config = _serializer.Deserialize<GameConfig>(payload);
            }
            catch (Exception ex)
            {
                throw new InvalidConfigDataException($"Failed to parse config JSON: {ex.Message}", ex);
            }

            if (config == null)
            {
                throw new InvalidConfigDataException("Deserialized configuration was null.");
            }

            config.Validate();
            return config;
        }

        public void Save(GameConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            config.Validate();
            _storage.Write(StorageKey, _serializer.Serialize(config));
        }
    }
}
