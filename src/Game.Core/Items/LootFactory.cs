using System;
using Game.Core.ValueObjects;

namespace Game.Core.Items
{
    /// <summary>
    /// Abstract Creator of the GoF Factory Method pattern.
    /// Encapsulates item creation so callers never scatter <c>new Weapon/Potion</c> across gameplay code.
    /// </summary>
    public abstract class LootFactoryBase
    {
        public abstract Item CreateLoot(Random random, int floorNumber);

        public virtual int RollGold(Random random, int floorNumber)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            int clampedFloor = Math.Max(1, floorNumber);
            return 5 + (clampedFloor * 3) + random.Next(0, 6);
        }
    }

    /// <summary>
    /// Concrete Creator for standard enemy drops (potions, basic weapons, light armor).
    /// </summary>
    public sealed class StandardEnemyLootFactory : LootFactoryBase
    {
        public override Item CreateLoot(Random random, int floorNumber)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            int clampedFloor = Math.Max(1, floorNumber);

            int roll = random.Next(100);
            if (roll < 45)
            {
                return new HealthPotion(25 + (clampedFloor * 5));
            }

            if (roll < 70)
            {
                return new ManaPotion(20 + (clampedFloor * 3));
            }

            if (roll < 85)
            {
                return new Weapon("Iron Shortsword", 8 + (clampedFloor * 2), DamageType.Physical, 0.08f, false, ItemRarity.Uncommon);
            }

            return new Armor("Leather Vest", 3 + clampedFloor, ItemRarity.Uncommon);
        }
    }

    /// <summary>
    /// Concrete Creator for treasure chests (enchant scrolls and higher-tier gear).
    /// </summary>
    public sealed class TreasureChestLootFactory : LootFactoryBase
    {
        public override Item CreateLoot(Random random, int floorNumber)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            int clampedFloor = Math.Max(1, floorNumber);

            int roll = random.Next(100);
            if (roll < 35)
            {
                return new EnchantScroll("Scroll of Fire", w => new FireEnchantment(w), ItemRarity.Rare);
            }

            if (roll < 65)
            {
                return new EnchantScroll("Scroll of Frost", w => new FrostEnchantment(w), ItemRarity.Rare);
            }

            if (roll < 85)
            {
                return new Weapon("Crystal Warhammer", 12 + (clampedFloor * 2), DamageType.Physical, 0.12f, isBlunt: true, ItemRarity.Rare);
            }

            return new Armor("Crystal Mail", 6 + clampedFloor, ItemRarity.Rare);
        }

        public override int RollGold(Random random, int floorNumber)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            return base.RollGold(random, floorNumber) * 2;
        }
    }

    /// <summary>
    /// Concrete Creator for boss victory chests (guaranteed Epic/Legendary gear + bonus gold).
    /// </summary>
    public sealed class BossChestLootFactory : LootFactoryBase
    {
        public override Item CreateLoot(Random random, int floorNumber)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            int clampedFloor = Math.Max(1, floorNumber);

            if (random.Next(2) == 0)
            {
                return new Weapon("Mythic Sunblade", 18 + (clampedFloor * 3), DamageType.Fire, 0.20f, false, ItemRarity.Legendary);
            }

            return new Armor("Aegis Plate", 10 + (clampedFloor * 2), ItemRarity.Epic);
        }

        public override int RollGold(Random random, int floorNumber)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            return 50 + (Math.Max(1, floorNumber) * 15);
        }
    }
}
