using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using Game.Core.Contracts;

namespace Game.Core.Tests.Fakes
{
    /// <summary>
    /// In-memory fake of <see cref="ISaveStorage"/> for deterministic, disk-free unit tests.
    /// </summary>
    public sealed class InMemorySaveStorage : ISaveStorage
    {
        private readonly Dictionary<string, string> _store = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public void Write(string key, string payload)
        {
            _store[key] = payload;
        }

        public bool Exists(string key) => _store.ContainsKey(key);

        public string Read(string key) => _store[key];

        public bool Delete(string key) => _store.Remove(key);

        public IReadOnlyList<string> ListKeys() => new List<string>(_store.Keys).AsReadOnly();
    }

    /// <summary>
    /// Headless JSON serializer for EditMode tests (mirrors Game.Infrastructure.Storage.JsonSaveSerializer).
    /// </summary>
    public sealed class TestJsonSerializer : ISaveSerializer
    {
        public string Serialize<T>(T value)
        {
            var serializer = new DataContractJsonSerializer(typeof(T));
            using (var stream = new MemoryStream())
            {
                serializer.WriteObject(stream, value);
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }

        public T Deserialize<T>(string payload)
        {
            var serializer = new DataContractJsonSerializer(typeof(T));
            byte[] bytes = Encoding.UTF8.GetBytes(payload);
            using (var stream = new MemoryStream(bytes))
            {
                return (T)serializer.ReadObject(stream);
            }
        }
    }
}
