using System;
using Game.Core.Contracts;
using Game.Core.Storage;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Presentation ViewModel for the Controls &amp; Accessibility Settings screen.
    /// Persists key remaps and accessibility toggles immediately via <see cref="KeyBindingProfile"/>.
    /// </summary>
    public sealed class KeyBindingsScreen : ScreenBase
    {
        private readonly KeyBindingProfile _profile;
        private readonly ISaveStorage _storage;
        private readonly ISaveSerializer _serializer;

        public override bool PausesGameplay => true;
        public AccessibilityOptions Accessibility => _profile.Accessibility;

        public KeyBindingsScreen(KeyBindingProfile profile, ISaveStorage storage, ISaveSerializer serializer)
            : base(ScreenId.Pause, "Controls & Accessibility")
        {
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        }

        public string GetBindingLabel(GameAction action) => _profile.GetKey(action);

        public bool RebindAndSave(GameAction action, string newKey)
        {
            if (!_profile.Rebind(action, newKey))
            {
                return false;
            }

            _profile.Save(_storage, _serializer);
            return true;
        }

        public void SetAccessibility(
            float? screenShakeScale = null,
            bool? showDamageNumbers = null,
            bool? showMinimap = null,
            bool? autoPickupGold = null,
            bool? highContrastHazards = null)
        {
            if (screenShakeScale.HasValue) _profile.Accessibility.ScreenShakeScale = Math.Max(0.0f, Math.Min(1.0f, screenShakeScale.Value));
            if (showDamageNumbers.HasValue) _profile.Accessibility.ShowDamageNumbers = showDamageNumbers.Value;
            if (showMinimap.HasValue) _profile.Accessibility.ShowMinimap = showMinimap.Value;
            if (autoPickupGold.HasValue) _profile.Accessibility.AutoPickupGold = autoPickupGold.Value;
            if (highContrastHazards.HasValue) _profile.Accessibility.HighContrastHazards = highContrastHazards.Value;

            _profile.Save(_storage, _serializer);
        }

        public void ResetDefaultsAndSave()
        {
            _profile.ResetToDefaults();
            _profile.Save(_storage, _serializer);
        }
    }
}
