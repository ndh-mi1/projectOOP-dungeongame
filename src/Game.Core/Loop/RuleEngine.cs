using System;
using System.Collections.Generic;
using Game.Core.Entities;
using Game.Core.ValueObjects;

namespace Game.Core.Loop
{
    /// <summary>
    /// Bộ đánh giá và thực thi các luật chơi cốt lõi R-08..R-19 tách biệt khỏi Unity Engine (Tiêu chí 3.1).
    /// Mọi hằng số cân bằng được định danh tường minh, cho phép kiểm chứng trực tiếp bằng Unit Test.
    /// </summary>
    public class RuleEngine
    {
        public const float PitFallHealthLossRatio = 0.20f;
        public const float PitFallStunDurationSeconds = 0.8f;
        public const float SpikeTrapCycleSeconds = 3.0f;
        public const float SpikeTrapSafeEndSeconds = 1.5f;
        public const float SpikeTrapWarningEndSeconds = 2.0f;
        public const int SpikeTrapDamage = 15;
        public const int RequiredCrystalShardsForVictory = 3;

        private const int ScorePerEnemyKill = 50;
        private const int ScorePerBossKill = 1000;
        private const int ScorePerGold = 5;
        private const int ScorePerFloor = 500;
        private const int ScorePenaltyPerSecond = 2;
        private const float CycleBoundaryEpsilon = 0.0001f;

        /// <summary>
        /// Luật R-08: Rơi xuống hố sâu gây mất 20% máu hiện tại, choáng 0.8s và đưa về ô an toàn gần nhất.
        /// </summary>
        public int ApplyPitFall(Actor actor, float safeX, float safeY)
        {
            if (actor == null)
            {
                throw new ArgumentNullException(nameof(actor));
            }

            if (actor.IsDead)
            {
                return 0;
            }

            int pitDamage = Math.Max(1, (int)Math.Round(actor.CurrentHealth * PitFallHealthLossRatio));
            int healthBefore = actor.CurrentHealth;
            actor.TakeDamage(new DamageInfo(pitDamage, DamageType.Physical));
            int actualDamage = healthBefore - actor.CurrentHealth;

            if (!actor.IsDead)
            {
                actor.ApplyStun(PitFallStunDurationSeconds);
                actor.SetPosition(safeX, safeY);
            }

            return actualDamage;
        }

        /// <summary>
        /// Luật R-09: Đánh giá pha bẫy gai chu kỳ 3.0s (0..1.5s An toàn, 1.5..2.0s Cảnh báo, 2.0..3.0s Kích hoạt).
        /// </summary>
        public SpikeTrapPhase EvaluateSpikeTrapPhase(float elapsedSeconds)
        {
            if (elapsedSeconds < 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(elapsedSeconds), "Thời gian trôi qua không được âm.");
            }

            float phaseTime = elapsedSeconds % SpikeTrapCycleSeconds;

            if (phaseTime < SpikeTrapSafeEndSeconds - CycleBoundaryEpsilon)
            {
                return SpikeTrapPhase.Safe;
            }

            if (phaseTime < SpikeTrapWarningEndSeconds - CycleBoundaryEpsilon)
            {
                return SpikeTrapPhase.Warning;
            }

            return SpikeTrapPhase.Active;
        }

        /// <summary>
        /// Luật R-10: Phòng Combat chỉ mở khóa niêm phong khi toàn bộ kẻ địch trong phòng đều đã bị tiêu diệt.
        /// </summary>
        public bool IsRoomCleared(IReadOnlyList<Enemy> enemies)
        {
            if (enemies == null || enemies.Count == 0)
            {
                return true;
            }

            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] != null && !enemies[i].IsDead)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Luật R-17: Tính tổng điểm Run theo công thức chuẩn hóa từ Content Bible.
        /// </summary>
        public int CalculateRunScore(
            int enemiesKilled,
            int bossesKilled,
            int goldCollected,
            int floorsCleared,
            float elapsedSeconds)
        {
            if (enemiesKilled < 0 || bossesKilled < 0 || goldCollected < 0 || floorsCleared < 0 || elapsedSeconds < 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(elapsedSeconds), "Các chỉ số tính điểm không được âm.");
            }

            int positiveScore =
                (enemiesKilled * ScorePerEnemyKill) +
                (bossesKilled * ScorePerBossKill) +
                (goldCollected * ScorePerGold) +
                (floorsCleared * ScorePerFloor);

            int timePenalty = (int)Math.Floor(elapsedSeconds) * ScorePenaltyPerSecond;
            return Math.Max(0, positiveScore - timePenalty);
        }

        /// <summary>
        /// Luật R-18: Kích hoạt kết thúc thất bại ngay khi máu người chơi về 0.
        /// </summary>
        public bool ShouldTriggerGameOver(RoguePlayer player)
        {
            return player != null && player.IsDead;
        }

        /// <summary>
        /// Luật R-19: Chiến thắng chỉ hợp lệ khi Boss cuối bị hạ gục và thu thập đủ 3 Mảnh Pha Lê.
        /// </summary>
        public bool ShouldTriggerVictory(bool finalBossDefeated, int crystalShardsCollected)
        {
            return finalBossDefeated && crystalShardsCollected >= RequiredCrystalShardsForVictory;
        }
    }
}
