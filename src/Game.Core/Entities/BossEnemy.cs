using System;
using Game.Core.AI;
using Game.Core.Contracts;
using Game.Core.ValueObjects;

namespace Game.Core.Entities
{
    /// <summary>
    /// Thực thể Trùm cuối / Đại Thủ lĩnh đa pha hành vi kế thừa từ Enemy (Blueprint #14).
    /// Tự động chuyển đổi pha chiến đấu và chiến thuật IEnemyAI khi máu giảm qua ngưỡng quy định.
    /// </summary>
    public class BossEnemy : Enemy
    {
        private const int InitialPhase = 1;
        private const int MidPhase = 2;
        private const int EnragePhase = 3;
        private const float DefaultPhase2Threshold = 0.60f;
        private const float DefaultPhase3Threshold = 0.30f;
        private const float DefaultEnrageSpeedMultiplier = 1.50f;

        private readonly float _phase2Threshold;
        private readonly float _phase3Threshold;
        private readonly float _enrageSpeedMultiplier;
        private readonly IEnemyAI _phase2AI;
        private readonly IEnemyAI _phase3AI;
        private bool _isEnraged;

        public int CurrentPhase { get; private set; }
        public float Phase2Threshold => _phase2Threshold;
        public float Phase3Threshold => _phase3Threshold;
        public bool IsEnraged => _isEnraged;

        /// <summary>
        /// Sự kiện phát khi Boss chuyển pha (previousPhase, newPhase).
        /// </summary>
        public event Action<int, int> PhaseChanged;

        public BossEnemy(
            Guid id,
            string name,
            string enemyType,
            float initialX,
            float initialY,
            int maxHealth,
            float baseSpeed,
            int experienceReward,
            IEnemyAI phase1AI,
            IEnemyAI phase2AI = null,
            IEnemyAI phase3AI = null,
            IGameEventBus eventBus = null,
            float phase2Threshold = DefaultPhase2Threshold,
            float phase3Threshold = DefaultPhase3Threshold,
            float enrageSpeedMultiplier = DefaultEnrageSpeedMultiplier)
            : base(id, name, enemyType, initialX, initialY, maxHealth, baseSpeed, experienceReward, phase1AI, eventBus)
        {
            if (phase2Threshold <= 0.0f || phase2Threshold >= 1.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(phase2Threshold), "Ngưỡng pha 2 phải nằm trong khoảng (0, 1).");
            }

            if (phase3Threshold <= 0.0f || phase3Threshold >= phase2Threshold)
            {
                throw new ArgumentOutOfRangeException(nameof(phase3Threshold), "Ngưỡng pha 3 phải dương và nhỏ hơn ngưỡng pha 2.");
            }

            if (enrageSpeedMultiplier < 1.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(enrageSpeedMultiplier), "Hệ số tăng tốc cuồng nộ phải >= 1.0.");
            }

            _phase2AI = phase2AI;
            _phase3AI = phase3AI;
            _phase2Threshold = phase2Threshold;
            _phase3Threshold = phase3Threshold;
            _enrageSpeedMultiplier = enrageSpeedMultiplier;
            CurrentPhase = InitialPhase;
        }

        public BossEnemy(
            string name,
            string enemyType,
            float initialX,
            float initialY,
            int maxHealth,
            float baseSpeed,
            int experienceReward,
            IEnemyAI phase1AI,
            IEnemyAI phase2AI = null,
            IEnemyAI phase3AI = null,
            IGameEventBus eventBus = null)
            : this(
                Guid.NewGuid(),
                name,
                enemyType,
                initialX,
                initialY,
                maxHealth,
                baseSpeed,
                experienceReward,
                phase1AI,
                phase2AI,
                phase3AI,
                eventBus)
        {
        }

        public override void TakeDamage(DamageInfo damageInfo)
        {
            base.TakeDamage(damageInfo);

            if (!IsDead)
            {
                EvaluatePhaseTransition();
            }
        }

        private void EvaluatePhaseTransition()
        {
            float hpRatio = (float)CurrentHealth / MaxHealth;
            int targetPhase = InitialPhase;

            if (hpRatio <= _phase3Threshold)
            {
                targetPhase = EnragePhase;
            }
            else if (hpRatio <= _phase2Threshold)
            {
                targetPhase = MidPhase;
            }

            if (targetPhase <= CurrentPhase)
            {
                return;
            }

            int previousPhase = CurrentPhase;
            CurrentPhase = targetPhase;

            if (CurrentPhase == MidPhase && _phase2AI != null)
            {
                SetAIStrategy(_phase2AI);
            }
            else if (CurrentPhase == EnragePhase)
            {
                IEnemyAI nextStrategy = _phase3AI ?? _phase2AI;
                if (nextStrategy != null)
                {
                    SetAIStrategy(nextStrategy);
                }

                if (!_isEnraged)
                {
                    BaseSpeed *= _enrageSpeedMultiplier;
                    _isEnraged = true;
                }
            }

            PhaseChanged?.Invoke(previousPhase, CurrentPhase);
        }
    }
}
