using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Entities;
using Game.Core.ValueObjects;

namespace Game.Core.World
{
    /// <summary>
    /// Enumeration of all tile types in the dungeon grid, including room obstacles and lockable doors.
    /// </summary>
    public enum TileType
    {
        Void = 0,
        Floor = 1,
        Wall = 2,
        Door = 3,
        StairsDown = 4,
        Water = 5,
        Lava = 6,
        Trap = 7,
        Basalt = 8,
        Ice = 9,
        Poison = 10,
        Fire = 11,
        LockedDoor = 12
    }

    /// <summary>
    /// Flyweight class representing shared intrinsic properties and step behavior of a terrain tile.
    /// Eliminates per-cell memory overhead across large dungeon grids.
    /// </summary>
    public sealed class TileKind
    {
        public TileType Type { get; }
        public string Name { get; }
        public bool IsWalkable { get; }
        public bool IsOpaque { get; }
        public float MovementCost { get; }
        public int StepDamage { get; }
        public DamageType StepDamageType { get; }
        public StatusEffectType? StepStatusEffect { get; }

        private TileKind(
            TileType type,
            string name,
            bool isWalkable,
            bool isOpaque,
            float movementCost = 1.0f,
            int stepDamage = 0,
            DamageType stepDamageType = DamageType.Physical,
            StatusEffectType? stepStatusEffect = null)
        {
            Type = type;
            Name = name ?? throw new ArgumentNullException(nameof(name));
            IsWalkable = isWalkable;
            IsOpaque = isOpaque;
            MovementCost = movementCost;
            StepDamage = stepDamage;
            StepDamageType = stepDamageType;
            StepStatusEffect = stepStatusEffect;
        }

        public static readonly TileKind Void = new TileKind(TileType.Void, "Void", isWalkable: false, isOpaque: true, movementCost: float.PositiveInfinity);
        public static readonly TileKind Floor = new TileKind(TileType.Floor, "Stone Floor", isWalkable: true, isOpaque: false, movementCost: 1.0f);
        public static readonly TileKind Wall = new TileKind(TileType.Wall, "Stone Wall", isWalkable: false, isOpaque: true, movementCost: float.PositiveInfinity);
        public static readonly TileKind Door = new TileKind(TileType.Door, "Dungeon Door", isWalkable: true, isOpaque: false, movementCost: 1.0f);
        public static readonly TileKind LockedDoor = new TileKind(TileType.LockedDoor, "Locked Room Gate", isWalkable: false, isOpaque: true, movementCost: float.PositiveInfinity);
        public static readonly TileKind StairsDown = new TileKind(TileType.StairsDown, "Stairs Down", isWalkable: true, isOpaque: false, movementCost: 1.0f);
        public static readonly TileKind Water = new TileKind(TileType.Water, "Shallow Water", isWalkable: true, isOpaque: false, movementCost: 1.5f);
        public static readonly TileKind Lava = new TileKind(TileType.Lava, "Molten Lava", isWalkable: true, isOpaque: false, movementCost: 2.0f, stepDamage: 15, stepDamageType: DamageType.Fire, stepStatusEffect: StatusEffectType.Burn);
        public static readonly TileKind Trap = new TileKind(TileType.Trap, "Spike Trap", isWalkable: true, isOpaque: false, movementCost: 1.0f, stepDamage: 10, stepDamageType: DamageType.Physical);
        public static readonly TileKind Basalt = new TileKind(TileType.Basalt, "Solidified Basalt", isWalkable: true, isOpaque: false, movementCost: 1.0f);
        public static readonly TileKind Ice = new TileKind(TileType.Ice, "Slippery Ice", isWalkable: true, isOpaque: false, movementCost: 0.6f, stepDamage: 4, stepDamageType: DamageType.Ice, stepStatusEffect: StatusEffectType.Freeze);
        public static readonly TileKind Poison = new TileKind(TileType.Poison, "Poison Pool", isWalkable: true, isOpaque: false, movementCost: 1.2f, stepDamage: 6, stepDamageType: DamageType.Poison, stepStatusEffect: StatusEffectType.Poison);
        public static readonly TileKind Fire = new TileKind(TileType.Fire, "Fire Brazier", isWalkable: true, isOpaque: false, movementCost: 1.1f, stepDamage: 8, stepDamageType: DamageType.Fire, stepStatusEffect: StatusEffectType.Burn);

        private static readonly Dictionary<TileType, TileKind> Registry = new Dictionary<TileType, TileKind>
        {
            { TileType.Void, Void },
            { TileType.Floor, Floor },
            { TileType.Wall, Wall },
            { TileType.Door, Door },
            { TileType.LockedDoor, LockedDoor },
            { TileType.StairsDown, StairsDown },
            { TileType.Water, Water },
            { TileType.Lava, Lava },
            { TileType.Trap, Trap },
            { TileType.Basalt, Basalt },
            { TileType.Ice, Ice },
            { TileType.Poison, Poison },
            { TileType.Fire, Fire }
        };

        /// <summary>
        /// Retrieves the shared Flyweight instance for the specified <see cref="TileType"/>.
        /// </summary>
        public static TileKind FromType(TileType type)
        {
            if (Registry.TryGetValue(type, out TileKind kind))
            {
                return kind;
            }

            throw new ArgumentOutOfRangeException(nameof(type), $"Unknown TileType: {type}");
        }

        /// <summary>
        /// Applies terrain step damage and optional elemental status effects (Burn, Poison, Freeze)
        /// when an actor enters this tile.
        /// </summary>
        public void OnStep(Actor actor, StatusEffectManager statusEffects = null)
        {
            if (actor == null)
            {
                throw new ArgumentNullException(nameof(actor));
            }

            if (actor.IsDead)
            {
                return;
            }

            if (StepDamage > 0)
            {
                actor.TakeDamage(new DamageInfo(StepDamage, StepDamageType));
            }

            if (statusEffects != null && !actor.IsDead && StepStatusEffect.HasValue)
            {
                StatusEffect effect = CreateStatusEffect(StepStatusEffect.Value);
                if (effect != null)
                {
                    statusEffects.ApplyEffect(effect);
                }
            }
        }

        private static StatusEffect CreateStatusEffect(StatusEffectType type)
        {
            switch (type)
            {
                case StatusEffectType.Burn:
                    return new BurnEffect();
                case StatusEffectType.Poison:
                    return new PoisonEffect();
                case StatusEffectType.Freeze:
                    return new FreezeEffect(duration: 0.75f);
                default:
                    return null;
            }
        }
    }
}
