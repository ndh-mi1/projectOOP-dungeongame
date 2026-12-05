using System;
using System.Collections.Generic;
using Game.Core.Entities;
using Game.Core.Items;
using Game.Core.Loop;
using Game.Core.Storage;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Title / Main Menu screen showing New Game, Continue (when a save exists), High Scores, and Exit.
    /// </summary>
    public sealed class MainMenuScreen : ScreenBase
    {
        private readonly SaveManager _saveManager;
        private readonly string _defaultSlot;

        public bool CanContinue { get; private set; }

        public MainMenuScreen(SaveManager saveManager = null, string defaultSlot = "slot1")
            : base(ScreenId.MainMenu, "Crystal Depths")
        {
            _saveManager = saveManager;
            _defaultSlot = defaultSlot;
        }

        public override void Refresh()
        {
            CanContinue = _saveManager != null && _saveManager.HasSave(_defaultSlot);
        }
    }

    /// <summary>
    /// Level &amp; Mode selection screen populated from external 10-PCU <see cref="LevelCatalogData"/>.
    /// </summary>
    public sealed class LevelSelectScreen : ScreenBase
    {
        private readonly List<LevelDefinition> _levels;

        public IReadOnlyList<LevelDefinition> Levels => _levels.AsReadOnly();
        public int SelectedIndex { get; private set; }
        public LevelDefinition SelectedLevel => _levels.Count > 0 ? _levels[SelectedIndex] : null;

        public LevelSelectScreen(IReadOnlyList<LevelDefinition> levels)
            : base(ScreenId.LevelSelect, "Select Floor / Mode")
        {
            _levels = levels != null ? new List<LevelDefinition>(levels) : new List<LevelDefinition>();
        }

        public bool SelectIndex(int index)
        {
            if (index < 0 || index >= _levels.Count)
            {
                return false;
            }

            SelectedIndex = index;
            return true;
        }
    }

    /// <summary>
    /// Active gameplay HUD container screen.
    /// </summary>
    public sealed class PlayingScreen : ScreenBase
    {
        public PlayingScreen()
            : base(ScreenId.Playing, "Dungeon Run")
        {
        }
    }

    /// <summary>
    /// Pause overlay with quick Save support.
    /// </summary>
    public sealed class PauseScreen : ScreenBase
    {
        public override bool PausesGameplay => true;
        public string LastSaveMessage { get; private set; } = string.Empty;

        public PauseScreen()
            : base(ScreenId.Pause, "Paused")
        {
        }

        public bool SaveRun(SaveManager saveManager, string slotName, GameSaveData snapshot)
        {
            if (saveManager == null || snapshot == null)
            {
                LastSaveMessage = "Save unavailable.";
                return false;
            }

            saveManager.Save(slotName, snapshot);
            LastSaveMessage = $"Saved to '{slotName}'.";
            return true;
        }
    }

    /// <summary>
    /// Inventory &amp; Equipment overlay allowing players to inspect and use items polymorphically.
    /// </summary>
    public sealed class InventoryScreen : ScreenBase
    {
        private readonly RoguePlayer _player;
        private readonly EquipmentSlots _equipment;
        private readonly Inventory _inventory;

        public override bool PausesGameplay => true;
        public IReadOnlyList<Item> Items => _inventory.Items;
        public string EquippedWeaponName => _equipment.ActiveWeapon?.Name ?? "Unarmed";
        public int EquippedArmorValue => _equipment.TotalArmor;

        public InventoryScreen(RoguePlayer player, EquipmentSlots equipment, Inventory inventory)
            : base(ScreenId.Inventory, "Inventory")
        {
            _player = player ?? throw new ArgumentNullException(nameof(player));
            _equipment = equipment ?? throw new ArgumentNullException(nameof(equipment));
            _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        }

        public bool TryUseItemAt(int index)
        {
            if (index < 0 || index >= _inventory.Count)
            {
                return false;
            }

            Item item = _inventory.Items[index];
            var context = new ItemUseContext(_player, _equipment, _inventory);
            return _inventory.UseItem(item, context);
        }
    }

    /// <summary>
    /// Dungeon Shop overlay connected to <see cref="ShopSystem"/>, <see cref="Wallet"/>, and <see cref="Inventory"/>.
    /// </summary>
    public sealed class ShopScreen : ScreenBase
    {
        private readonly ShopSystem _shop;
        private readonly Wallet _wallet;
        private readonly Inventory _inventory;

        public override bool PausesGameplay => true;
        public int PlayerGold => _wallet.Gold;
        public IReadOnlyList<ShopOffer> Offers => _shop.Offers;

        public ShopScreen(ShopSystem shop, Wallet wallet, Inventory inventory)
            : base(ScreenId.Shop, "Dungeon Shop")
        {
            _shop = shop ?? throw new ArgumentNullException(nameof(shop));
            _wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        }

        public bool TryBuy(string offerId) => _shop.TryBuy(offerId, _wallet, _inventory);
    }

    /// <summary>
    /// High Score leaderboard screen backed by <see cref="HighScoreTracker"/>.
    /// </summary>
    public sealed class HighScoreScreen : ScreenBase
    {
        private readonly HighScoreTracker _tracker;
        private IReadOnlyList<HighScoreEntry> _entries = Array.Empty<HighScoreEntry>();

        public IReadOnlyList<HighScoreEntry> Entries => _entries;

        public HighScoreScreen(HighScoreTracker tracker)
            : base(ScreenId.HighScore, "High Scores")
        {
            _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
        }

        public override void Refresh()
        {
            _entries = _tracker.GetTopScores();
        }
    }

    /// <summary>
    /// End-of-run summary screen used for both <see cref="ScreenId.Victory"/> and <see cref="ScreenId.GameOver"/>.
    /// </summary>
    public sealed class RunSummaryScreen : ScreenBase
    {
        public bool IsVictory { get; private set; }
        public int FinalScore { get; private set; }
        public int FloorsCleared { get; private set; }
        public int EnemiesKilled { get; private set; }
        public int BossesKilled { get; private set; }
        public float ElapsedSeconds { get; private set; }

        public RunSummaryScreen(ScreenId id, string title)
            : base(id, title)
        {
        }

        public override void OnRunEnded(RunEndedEvent evt)
        {
            BindResult(evt);
        }

        public void BindResult(RunEndedEvent evt)
        {
            if (evt == null) return;
            IsVictory = evt.IsVictory;
            FinalScore = evt.FinalScore;
            FloorsCleared = evt.FloorsCleared;
            EnemiesKilled = evt.EnemiesKilled;
            BossesKilled = evt.BossesKilled;
            ElapsedSeconds = evt.ElapsedSeconds;
        }
    }
}
