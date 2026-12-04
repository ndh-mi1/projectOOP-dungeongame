using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using Game.Core.Contracts;
using Game.Core.Exceptions;
using Game.Core.Items;
using Game.Core.ValueObjects;

namespace Game.Core.Storage
{
    [DataContract]
    public sealed class LevelCatalogData
    {
        [DataMember] public int SchemaVersion { get; set; } = 1;
        [DataMember] public List<LevelDefinition> Levels { get; set; } = new List<LevelDefinition>();

        public void Validate()
        {
            if (Levels == null || Levels.Count == 0)
            {
                throw new InvalidConfigDataException("Level catalog must contain at least 1 level definition.");
            }

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (LevelDefinition level in Levels)
            {
                if (level == null)
                {
                    throw new InvalidConfigDataException("Null level entry in level catalog.");
                }

                level.Validate();
                if (!seenIds.Add(level.Id))
                {
                    throw new InvalidConfigDataException($"Duplicate level ID '{level.Id}'.");
                }
            }
        }
    }

    [DataContract]
    public sealed class LevelDefinition
    {
        [DataMember] public string Id { get; set; }
        [DataMember] public int FloorNumber { get; set; }
        [DataMember] public string Name { get; set; }
        [DataMember] public string Mode { get; set; } = "Story";
        [DataMember] public string Biome { get; set; } = "Crypt";
        [DataMember] public int Width { get; set; } = 50;
        [DataMember] public int Height { get; set; } = 50;
        [DataMember] public int MaxBspDepth { get; set; } = 4;
        [DataMember] public int EnemyBudget { get; set; } = 6;
        [DataMember] public bool HasBoss { get; set; }
        [DataMember] public string BossType { get; set; }
        [DataMember] public float HazardDensity { get; set; }

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(Id) || string.IsNullOrWhiteSpace(Name))
            {
                throw new InvalidConfigDataException("Level Id and Name are required.");
            }

            if (FloorNumber < 1 || Width < 15 || Height < 15 || MaxBspDepth < 2 || EnemyBudget < 0)
            {
                throw new InvalidConfigDataException($"Invalid dimensions or budget on level '{Id}'.");
            }

