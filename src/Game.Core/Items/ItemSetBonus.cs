using System;
using System.Collections.Generic;
using Game.Core.ValueObjects;

namespace Game.Core.Items
{
    public enum EquipmentSetKind
    {
        CrystalResonance = 0,
        PyromancerFury = 1,
        CryoShatterMastery = 2,
        VenomStalker = 3
    }

    /// <summary>
    /// Represents an active equipment synergy bonus unlocked by combining specific weapons,
    /// enchantments, armors, and relics (Checklist 1.3 item combos).
    /// </summary>
    public sealed class ActiveSetBonus
    {
        public EquipmentSetKind Kind { get; }
        public string Name { get; }
        public string Description { get; }
        public int BonusDamage { get; }
        public int BonusArmor { get; }
        public float BonusCritChance { get; }

        public ActiveSetBonus(
            EquipmentSetKind kind,
            string name,
            string description,
            int bonusDamage = 0,
            int bonusArmor = 0,
            float bonusCritChance = 0.0f)
        {
            Kind = kind;
            Name = name;
            Description = description;
            BonusDamage = bonusDamage;
            BonusArmor = bonusArmor;
            BonusCritChance = bonusCritChance;
        }
    }

    /// <summary>
    /// Evaluates cross-slot equipment synergies across <see cref="EquipmentSlots"/> (weapon + decorators + armor)
    /// and <see cref="RelicSlots"/> without using any <c>is</c>/<c>as</c> downcasts.
    /// </summary>
    public static class ItemSetBonusEvaluator
    {
        public static IReadOnlyList<ActiveSetBonus> Evaluate(EquipmentSlots equipment, RelicSlots relics = null)
        {
            if (equipment == null) throw new ArgumentNullException(nameof(equipment));

            var active = new List<ActiveSetBonus>();
            IWeapon weapon = equipment.ActiveWeapon;
            Armor armor = equipment.Armor;

            // 1. Crystal Resonance: Crystal-named weapon + Crystal-named armor or Crystal Amulet relic
            bool hasCrystalWeapon = weapon != null && ContainsKeyword(weapon.Name, "Crystal");
            bool hasCrystalArmor = armor != null && ContainsKeyword(armor.Name, "Crystal");
            bool hasCrystalRelic = HasRelicNamed(relics, "Crystal");
            int crystalPieces = (hasCrystalWeapon ? 1 : 0) + (hasCrystalArmor ? 1 : 0) + (hasCrystalRelic ? 1 : 0);
            if (crystalPieces >= 2)
            {
                active.Add(new ActiveSetBonus(
                    EquipmentSetKind.CrystalResonance,
                    "Crystal Resonance (2pc)",
                    "+4 Damage & +3 Armor when wielding 2+ Crystal artifacts.",
                    bonusDamage: 4,
                    bonusArmor: 3));
            }

            // 2. Pyromancer Fury: Fire weapon/enchantment + Mana Conduit or Vampiric Ring
            bool isFireWeapon = weapon != null && (weapon.DamageType == DamageType.Fire || HasEnchantment(weapon, "Fire"));
            if (isFireWeapon && (HasRelicNamed(relics, "Mana Conduit") || HasRelicNamed(relics, "Vampiric")))
            {
                active.Add(new ActiveSetBonus(
                    EquipmentSetKind.PyromancerFury,
                    "Pyromancer Fury",
                    "+5 Fire Damage & +10% Crit Chance when combining Fire weapons with conduit/vampiric relics.",
                    bonusDamage: 5,
                    bonusCritChance: 0.10f));
            }

            // 3. Cryo Shatter Mastery: Blunt weapon + Frost enchantment (synergizes with TV1 Shatter 2.5x)
            if (weapon != null && weapon.IsBlunt && HasEnchantment(weapon, "Frost"))
            {
                active.Add(new ActiveSetBonus(
                    EquipmentSetKind.CryoShatterMastery,
                    "Cryo Shatter Mastery",
                    "+3 Damage & +8% Crit on Frost-enchanted blunt weapons.",
                    bonusDamage: 3,
                    bonusCritChance: 0.08f));
            }

            // 4. Venom Stalker: Venomous enchantment + Swift Boots relic
            if (weapon != null && HasEnchantment(weapon, "Venomous") && HasRelicNamed(relics, "Swift"))
            {
                active.Add(new ActiveSetBonus(
                    EquipmentSetKind.VenomStalker,
                    "Venom Stalker",
                    "+3 Damage & +12% Crit when pairing Venomous weapons with Swift Boots.",
                    bonusDamage: 3,
                    bonusCritChance: 0.12f));
            }

            return active.AsReadOnly();
        }

        public static int SumBonusDamage(IReadOnlyList<ActiveSetBonus> bonuses)
        {
            if (bonuses == null) return 0;
            int total = 0;
            for (int i = 0; i < bonuses.Count; i++) total += bonuses[i].BonusDamage;
            return total;
        }

        public static int SumBonusArmor(IReadOnlyList<ActiveSetBonus> bonuses)
        {
            if (bonuses == null) return 0;
            int total = 0;
            for (int i = 0; i < bonuses.Count; i++) total += bonuses[i].BonusArmor;
            return total;
        }

        private static bool HasEnchantment(IWeapon weapon, string enchantName)
        {
            for (int i = 0; i < weapon.EnchantmentNames.Count; i++)
            {
                if (string.Equals(weapon.EnchantmentNames[i], enchantName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasRelicNamed(RelicSlots relics, string keyword)
        {
            if (relics == null) return false;
            for (int i = 0; i < relics.Equipped.Count; i++)
            {
                if (ContainsKeyword(relics.Equipped[i].Name, keyword))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool ContainsKeyword(string text, string keyword)
        {
            return !string.IsNullOrWhiteSpace(text) &&
                   text.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
