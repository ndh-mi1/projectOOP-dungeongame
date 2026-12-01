using System;
using Game.Core.Combat;
using Game.Core.Contracts;
using Game.Core.Entities;
using Game.Core.Events;
using Game.Core.Loop;

namespace Game.Presentation.CombatViews
{
    /// <summary>
    /// Thin Observer HUD view-model subscribing to <see cref="IGameEventBus"/>.
    /// Exposes read-only combat telemetry (HP/Mana/Level, Boss bar, Elemental Reaction banner, Run summary)
    /// for Unity UI binding and cleanly unsubscribes on <see cref="Dispose"/> to prevent memory leaks.
    /// </summary>
    public sealed class CombatHudView : IDisposable
    {
        private readonly IGameEventBus _eventBus;
        private bool _disposed;

        public int PlayerCurrentHealth { get; private set; }
        public int PlayerMaxHealth { get; private set; }
        public float PlayerHealthRatio => PlayerMaxHealth > 0 ? (float)PlayerCurrentHealth / PlayerMaxHealth : 0.0f;

        public int PlayerCurrentMana { get; private set; }
        public int PlayerMaxMana { get; private set; }
        public float PlayerManaRatio => PlayerMaxMana > 0 ? (float)PlayerCurrentMana / PlayerMaxMana : 0.0f;

        public int PlayerLevel { get; private set; }
        public int TotalKillsObserved { get; private set; }
        public int TotalExperienceObserved { get; private set; }

        public bool HasReactionBanner { get; private set; }
        public ReactionType LastReactionType { get; private set; }
        public int LastReactionDamage { get; private set; }

        public bool HasActiveBoss { get; private set; }
        public string ActiveBossName { get; private set; } = string.Empty;
        public int ActiveBossPhase { get; private set; }
        public float ActiveBossHealthRatio { get; private set; }

        public bool IsRunEnded { get; private set; }
        public bool IsVictory { get; private set; }
        public int FinalScore { get; private set; }

        public CombatHudView(IGameEventBus eventBus)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));

            _eventBus.Subscribe<EnemyKilledEvent>(HandleEnemyKilled);
            _eventBus.Subscribe<ReactionTriggeredEvent>(HandleReactionTriggered);
            _eventBus.Subscribe<RunEndedEvent>(HandleRunEnded);
        }

        /// <summary>
        /// Refreshes player HUD counters from the current <see cref="RoguePlayer"/> state.
        /// </summary>
        public void SyncPlayer(RoguePlayer player)
        {
            if (player == null)
            {
                throw new ArgumentNullException(nameof(player));
            }

            PlayerCurrentHealth = player.CurrentHealth;
            PlayerMaxHealth = player.MaxHealth;
            PlayerCurrentMana = player.CurrentMana;
            PlayerMaxMana = player.MaxMana;
            PlayerLevel = player.Level;
        }

        /// <summary>
        /// Refreshes the boss health bar and phase indicator, or clears it when boss is null/dead.
        /// </summary>
        public void SyncBoss(BossEnemy boss)
        {
            if (boss == null || boss.IsDead)
            {
                HasActiveBoss = false;
                ActiveBossName = string.Empty;
                ActiveBossPhase = 0;
                ActiveBossHealthRatio = 0.0f;
                return;
            }

            HasActiveBoss = true;
            ActiveBossName = boss.Name;
            ActiveBossPhase = boss.CurrentPhase;
            ActiveBossHealthRatio = boss.MaxHealth > 0 ? (float)boss.CurrentHealth / boss.MaxHealth : 0.0f;
        }

        public void ClearReactionBanner()
        {
            HasReactionBanner = false;
            LastReactionDamage = 0;
        }

        private void HandleEnemyKilled(EnemyKilledEvent killedEvent)
        {
            if (_disposed || killedEvent == null)
            {
                return;
            }

            TotalKillsObserved++;
            TotalExperienceObserved += killedEvent.ExperienceReward;
        }

        private void HandleReactionTriggered(ReactionTriggeredEvent reactionEvent)
        {
            if (_disposed || reactionEvent == null)
            {
                return;
            }

            HasReactionBanner = true;
            LastReactionType = reactionEvent.Type;
            LastReactionDamage = reactionEvent.DamageDealt;
        }

        private void HandleRunEnded(RunEndedEvent runEndedEvent)
        {
            if (_disposed || runEndedEvent == null)
            {
                return;
            }

            IsRunEnded = true;
            IsVictory = runEndedEvent.IsVictory;
            FinalScore = runEndedEvent.FinalScore;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _eventBus.Unsubscribe<EnemyKilledEvent>(HandleEnemyKilled);
            _eventBus.Unsubscribe<ReactionTriggeredEvent>(HandleReactionTriggered);
            _eventBus.Unsubscribe<RunEndedEvent>(HandleRunEnded);
        }
    }
}
