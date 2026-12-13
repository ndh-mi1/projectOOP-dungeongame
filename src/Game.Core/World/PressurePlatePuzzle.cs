using System;
using System.Collections.Generic;
using Game.Core.Contracts;
using Game.Core.ValueObjects;

namespace Game.Core.World
{
    public sealed class PuzzleSolvedEvent
    {
        public string PuzzleId { get; }
        public int WrongAttempts { get; }

        public PuzzleSolvedEvent(string puzzleId, int wrongAttempts)
        {
            PuzzleId = puzzleId;
            WrongAttempts = wrongAttempts;
        }
    }

    /// <summary>
    /// Ordered sequence pressure-plate puzzle inside treasure/shrine rooms.
    /// Stepping on plates in the required sequence solves the puzzle and unlocks rewards;
    /// stepping out of order resets current progress cleanly without softlocking the player.
    /// </summary>
    public sealed class PressurePlatePuzzle
    {
        private readonly List<GridPos> _expectedSequence;
        private readonly IGameEventBus _eventBus;

        public string PuzzleId { get; }
        public IReadOnlyList<GridPos> ExpectedSequence => _expectedSequence.AsReadOnly();
        public int CurrentStepIndex { get; private set; }
        public int WrongAttemptCount { get; private set; }
        public bool IsSolved { get; private set; }

        public PressurePlatePuzzle(string puzzleId, IReadOnlyList<GridPos> expectedSequence, IGameEventBus eventBus = null)
        {
            if (string.IsNullOrWhiteSpace(puzzleId)) throw new ArgumentException("PuzzleId cannot be empty.", nameof(puzzleId));
            if (expectedSequence == null || expectedSequence.Count < 2)
            {
                throw new ArgumentException("Puzzle must contain at least 2 pressure plates.", nameof(expectedSequence));
            }

            PuzzleId = puzzleId;
            _expectedSequence = new List<GridPos>(expectedSequence);
            _eventBus = eventBus;
        }

        /// <summary>
        /// Handles an actor stepping onto <paramref name="position"/>.
        /// Returns true if the step advanced or solved the puzzle, false if ignored or wrong order.
        /// </summary>
        public bool StepOn(GridPos position)
        {
            if (IsSolved || !ContainsPlate(position))
            {
                return false;
            }

            if (_expectedSequence[CurrentStepIndex] == position)
            {
                CurrentStepIndex++;
                if (CurrentStepIndex >= _expectedSequence.Count)
                {
                    IsSolved = true;
                    _eventBus?.Publish(new PuzzleSolvedEvent(PuzzleId, WrongAttemptCount));
                }

                return true;
            }

            // Re-stepping on the plate that was just activated does not penalize the player
            if (CurrentStepIndex > 0 && _expectedSequence[CurrentStepIndex - 1] == position)
            {
                return false;
            }

            // Wrong plate -> reset progress cleanly
            CurrentStepIndex = 0;
            WrongAttemptCount++;
            return false;
        }

        private bool ContainsPlate(GridPos pos)
        {
            for (int i = 0; i < _expectedSequence.Count; i++)
            {
                if (_expectedSequence[i] == pos) return true;
            }

            return false;
        }
    }
}
