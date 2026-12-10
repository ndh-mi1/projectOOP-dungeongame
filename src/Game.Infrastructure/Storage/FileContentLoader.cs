using System;
using System.IO;
using System.Text;
using Game.Core.Exceptions;
using Game.Core.Storage;

namespace Game.Infrastructure.Storage
{
    /// <summary>
    /// Disk-backed content loader reading external JSON files (<c>levels.json</c>, <c>balancing.json</c>)
    /// from a relative data directory (Checklist 1.2, 1.3, 2.3).
    /// </summary>
    public sealed class FileContentLoader
    {
        public const string LevelsFileName = "levels.json";
        public const string BalancingFileName = "balancing.json";

        private readonly string _dataDirectory;
        private readonly ContentCatalogLoader _catalogLoader;

        public FileContentLoader(string dataDirectory, JsonSaveSerializer serializer = null)
        {
            if (string.IsNullOrWhiteSpace(dataDirectory))
            {
                throw new ArgumentException("Data directory cannot be empty.", nameof(dataDirectory));
            }

            _dataDirectory = Path.GetFullPath(dataDirectory);
            _catalogLoader = new ContentCatalogLoader(serializer ?? new JsonSaveSerializer());
        }

        public LevelCatalogData LoadLevels()
        {
            string path = Path.Combine(_dataDirectory, LevelsFileName);
            if (!File.Exists(path))
            {
                throw new InvalidConfigDataException($"Levels data file not found: {LevelsFileName}");
            }

            string json = File.ReadAllText(path, Encoding.UTF8);
            return _catalogLoader.ParseLevels(json);
        }

        public BalancingCatalogData LoadBalancing()
        {
            string path = Path.Combine(_dataDirectory, BalancingFileName);
            if (!File.Exists(path))
            {
                throw new InvalidConfigDataException($"Balancing data file not found: {BalancingFileName}");
            }

            string json = File.ReadAllText(path, Encoding.UTF8);
            return _catalogLoader.ParseBalancing(json);
        }
    }
}
