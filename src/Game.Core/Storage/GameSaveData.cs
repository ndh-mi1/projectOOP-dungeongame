using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using Game.Core.Exceptions;
using Game.Core.Items;
using Game.Core.ValueObjects;

namespace Game.Core.Storage
{
    /// <summary>
    /// Unified save data schema covering both TV1 (player, enemies, run progress)
    /// and TV2 (floor seed, cleared rooms, inventory, equipped items and enchantments).
    /// </summary>
    [DataContract]
    public sealed class GameSaveData
    {
        public const int CurrentSchemaVersion = 1;

        [DataMember] public int SchemaVersion { get; set; } = CurrentSchemaVersion;
        [DataMember] public string SavedAtUtcIso { get; set; }
        [DataMember] public int FloorNumber { get; set; } = 1;
        [DataMember] public int DungeonSeed { get; set; }
        [DataMember] public float ElapsedSeconds { get; set; }
        [DataMember] public int CrystalShardsCollected { get; set; }
        [DataMember] public int EnemiesDefeated { get; set; }
        [DataMember] public int BossesDefeated { get; set; }
        [DataMember] public int Gold { get; set; }
        [DataMember] public PlayerSaveData Player { get; set; }
        [DataMember] public EquipmentSaveData Equipment { get; set; } = new EquipmentSaveData();
        [DataMember] public List<ItemSaveData> Inventory { get; set; } = new List<ItemSaveData>();
        [DataMember] public List<EnemySaveData> Enemies { get; set; } = new List<EnemySaveData>();
        [DataMember] public List<int> ClearedRoomIds { get; set; } = new List<int>();

        /// <summary>
        /// Validates all required fields and domain invariants across TV1 and TV2 state.
        /// Throws <see cref="SaveDataCorruptedException"/> if any field is missing or invalid.
        /// </summary>
        public void Validate(string slotName)
        {
            if (SchemaVersion != CurrentSchemaVersion)
            {
                throw new SaveDataCorruptedException(slotName, $"Unsupported save schema version: {SchemaVersion}.");
            }

            if (FloorNumber < 1)
            {
                throw new SaveDataCorruptedException(slotName, "FloorNumber must be at least 1.");
            }

            if (ElapsedSeconds < 0.0f || float.IsNaN(ElapsedSeconds) || float.IsInfinity(ElapsedSeconds))
            {
                throw new SaveDataCorruptedException(slotName, "ElapsedSeconds must be a non-negative finite number.");
            }

            if (CrystalShardsCollected < 0 || EnemiesDefeated < 0 || BossesDefeated < 0 || Gold < 0)
            {
                throw new SaveDataCorruptedException(slotName, "Progress counters cannot be negative.");
            }

            if (Player == null)
            {
                throw new SaveDataCorruptedException(slotName, "Missing required Player section in save data.");
            }

            Player.Validate(slotName);

            if (Equipment == null)
            {
                throw new SaveDataCorruptedException(slotName, "Missing required Equipment section in save data.");
            }

            if (Equipment.Enchantments != null && Equipment.Enchantments.Count > EquipmentSlots.MaxEnchantments)
            {
                throw new SaveDataCorruptedException(slotName, "Enchantment count exceeds maximum allowed.");
            }

            if (Inventory == null)
            {
                throw new SaveDataCorruptedException(slotName, "Missing required Inventory section in save data.");
            }

            if (Enemies == null)
            {
                throw new SaveDataCorruptedException(slotName, "Missing required Enemies section in save data.");
            }

            foreach (EnemySaveData enemy in Enemies)
            {
                if (enemy == null)
                {
                    throw new SaveDataCorruptedException(slotName, "Null enemy entry in save data.");
                }

                enemy.Validate(slotName);
            }
        }
    }

    [DataContract]
    public sealed class PlayerSaveData
    {
        [DataMember] public string Name { get; set; }
        [DataMember] public float PositionX { get; set; }
        [DataMember] public float PositionY { get; set; }
        [DataMember] public int CurrentHealth { get; set; }
        [DataMember] public int MaxHealth { get; set; }
        [DataMember] public float BaseSpeed { get; set; }
        [DataMember] public int CurrentMana { get; set; }
        [DataMember] public int MaxMana { get; set; }
        [DataMember] public int Level { get; set; } = 1;
        [DataMember] public int Experience { get; set; }

        public void Validate(string slotName)
        {
            if (string.IsNullOrWhiteSpace(Name))
            {
                throw new SaveDataCorruptedException(slotName, "Player name is missing.");
            }

            if (float.IsNaN(PositionX) || float.IsInfinity(PositionX) ||
                float.IsNaN(PositionY) || float.IsInfinity(PositionY))
            {
                throw new SaveDataCorruptedException(slotName, "Player position is invalid.");
            }

            if (MaxHealth < 1 || CurrentHealth < 0 || CurrentHealth > MaxHealth)
            {
                throw new SaveDataCorruptedException(slotName, "Player health invariant violated.");
            }

            if (MaxMana < 1 || CurrentMana < 0 || CurrentMana > MaxMana)
            {
                throw new SaveDataCorruptedException(slotName, "Player mana invariant violated.");
            }

            if (BaseSpeed < 0.0f || Level < 1 || Experience < 0)
            {
                throw new SaveDataCorruptedException(slotName, "Player speed/level/experience invariant violated.");
            }
        }
    }

    [DataContract]
    public sealed class EquipmentSaveData
    {
        [DataMember] public string WeaponName { get; set; }
        [DataMember] public int WeaponBaseDamage { get; set; }
        [DataMember] public int WeaponDamageType { get; set; }
        [DataMember] public float WeaponCritChance { get; set; }
        [DataMember] public bool WeaponIsBlunt { get; set; }
        [DataMember] public int WeaponRarity { get; set; }
        [DataMember] public List<string> Enchantments { get; set; } = new List<string>();
        [DataMember] public string ArmorName { get; set; }
        [DataMember] public int ArmorValue { get; set; }
        [DataMember] public int ArmorRarity { get; set; }
    }

    [DataContract]
    public sealed class ItemSaveData
    {
        [DataMember] public string Kind { get; set; }
        [DataMember] public string Name { get; set; }
        [DataMember] public int Rarity { get; set; }
        [DataMember] public int PrimaryValue { get; set; }
        [DataMember] public int DamageType { get; set; }
        [DataMember] public float CritChance { get; set; }
        [DataMember] public bool IsBlunt { get; set; }
        [DataMember] public string EnchantmentTag { get; set; }
    }

    [DataContract]
    public sealed class EnemySaveData
    {
        [DataMember] public string Name { get; set; }
        [DataMember] public float PositionX { get; set; }
        [DataMember] public float PositionY { get; set; }
        [DataMember] public int CurrentHealth { get; set; }
        [DataMember] public int MaxHealth { get; set; }
        [DataMember] public float BaseSpeed { get; set; }
        [DataMember] public bool IsDead { get; set; }
        [DataMember] public string BehaviorName { get; set; }

        public void Validate(string slotName)
        {
            if (string.IsNullOrWhiteSpace(Name))
            {
                throw new SaveDataCorruptedException(slotName, "Enemy name is missing.");
            }

            if (MaxHealth < 1 || CurrentHealth < 0 || CurrentHealth > MaxHealth)
            {
                throw new SaveDataCorruptedException(slotName, $"Enemy '{Name}' health invariant violated.");
            }
        }
    }
}
