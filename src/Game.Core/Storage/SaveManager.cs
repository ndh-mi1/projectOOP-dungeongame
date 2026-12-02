using System;
using System.Collections.Generic;
using Game.Core.Contracts;
using Game.Core.Entities;
using Game.Core.Exceptions;
using Game.Core.Items;
using Game.Core.ValueObjects;
using Game.Core.World;

namespace Game.Core.Storage
{
    /// <summary>
    /// Coordinates saving, loading, validation, and snapshot mapping across TV1 and TV2 state.
    /// Depends only on <see cref="ISaveStorage"/> and <see cref="ISaveSerializer"/> (DIP).
    /// </summary>
    public sealed class SaveManager
    {
        private const string SlotPrefix = "save_";

        private static readonly Dictionary<string, Func<IWeapon, WeaponDecorator>> EnchantmentRegistry =
            new Dictionary<string, Func<IWeapon, WeaponDecorator>>(StringComparer.OrdinalIgnoreCase)
            {
                { "Fire", w => new FireEnchantment(w) },
                { "Frost", w => new FrostEnchantment(w) },
                { "Venomous", w => new PoisonEnchantment(w) },
                { "Sharp", w => new SharpnessEnchantment(w) }
            };

        private readonly ISaveStorage _storage;
        private readonly ISaveSerializer _serializer;

        public SaveManager(ISaveStorage storage, ISaveSerializer serializer)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        }

        public void Save(string slotName, GameSaveData data)
        {
            string key = NormalizeSlotKey(slotName);
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (string.IsNullOrWhiteSpace(data.SavedAtUtcIso))
            {
                data.SavedAtUtcIso = DateTime.UtcNow.ToString("O");
            }

            data.Validate(slotName);
            string payload = _serializer.Serialize(data);
            _storage.Write(key, payload);
        }

        public GameSaveData Load(string slotName)
        {
            string key = NormalizeSlotKey(slotName);
            if (!_storage.Exists(key))
            {
                throw new SaveSlotNotFoundException(slotName);
            }

            string payload = _storage.Read(key);
            if (string.IsNullOrWhiteSpace(payload))
            {
                throw new SaveDataCorruptedException(slotName, "Save file payload is empty.");
            }

            GameSaveData data;
            try
            {
                data = _serializer.Deserialize<GameSaveData>(payload);
            }
            catch (Exception ex)
            {
                throw new SaveDataCorruptedException(slotName, $"Failed to parse save data: {ex.Message}", ex);
            }

            if (data == null)
            {
                throw new SaveDataCorruptedException(slotName, "Deserialized save data was null.");
            }

            data.Validate(slotName);
            return data;
        }

        /// <summary>
        /// Safe load that catches missing/corrupted save errors and reports a human-readable message
        /// without crashing gameplay.
        /// </summary>
        public bool TryLoad(string slotName, out GameSaveData data, out string errorMessage)
        {
            try
            {
                data = Load(slotName);
                errorMessage = null;
                return true;
            }
            catch (GameException ex)
            {
                data = null;
                errorMessage = ex.Message;
                return false;
            }
        }

        public bool HasSave(string slotName) => _storage.Exists(NormalizeSlotKey(slotName));

        public bool Delete(string slotName) => _storage.Delete(NormalizeSlotKey(slotName));