            if (HazardDensity < 0.0f || HazardDensity > 0.5f)
            {
                throw new InvalidConfigDataException($"HazardDensity on level '{Id}' must be in [0.0, 0.5].");
            }
        }
    }

    [DataContract]
    public sealed class BalancingCatalogData
    {
        [DataMember] public int SchemaVersion { get; set; } = 1;
        [DataMember] public List<EnemyBalanceEntry> Enemies { get; set; } = new List<EnemyBalanceEntry>();
        [DataMember] public List<ItemBalanceEntry> Items { get; set; } = new List<ItemBalanceEntry>();

        public void Validate()
        {
            if (Enemies == null || Enemies.Count == 0)
            {
                throw new InvalidConfigDataException("Balancing catalog must define at least 1 enemy.");
            }

            if (Items == null || Items.Count == 0)
            {
                throw new InvalidConfigDataException("Balancing catalog must define at least 1 item.");
            }

            foreach (EnemyBalanceEntry enemy in Enemies)
            {
                if (enemy == null || string.IsNullOrWhiteSpace(enemy.EnemyType) || enemy.MaxHealth < 1 || enemy.BaseSpeed <= 0.0f)
                {
                    throw new InvalidConfigDataException("Invalid enemy entry in balancing catalog.");
                }
            }

            foreach (ItemBalanceEntry item in Items)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.Id) || string.IsNullOrWhiteSpace(item.Kind) || item.ShopPrice < 1)
                {
                    throw new InvalidConfigDataException("Invalid item entry in balancing catalog.");
                }
            }
        }
    }

    [DataContract]
    public sealed class EnemyBalanceEntry
    {
        [DataMember] public string EnemyType { get; set; }
        [DataMember] public string AIBehavior { get; set; }
        [DataMember] public int MaxHealth { get; set; }
        [DataMember] public float BaseSpeed { get; set; }
        [DataMember] public int ContactDamage { get; set; }
        [DataMember] public int ExperienceReward { get; set; }
        [DataMember] public bool IsBoss { get; set; }
    }

    [DataContract]
    public sealed class ItemBalanceEntry
    {
        [DataMember] public string Id { get; set; }
        [DataMember] public string Kind { get; set; }
        [DataMember] public string Name { get; set; }
        [DataMember] public int Rarity { get; set; }
        [DataMember] public int PrimaryValue { get; set; }
        [DataMember] public int DamageType { get; set; }
        [DataMember] public float CritChance { get; set; }
        [DataMember] public bool IsBlunt { get; set; }
        [DataMember] public int ShopPrice { get; set; }
        [DataMember] public int ShopStock { get; set; } = 1;
    }

    /// <summary>
    /// Loads and validates external 10-PCU level definitions and unified TV1–TV2 balancing tables
    /// without recompiling (Checklist 1.1 &amp; 1.3).
    /// </summary>
    public sealed class ContentCatalogLoader
    {
        private readonly ISaveSerializer _serializer;

        public ContentCatalogLoader(ISaveSerializer serializer)
        {
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        }

        public LevelCatalogData ParseLevels(string jsonPayload)
        {
            if (string.IsNullOrWhiteSpace(jsonPayload))
            {
                throw new InvalidConfigDataException("Levels JSON payload is empty.");
            }

            LevelCatalogData catalog;
            try
            {
                catalog = _serializer.Deserialize<LevelCatalogData>(jsonPayload);
            }
            catch (Exception ex)
            {
                throw new InvalidConfigDataException($"Failed to parse levels JSON: {ex.Message}", ex);
            }

            if (catalog == null)
            {
                throw new InvalidConfigDataException("Levels catalog deserialized to null.");
            }

            catalog.Validate();
            return catalog;
        }

        public BalancingCatalogData ParseBalancing(string jsonPayload)
        {
            if (string.IsNullOrWhiteSpace(jsonPayload))
            {
                throw new InvalidConfigDataException("Balancing JSON payload is empty.");
            }

            BalancingCatalogData catalog;
            try
            {
                catalog = _serializer.Deserialize<BalancingCatalogData>(jsonPayload);
            }
            catch (Exception ex)
            {
                throw new InvalidConfigDataException($"Failed to parse balancing JSON: {ex.Message}", ex);
            }

            if (catalog == null)
            {
                throw new InvalidConfigDataException("Balancing catalog deserialized to null.");
            }

            catalog.Validate();
            return catalog;
        }

        /// <summary>
        /// Builds <see cref="ShopOffer"/> instances directly from external balancing JSON.
        /// Changing item prices or stats in JSON updates the shop immediately without recompiling.
        /// </summary>
        public static List<ShopOffer> BuildShopOffers(BalancingCatalogData balancing)
        {
            if (balancing == null)
            {
                throw new ArgumentNullException(nameof(balancing));
            }

            var offers = new List<ShopOffer>();
            foreach (ItemBalanceEntry entry in balancing.Items)
            {
                ItemBalanceEntry captured = entry;
                offers.Add(new ShopOffer(
                    captured.Id,
                    captured.Name,
                    captured.ShopPrice,
                    captured.ShopStock,
                    () => CreateItem(captured)));
            }

            return offers;
        }

        public static Item CreateItem(ItemBalanceEntry entry)
        {
            if (entry == null)
            {
                throw new ArgumentNullException(nameof(entry));
            }

            switch (entry.Kind)
            {
                case "Weapon":
                    return new Weapon(
                        entry.Name,
                        entry.PrimaryValue,
                        (DamageType)entry.DamageType,
                        entry.CritChance,
                        entry.IsBlunt,
                        (ItemRarity)entry.Rarity);
                case "Armor":
                    return new Armor(entry.Name, entry.PrimaryValue, (ItemRarity)entry.Rarity);
                case "HealthPotion":
                    return new HealthPotion(entry.PrimaryValue, (ItemRarity)entry.Rarity);
                case "ManaPotion":
                    return new ManaPotion(entry.PrimaryValue, (ItemRarity)entry.Rarity);
                case "FireScroll":
                    return new EnchantScroll(entry.Name, w => new FireEnchantment(w), (ItemRarity)entry.Rarity);
                case "FrostScroll":
                    return new EnchantScroll(entry.Name, w => new FrostEnchantment(w), (ItemRarity)entry.Rarity);
                default:
                    throw new InvalidConfigDataException($"Unknown item kind '{entry.Kind}' in balancing catalog.");
            }
        }
    }
}
