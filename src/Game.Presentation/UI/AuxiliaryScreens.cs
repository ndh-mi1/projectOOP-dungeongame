using System;
using System.Collections.Generic;
using Game.Core.Storage;
using Game.Presentation.Audio;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Audio settings view-model bound directly to <see cref="AudioManager"/> for persistent volume tuning.
    /// </summary>
    public sealed class SettingsScreen : ScreenBase
    {
        private readonly AudioManager _audioManager;

        public override bool PausesGameplay => true;
        public float MasterVolume => _audioManager.MasterVolume;
        public float BgmVolume => _audioManager.BgmVolume;
        public float SfxVolume => _audioManager.SfxVolume;

        public SettingsScreen(AudioManager audioManager)
            : base(ScreenId.Pause, "Audio Settings")
        {
            _audioManager = audioManager ?? throw new ArgumentNullException(nameof(audioManager));
        }

        public void SetMasterVolume(float value) => _audioManager.SetMasterVolume(value);
        public void SetBgmVolume(float value) => _audioManager.SetBgmVolume(value);
        public void SetSfxVolume(float value) => _audioManager.SetSfxVolume(value);
    }

    /// <summary>
    /// Read-only metadata summary for one save slot shown in <see cref="SaveSlotBrowserScreen"/>.
    /// </summary>
    public sealed class SaveSlotSummary
    {
        public string SlotName { get; }
        public bool IsCorrupted { get; }
        public string PlayerName { get; }
        public int FloorNumber { get; }
        public int PlayerHealth { get; }
        public int PlayerMaxHealth { get; }
        public int Gold { get; }
        public string SavedAtUtcIso { get; }
        public string ErrorMessage { get; }

        public SaveSlotSummary(
            string slotName,
            bool isCorrupted,
            string playerName = "",
            int floorNumber = 0,
            int playerHealth = 0,
            int playerMaxHealth = 0,
            int gold = 0,
            string savedAtUtcIso = "",
            string errorMessage = "")
        {
            SlotName = slotName;
            IsCorrupted = isCorrupted;
            PlayerName = playerName;
            FloorNumber = floorNumber;
            PlayerHealth = playerHealth;
            PlayerMaxHealth = playerMaxHealth;
            Gold = gold;
            SavedAtUtcIso = savedAtUtcIso;
            ErrorMessage = errorMessage;
        }
    }

    /// <summary>
    /// Multi-slot save browser exposing valid and corrupted slot previews safely without crashing.
    /// </summary>
    public sealed class SaveSlotBrowserScreen : ScreenBase
    {
        private readonly SaveManager _saveManager;
        private readonly List<SaveSlotSummary> _summaries = new List<SaveSlotSummary>();

        public IReadOnlyList<SaveSlotSummary> Slots => _summaries.AsReadOnly();
        public string SelectedSlotName { get; private set; } = string.Empty;

        public SaveSlotBrowserScreen(SaveManager saveManager)
            : base(ScreenId.MainMenu, "Load / Manage Saves")
        {
            _saveManager = saveManager ?? throw new ArgumentNullException(nameof(saveManager));
        }

        public override void Refresh()
        {
            _summaries.Clear();
            IReadOnlyList<string> slotNames = _saveManager.ListSlots();

            for (int i = 0; i < slotNames.Count; i++)
            {
                string slot = slotNames[i];
                if (_saveManager.TryLoad(slot, out GameSaveData data, out string error))
                {
                    _summaries.Add(new SaveSlotSummary(
                        slot,
                        isCorrupted: false,
                        data.Player.Name,
                        data.FloorNumber,
                        data.Player.CurrentHealth,
                        data.Player.MaxHealth,
                        data.Gold,
                        data.SavedAtUtcIso));
                }
                else
                {
                    _summaries.Add(new SaveSlotSummary(slot, isCorrupted: true, errorMessage: error));
                }
            }
        }

        public bool SelectSlot(string slotName)
        {
            for (int i = 0; i < _summaries.Count; i++)
            {
                if (string.Equals(_summaries[i].SlotName, slotName, StringComparison.OrdinalIgnoreCase) && !_summaries[i].IsCorrupted)
                {
                    SelectedSlotName = _summaries[i].SlotName;
                    return true;
                }
            }

            return false;
        }

        public bool DeleteSlot(string slotName)
        {
            bool deleted = _saveManager.Delete(slotName);
            if (deleted)
            {
                if (string.Equals(SelectedSlotName, slotName, StringComparison.OrdinalIgnoreCase))
                {
                    SelectedSlotName = string.Empty;
                }

                Refresh();
            }

            return deleted;
        }
    }
}
