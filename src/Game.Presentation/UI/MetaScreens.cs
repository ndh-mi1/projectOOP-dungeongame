using System;
using System.Collections.Generic;
using Game.Core.Items;
using Game.Core.Storage;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Blacksmith upgrade screen ViewModel exposing upgrade costs, tiers, and forge actions.
    /// </summary>
    public sealed class BlacksmithScreen : ScreenBase
    {
        private readonly BlacksmithService _blacksmith;
        private readonly EquipmentSlots _equipment;
        private readonly Wallet _wallet;

        public override bool PausesGameplay => true;
        public int WeaponTier => _blacksmith.WeaponTier;
        public int ArmorTier => _blacksmith.ArmorTier;
        public int NextWeaponCost => _blacksmith.GetNextWeaponUpgradeCost();
        public int NextArmorCost => _blacksmith.GetNextArmorUpgradeCost();
        public int PlayerGold => _wallet.Gold;

        public BlacksmithScreen(BlacksmithService blacksmith, EquipmentSlots equipment, Wallet wallet)
            : base(ScreenId.Shop, "Blacksmith Forge")
        {
            _blacksmith = blacksmith ?? throw new ArgumentNullException(nameof(blacksmith));
            _equipment = equipment ?? throw new ArgumentNullException(nameof(equipment));
            _wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
        }

        public bool TryUpgradeWeapon() => _blacksmith.TryUpgradeWeapon(_equipment, _wallet);
        public bool TryUpgradeArmor() => _blacksmith.TryUpgradeArmor(_equipment, _wallet);
    }

    /// <summary>
    /// Relic loadout screen ViewModel displaying active passive bonuses and equip/unequip actions.
    /// </summary>
    public sealed class RelicLoadoutScreen : ScreenBase
    {
        private readonly RelicSlots _relicSlots;

        public override bool PausesGameplay => true;
        public IReadOnlyList<Relic> EquippedRelics => _relicSlots.Equipped;
        public int TotalBonusDamage => _relicSlots.TotalBonusDamage;
        public int TotalBonusArmor => _relicSlots.TotalBonusArmor;
        public float TotalBonusSpeed => _relicSlots.TotalBonusSpeed;

        public RelicLoadoutScreen(RelicSlots relicSlots)
            : base(ScreenId.Inventory, "Relic Loadout")
        {
            _relicSlots = relicSlots ?? throw new ArgumentNullException(nameof(relicSlots));
        }

        public bool TryEquip(Relic relic) => _relicSlots.Equip(relic);
        public bool TryUnequip(Relic relic) => _relicSlots.Unequip(relic);
    }

    /// <summary>
    /// Crafting bench screen ViewModel backed by <see cref="CraftingSystem"/>.
    /// </summary>
    public sealed class CraftingScreen : ScreenBase
    {
        private readonly CraftingSystem _crafting;
        private readonly Inventory _inventory;
        private readonly Wallet _wallet;

        public override bool PausesGameplay => true;
        public IReadOnlyList<CraftingRecipe> Recipes => _crafting.Recipes;
        public int PlayerGold => _wallet.Gold;

        public CraftingScreen(CraftingSystem crafting, Inventory inventory, Wallet wallet)
            : base(ScreenId.Shop, "Alchemy & Crafting")
        {
            _crafting = crafting ?? throw new ArgumentNullException(nameof(crafting));
            _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
            _wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
        }

        public bool CanCraft(string recipeId) => _crafting.CanCraft(recipeId, _inventory, _wallet);
        public bool TryCraft(string recipeId) => _crafting.TryCraft(recipeId, _inventory, _wallet);
    }

    /// <summary>
    /// Bounty Board screen ViewModel showing live quest progress and reward claiming.
    /// </summary>
    public sealed class BountyBoardScreen : ScreenBase
    {
        private readonly BountyBoard _board;
        private readonly Wallet _wallet;

        public override bool PausesGameplay => true;
        public IReadOnlyList<BountyQuest> Quests => _board.Quests;

        public BountyBoardScreen(BountyBoard board, Wallet wallet)
            : base(ScreenId.Pause, "Dungeon Bounties")
        {
            _board = board ?? throw new ArgumentNullException(nameof(board));
            _wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
        }

        public bool TryClaim(string bountyId) => _board.TryClaimReward(bountyId, _wallet);
    }

    /// <summary>
    /// Post-run / live statistics screen ViewModel backed by <see cref="RunStatsTracker"/>.
    /// </summary>
    public sealed class RunStatisticsScreen : ScreenBase
    {
        private readonly RunStatsTracker _stats;

        public int EnemiesKilled => _stats.EnemiesKilled;
        public int BossesKilled => _stats.BossesKilled;
        public int ReactionsTriggered => _stats.ReactionsTriggered;
        public int ItemsPurchased => _stats.ItemsPurchased;
        public int GoldSpent => _stats.GoldSpent;
        public int HighestFloorReached => _stats.HighestFloorReached;
        public int AchievementsUnlocked => _stats.AchievementsUnlocked;

        public RunStatisticsScreen(RunStatsTracker stats)
            : base(ScreenId.HighScore, "Run Statistics")
        {
            _stats = stats ?? throw new ArgumentNullException(nameof(stats));
        }
    }
}
