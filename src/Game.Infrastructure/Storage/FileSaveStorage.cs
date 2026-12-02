using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Game.Core.Contracts;

namespace Game.Infrastructure.Storage
{
    /// <summary>
    /// File-system implementation of <see cref="ISaveStorage"/> with atomic temp-file writes
    /// and strict key sanitization (prevents path traversal).
    /// </summary>
    public sealed class FileSaveStorage : ISaveStorage
    {
        private const string FileExtension = ".json";

        private readonly string _rootDirectory;

        public FileSaveStorage(string rootDirectory)
        {
            if (string.IsNullOrWhiteSpace(rootDirectory))
            {
                throw new ArgumentException("Root directory cannot be empty.", nameof(rootDirectory));
            }

            _rootDirectory = Path.GetFullPath(rootDirectory);
            Directory.CreateDirectory(_rootDirectory);
        }

        public void Write(string key, string payload)
        {
            if (payload == null)
            {
                throw new ArgumentNullException(nameof(payload));
            }

            string targetPath = ResolvePath(key);
            string tempPath = targetPath + ".tmp";

            File.WriteAllText(tempPath, payload, Encoding.UTF8);
            if (File.Exists(targetPath))
            {
                File.Delete(targetPath);
            }

            File.Move(tempPath, targetPath);
        }

        public bool Exists(string key)
        {
            return File.Exists(ResolvePath(key));
        }

        public string Read(string key)
        {
            string targetPath = ResolvePath(key);
            return File.ReadAllText(targetPath, Encoding.UTF8);
        }

        public bool Delete(string key)
        {
            string targetPath = ResolvePath(key);
            if (!File.Exists(targetPath))
            {
                return false;
            }

            File.Delete(targetPath);
            return true;
        }

        public IReadOnlyList<string> ListKeys()
        {
            if (!Directory.Exists(_rootDirectory))
            {
                return Array.Empty<string>();
            }

            string[] files = Directory.GetFiles(_rootDirectory, "*" + FileExtension);
            var keys = new List<string>(files.Length);
            foreach (string file in files)
            {
                keys.Add(Path.GetFileNameWithoutExtension(file));
            }

            return keys.AsReadOnly();
        }

        private string ResolvePath(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("Storage key cannot be empty.", nameof(key));
            }

            string trimmed = key.Trim();
            if (trimmed.Contains("..") || trimmed.Contains("/") || trimmed.Contains("\\") || trimmed.Contains(":"))
            {
                throw new ArgumentException($"Invalid storage key '{key}'.", nameof(key));
            }

            return Path.Combine(_rootDirectory, trimmed + FileExtension);
        }
    }
}
