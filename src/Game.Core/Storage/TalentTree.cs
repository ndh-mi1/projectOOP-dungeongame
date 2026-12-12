using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using Game.Core.Contracts;
using Game.Core.Loop;

namespace Game.Core.Storage
{
    public enum TalentStatType
    {
        MaxHealth = 0,
        MaxMana = 1,
        BonusDamage = 2,
        BonusArmor = 3,
        BonusSpeed = 4,
        ShopDiscountPercent = 5,
        GoldBonusPercent = 6
    }

    /// <summary>
    /// Immutable summary of all permanent stat upgrades unlocked in <see cref="TalentTree"/>.
    /// </summary>
    public sealed class PermanentTalentBonuses
    {
        public int BonusMaxHealth { get; }
        public int BonusMaxMana { get; }
        public int BonusDamage { get; }
        public int BonusArmor { get; }
        public float BonusSpeed { get; }
        public int ShopDiscountPercent { get; }
        public int GoldBonusPercent { get; }

        public PermanentTalentBonuses(
            int bonusMaxHealth,
            int bonusMaxMana,
            int bonusDamage,
            int bonusArmor,
            float bonusSpeed,
            int shopDiscountPercent,
            int goldBonusPercent)
        {
            BonusMaxHealth = bonusMaxHealth;
            BonusMaxMana = bonusMaxMana;
            BonusDamage = bonusDamage;
            BonusArmor = bonusArmor;
            BonusSpeed = bonusSpeed;
            ShopDiscountPercent = shopDiscountPercent;
            GoldBonusPercent = goldBonusPercent;
        }
    }

    /// <summary>
    /// Single upgradeable node in the persistent roguelite talent DAG.
    /// </summary>
    public sealed class TalentNode
    {
        public string Id { get; }
        public string Title { get; }
        public string Description { get; }
        public TalentStatType StatType { get; }
        public float ValuePerRank { get; }
        public int MaxRank { get; }
        public int BaseSoulCost { get; }
        public string PrerequisiteId { get; }
        public int CurrentRank { get; private set; }

        public bool IsMaxed => CurrentRank >= MaxRank;
        public float CurrentTotalValue => CurrentRank * ValuePerRank;

        public TalentNode(
            string id,
            string title,
            string description,
            TalentStatType statType,
            float valuePerRank,
            int maxRank,
            int baseSoulCost,
            string prerequisiteId = null)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Talent Id cannot be empty.", nameof(id));
            if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("Talent Title cannot be empty.", nameof(title));
            if (maxRank < 1) throw new ArgumentOutOfRangeException(nameof(maxRank), "MaxRank must be at least 1.");
            if (baseSoulCost < 1) throw new ArgumentOutOfRangeException(nameof(baseSoulCost), "BaseSoulCost must be at least 1.");

            Id = id;
            Title = title;
            Description = description ?? string.Empty;
            StatType = statType;
            ValuePerRank = valuePerRank;
            MaxRank = maxRank;
            BaseSoulCost = baseSoulCost;
            PrerequisiteId = prerequisiteId ?? string.Empty;
        }

        public int GetNextRankCost()
        {
            return IsMaxed ? 0 : BaseSoulCost * (CurrentRank + 1);
        }

        public int ComputeTotalSoulsInvested()
        {
            int sum = 0;
            for (int r = 1; r <= CurrentRank; r++)
            {
                sum += BaseSoulCost * r;
            }

            return sum;
        }

        internal void IncrementRank()
        {
            if (!IsMaxed) CurrentRank++;
        }

        internal void SetRankClamped(int rank)
        {
            CurrentRank = Math.Max(0, Math.Min(MaxRank, rank));
        }

