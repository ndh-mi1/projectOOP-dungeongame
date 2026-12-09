using System;
using System.Collections.Generic;
using Game.Core.Items;
using Game.Core.ValueObjects;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Represents a single stat difference between a candidate item and the player's currently equipped gear.
    /// </summary>
    public sealed class StatDelta
    {
        public string Label { get; }
        public float CurrentValue { get; }
        public float CandidateValue { get; }
        public float Delta => CandidateValue - CurrentValue;
        public bool IsImprovement => Delta > 0.0001f;
        public bool IsDowngrade => Delta < -0.0001f;

        public StatDelta(string label, float currentValue, float candidateValue)
        {
            Label = label;
            CurrentValue = currentValue;
            CandidateValue = candidateValue;
        }

        public string FormatDisplay()
        {
            string sign = Delta > 0 ? "+" : string.Empty;
            string arrow = IsImprovement ? " ▲" : IsDowngrade ? " ▼" : string.Empty;
            return $"{Label}: {sign}{Delta:0.##}{arrow}";
        }
    }

    /// <summary>
    /// Read-only structured tooltip model for rendering hover/inspect panels in Inventory and Shop UI.
    /// </summary>
    public sealed class ItemTooltip
    {
        public string Title { get; }
        public string KindLabel { get; }
        public string RarityLabel { get; }
        public IReadOnlyList<string> StatLines { get; }
        public IReadOnlyList<StatDelta> ComparisonDeltas { get; }

        public ItemTooltip(
            string title,
            string kindLabel,
            string rarityLabel,
            IReadOnlyList<string> statLines,
            IReadOnlyList<StatDelta> comparisonDeltas)
        {
            Title = title;
            KindLabel = kindLabel;
            RarityLabel = rarityLabel;
            StatLines = statLines;
            ComparisonDeltas = comparisonDeltas;
        }
    }

    /// <summary>
    /// Builds rich item tooltips and side-by-side stat comparisons against <see cref="EquipmentSlots"/>
    /// using polymorphic <see cref="Item.Describe"/> (zero <c>is</c>/<c>as</c> downcasts).
    /// </summary>
    public static class ItemTooltipBuilder
    {
        public static ItemTooltip Build(Item item, EquipmentSlots currentEquipment = null)
        {
            if (item == null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            ItemDescriptor desc = item.Describe();
            var lines = new List<string>();
            var deltas = new List<StatDelta>();

            switch (desc.Kind)
            {
                case "Weapon":
                    lines.Add($"Damage: {desc.PrimaryValue} ({(DamageType)desc.DamageTypeCode})");
                    lines.Add($"Crit Chance: {(int)Math.Round(desc.CritChance * 100.0f)}%");
                    if (desc.IsBlunt) lines.Add("Trait: Blunt (triggers 2.5x Shatter on Frozen)");

                    if (currentEquipment != null)
                    {
                        float equippedDmg = currentEquipment.ActiveWeapon?.BaseDamage ?? 0;
                        float equippedCrit = (currentEquipment.ActiveWeapon?.CritChance ?? 0.0f) * 100.0f;
                        deltas.Add(new StatDelta("DMG", equippedDmg, desc.PrimaryValue));
                        deltas.Add(new StatDelta("CRIT%", equippedCrit, (float)Math.Round(desc.CritChance * 100.0f)));
                    }

                    break;

                case "Armor":
                    lines.Add($"Armor: +{desc.PrimaryValue} flat reduction");
                    if (currentEquipment != null)
                    {
                        deltas.Add(new StatDelta("ARM", currentEquipment.TotalArmor, desc.PrimaryValue));
                    }

                    break;

                case "HealthPotion":
                    lines.Add($"Restores {desc.PrimaryValue} HP immediately.");
                    break;

                case "ManaPotion":
                    lines.Add($"Restores {desc.PrimaryValue} Mana immediately.");
                    break;

                case "Relic":
                    lines.Add($"Passive Artifact (Power Rating: {desc.PrimaryValue})");
                    break;

                default:
                    lines.Add("Consumable / Enchantment Scroll");
                    break;
            }

            return new ItemTooltip(
                desc.Name,
                desc.Kind,
                desc.Rarity.ToString(),
                lines.AsReadOnly(),
                deltas.AsReadOnly());
        }
    }
}
