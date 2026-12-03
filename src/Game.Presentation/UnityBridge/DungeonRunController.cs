using System;
using Game.Core.Entities;
using Game.Core.World;
using Game.Presentation.Bootstrap;
using Game.Presentation.CombatViews;

#if UNITY_5_3_OR_NEWER
using UnityEngine;
#endif

namespace Game.Presentation.UnityBridge
{
    /// <summary>
    /// Engine-agnostic configuration DTO for launching a playable dungeon run.
    /// Keeps default balance parameters out of MonoBehaviour logic.
    /// </summary>
    public sealed class DungeonRunConfiguration
    {
        public int FloorNumber { get; }
        public int MapWidth { get; }
        public int MapHeight { get; }
        public int MaxBspDepth { get; }
        public int DungeonSeed { get; }
        public string PlayerEntityKey { get; }

        public DungeonRunConfiguration(
            int floorNumber = 1,
            int mapWidth = 48,
            int mapHeight = 48,
            int maxBspDepth = 3,
            int dungeonSeed = 2026,
            string playerEntityKey = "knight")
        {
            if (floorNumber < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(floorNumber), "FloorNumber must be >= 1.");
            }

            if (mapWidth < 16 || mapHeight < 16)
            {
                throw new ArgumentOutOfRangeException(nameof(mapWidth), "Map dimensions must be at least 16x16.");
            }

            FloorNumber = floorNumber;
            MapWidth = mapWidth;
            MapHeight = mapHeight;
            MaxBspDepth = maxBspDepth;
            DungeonSeed = dungeonSeed;
            PlayerEntityKey = string.IsNullOrWhiteSpace(playerEntityKey) ? "knight" : playerEntityKey;
        }
    }

#if UNITY_5_3_OR_NEWER
    /// <summary>
    /// Thin Unity MonoBehaviour entry point for Scene DungeonRun.unity (W4.12 / P5).
    /// Contains ZERO gameplay rules: delegates all simulation, collision, AI, HUD, and FX
    /// to <see cref="GameBootstrap"/> and <see cref="CombatSessionContext"/>.
    /// </summary>
    public sealed class DungeonRunController : MonoBehaviour
    {
        private const int DefaultPlayerMaxHp = 100;
        private const float DefaultPlayerSpeed = 5.0f;
        private const int DefaultPlayerMaxMana = 60;

        [SerializeField] private int _floorNumber = 1;
        [SerializeField] private int _mapWidth = 48;
        [SerializeField] private int _mapHeight = 48;
        [SerializeField] private int _dungeonSeed = 2026;
        [SerializeField] private string _playerEntityKey = "knight";

        private CombatSessionContext _session;
        private Floor _activeFloor;

        public CombatSessionContext ActiveSession => _session;
        public Floor ActiveFloor => _activeFloor;

        private void Start()
        {
            var config = new DungeonRunConfiguration(_floorNumber, _mapWidth, _mapHeight, 3, _dungeonSeed, _playerEntityKey);
            var generator = new DungeonGenerator(new System.Random(config.DungeonSeed));
            _activeFloor = generator.Generate(config.FloorNumber, config.MapWidth, config.MapHeight, config.MaxBspDepth);

            var start = _activeFloor.StartPosition;
            var player = new RoguePlayer(
                "Hero",
                start.X + 0.5f,
                start.Y + 0.5f,
                DefaultPlayerMaxHp,
                DefaultPlayerSpeed,
                DefaultPlayerMaxMana);

            var spriteProvider = new MasterManifestSpriteProvider(Array.Empty<SpriteClipInfo>());
            var bootstrap = new GameBootstrap();
            _session = bootstrap.CreateCombatSession(player, _activeFloor, spriteProvider, config.PlayerEntityKey);
            _session.Loop.Start();
        }

        private void Update()
        {
            if (_session == null)
            {
                return;
            }

            float horizontal = Input.GetAxisRaw("Horizontal");
            float vertical = Input.GetAxisRaw("Vertical");
            _session.InputAdapter.SetMoveInput(horizontal, vertical);

            if (Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0))
            {
                _session.InputAdapter.QueueAttack();
            }

            if (Input.GetKeyDown(KeyCode.LeftShift))
            {
                _session.InputAdapter.QueueDash();
            }

            _session.TickFrame(Time.deltaTime);
        }

        private void OnDestroy()
        {
            _session?.Dispose();
            _session = null;
        }
    }
#endif
}
