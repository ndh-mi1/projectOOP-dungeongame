using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using Game.Core.Contracts;

namespace Game.Core.Storage
{
    [DataContract]
    public sealed class HighScoreEntry
    {
        [DataMember] public string PlayerName { get; set; }
        [DataMember] public int Score { get; set; }
        [DataMember] public int FloorReached { get; set; }
        [DataMember] public int EnemiesDefeated { get; set; }
        [DataMember] public bool Victory { get; set; }
        [DataMember] public float DurationSeconds { get; set; }
        [DataMember] public string RecordedAtUtcIso { get; set; }
    }

    [DataContract]
    public sealed class HighScoreBoard
    {
        [DataMember] public List<HighScoreEntry> Entries { get; set; } = new List<HighScoreEntry>();
    }

    /// <summary>
    /// Tracks top run scores and match statistics persistently via <see cref="ISaveStorage"/>.
    /// Gracefully recovers if the leaderboard file is missing or corrupted.
    /// </summary>
    public sealed class HighScoreTracker
    {
        public const string StorageKey = "highscores";
        public const int DefaultMaxEntries = 10;

        private readonly ISaveStorage _storage;
        private readonly ISaveSerializer _serializer;
        private readonly int _maxEntries;

        public HighScoreTracker(ISaveStorage storage, ISaveSerializer serializer, int maxEntries = DefaultMaxEntries)
        {
            if (maxEntries < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maxEntries), "MaxEntries must be at least 1.");
            }

            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
            _maxEntries = maxEntries;
        }

        public IReadOnlyList<HighScoreEntry> GetTopScores()
        {
            HighScoreBoard board = LoadBoardOrEmpty();
            return board.Entries.AsReadOnly();
        }

        public IReadOnlyList<HighScoreEntry> RecordScore(HighScoreEntry entry)
        {
            if (entry == null)
            {
                throw new ArgumentNullException(nameof(entry));
            }

            if (string.IsNullOrWhiteSpace(entry.PlayerName))
            {
                throw new ArgumentException("PlayerName cannot be empty.", nameof(entry));
            }

            if (entry.Score < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(entry), "Score cannot be negative.");
            }

            if (string.IsNullOrWhiteSpace(entry.RecordedAtUtcIso))
            {
                entry.RecordedAtUtcIso = DateTime.UtcNow.ToString("O");
            }

            HighScoreBoard board = LoadBoardOrEmpty();
            board.Entries.Add(entry);
            board.Entries.Sort((a, b) => b.Score.CompareTo(a.Score));

            if (board.Entries.Count > _maxEntries)
            {
                board.Entries.RemoveRange(_maxEntries, board.Entries.Count - _maxEntries);
            }

            _storage.Write(StorageKey, _serializer.Serialize(board));
            return board.Entries.AsReadOnly();
        }

        public void Clear()
        {
            _storage.Delete(StorageKey);
        }

        private HighScoreBoard LoadBoardOrEmpty()
        {
            if (!_storage.Exists(StorageKey))
            {
                return new HighScoreBoard();
            }

            try
            {
                string payload = _storage.Read(StorageKey);
                if (string.IsNullOrWhiteSpace(payload))
                {
                    return new HighScoreBoard();
                }

                HighScoreBoard board = _serializer.Deserialize<HighScoreBoard>(payload);
                if (board == null || board.Entries == null)
                {
                    return new HighScoreBoard();
                }

                return board;
            }
            catch (Exception ex) when (ex is SerializationException || ex is FormatException || ex is InvalidOperationException)
            {
                return new HighScoreBoard();
            }
        }
    }
}
