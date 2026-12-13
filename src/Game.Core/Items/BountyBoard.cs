using System;
using System.Collections.Generic;
using Game.Core.Contracts;
using Game.Core.Events;
using Game.Core.World;

namespace Game.Core.Items
{
    public enum BountyObjectiveType
    {
        KillEnemies = 0,
        ClearRooms = 1,
        ReachFloor = 2
    }

    public sealed class BountyQuest
    {
        public string Id { get; }
        public string Title { get; }
        public BountyObjectiveType ObjectiveType { get; }
        public int TargetCount { get; }
        public int CurrentCount { get; private set; }
        public int GoldReward { get; }
        public bool IsCompleted => CurrentCount >= TargetCount;
        public bool IsClaimed { get; private set; }

        public BountyQuest(string id, string title, BountyObjectiveType objectiveType, int targetCount, int goldReward)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Bounty Id cannot be empty.", nameof(id));
            if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("Bounty Title cannot be empty.", nameof(title));
            if (targetCount < 1) throw new ArgumentOutOfRangeException(nameof(targetCount), "TargetCount must be at least 1.");
            if (goldReward < 1) throw new ArgumentOutOfRangeException(nameof(goldReward), "GoldReward must be at least 1.");

            Id = id;
            Title = title;
            ObjectiveType = objectiveType;
            TargetCount = targetCount;
            GoldReward = goldReward;
        }

        internal void Advance(int amount = 1)
        {
            if (amount > 0 && !IsCompleted)
            {
                CurrentCount = Math.Min(TargetCount, CurrentCount + amount);
            }
        }

        internal void SetProgressAtLeast(int value)
        {
            if (value > CurrentCount)
            {
                CurrentCount = Math.Min(TargetCount, value);
            }
        }

        internal bool MarkClaimed()
        {
            if (!IsCompleted || IsClaimed) return false;
            IsClaimed = true;
            return true;
        }
    }

    public sealed class BountyClaimedEvent
    {
        public string BountyId { get; }
        public int GoldReward { get; }

        public BountyClaimedEvent(string bountyId, int goldReward)
        {
            BountyId = bountyId;
            GoldReward = goldReward;
        }
    }

    /// <summary>
    /// Observer-driven dungeon bounty board tracking active run quests via <see cref="IGameEventBus"/>.
    /// </summary>
    public sealed class BountyBoard : IDisposable
    {
        private readonly IGameEventBus _eventBus;
        private readonly List<BountyQuest> _quests = new List<BountyQuest>();
        private bool _disposed;

        public IReadOnlyList<BountyQuest> Quests => _quests.AsReadOnly();

        public BountyBoard(IGameEventBus eventBus, IEnumerable<BountyQuest> quests = null)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));

            if (quests != null)
            {
                foreach (BountyQuest q in quests)
                {
                    if (q != null) _quests.Add(q);
                }
            }
            else
            {
                _quests.Add(new BountyQuest("bounty_kills", "Hunt 5 Monsters", BountyObjectiveType.KillEnemies, 5, 45));
                _quests.Add(new BountyQuest("bounty_rooms", "Clear 3 Rooms", BountyObjectiveType.ClearRooms, 3, 60));
                _quests.Add(new BountyQuest("bounty_floor", "Descend to Floor 3", BountyObjectiveType.ReachFloor, 3, 80));
            }

            _eventBus.Subscribe<EnemyKilledEvent>(HandleEnemyKilled);
            _eventBus.Subscribe<RoomStateChangedEvent>(HandleRoomStateChanged);
            _eventBus.Subscribe<FloorTransitionEvent>(HandleFloorTransition);
        }

        public bool TryClaimReward(string bountyId, Wallet wallet)
        {
            if (string.IsNullOrWhiteSpace(bountyId) || wallet == null) return false;

            for (int i = 0; i < _quests.Count; i++)
            {
                BountyQuest quest = _quests[i];
                if (string.Equals(quest.Id, bountyId, StringComparison.OrdinalIgnoreCase) && quest.MarkClaimed())
                {
                    wallet.AddGold(quest.GoldReward);
                    _eventBus.Publish(new BountyClaimedEvent(quest.Id, quest.GoldReward));
                    return true;
                }
            }

            return false;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _eventBus.Unsubscribe<EnemyKilledEvent>(HandleEnemyKilled);
            _eventBus.Unsubscribe<RoomStateChangedEvent>(HandleRoomStateChanged);
            _eventBus.Unsubscribe<FloorTransitionEvent>(HandleFloorTransition);
        }

        private void HandleEnemyKilled(EnemyKilledEvent evt)
        {
            if (evt == null) return;
            for (int i = 0; i < _quests.Count; i++)
            {
                if (_quests[i].ObjectiveType == BountyObjectiveType.KillEnemies) _quests[i].Advance();
            }
        }

        private void HandleRoomStateChanged(RoomStateChangedEvent evt)
        {
            if (evt == null || evt.NewState != RoomState.Cleared) return;
            for (int i = 0; i < _quests.Count; i++)
            {
                if (_quests[i].ObjectiveType == BountyObjectiveType.ClearRooms) _quests[i].Advance();
            }
        }

        private void HandleFloorTransition(FloorTransitionEvent evt)
        {
            if (evt == null) return;
            for (int i = 0; i < _quests.Count; i++)
            {
                if (_quests[i].ObjectiveType == BountyObjectiveType.ReachFloor) _quests[i].SetProgressAtLeast(evt.FloorNumber);
            }
        }
    }
}
