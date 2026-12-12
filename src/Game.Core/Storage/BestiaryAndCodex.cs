using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using Game.Core.Combat;
using Game.Core.Contracts;
using Game.Core.Events;
using Game.Core.Items;
using Game.Core.World;

namespace Game.Core.Storage
{
    public enum CodexCategory
    {
        Enemy = 0,
        Reaction = 1,
        Biome = 2,
        Relic = 3
    }

    public sealed class CodexEntry
    {
        public string Id { get; }
        public CodexCategory Category { get; }
        public string Title { get; }
        public string LoreText { get; }
        public string TacticalHint { get; }
        public bool IsUnlocked { get; private set; }
        public int EncounterCount { get; private set; }

        public CodexEntry(string id, CodexCategory category, string title, string loreText, string tacticalHint)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Category = category;
            Title = title ?? throw new ArgumentNullException(nameof(title));
            LoreText = loreText ?? string.Empty;
            TacticalHint = tacticalHint ?? string.Empty;
        }

        internal bool RecordEncounter(int amount = 1)
        {
            bool newlyUnlocked = !IsUnlocked;
            IsUnlocked = true;
            EncounterCount += Math.Max(1, amount);
            return newlyUnlocked;
        }

        internal void Restore(bool unlocked, int count)
        {
            IsUnlocked = unlocked;
            EncounterCount = Math.Max(0, count);
        }

