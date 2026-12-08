using System;
using System.Collections.Generic;
using Game.Core.Entities;

namespace Game.Core.Items
{
    /// <summary>
    /// Abstract passive artifact item (Blueprint 4.4 Cross-Module LSP).
    /// Concrete relics override passive stat bonuses and combat/floor hooks polymorphically.
    /// </summary>
    public abstract class Relic : Item
    {
        public virtual int BonusDamage => 0;
        public virtual int BonusArmor => 0;
        public virtual float BonusSpeed => 0.0f;

        protected Relic(string name, ItemRarity rarity = ItemRarity.Rare)
            : base(name, rarity)
        {
        }

        /// <summary>
        /// Triggered whenever the bearer deals positive damage to a target.
        /// </summary>
        public virtual void OnHitDealt(RoguePlayer bearer, int damageDealt)
        {
        }

        /// <summary>
        /// Triggered whenever the bearer descends into a new dungeon floor.
        /// </summary>
        public virtual void OnFloorEntered(RoguePlayer bearer)
        {
        }

        public override bool Use(ItemUseContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            // Relics are equipped via RelicSlots; default Use validates presence in inventory.
            return context.Inventory.Contains(this);
        }

        public override ItemDescriptor Describe() =>
            new ItemDescriptor("Relic", Name, Rarity, BonusDamage + BonusArmor);
    }

    /// <summary>
    /// Blueprint 4.4 signature relic: restores 20% of damage dealt (minimum 1 HP) on every hit.
    /// </summary>
    public sealed class VampiricRing : Relic
    {
        public const float LifestealRatio = 0.20f;

        public VampiricRing()
            : base("Vampiric Ring", ItemRarity.Epic)
        {
        }

        public override void OnHitDealt(RoguePlayer bearer, int damageDealt)
        {
            if (bearer == null || bearer.IsDead || damageDealt <= 0)
            {
                return;
            }

            int heal = Math.Max(1, (int)Math.Round(damageDealt * LifestealRatio));
            bearer.Heal(heal);
        }
    }

    /// <summary>
    /// Grants flat passive armor and mends 10 HP upon entering each new floor.
    /// </summary>
    public sealed class CrystalAmulet : Relic
    {
        public const int FloorHealAmount = 10;

        public override int BonusArmor => 3;

        public CrystalAmulet()
            : base("Crystal Amulet", ItemRarity.Rare)
        {
        }

        public override void OnFloorEntered(RoguePlayer bearer)
        {
            if (bearer == null || bearer.IsDead)
            {
                return;
            }

            bearer.Heal(FloorHealAmount);
        }
    }

    /// <summary>
    /// Grants bonus movement speed and slight critical strike damage.
    /// </summary>
    public sealed class SwiftBoots : Relic
    {
        public override float BonusSpeed => 1.2f;
        public override int BonusDamage => 1;

        public SwiftBoots()
            : base("Swift Boots", ItemRarity.Uncommon)
        {
        }
    }

    /// <summary>
    /// Restores mana on every landed weapon strike, rewarding aggressive melee-caster hybrids.
    /// </summary>
    public sealed class ManaConduit : Relic
    {
        public const int ManaPerHit = 5;

        public override int BonusDamage => 2;

        public ManaConduit()
            : base("Mana Conduit", ItemRarity.Rare)
        {
        }

        public override void OnHitDealt(RoguePlayer bearer, int damageDealt)
        {
            if (bearer == null || bearer.IsDead || damageDealt <= 0)
            {
                return;
            }

            bearer.RestoreMana(ManaPerHit);
        }
    }

    /// <summary>
    /// Manages equipped passive relics (Aggregation: relics can be unequipped back to inventory).
    /// Caps active relics at <see cref="MaxSlots"/> to preserve game balance.
    /// </summary>
    public sealed class RelicSlots
    {
        public const int MaxSlots = 3;

        private readonly List<Relic> _equipped = new List<Relic>();

        public int Count => _equipped.Count;
        public bool IsFull => _equipped.Count >= MaxSlots;
        public IReadOnlyList<Relic> Equipped => _equipped.AsReadOnly();

        public int TotalBonusDamage
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < _equipped.Count; i++) sum += _equipped[i].BonusDamage;
                return sum;
            }
        }

        public int TotalBonusArmor
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < _equipped.Count; i++) sum += _equipped[i].BonusArmor;
                return sum;
            }
        }

        public float TotalBonusSpeed
        {
            get
            {
                float sum = 0.0f;
                for (int i = 0; i < _equipped.Count; i++) sum += _equipped[i].BonusSpeed;
                return sum;
            }
        }

        public bool Equip(Relic relic)
        {
            if (relic == null)
            {
                throw new ArgumentNullException(nameof(relic));
            }

            if (IsFull || _equipped.Contains(relic))
            {
                return false;
            }

            _equipped.Add(relic);
            return true;
        }

        public bool Unequip(Relic relic)
        {
            return relic != null && _equipped.Remove(relic);
        }

        public void NotifyHitDealt(RoguePlayer bearer, int damageDealt)
        {
            for (int i = 0; i < _equipped.Count; i++)
            {
                _equipped[i].OnHitDealt(bearer, damageDealt);
            }
        }

        public void NotifyFloorEntered(RoguePlayer bearer)
        {
            for (int i = 0; i < _equipped.Count; i++)
            {
                _equipped[i].OnFloorEntered(bearer);
            }
        }

        public void Clear() => _equipped.Clear();
    }
}
