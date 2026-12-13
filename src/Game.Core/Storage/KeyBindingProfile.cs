using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using Game.Core.Contracts;
using Game.Core.Exceptions;

namespace Game.Core.Storage
{
    public enum GameAction
    {
        MoveUp = 0,
        MoveDown = 1,
        MoveLeft = 2,
        MoveRight = 3,
        Attack = 4,
        Dash = 5,
        Interact = 6,
        Inventory = 7,
        Shop = 8,
        Pause = 9,
        QuickSlot1 = 10,
        QuickSlot2 = 11,
        QuickSlot3 = 12,
        QuickSlot4 = 13,
        ToggleMinimap = 14
    }

    [DataContract]
    public sealed class KeyBindingEntry
    {
        [DataMember] public int ActionCode { get; set; }
        [DataMember] public string KeyName { get; set; }
    }

    [DataContract]
    public sealed class AccessibilityOptions
    {
        [DataMember] public float ScreenShakeScale { get; set; } = 1.0f;
        [DataMember] public bool ShowDamageNumbers { get; set; } = true;
        [DataMember] public bool ShowMinimap { get; set; } = true;
        [DataMember] public bool AutoPickupGold { get; set; } = true;
        [DataMember] public bool HighContrastHazards { get; set; }

        public void Validate()
        {
            if (float.IsNaN(ScreenShakeScale) || ScreenShakeScale < 0.0f || ScreenShakeScale > 1.0f)
            {
                throw new InvalidConfigDataException("ScreenShakeScale must be in range [0.0, 1.0].");
            }
        }
    }

    /// <summary>
    /// Serializable user control &amp; accessibility profile with collision-safe key remapping.
    /// </summary>
    [DataContract]
    public sealed class UserPreferencesData
    {
        [DataMember] public List<KeyBindingEntry> Bindings { get; set; } = new List<KeyBindingEntry>();
        [DataMember] public AccessibilityOptions Accessibility { get; set; } = new AccessibilityOptions();
    }

    /// <summary>
    /// Domain controller for remapping keyboard bindings with automatic conflict swapping
    /// and persisting <see cref="AccessibilityOptions"/> through <see cref="ISaveStorage"/>.
    /// </summary>
    public sealed class KeyBindingProfile
    {
        public const string StorageKey = "user_preferences";

        private readonly Dictionary<GameAction, string> _bindings = new Dictionary<GameAction, string>();

        public AccessibilityOptions Accessibility { get; private set; } = new AccessibilityOptions();

        public KeyBindingProfile()
        {
            ResetToDefaults();
        }

        public string GetKey(GameAction action)
        {
            return _bindings.TryGetValue(action, out string key) ? key : string.Empty;
        }

        /// <summary>
        /// Rebinds <paramref name="action"/> to <paramref name="newKey"/>.
        /// If another action already uses <paramref name="newKey"/>, their keys are swapped cleanly
        /// so no action is ever left unbound.
        /// </summary>
        public bool Rebind(GameAction action, string newKey)
        {
            if (string.IsNullOrWhiteSpace(newKey))
            {
                return false;
            }

            string normalized = newKey.Trim().ToUpperInvariant();
            string previousKey = GetKey(action);

            foreach (KeyValuePair<GameAction, string> kvp in new List<KeyValuePair<GameAction, string>>(_bindings))
            {
                if (kvp.Key != action && string.Equals(kvp.Value, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    _bindings[kvp.Key] = previousKey;
                    break;
                }
            }

            _bindings[action] = normalized;
            return true;
        }

        public void ResetToDefaults()
        {
            _bindings.Clear();
            _bindings[GameAction.MoveUp] = "W";
            _bindings[GameAction.MoveDown] = "S";
            _bindings[GameAction.MoveLeft] = "A";
            _bindings[GameAction.MoveRight] = "D";
            _bindings[GameAction.Attack] = "SPACE";
            _bindings[GameAction.Dash] = "LEFTSHIFT";
            _bindings[GameAction.Interact] = "E";
            _bindings[GameAction.Inventory] = "I";
            _bindings[GameAction.Shop] = "B";
            _bindings[GameAction.Pause] = "ESCAPE";
            _bindings[GameAction.QuickSlot1] = "1";
            _bindings[GameAction.QuickSlot2] = "2";
            _bindings[GameAction.QuickSlot3] = "3";
            _bindings[GameAction.QuickSlot4] = "4";
            _bindings[GameAction.ToggleMinimap] = "M";
            Accessibility = new AccessibilityOptions();
        }

        public UserPreferencesData ToData()
        {
            var data = new UserPreferencesData { Accessibility = Accessibility };
            foreach (KeyValuePair<GameAction, string> kvp in _bindings)
            {
                data.Bindings.Add(new KeyBindingEntry { ActionCode = (int)kvp.Key, KeyName = kvp.Value });
            }

            return data;
        }

        public void ApplyData(UserPreferencesData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            data.Accessibility?.Validate();

            ResetToDefaults();
            if (data.Bindings != null)
            {
                foreach (KeyBindingEntry entry in data.Bindings)
                {
                    if (entry != null && !string.IsNullOrWhiteSpace(entry.KeyName) && Enum.IsDefined(typeof(GameAction), entry.ActionCode))
                    {
                        _bindings[(GameAction)entry.ActionCode] = entry.KeyName.Trim().ToUpperInvariant();
                    }
                }
            }

            if (data.Accessibility != null)
            {
                Accessibility = data.Accessibility;
            }
        }

        public void Save(ISaveStorage storage, ISaveSerializer serializer)
        {
            if (storage == null) throw new ArgumentNullException(nameof(storage));
            if (serializer == null) throw new ArgumentNullException(nameof(serializer));

            Accessibility.Validate();
            storage.Write(StorageKey, serializer.Serialize(ToData()));
        }

        public void LoadOrDefault(ISaveStorage storage, ISaveSerializer serializer)
        {
            if (storage == null) throw new ArgumentNullException(nameof(storage));
            if (serializer == null) throw new ArgumentNullException(nameof(serializer));

            if (!storage.Exists(StorageKey))
            {
                ResetToDefaults();
                return;
            }

            string payload = storage.Read(StorageKey);
            if (string.IsNullOrWhiteSpace(payload))
            {
                ResetToDefaults();
                return;
            }

            try
            {
                UserPreferencesData data = serializer.Deserialize<UserPreferencesData>(payload);
                if (data != null)
                {
                    ApplyData(data);
                }
            }
            catch (Exception ex) when (ex is SerializationException || ex is InvalidConfigDataException || ex is FormatException)
            {
                ResetToDefaults();
            }
        }
    }
}