        public IReadOnlyList<string> ListSlots()
        {
            var slots = new List<string>();
            foreach (string key in _storage.ListKeys())
            {
                if (key.StartsWith(SlotPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    slots.Add(key.Substring(SlotPrefix.Length));
                }
            }

            return slots.AsReadOnly();
        }

        /// <summary>
        /// Captures a unified snapshot of live TV1 (player, enemies) and TV2 (floor, equipment, inventory) state.
        /// </summary>
        public static GameSaveData CaptureSnapshot(
            RoguePlayer player,
            EquipmentSlots equipment,
            Inventory inventory,
            Floor floor,
            int dungeonSeed,
            IReadOnlyList<Enemy> enemies = null,
            float elapsedSeconds = 0.0f,
            int crystalShards = 0,
            int enemiesDefeated = 0,
            int bossesDefeated = 0,
            int gold = 0)
        {
            if (player == null) throw new ArgumentNullException(nameof(player));
            if (equipment == null) throw new ArgumentNullException(nameof(equipment));
            if (inventory == null) throw new ArgumentNullException(nameof(inventory));
            if (floor == null) throw new ArgumentNullException(nameof(floor));

            var save = new GameSaveData
            {
                SchemaVersion = GameSaveData.CurrentSchemaVersion,
                SavedAtUtcIso = DateTime.UtcNow.ToString("O"),
                FloorNumber = floor.FloorNumber,
                DungeonSeed = dungeonSeed,
                ElapsedSeconds = elapsedSeconds,
                CrystalShardsCollected = crystalShards,
                EnemiesDefeated = enemiesDefeated,
                BossesDefeated = bossesDefeated,
                Gold = gold,
                Player = new PlayerSaveData
                {
                    Name = player.Name,
                    PositionX = player.PositionX,
                    PositionY = player.PositionY,
                    CurrentHealth = player.CurrentHealth,
                    MaxHealth = player.MaxHealth,
                    BaseSpeed = player.BaseSpeed,
                    CurrentMana = player.CurrentMana,
                    MaxMana = player.MaxMana,
                    Level = player.Level,
                    Experience = player.Experience
                },
                Equipment = CaptureEquipment(equipment),
                Inventory = CaptureInventory(inventory),
                Enemies = CaptureEnemies(enemies),
                ClearedRoomIds = CaptureClearedRooms(floor)
            };

            return save;
        }

        /// <summary>
        /// Restores a live <see cref="RoguePlayer"/> from saved player data.
        /// </summary>
        public static RoguePlayer RestorePlayer(PlayerSaveData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));

            var player = new RoguePlayer(
                data.Name,
                data.PositionX,
                data.PositionY,
                data.MaxHealth,
                data.BaseSpeed,
                data.MaxMana);

            int hpMissing = data.MaxHealth - data.CurrentHealth;
            if (hpMissing > 0)
            {
                player.TakeDamage(new DamageInfo(hpMissing, DamageType.Physical));
            }

            int manaMissing = data.MaxMana - data.CurrentMana;
            if (manaMissing > 0)
            {
                player.ConsumeMana(manaMissing);
            }

            if (data.Experience > 0)
            {
                player.GainExperience(data.Experience);
            }

