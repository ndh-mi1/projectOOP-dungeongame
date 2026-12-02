using System;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using Game.Core.Contracts;

namespace Game.Infrastructure.Storage
{
    /// <summary>
    /// JSON serializer implementation using BCL <see cref="DataContractJsonSerializer"/>.
    /// Zero external package dependencies — works identically in Unity 6 and headless .NET tests.
    /// </summary>
    public sealed class JsonSaveSerializer : ISaveSerializer
    {
        public string Serialize<T>(T value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            var serializer = new DataContractJsonSerializer(typeof(T));
            using (var stream = new MemoryStream())
            {
                serializer.WriteObject(stream, value);
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }

        public T Deserialize<T>(string payload)
        {
            if (string.IsNullOrWhiteSpace(payload))
            {
                throw new ArgumentException("JSON payload cannot be empty.", nameof(payload));
            }

            var serializer = new DataContractJsonSerializer(typeof(T));
            byte[] bytes = Encoding.UTF8.GetBytes(payload);
            using (var stream = new MemoryStream(bytes))
            {
                return (T)serializer.ReadObject(stream);
            }
        }
    }
}