        internal void ResetRank() => CurrentRank = 0;
    }

    public sealed class TalentUpgradedEvent
    {
        public string TalentId { get; }
        public int NewRank { get; }
        public int SoulsSpent { get; }

        public TalentUpgradedEvent(string talentId, int newRank, int soulsSpent)
        {
            TalentId = talentId;
            NewRank = newRank;
            SoulsSpent = soulsSpent;
        }
    }

    [DataContract]
    public sealed class TalentRankSaveEntry
    {
        [DataMember] public string TalentId { get; set; }
        [DataMember] public int Rank { get; set; }
    }

    [DataContract]
    public sealed class TalentTreeSaveData
    {
        [DataMember] public int SoulShards { get; set; }
        [DataMember] public List<TalentRankSaveEntry> Ranks { get; set; } = new List<TalentRankSaveEntry>();
    }

    /// <summary>
    /// Persistent Roguelite meta-progression tree (DAG with prerequisite guards, full Respec refund,
    /// automatic Soul Shard earning on <see cref="RunEndedEvent"/>, and JSON persistence via <see cref="ISaveStorage"/>).
    /// </summary>
    public sealed class TalentTree : IDisposable
    {
        public const string StorageKey = "meta_talents";

        private readonly List<TalentNode> _nodes = new List<TalentNode>();
        private readonly Dictionary<string, TalentNode> _nodeLookup = new Dictionary<string, TalentNode>(StringComparer.OrdinalIgnoreCase);
        private readonly IGameEventBus _eventBus;
        private bool _disposed;

        public int SoulShards { get; private set; }
        public IReadOnlyList<TalentNode> Nodes => _nodes.AsReadOnly();

        public TalentTree(IGameEventBus eventBus = null, int initialSouls = 0)
        {
            if (initialSouls < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(initialSouls), "Initial soul shards cannot be negative.");
            }

            _eventBus = eventBus;
            SoulShards = initialSouls;
            RegisterDefaultTree();

            _eventBus?.Subscribe<RunEndedEvent>(HandleRunEnded);
        }

        public void AddSoulShards(int amount)
        {
            if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount), "Soul shards to add must be positive.");
            SoulShards += amount;
        }

        /// <summary>
        /// Calculates and awards persistent Soul Shards earned at the end of a run (even on defeat).
        /// </summary>
        public int AwardSoulsForRun(RunEndedEvent evt)
        {
            if (evt == null) throw new ArgumentNullException(nameof(evt));

            int earned = 10 + (evt.FloorsCleared * 15) + (evt.EnemiesKilled * 2) + (evt.BossesKilled * 40) + (evt.IsVictory ? 100 : 0);
            SoulShards += earned;
            return earned;
        }

        public TalentNode GetNode(string talentId)
        {
            if (string.IsNullOrWhiteSpace(talentId)) return null;
            return _nodeLookup.TryGetValue(talentId, out TalentNode node) ? node : null;
        }

        public bool IsPrerequisiteMet(TalentNode node)
        {
            if (node == null) return false;
            if (string.IsNullOrEmpty(node.PrerequisiteId)) return true;

            TalentNode prereq = GetNode(node.PrerequisiteId);
            return prereq != null && prereq.CurrentRank >= 1;
        }

        public bool CanUpgrade(string talentId)
        {
            TalentNode node = GetNode(talentId);
            if (node == null || node.IsMaxed || !IsPrerequisiteMet(node))
            {
                return false;
            }

            return SoulShards >= node.GetNextRankCost();
        }

        public bool TryUpgrade(string talentId)
        {
            if (!CanUpgrade(talentId)) return false;

            TalentNode node = GetNode(talentId);
            int cost = node.GetNextRankCost();
            SoulShards -= cost;
            node.IncrementRank();
            _eventBus?.Publish(new TalentUpgradedEvent(node.Id, node.CurrentRank, cost));
            return true;
        }

        /// <summary>
        /// Resets every talent back to Rank 0 and refunds 100% of invested Soul Shards.
        /// </summary>
        public int RespecAll()
        {
            int refunded = 0;
            for (int i = 0; i < _nodes.Count; i++)
            {
                refunded += _nodes[i].ComputeTotalSoulsInvested();
                _nodes[i].ResetRank();
            }

            SoulShards += refunded;
            return refunded;
        }

        public PermanentTalentBonuses ComputePermanentBonuses()
        {
            int maxHp = 0;
            int maxMana = 0;
            int damage = 0;
            int armor = 0;
            float speed = 0.0f;
            int discount = 0;
            int goldBonus = 0;

            for (int i = 0; i < _nodes.Count; i++)
            {
                TalentNode n = _nodes[i];
                switch (n.StatType)
                {
                    case TalentStatType.MaxHealth: maxHp += (int)Math.Round(n.CurrentTotalValue); break;
                    case TalentStatType.MaxMana: maxMana += (int)Math.Round(n.CurrentTotalValue); break;
                    case TalentStatType.BonusDamage: damage += (int)Math.Round(n.CurrentTotalValue); break;
                    case TalentStatType.BonusArmor: armor += (int)Math.Round(n.CurrentTotalValue); break;
                    case TalentStatType.BonusSpeed: speed += n.CurrentTotalValue; break;
                    case TalentStatType.ShopDiscountPercent: discount += (int)Math.Round(n.CurrentTotalValue); break;
                    case TalentStatType.GoldBonusPercent: goldBonus += (int)Math.Round(n.CurrentTotalValue); break;
                }
            }

            return new PermanentTalentBonuses(maxHp, maxMana, damage, armor, speed, discount, goldBonus);
        }

        public void Save(ISaveStorage storage, ISaveSerializer serializer)
        {
            if (storage == null) throw new ArgumentNullException(nameof(storage));
            if (serializer == null) throw new ArgumentNullException(nameof(serializer));

            var data = new TalentTreeSaveData { SoulShards = SoulShards };
            for (int i = 0; i < _nodes.Count; i++)
            {
                data.Ranks.Add(new TalentRankSaveEntry { TalentId = _nodes[i].Id, Rank = _nodes[i].CurrentRank });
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

                TalentTreeSaveData data = serializer.Deserialize<TalentTreeSaveData>(payload);
                if (data == null) return;

                SoulShards = Math.Max(0, data.SoulShards);
                for (int i = 0; i < _nodes.Count; i++) _nodes[i].ResetRank();

                if (data.Ranks != null)
                {
                    for (int i = 0; i < data.Ranks.Count; i++)
                    {
                        TalentRankSaveEntry entry = data.Ranks[i];
                        TalentNode node = GetNode(entry?.TalentId);
                        if (node != null)
                        {
                            node.SetRankClamped(entry.Rank);
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is SerializationException || ex is FormatException)
            {
                // Corrupt meta file falls back safely to clean defaults
                SoulShards = 0;
                for (int i = 0; i < _nodes.Count; i++) _nodes[i].ResetRank();
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _eventBus?.Unsubscribe<RunEndedEvent>(HandleRunEnded);
        }

        private void HandleRunEnded(RunEndedEvent evt)
        {
            if (evt != null) AwardSoulsForRun(evt);
        }

        private void RegisterDefaultTree()
        {
            Register(new TalentNode("vitality", "Crystal Vitality", "+15 Max HP per rank.", TalentStatType.MaxHealth, 15f, maxRank: 5, baseSoulCost: 25));
            Register(new TalentNode("iron_skin", "Iron Skin", "+2 Base Armor per rank.", TalentStatType.BonusArmor, 2f, maxRank: 4, baseSoulCost: 35, prerequisiteId: "vitality"));
            Register(new TalentNode("arcane_flow", "Arcane Flow", "+10 Max Mana per rank.", TalentStatType.MaxMana, 10f, maxRank: 4, baseSoulCost: 30, prerequisiteId: "vitality"));
            Register(new TalentNode("swift_step", "Swift Footwork", "+0.3 Move Speed per rank.", TalentStatType.BonusSpeed, 0.3f, maxRank: 3, baseSoulCost: 30));
            Register(new TalentNode("crystal_greed", "Crystal Greed", "+10% Gold earned per rank.", TalentStatType.GoldBonusPercent, 10f, maxRank: 4, baseSoulCost: 35, prerequisiteId: "swift_step"));
            Register(new TalentNode("merchant_favor", "Merchant's Favor", "-5% Shop prices per rank.", TalentStatType.ShopDiscountPercent, 5f, maxRank: 3, baseSoulCost: 40, prerequisiteId: "crystal_greed"));
            Register(new TalentNode("warlord_might", "Warlord's Might", "+3 Weapon Damage per rank.", TalentStatType.BonusDamage, 3f, maxRank: 5, baseSoulCost: 45, prerequisiteId: "iron_skin"));
        }

        private void Register(TalentNode node)
        {
            _nodes.Add(node);
            _nodeLookup[node.Id] = node;
        }
    }
}