            return player;
        }

        /// <summary>
        /// Restores equipped weapon (with stacked decorators) and armor into <see cref="EquipmentSlots"/>.
        /// </summary>
        public static void RestoreEquipment(EquipmentSaveData data, EquipmentSlots slots)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (slots == null) throw new ArgumentNullException(nameof(slots));

            if (!string.IsNullOrWhiteSpace(data.WeaponName))
            {
                var weapon = new Weapon(
                    data.WeaponName,
                    data.WeaponBaseDamage,
                    (DamageType)data.WeaponDamageType,
                    data.WeaponCritChance,
                    data.WeaponIsBlunt,
                    (ItemRarity)data.WeaponRarity);

                slots.EquipWeapon(weapon);

                if (data.Enchantments != null)
                {
                    foreach (string enchantName in data.Enchantments)
                    {
                        if (EnchantmentRegistry.TryGetValue(enchantName, out Func<IWeapon, WeaponDecorator> factory))
                        {
                            slots.Enchant(factory);
                        }
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(data.ArmorName))
            {
                slots.EquipArmor(new Armor(data.ArmorName, data.ArmorValue, (ItemRarity)data.ArmorRarity));
            }
        }

        /// <summary>
        /// Restores saved items into an <see cref="Inventory"/>.
        /// </summary>
        public static void RestoreInventory(IReadOnlyList<ItemSaveData> savedItems, Inventory inventory)
        {
            if (savedItems == null) throw new ArgumentNullException(nameof(savedItems));
            if (inventory == null) throw new ArgumentNullException(nameof(inventory));

            inventory.Clear();
            foreach (ItemSaveData dto in savedItems)
            {
                Item restored = DeserializeItem(dto);
                if (restored != null)
                {
                    inventory.AddItem(restored);
                }
            }
        }

        private static EquipmentSaveData CaptureEquipment(EquipmentSlots equipment)
        {
            var dto = new EquipmentSaveData();
            if (equipment.WeaponItem != null)
            {
                dto.WeaponName = equipment.WeaponItem.Name;
                dto.WeaponBaseDamage = equipment.WeaponItem.BaseDamage;
                dto.WeaponDamageType = (int)equipment.WeaponItem.DamageType;
                dto.WeaponCritChance = equipment.WeaponItem.CritChance;
                dto.WeaponIsBlunt = equipment.WeaponItem.IsBlunt;
                dto.WeaponRarity = (int)equipment.WeaponItem.Rarity;
                dto.Enchantments = new List<string>(equipment.ActiveWeapon.EnchantmentNames);
            }

            if (equipment.Armor != null)
            {
                dto.ArmorName = equipment.Armor.Name;
                dto.ArmorValue = equipment.Armor.ArmorValue;
                dto.ArmorRarity = (int)equipment.Armor.Rarity;
            }

            return dto;
        }

        private static List<ItemSaveData> CaptureInventory(Inventory inventory)
        {
            var list = new List<ItemSaveData>();
            foreach (Item item in inventory.Items)
            {
                list.Add(SerializeItem(item));
            }

            return list;
        }

        private static ItemSaveData SerializeItem(Item item)
        {
            ItemDescriptor desc = item.Describe();
            return new ItemSaveData
            {
                Kind = desc.Kind,
                Name = desc.Name,
                Rarity = (int)desc.Rarity,
                PrimaryValue = desc.PrimaryValue,
                DamageType = desc.DamageTypeCode,
                CritChance = desc.CritChance,
                IsBlunt = desc.IsBlunt
            };
        }

        private static Item DeserializeItem(ItemSaveData dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.Kind))
            {
                return null;
            }

            switch (dto.Kind)
            {
                case "Weapon":
                    return new Weapon(
                        dto.Name,
                        dto.PrimaryValue,
                        (DamageType)dto.DamageType,
                        dto.CritChance,
                        dto.IsBlunt,
                        (ItemRarity)dto.Rarity);
                case "Armor":
                    return new Armor(dto.Name, dto.PrimaryValue, (ItemRarity)dto.Rarity);
                case "HealthPotion":
                    return new HealthPotion(dto.PrimaryValue, (ItemRarity)dto.Rarity);
                case "ManaPotion":
                    return new ManaPotion(dto.PrimaryValue, (ItemRarity)dto.Rarity);
                default:
                    return null;
            }
        }

        private static List<EnemySaveData> CaptureEnemies(IReadOnlyList<Enemy> enemies)
        {
            var list = new List<EnemySaveData>();
            if (enemies == null)
            {
                return list;
            }

            foreach (Enemy enemy in enemies)
            {
                if (enemy == null) continue;
                list.Add(new EnemySaveData
                {
                    Name = enemy.Name,
                    PositionX = enemy.PositionX,
                    PositionY = enemy.PositionY,
                    CurrentHealth = enemy.CurrentHealth,
                    MaxHealth = enemy.MaxHealth,
                    BaseSpeed = enemy.BaseSpeed,
                    IsDead = enemy.IsDead,
                    BehaviorName = enemy.CurrentAI?.BehaviorName ?? string.Empty
                });
            }

            return list;
        }

        private static List<int> CaptureClearedRooms(Floor floor)
        {
            var ids = new List<int>();
            foreach (RoomNode room in floor.Rooms)
            {
                if (room.State == RoomState.Cleared)
                {
                    ids.Add(room.Id);
                }
            }

            return ids;
        }

        private static string NormalizeSlotKey(string slotName)
        {
            if (string.IsNullOrWhiteSpace(slotName))
            {
                throw new ArgumentException("Save slot name cannot be empty.", nameof(slotName));
            }

            return SlotPrefix + slotName.Trim();
        }
    }
}
