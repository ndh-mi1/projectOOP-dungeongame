namespace Game.Core.Loop
{
    /// <summary>
    /// Sự kiện phát qua IGameEventBus khi một lượt chơi kết thúc (Thắng R-19 hoặc Tử trận R-18).
    /// </summary>
    public sealed class RunEndedEvent
    {
        public bool IsVictory { get; }
        public int FinalScore { get; }
        public float ElapsedSeconds { get; }
        public int FloorsCleared { get; }
        public int EnemiesKilled { get; }
        public int BossesKilled { get; }

        public RunEndedEvent(
            bool isVictory,
            int finalScore,
            float elapsedSeconds,
            int floorsCleared,
            int enemiesKilled,
            int bossesKilled)
        {
            IsVictory = isVictory;
            FinalScore = finalScore;
            ElapsedSeconds = elapsedSeconds;
            FloorsCleared = floorsCleared;
            EnemiesKilled = enemiesKilled;
            BossesKilled = bossesKilled;
        }
    }
}
