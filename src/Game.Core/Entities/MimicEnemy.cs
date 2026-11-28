using System;
using Game.Core.AI;
using Game.Core.Contracts;
using Game.Core.ValueObjects;

namespace Game.Core.Entities
{
    /// <summary>
    /// Thực thể Quái rương ngụy trang kế thừa từ Enemy (Blueprint #15, AmbushAI).
    /// Bất động ở trạng thái ngụy trang cho tới khi người chơi áp sát dưới ngưỡng kích hoạt, tương tác hoặc tấn công.
    /// </summary>
    public class MimicEnemy : Enemy
    {
        private const float DefaultTriggerRadius = 1.5f;
        private const float DefaultAmbushCritMultiplier = 1.5f;

        private bool _hasPendingAmbushCrit;

        public bool IsDisguised { get; private set; }
        public float TriggerRadius { get; }
        public float AmbushCritMultiplier { get; }

        public MimicEnemy(
            Guid id,
            string name,
            string enemyType,
            float initialX,
            float initialY,
            int maxHealth,
            float baseSpeed,
            int experienceReward,
            IEnemyAI ambushAI,
            IGameEventBus eventBus = null,
            float triggerRadius = DefaultTriggerRadius,
            float ambushCritMultiplier = DefaultAmbushCritMultiplier)
            : base(id, name, enemyType, initialX, initialY, maxHealth, baseSpeed, experienceReward, ambushAI, eventBus)
        {
            if (triggerRadius <= 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(triggerRadius), "Bán kính kích hoạt Mimic phải lớn hơn 0.");
            }

            if (ambushCritMultiplier < 1.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(ambushCritMultiplier), "Hệ số chí mạng phục kích phải >= 1.0.");
            }

            TriggerRadius = triggerRadius;
            AmbushCritMultiplier = ambushCritMultiplier;
            IsDisguised = true;
            _hasPendingAmbushCrit = false;
        }

        public MimicEnemy(
            string name,
            string enemyType,
            float initialX,
            float initialY,
            int maxHealth,
            float baseSpeed,
            int experienceReward,
            IEnemyAI ambushAI,
            IGameEventBus eventBus = null)
            : this(Guid.NewGuid(), name, enemyType, initialX, initialY, maxHealth, baseSpeed, experienceReward, ambushAI, eventBus)
        {
        }

        /// <summary>
        /// Đánh thức Mimic thoát khỏi trạng thái rương ngụy trang khi người chơi tương tác hoặc bị tấn công.
        /// </summary>
        public bool Awaken()
        {
            if (IsDead || !IsDisguised)
            {
                return false;
            }

            IsDisguised = false;
            _hasPendingAmbushCrit = true;
            return true;
        }

        /// <summary>
        /// Kích hoạt khi người chơi mở nhầm rương giả.
        /// </summary>
        public bool Interact()
        {
            return Awaken();
        }

        /// <summary>
        /// Tiêu thụ đòn cắn bất ngờ đầu tiên ngay sau khi Mimic thức tỉnh.
        /// </summary>
        public bool ConsumeAmbushCrit()
        {
            if (!_hasPendingAmbushCrit)
            {
                return false;
            }

            _hasPendingAmbushCrit = false;
            return true;
        }

        public override void TakeDamage(DamageInfo damageInfo)
        {
            if (IsDisguised && !IsDead)
            {
                Awaken();
            }

            base.TakeDamage(damageInfo);
        }

        public override void Move(float directionX, float directionY, float deltaTime)
        {
            if (IsDisguised)
            {
                return;
            }

            base.Move(directionX, directionY, deltaTime);
        }

        public new void PerformAITurn(Actor target, ITileQuery tileQuery, float deltaTime)
        {
            if (IsDead || target == null || target.IsDead || tileQuery == null || deltaTime <= 0.0f)
            {
                return;
            }

            if (IsDisguised)
            {
                float dx = target.PositionX - PositionX;
                float dy = target.PositionY - PositionY;
                float distanceSquared = (dx * dx) + (dy * dy);

                if (distanceSquared >= TriggerRadius * TriggerRadius)
                {
                    return;
                }

                Awaken();
            }

            base.PerformAITurn(target, tileQuery, deltaTime);
        }
    }
}
