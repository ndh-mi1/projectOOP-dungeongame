using System;
using Game.Core.AI;
using Game.Core.Contracts;
using Game.Core.Events;
using Game.Core.Physics;
using Game.Core.ValueObjects;

namespace Game.Core.Entities
{
    /// <summary>
    /// Thực thể kẻ địch trong hầm ngục kế thừa từ Actor.
    /// Minh chứng GoF Strategy Pattern: Ủy quyền ra quyết định di chuyển cho IEnemyAI.
    /// Hỗ trợ hoán đổi chiến thuật trong thời gian chạy (Runtime Strategy Swap).
    /// </summary>
    public class Enemy : Actor
    {
        private const int DefaultMinReward = 0;
        private const float CellCenterOffset = 0.5f;
        private const float DefaultEnemyColliderSize = 0.65f;
        private const float DiagonalNormalizeThreshold = 1.0f;
        private IEnemyAI _aiStrategy;
        private readonly IGameEventBus _eventBus;

        public string EnemyType { get; }
        public int ExperienceReward { get; }
        public IEnemyAI CurrentAI => _aiStrategy;

        public Enemy(
            Guid id,
            string name,
            string enemyType,
            float initialX,
            float initialY,
            int maxHealth,
            float baseSpeed,
            int experienceReward,
            IEnemyAI initialAI,
            IGameEventBus eventBus = null)
            : base(id, name, initialX, initialY, maxHealth, baseSpeed)
        {
            if (string.IsNullOrWhiteSpace(enemyType))
            {
                throw new ArgumentException("Loại kẻ địch không được để trống.", nameof(enemyType));
            }

            EnemyType = enemyType;
            ExperienceReward = Math.Max(DefaultMinReward, experienceReward);
            _aiStrategy = initialAI ?? throw new ArgumentNullException(nameof(initialAI), "Chiến thuật AI khởi tạo không được null.");
            _eventBus = eventBus;
        }

        public Enemy(
            string name,
            string enemyType,
            float initialX,
            float initialY,
            int maxHealth,
            float baseSpeed,
            int experienceReward,
            IEnemyAI initialAI,
            IGameEventBus eventBus = null)
            : this(Guid.NewGuid(), name, enemyType, initialX, initialY, maxHealth, baseSpeed, experienceReward, initialAI, eventBus)
        {
        }

        /// <summary>
        /// Hoán đổi chiến thuật hành vi tại thời gian thực (GoF Strategy Pattern - Tiêu chí 4.6).
        /// </summary>
        /// <param name="newStrategy">Chiến thuật mới thay thế.</param>
        public void SetAIStrategy(IEnemyAI newStrategy)
        {
            _aiStrategy = newStrategy ?? throw new ArgumentNullException(nameof(newStrategy), "Chiến thuật mới không được null.");
        }

        /// <summary>
        /// Thực thi 1 chu kỳ ra quyết định và di chuyển của AI theo chiến thuật hiện tại.
        /// Hướng về tâm ô mục tiêu (X + 0.5, Y + 0.5) và phân giải va chạm bằng Swept AABB để không bao giờ trèo lên tường.
        /// </summary>
        public void PerformAITurn(Actor target, ITileQuery tileQuery, float deltaTime)
        {
            if (IsDead || !StateMachine.CanMove || target == null || target.IsDead || tileQuery == null || deltaTime <= 0.0f)
            {
                return;
            }

            GridPos nextCell = _aiStrategy.DecideNextCell(this, target, tileQuery);
            if (nextCell == GridPosition)
            {
                return;
            }

            float targetX = nextCell.X != GridPosition.X ? nextCell.X + CellCenterOffset : PositionX;
            float targetY = nextCell.Y != GridPosition.Y ? nextCell.Y + CellCenterOffset : PositionY;
            float dirX = targetX - PositionX;
            float dirY = targetY - PositionY;

            float lenSq = (dirX * dirX) + (dirY * dirY);
            if (lenSq <= float.Epsilon)
            {
                return;
            }

            float nx = dirX;
            float ny = dirY;
            if (lenSq > DiagonalNormalizeThreshold)
            {
                float invLen = 1.0f / (float)Math.Sqrt(lenSq);
                nx *= invLen;
                ny *= invLen;
            }

            float velX = nx * BaseSpeed * deltaTime;
            float velY = ny * BaseSpeed * deltaTime;

            AABB2D bodyBox = AABB2D.FromCenter(PositionX, PositionY, DefaultEnemyColliderSize, DefaultEnemyColliderSize);
            MovementResult result = CollisionDetector.ResolveTileMovement(bodyBox, velX, velY, tileQuery);

            float halfBox = DefaultEnemyColliderSize * CellCenterOffset;
            SetPosition(result.FinalX + halfBox, result.FinalY + halfBox);
        }

        public override void Update(float deltaTime)
        {
            if (IsDead || deltaTime <= 0.0f)
            {
                return;
            }

            base.Update(deltaTime);
        }

        /// <summary>
        /// Kích hoạt khi quái vật bị tiêu diệt, phát sự kiện lên GameEventBus để phân hệ TV2 nhận biết rơi đồ.
        /// </summary>
        protected override void OnKilled()
        {
            base.OnKilled();

            _eventBus?.Publish(new EnemyKilledEvent(Id, EnemyType, GridPosition, ExperienceReward));
        }
    }
}
