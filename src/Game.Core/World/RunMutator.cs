using System;
using System.Collections.Generic;

namespace Game.Core.World
{
    /// <summary>
    /// Abstract polymorphic Run Mutator (Strategy/Modifier pattern).
    /// Modifies floor difficulty, hazard density, economy, and score multipliers without editing generator logic (OCP).
    /// </summary>
    public abstract class RunMutator
    {
        public string Id { get; }
        public string Title { get; }
        public string Description { get; }
        public float ScoreMultiplierBonus { get; }

        public virtual float DifficultyBonus => 0.0f;
        public virtual float HazardDensityDelta => 0.0f;
        public virtual int ExtraEnemyBudget => 0;
        public virtual float GoldMultiplier => 1.0f;
        public virtual float PlayerMaxHpScale => 1.0f;
        public virtual bool DisablesShop => false;
        public virtual bool ForcesBossEveryFloor => false;

        protected RunMutator(string id, string title, string description, float scoreMultiplierBonus)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Description = description ?? string.Empty;
            ScoreMultiplierBonus = Math.Max(0.0f, scoreMultiplierBonus);
        }
    }

    public sealed class GlassCannonMutator : RunMutator
    {
        public override float PlayerMaxHpScale => 0.50f;
        public override float DifficultyBonus => 0.15f;

        public GlassCannonMutator()
            : base("glass_cannon", "Glass Cannon", "Player Max HP reduced by 50%, +40% Score.", scoreMultiplierBonus: 0.40f)
        {
        }
    }

    public sealed class SwarmingDepthsMutator : RunMutator
    {
        public override int ExtraEnemyBudget => 4;
        public override float DifficultyBonus => 0.20f;

        public SwarmingDepthsMutator()
            : base("swarming_depths", "Swarming Depths", "+4 extra enemies per floor, +35% Score.", scoreMultiplierBonus: 0.35f)
        {
        }
    }

    public sealed class CursedEconomyMutator : RunMutator
    {
        public override float GoldMultiplier => 0.60f;

        public CursedEconomyMutator()
            : base("cursed_economy", "Cursed Economy", "Gold drops reduced by 40%, +25% Score.", scoreMultiplierBonus: 0.25f)
        {
        }
    }

    public sealed class HazardousBiomesMutator : RunMutator
    {
        public override float HazardDensityDelta => 0.12f;

        public HazardousBiomesMutator()
            : base("hazardous_biomes", "Hazardous Biomes", "+12% Ice/Fire/Poison/Trap density in every room, +30% Score.", scoreMultiplierBonus: 0.30f)
        {
        }
    }

    public sealed class IronmanNoShopMutator : RunMutator
    {
        public override bool DisablesShop => true;

        public IronmanNoShopMutator()
            : base("ironman_no_shop", "Ironman Vow", "Dungeon Shop is sealed for the entire run, +35% Score.", scoreMultiplierBonus: 0.35f)
        {
        }
    }

    public sealed class BossFrenzyMutator : RunMutator
    {
        public override bool ForcesBossEveryFloor => true;
        public override float DifficultyBonus => 0.25f;

        public BossFrenzyMutator()
            : base("boss_frenzy", "Boss Frenzy", "A Boss guards every single floor, +50% Score.", scoreMultiplierBonus: 0.50f)
        {
        }
    }

    /// <summary>
    /// Aggregates active <see cref="RunMutator"/> selections and projects them onto any <see cref="FloorDescriptor"/>.
    /// Enforces safety clamps (HP scale >= 0.25, hazard density <= 0.45) to keep every run 100% winnable.
    /// </summary>
    public sealed class RunMutatorProfile
    {
        public const float MinSafeHpScale = 0.25f;
        public const float MaxSafeHazardDensity = 0.45f;

        private readonly List<RunMutator> _catalog = new List<RunMutator>
        {
            new GlassCannonMutator(),
            new SwarmingDepthsMutator(),
            new CursedEconomyMutator(),
            new HazardousBiomesMutator(),
            new IronmanNoShopMutator(),
            new BossFrenzyMutator()
        };

        private readonly HashSet<string> _enabledIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<RunMutator> AllMutators => _catalog.AsReadOnly();
        public int ActiveCount => _enabledIds.Count;

        public bool IsEnabled(string mutatorId) => !string.IsNullOrWhiteSpace(mutatorId) && _enabledIds.Contains(mutatorId);

        public bool Toggle(string mutatorId)
        {
            if (FindById(mutatorId) == null) return false;

            if (_enabledIds.Contains(mutatorId))
            {
                _enabledIds.Remove(mutatorId);
                return false;
            }

            _enabledIds.Add(mutatorId);
            return true;
        }

        public void Enable(string mutatorId)
        {
            if (FindById(mutatorId) != null) _enabledIds.Add(mutatorId);
        }

        public void ClearAll() => _enabledIds.Clear();

        public IReadOnlyList<RunMutator> GetActiveMutators()
        {
            var list = new List<RunMutator>();
            for (int i = 0; i < _catalog.Count; i++)
            {
                if (_enabledIds.Contains(_catalog[i].Id)) list.Add(_catalog[i]);
            }

            return list.AsReadOnly();
        }

        public float TotalScoreMultiplier
        {
            get
            {
                float mult = 1.0f;
                foreach (RunMutator m in GetActiveMutators()) mult += m.ScoreMultiplierBonus;
                return mult;
            }
        }

        public float EffectivePlayerHpScale
        {
            get
            {
                float scale = 1.0f;
                foreach (RunMutator m in GetActiveMutators()) scale *= m.PlayerMaxHpScale;
                return Math.Max(MinSafeHpScale, scale);
            }
        }

        public float EffectiveGoldMultiplier
        {
            get
            {
                float mult = 1.0f;
                foreach (RunMutator m in GetActiveMutators()) mult *= m.GoldMultiplier;
                return mult;
            }
        }

        public bool IsShopAllowed
        {
            get
            {
                foreach (RunMutator m in GetActiveMutators())
                {
                    if (m.DisablesShop) return false;
                }

                return true;
            }
        }

        /// <summary>
        /// Produces a modified <see cref="FloorDescriptor"/> with all active mutator effects applied safely.
        /// </summary>
        public FloorDescriptor ApplyTo(FloorDescriptor baseFloor)
        {
            if (baseFloor == null) throw new ArgumentNullException(nameof(baseFloor));

            float difficulty = baseFloor.DifficultyMultiplier;
            float hazardDensity = baseFloor.HazardDensity;
            int enemyBudget = baseFloor.EnemyBudget;
            bool hasBoss = baseFloor.HasBoss;
            string bossType = baseFloor.BossType;

            foreach (RunMutator m in GetActiveMutators())
            {
                difficulty += m.DifficultyBonus;
                hazardDensity += m.HazardDensityDelta;
                enemyBudget += m.ExtraEnemyBudget;
                if (m.ForcesBossEveryFloor && !hasBoss)
                {
                    hasBoss = true;
                    bossType = "CryoWardenBoss";
                }
            }

            return new FloorDescriptor(
                baseFloor.Mode,
                baseFloor.FloorNumber,
                baseFloor.Name,
                baseFloor.Biome,
                baseFloor.Width,
                baseFloor.Height,
                baseFloor.MaxBspDepth,
                Math.Max(1, enemyBudget),
                hasBoss,
                bossType,
                Math.Min(MaxSafeHazardDensity, Math.Max(0.0f, hazardDensity)),
                difficulty,
                baseFloor.IsFinalFloor);
        }

        private RunMutator FindById(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            for (int i = 0; i < _catalog.Count; i++)
            {
                if (string.Equals(_catalog[i].Id, id, StringComparison.OrdinalIgnoreCase)) return _catalog[i];
            }

            return null;
        }
    }
}
