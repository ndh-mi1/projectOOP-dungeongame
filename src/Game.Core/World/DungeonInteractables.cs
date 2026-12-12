using System;
using Game.Core.Contracts;
using Game.Core.Entities;
using Game.Core.Items;
using Game.Core.ValueObjects;

namespace Game.Core.World
{
    public sealed class ChestOpenedEvent
    {
        public GridPos Position { get; }
        public Item LootItem { get; }
        public int GoldAwarded { get; }

        public ChestOpenedEvent(GridPos position, Item lootItem, int goldAwarded)
        {
            Position = position;
            LootItem = lootItem;
            GoldAwarded = goldAwarded;
        }
    }

    public enum ShrineType
    {
        HealingFountain = 0,
        BloodAltar = 1,
        CrystalObelisk = 2
    }

    public sealed class ShrineUsedEvent
    {
        public GridPos Position { get; }
        public ShrineType Type { get; }
        public string OutcomeSummary { get; }

        public ShrineUsedEvent(GridPos position, ShrineType type, string outcomeSummary)
        {
            Position = position;
            Type = type;
            OutcomeSummary = outcomeSummary;
        }
    }

    /// <summary>
    /// Interactive dungeon treasure chest that opens exactly once using an injected <see cref="LootFactoryBase"/>.
    /// </summary>
    public sealed class TreasureChest
    {
        private readonly LootFactoryBase _lootFactory;
        private readonly IGameEventBus _eventBus;

        public GridPos Position { get; }
        public bool IsOpened { get; private set; }

        public TreasureChest(GridPos position, LootFactoryBase lootFactory, IGameEventBus eventBus = null)
        {
            Position = position;
            _lootFactory = lootFactory ?? throw new ArgumentNullException(nameof(lootFactory));
            _eventBus = eventBus;
        }

        /// <summary>
        /// Opens the chest, adds generated item to <paramref name="inventory"/> (when space permits),
        /// awards gold into <paramref name="wallet"/>, and publishes <see cref="ChestOpenedEvent"/>.
        /// Guard: returns false if already opened.
        /// </summary>
        public bool TryOpen(int floorNumber, Random random, Inventory inventory, Wallet wallet, out Item item, out int gold)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            if (inventory == null) throw new ArgumentNullException(nameof(inventory));
            if (wallet == null) throw new ArgumentNullException(nameof(wallet));

            if (IsOpened)
            {
                item = null;
                gold = 0;
                return false;
            }

            IsOpened = true;
            item = _lootFactory.CreateLoot(random, floorNumber);
            gold = _lootFactory.RollGold(random, floorNumber);

            if (item != null && !inventory.IsFull)
            {
                inventory.AddItem(item);
            }

            if (gold > 0)
            {
                wallet.AddGold(gold);
            }

            _eventBus?.Publish(new ChestOpenedEvent(Position, item, gold));
            return true;
        }
    }

    /// <summary>
    /// Interactive single-use dungeon shrine offering risk/reward choices inside rooms:
    /// Healing Fountain (+40% HP), Blood Altar (-20% HP for +60 Gold, refuses lethal sacrifice),
    /// or Crystal Obelisk (full Mana + 50 XP).
    /// </summary>
    public sealed class DungeonShrine
    {
        public const int BloodAltarGoldReward = 60;
        public const int CrystalObeliskXpReward = 50;

        private readonly IGameEventBus _eventBus;

        public GridPos Position { get; }
        public ShrineType Type { get; }
        public bool IsConsumed { get; private set; }

        public DungeonShrine(GridPos position, ShrineType type, IGameEventBus eventBus = null)
        {
            Position = position;
            Type = type;
            _eventBus = eventBus;
        }

        public bool TryActivate(RoguePlayer player, Wallet wallet)
        {
            if (player == null) throw new ArgumentNullException(nameof(player));
            if (wallet == null) throw new ArgumentNullException(nameof(wallet));

            if (IsConsumed || player.IsDead)
            {
                return false;
            }

            string summary;
            switch (Type)
            {
                case ShrineType.HealingFountain:
                    int heal = Math.Max(1, (int)Math.Round(player.MaxHealth * 0.40f));
                    player.Heal(heal);
                    summary = $"Restored {heal} HP.";
                    break;

                case ShrineType.BloodAltar:
                    int sacrifice = Math.Max(1, (int)Math.Round(player.MaxHealth * 0.20f));
                    if (player.CurrentHealth <= sacrifice)
                    {
                        return false; // Safety guard: never allow lethal self-sacrifice
                    }

                    player.TakeDamage(new DamageInfo(sacrifice, DamageType.Physical));
                    wallet.AddGold(BloodAltarGoldReward);
                    summary = $"Sacrificed {sacrifice} HP for {BloodAltarGoldReward} Gold.";
                    break;

                case ShrineType.CrystalObelisk:
                    player.RestoreMana(player.MaxMana);
                    player.GainExperience(CrystalObeliskXpReward);
                    summary = $"Restored full Mana and gained {CrystalObeliskXpReward} XP.";
                    break;

                default:
                    return false;
            }

            IsConsumed = true;
            _eventBus?.Publish(new ShrineUsedEvent(Position, Type, summary));
            return true;
        }
    }
}
