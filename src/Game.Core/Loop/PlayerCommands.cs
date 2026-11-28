using System;
using Game.Core.Contracts;
using Game.Core.Entities;
using Game.Core.Physics;

namespace Game.Core.Loop
{
    internal static class PlayerSweptMovementHelper
    {
        private const float DiagonalNormalizeThreshold = 1.0f;
        private const float HalfScale = 0.5f;

        internal static bool TryMoveSwept(
            RoguePlayer player,
            ITileQuery tileQuery,
            float directionX,
            float directionY,
            float speedMultiplier,
            float colliderSize,
            float deltaTime)
        {
            if (player == null || tileQuery == null || player.IsDead || !player.StateMachine.CanMove || deltaTime <= 0.0f)
            {
                return false;
            }

            float lenSq = (directionX * directionX) + (directionY * directionY);
            if (lenSq <= float.Epsilon)
            {
                return false;
            }

            float nx = directionX;
            float ny = directionY;
            if (lenSq > DiagonalNormalizeThreshold)
            {
                float invLen = 1.0f / (float)Math.Sqrt(lenSq);
                nx *= invLen;
                ny *= invLen;
            }

            float velX = nx * player.BaseSpeed * speedMultiplier * deltaTime;
            float velY = ny * player.BaseSpeed * speedMultiplier * deltaTime;

            AABB2D bodyBox = AABB2D.FromCenter(player.PositionX, player.PositionY, colliderSize, colliderSize);
            MovementResult result = CollisionDetector.ResolveTileMovement(bodyBox, velX, velY, tileQuery);

            float halfBox = colliderSize * HalfScale;
            player.SetPosition(result.FinalX + halfBox, result.FinalY + halfBox);
            return true;
        }
    }

    /// <summary>
    /// Lệnh di chuyển người chơi có kiểm tra va chạm quét khối Swept AABB chống xuyên tường (Luật R-07).
    /// </summary>
    public sealed class MoveCommand : IPlayerCommand
    {
        private const float DefaultColliderSize = 0.70f;
        private const float NormalSpeedMultiplier = 1.0f;

        public float DirectionX { get; }
        public float DirectionY { get; }
        public float ColliderSize { get; }

        public MoveCommand(float directionX, float directionY, float colliderSize = DefaultColliderSize)
        {
            if (colliderSize <= 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(colliderSize), "Kích thước collider phải lớn hơn 0.");
            }

            DirectionX = directionX;
            DirectionY = directionY;
            ColliderSize = colliderSize;
        }

        public bool Execute(RoguePlayer player, ITileQuery tileQuery, float deltaTime)
        {
            return PlayerSweptMovementHelper.TryMoveSwept(
                player,
                tileQuery,
                DirectionX,
                DirectionY,
                NormalSpeedMultiplier,
                ColliderSize,
                deltaTime);
        }
    }

    /// <summary>
    /// Lệnh tung đòn tấn công; tuân thủ Guard đa hình trên ActorStateMachine (bị chặn khi Stunned/Dead).
    /// </summary>
    public sealed class AttackCommand : IPlayerCommand
    {
        public bool Execute(RoguePlayer player, ITileQuery tileQuery, float deltaTime)
        {
            if (player == null || player.IsDead)
            {
                return false;
            }

            return player.TryPerformAttack();
        }
    }

    /// <summary>
    /// Lệnh lướt né tốc độ cao kèm i-frames 0.3s (Luật R-02) và chặn xuyên tường bằng Swept AABB (R-07).
    /// </summary>
    public sealed class DashCommand : IPlayerCommand
    {
        private const float DefaultColliderSize = 0.70f;
        private const float DefaultDashSpeedMultiplier = 2.5f;
        private const float DefaultInvulnerabilitySeconds = 0.30f;

        public float DirectionX { get; }
        public float DirectionY { get; }
        public float DashSpeedMultiplier { get; }
        public float InvulnerabilityDuration { get; }
        public float ColliderSize { get; }

        public DashCommand(
            float directionX,
            float directionY,
            float dashSpeedMultiplier = DefaultDashSpeedMultiplier,
            float invulnerabilityDuration = DefaultInvulnerabilitySeconds,
            float colliderSize = DefaultColliderSize)
        {
            if (dashSpeedMultiplier < 1.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(dashSpeedMultiplier), "Hệ số lướt phải >= 1.0.");
            }

            if (invulnerabilityDuration <= 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(invulnerabilityDuration), "Thời lượng i-frames phải > 0.");
            }

            if (colliderSize <= 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(colliderSize), "Kích thước collider phải > 0.");
            }

            DirectionX = directionX;
            DirectionY = directionY;
            DashSpeedMultiplier = dashSpeedMultiplier;
            InvulnerabilityDuration = invulnerabilityDuration;
            ColliderSize = colliderSize;
        }

        public bool Execute(RoguePlayer player, ITileQuery tileQuery, float deltaTime)
        {
            bool moved = PlayerSweptMovementHelper.TryMoveSwept(
                player,
                tileQuery,
                DirectionX,
                DirectionY,
                DashSpeedMultiplier,
                ColliderSize,
                deltaTime);

            if (!moved)
            {
                return false;
            }

            player.TriggerInvulnerability(InvulnerabilityDuration);
            return true;
        }
    }
}
