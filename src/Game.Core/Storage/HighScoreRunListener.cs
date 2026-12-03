using System;
using Game.Core.Contracts;
using Game.Core.Loop;

namespace Game.Core.Storage
{
    /// <summary>
    /// Observer bridge listening to TV1's <see cref="RunEndedEvent"/> on <see cref="IGameEventBus"/>
    /// and persisting match results into <see cref="HighScoreTracker"/>.
    /// </summary>
    public sealed class HighScoreRunListener : IDisposable
    {
        private readonly IGameEventBus _eventBus;
        private readonly HighScoreTracker _tracker;
        private readonly string _playerName;
        private bool _disposed;

        public HighScoreRunListener(IGameEventBus eventBus, HighScoreTracker tracker, string playerName = "Adventurer")
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
            _playerName = string.IsNullOrWhiteSpace(playerName) ? "Adventurer" : playerName;

            _eventBus.Subscribe<RunEndedEvent>(HandleRunEnded);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _eventBus.Unsubscribe<RunEndedEvent>(HandleRunEnded);
        }

        private void HandleRunEnded(RunEndedEvent evt)
        {
            if (evt == null) return;

            _tracker.RecordScore(new HighScoreEntry
            {
                PlayerName = _playerName,
                Score = Math.Max(0, evt.FinalScore),
                FloorReached = Math.Max(1, evt.FloorsCleared + 1),
                EnemiesDefeated = Math.Max(0, evt.EnemiesKilled),
                Victory = evt.IsVictory,
                DurationSeconds = Math.Max(0.0f, evt.ElapsedSeconds)
            });
        }
    }
}