        internal void Reset()
        {
            IsUnlocked = false;
            EncounterCount = 0;
        }
    }

    public sealed class CodexEntryUnlockedEvent
    {
        public string EntryId { get; }
        public CodexCategory Category { get; }
        public string Title { get; }

        public CodexEntryUnlockedEvent(string entryId, CodexCategory category, string title)
        {
            EntryId = entryId;
            Category = category;
            Title = title;
        }
    }

    [DataContract]
    public sealed class CodexSaveItem
    {
        [DataMember] public string Id { get; set; }
        [DataMember] public bool IsUnlocked { get; set; }
        [DataMember] public int EncounterCount { get; set; }
    }

    [DataContract]
    public sealed class CodexSaveData
    {
        [DataMember] public List<CodexSaveItem> Entries { get; set; } = new List<CodexSaveItem>();
    }

    /// <summary>
    /// Persistent Bestiary &amp; Lore Compendium (23 entries across Enemies, Elemental Reactions, Biomes, and Relics).
    /// Automatically discovers entries via Observer subscriptions on <see cref="IGameEventBus"/>
    /// and persists discovery completion across sessions.
    /// </summary>
    public sealed class BestiaryAndCodex : IDisposable
    {
        public const string StorageKey = "meta_codex";

        private readonly List<CodexEntry> _entries = new List<CodexEntry>();
        private readonly Dictionary<string, CodexEntry> _lookup = new Dictionary<string, CodexEntry>(StringComparer.OrdinalIgnoreCase);
        private readonly IGameEventBus _eventBus;
        private bool _disposed;

        public IReadOnlyList<CodexEntry> AllEntries => _entries.AsReadOnly();
        public int TotalCount => _entries.Count;

        public int UnlockedCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _entries.Count; i++)
                {
                    if (_entries[i].IsUnlocked) count++;
                }

                return count;
            }
        }

        public float CompletionPercent => TotalCount > 0 ? (UnlockedCount * 100.0f) / TotalCount : 0.0f;

        public BestiaryAndCodex(IGameEventBus eventBus = null)
        {
            _eventBus = eventBus;
            SeedDefaultCatalog();

            if (_eventBus != null)
            {
                _eventBus.Subscribe<EnemyKilledEvent>(HandleEnemyKilled);
                _eventBus.Subscribe<ReactionTriggeredEvent>(HandleReaction);
                _eventBus.Subscribe<FloorTransitionEvent>(HandleFloorTransition);
                _eventBus.Subscribe<LootSpawnedEvent>(HandleLootSpawned);
            }
        }

        public CodexEntry GetEntry(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            return _lookup.TryGetValue(id, out CodexEntry entry) ? entry : null;
        }

        public IReadOnlyList<CodexEntry> GetByCategory(CodexCategory category)
        {
            var result = new List<CodexEntry>();
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].Category == category) result.Add(_entries[i]);
            }

            return result.AsReadOnly();
        }

        public bool Discover(string entryId)
        {
            CodexEntry entry = GetEntry(entryId);
            if (entry == null) return false;

            bool newlyUnlocked = entry.RecordEncounter();
            if (newlyUnlocked)
            {
                _eventBus?.Publish(new CodexEntryUnlockedEvent(entry.Id, entry.Category, entry.Title));
            }

            return newlyUnlocked;
        }

        public void Save(ISaveStorage storage, ISaveSerializer serializer)
        {
            if (storage == null) throw new ArgumentNullException(nameof(storage));
            if (serializer == null) throw new ArgumentNullException(nameof(serializer));

            var data = new CodexSaveData();
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].IsUnlocked)
                {
                    data.Entries.Add(new CodexSaveItem
                    {
                        Id = _entries[i].Id,
                        IsUnlocked = true,
                        EncounterCount = _entries[i].EncounterCount
                    });
                }
            }

            storage.Write(StorageKey, serializer.Serialize(data));
        }

        public void LoadOrDefault(ISaveStorage storage, ISaveSerializer serializer)
        {
            if (storage == null) throw new ArgumentNullException(nameof(storage));
            if (serializer == null) throw new ArgumentNullException(nameof(serializer));

            if (!storage.Exists(StorageKey)) return;

            try
            {
                string payload = storage.Read(StorageKey);
                if (string.IsNullOrWhiteSpace(payload)) return;

                CodexSaveData data = serializer.Deserialize<CodexSaveData>(payload);
                if (data?.Entries == null) return;

                for (int i = 0; i < _entries.Count; i++) _entries[i].Reset();

                for (int i = 0; i < data.Entries.Count; i++)
                {
                    CodexSaveItem saved = data.Entries[i];
                    CodexEntry target = GetEntry(saved?.Id);
                    if (target != null)
                    {
                        target.Restore(saved.IsUnlocked, saved.EncounterCount);
                    }
                }
            }
            catch (Exception ex) when (ex is SerializationException || ex is FormatException)
            {
                for (int i = 0; i < _entries.Count; i++) _entries[i].Reset();
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_eventBus != null)
            {
                _eventBus.Unsubscribe<EnemyKilledEvent>(HandleEnemyKilled);
                _eventBus.Unsubscribe<ReactionTriggeredEvent>(HandleReaction);
                _eventBus.Unsubscribe<FloorTransitionEvent>(HandleFloorTransition);
                _eventBus.Unsubscribe<LootSpawnedEvent>(HandleLootSpawned);
            }
        }

        private void HandleEnemyKilled(EnemyKilledEvent evt)
        {
            if (evt == null || string.IsNullOrWhiteSpace(evt.EnemyType)) return;
            Discover("enemy_" + evt.EnemyType.Trim().ToLowerInvariant());
        }

        private void HandleReaction(ReactionTriggeredEvent evt)
        {
            if (evt == null) return;
            Discover("reaction_" + evt.Type.ToString().ToLowerInvariant());
        }

        private void HandleFloorTransition(FloorTransitionEvent evt)
        {
            if (evt == null || string.IsNullOrWhiteSpace(evt.Biome)) return;
            Discover("biome_" + evt.Biome.Trim().ToLowerInvariant());
        }

        private void HandleLootSpawned(LootSpawnedEvent evt)
        {
            if (evt?.Item == null) return;
            if (evt.Item.Describe().Kind == "Relic")
            {
                string slug = evt.Item.Name.Trim().ToLowerInvariant().Replace(" ", "_");
                Discover("relic_" + slug);
            }
        }

        private void SeedDefaultCatalog()
        {
            // 8 Enemies
            Add("enemy_goblin", CodexCategory.Enemy, "Goblin Raider", "Agile scavengers stalking the upper crypts.", "Uses A* Chase; kite around pillars.");
            Add("enemy_skeletonguard", CodexCategory.Enemy, "Skeleton Guard", "Undead sentries patrolling old corridors.", "Breaks patrol once it gains Bresenham Line of Sight.");
            Add("enemy_arcanearcher", CodexCategory.Enemy, "Arcane Archer", "Keeps optimal 4-7 tile firing range.", "Close distance quickly with Dash i-frames.");
            Add("enemy_wraith", CodexCategory.Enemy, "Spectral Wraith", "Glides through walls in erratic swoops.", "Time melee swings during its swoop apex.");
            Add("enemy_mimic", CodexCategory.Enemy, "Treasure Mimic", "Disguised as an innocent chest until approached.", "Ambush crit strikes hard; bait from 1.5 tiles.");
            Add("enemy_boarknight", CodexCategory.Enemy, "Boar Charger", "Telegraphs a 0.6s charge at 300% speed.", "Sidestep to make it crash into walls for 1s stun.");
            Add("enemy_stonegolem", CodexCategory.Enemy, "Stone Golem", "Heavy colossus with 1.0s AoE Slam.", "Exit slam radius during telegraph, punish recovery.");
            Add("enemy_darkknightboss", CodexCategory.Enemy, "Dark Knight (Final Boss)", "Shattered the Crystal Heart in three enraged phases.", "Watch Phase 3 speed enrage below 30% HP.");

            // 5 Elemental Reactions
            Add("reaction_extinguish", CodexCategory.Reaction, "Extinguish", "Water douses Burn into obscuring steam.", "Clears Burn status and creates 2s smoke.");
            Add("reaction_electrocute", CodexCategory.Reaction, "Electrocute", "Lightning arcs across connected water clusters.", "Chain-stuns grouped enemies standing in water.");
            Add("reaction_shatter", CodexCategory.Reaction, "Shatter (2.5x)", "Blunt strike shatters a Frozen enemy.", "Pair Frost enchantment with Crystal Warhammer.");
            Add("reaction_combustion", CodexCategory.Reaction, "Combustion", "Fire ignites Poison clouds into an AoE blast.", "Deals 60 AoE damage across blast radius.");
            Add("reaction_solidify", CodexCategory.Reaction, "Solidify", "Ice cools Molten Lava into walkable Basalt.", "Creates safe bridge across lava for 5.0s.");

            // 6 Biomes
            Add("biome_crypt", CodexCategory.Biome, "Ashen Crypt", "Ancient stone tombs laced with spike traps.", "Balanced starter biome; watch doorway corners.");
            Add("biome_fungal", CodexCategory.Biome, "Fungal Halls", "Spore-choked chambers with toxic pools.", "Avoid Poison tiles or ignite clouds with Fire.");
            Add("biome_cryo", CodexCategory.Biome, "Cryo Sanctum", "Frozen halls ruled by the Cryo Warden.", "Ice tiles lower friction and chill targets.");
            Add("biome_forge", CodexCategory.Biome, "Molten Forge", "Volcanic foundries crisscrossed by Lava.", "Use Ice attacks to Solidify temporary bridges.");
            Add("biome_storm", CodexCategory.Biome, "Storm Abyss", "Flooded caverns crackling with static energy.", "Water pools amplify Lightning into Electrocute.");
            Add("biome_crystal", CodexCategory.Biome, "Crystal Citadel", "Heart of the shattered kingdom.", "Combines Ice, Fire, Poison, and Trap obstacles.");

            // 4 Relics
            Add("relic_vampiric_ring", CodexCategory.Relic, "Vampiric Ring", "Crimson band thirsting for battle.", "Restores 20% of weapon damage dealt as HP.");
            Add("relic_crystal_amulet", CodexCategory.Relic, "Crystal Amulet", "Warm shard pulsing with protective light.", "Grants +3 passive Armor & +10 HP each floor.");
            Add("relic_swift_boots", CodexCategory.Relic, "Swift Boots", "Winged greaves forged for scouts.", "+1.2 Move Speed; pairs with Venomous weapons.");
            Add("relic_mana_conduit", CodexCategory.Relic, "Mana Conduit", "Resonates with arcane strikes.", "Restores +5 Mana on every landed weapon hit.");
        }

        private void Add(string id, CodexCategory category, string title, string lore, string hint)
        {
            var entry = new CodexEntry(id, category, title, lore, hint);
            _entries.Add(entry);
            _lookup[id] = entry;
        }
    }
}
