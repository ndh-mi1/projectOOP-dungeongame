using System;

namespace Game.Core.Exceptions
{
    /// <summary>
    /// Base custom exception for all domain and persistence errors across TV1 and TV2 modules.
    /// </summary>
    public abstract class GameException : Exception
    {
        protected GameException(string message)
            : base(message)
        {
        }

        protected GameException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }

    /// <summary>
    /// Thrown when a save file is malformed JSON, missing required fields, or violates domain invariants.
    /// </summary>
    public sealed class SaveDataCorruptedException : GameException
    {
        public string SlotName { get; }

        public SaveDataCorruptedException(string slotName, string message)
            : base(message)
        {
            SlotName = slotName;
        }

        public SaveDataCorruptedException(string slotName, string message, Exception innerException)
            : base(message, innerException)
        {
            SlotName = slotName;
        }
    }

    /// <summary>
    /// Thrown when attempting to load a save slot that does not exist.
    /// </summary>
    public sealed class SaveSlotNotFoundException : GameException
    {
        public string SlotName { get; }

        public SaveSlotNotFoundException(string slotName)
            : base($"Save slot '{slotName}' was not found.")
        {
            SlotName = slotName;
        }
    }

    /// <summary>
    /// Thrown when external game configuration or balancing data contains invalid values.
    /// </summary>
    public sealed class InvalidConfigDataException : GameException
    {
        public InvalidConfigDataException(string message)
            : base(message)
        {
        }

        public InvalidConfigDataException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
