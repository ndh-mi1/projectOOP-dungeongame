namespace Game.Core.Loop
{
    /// <summary>
    /// Các trạng thái vòng đời tổng thể của ván chơi (Blueprint 7.1).
    /// </summary>
    public enum GameLifecycleState
    {
        Title = 0,
        Playing = 1,
        Paused = 2,
        Victory = 3,
        GameOver = 4
    }

    /// <summary>
    /// Pha chu kỳ 3.0 giây của bẫy gai sàn (Luật R-09).
    /// </summary>
    public enum SpikeTrapPhase
    {
        Safe = 0,
        Warning = 1,
        Active = 2
    }
}
