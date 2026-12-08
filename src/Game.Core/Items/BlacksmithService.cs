using System;
using Game.Core.Contracts;

namespace Game.Core.Items
{
    public sealed class ItemUpgradedEvent
    {
        public string ItemName { get; }
        public int NewTier { get; }
        public int GoldSpent { get; }

        public ItemUpgradedEvent(string itemName, int newTier, int goldSpent)
        {
            ItemName = itemName;
            NewTier = newTier;
            GoldSpent = goldSpent;
        }
    }

    /// <summary>
    /// Dungeon blacksmith service allowing players to forge-upgrade equipped weapons and armor
    /// using gold from <see cref="Wallet"/>, capped at <see cref="MaxUpgradeTier"/> for balance.
    /// </summary>
    public sealed class BlacksmithService
    {
        public const int MaxUpgradeTier = 5;
        public const int BaseUpgradeCost = 30;
        public const int WeaponDamagePerTier = 2;
        public const int ArmorBonusPerTier = 2;

        private readonly IGameEventBus _eventBus;
        private int _weaponTier;
        private int _armorTier;

        public int WeaponTier => _weaponTier;
        public int ArmorTier => _armorTier;

        public BlacksmithService(IGameEventBus eventBus = null)
        {
            _eventBus = eventBus;
        }

        public int GetNextWeaponUpgradeCost() => BaseUpgradeCost * (_weaponTier + 1);
        public int GetNextArmorUpgradeCost() => BaseUpgradeCost * (_armorTier + 1);

        /// <summary>
        /// Upgrades the currently equipped weapon by adding a <see cref="SharpnessEnchantment"/>
        /// or forging an upgraded weapon tier while preserving base item identity.
        /// </summary>
        public bool TryUpgradeWeapon(EquipmentSlots equipment, Wallet wallet)
        {
            if (equipment == null) throw new ArgumentNullException(nameof(equipment));
            if (wallet == null) throw new ArgumentNullException(nameof(wallet));

            if (!equipment.HasWeapon || _weaponTier >= MaxUpgradeTier)
            {
                return false;
            }

            int cost = GetNextWeaponUpgradeCost();
            if (!wallet.TrySpend(cost))
            {
                return false;
            }

            Weapon current = equipment.WeaponItem;
            int nextTier = _weaponTier + 1;
            var forged = new Weapon(
                $"{StripTierSuffix(current.Name)} +{nextTier}",
                current.BaseDamage + WeaponDamagePerTier,
                current.DamageType,
                current.CritChance,
                current.IsBlunt,
                current.Rarity);

            equipment.EquipWeapon(forged);
            _weaponTier = nextTier;
            _eventBus?.Publish(new ItemUpgradedEvent(forged.Name, nextTier, cost));
            return true;
        }

        /// <summary>
        /// Upgrades the currently equipped armor by +2 defense (capped at <see cref="Armor.MaxArmorValue"/>).
        /// </summary>
        public bool TryUpgradeArmor(EquipmentSlots equipment, Wallet wallet)
        {
            if (equipment == null) throw new ArgumentNullException(nameof(equipment));
            if (wallet == null) throw new ArgumentNullException(nameof(wallet));

            if (equipment.Armor == null || _armorTier >= MaxUpgradeTier)
            {
                return false;
            }

            if (equipment.Armor.ArmorValue + ArmorBonusPerTier > Armor.MaxArmorValue)
            {
                return false;
            }

            int cost = GetNextArmorUpgradeCost();
            if (!wallet.TrySpend(cost))
            {
                return false;
            }

            Armor current = equipment.Armor;
            int nextTier = _armorTier + 1;
            var forged = new Armor(
                $"{StripTierSuffix(current.Name)} +{nextTier}",
                current.ArmorValue + ArmorBonusPerTier,
                current.Rarity);

            equipment.EquipArmor(forged);
            _armorTier = nextTier;
            _eventBus?.Publish(new ItemUpgradedEvent(forged.Name, nextTier, cost));
            return true;
        }

        public void ResetTiers()
        {
            _weaponTier = 0;
            _armorTier = 0;
        }

        private static string StripTierSuffix(string name)
        {
            int idx = name.LastIndexOf(" +", StringComparison.Ordinal);
            return idx > 0 ? name.Substring(0, idx) : name;
        }
    }
}
