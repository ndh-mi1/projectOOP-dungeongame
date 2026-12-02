using System.Collections.Generic;

namespace Game.Core.Contracts
{
    /// <summary>
    /// Abstraction over persistent key-value storage (DIP).
    /// Allows Game.Core to save and load data without depending on System.IO or UnityEngine,
    /// and enables in-memory fakes for headless unit testing.
    /// </summary>
    public interface ISaveStorage
    {
        void Write(string key, string payload);
        bool Exists(string key);
        string Read(string key);
        bool Delete(string key);
        IReadOnlyList<string> ListKeys();
    }

    /// <summary>
    /// Abstraction over object-to-text serialization (e.g. JSON) injected into Core storage managers.
    /// </summary>
    public interface ISaveSerializer
    {
        string Serialize<T>(T value);
        T Deserialize<T>(string payload);
    }
}
