using System;
using System.Collections.Generic;
using Game.Core.AI;
using Game.Core.Combat;
using Game.Core.Entities;
using Game.Core.Items;
using Game.Core.Loop;
using Game.Core.Storage;
using Game.Core.ValueObjects;
using Game.Core.World;
using Game.Presentation.Bootstrap;
using Game.Presentation.CombatViews;
using Game.Presentation.UI;

#if UNITY_5_3_OR_NEWER
using System.IO;
using Game.Infrastructure.Storage;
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
    /// Thin Unity MonoBehaviour Composition Root for Scene DungeonRun.unity.
    /// Bridges TV1's Combat/AI/Physics/GameLoop and TV2's World/Loot/Shop/Save/ScreenManager
    /// into a complete playable loop (MainMenu -> LevelSelect -> Playing -> Inventory/Shop/Pause
    /// -> Boss/Victory/GameOver -> HighScore) with PixelLab 3-biome visuals. Contains zero gameplay rules.
    /// </summary>
    public sealed class DungeonRunController : MonoBehaviour
    {
        private const int DefaultPlayerMaxHp = 100;
        private const float DefaultPlayerSpeed = 5.5f;
        private const int DefaultPlayerMaxMana = 60;
        private const int StartingGold = 60;
        private const string DefaultSaveSlot = "slot1";
        private const float MeleeRangeTiles = 1.90f;
        private const float EnemyAnimFps = 6.0f;
        private const float CameraFollowLerp = 10.0f;
        private const float CameraZ = -10.0f;

        private static readonly string[] BiomeTilesets =
        {
            "crypt_crystal_wall",
            "magma_forge_wall",
            "royal_sanctum_wall"
        };

        private static readonly string[] BiomeDisplayNames =
        {
            "CRYSTAL CRYPT",
            "MAGMA FORGE",
            "ROYAL SANCTUM"
        };

        [SerializeField] private int _floorNumber = 1;
        [SerializeField] private int _mapWidth = 40;
        [SerializeField] private int _mapHeight = 40;
        [SerializeField] private int _dungeonSeed = 2026;
        [SerializeField] private string _playerEntityKey = "knight";

        // Persistent cross-floor & cross-run systems (TV1 + TV2)
        private SaveManager _saveManager;
        private HighScoreTracker _highScoreTracker;
        private LevelCatalogData _levelCatalog;
        private BalancingCatalogData _balancingCatalog;
        private ScreenManager _screenManager;
        private MainMenuScreen _mainMenuScreen;
        private LevelSelectScreen _levelSelectScreen;
        private PlayingScreen _playingScreen;
        private PauseScreen _pauseScreen;
        private InventoryScreen _inventoryScreen;
        private ShopScreen _shopScreen;
        private HighScoreScreen _highScoreScreen;
        private RunSummaryScreen _victoryScreen;
        private RunSummaryScreen _gameOverScreen;
        private DungeonUiOverlay _uiOverlay;

        // Active run state
        private CombatSessionContext _session;
        private Floor _activeFloor;
        private RoguePlayer _player;
        private Wallet _wallet;
        private Inventory _inventory;
        private EquipmentSlots _equipment;
        private ShopSystem _shop;
        private LootDirector _lootDirector;
        private HighScoreRunListener _highScoreListener;
        private FloorReactionListener _floorReactionListener;
        private readonly CombatResolver _combatResolver = new CombatResolver();
        private WeaponAttackExecutor _weaponExecutor;
        private BossEnemy _activeBoss;
        private int _activeBiomeIndex;
        private int _crystalShardsCollected;
        private bool _runInitialized;

        private sealed class EnemyVisualState
        {
            public Enemy Enemy { get; }
            public SpriteRenderer Renderer { get; }
            public ActorDirectionalClips Clips { get; }
            public float LastX { get; set; }
            public float LastY { get; set; }
            public string Facing { get; set; } = "down";
            public bool FlipX { get; set; }
            public float DeathAnimElapsed { get; set; }
            public bool DeathAnimStarted { get; set; }

            public EnemyVisualState(Enemy enemy, SpriteRenderer renderer, ActorDirectionalClips clips)
            {
                Enemy = enemy;
                Renderer = renderer;
                Clips = clips;
                LastX = enemy.PositionX;
                LastY = enemy.PositionY;
            }
        }

        // Visuals & audio
        private GameObject _worldRoot;
        private SpriteRenderer _playerRenderer;
        private SpriteRenderer _merchantRenderer;
        private readonly DirectionalSpriteBank _spriteBank = new DirectionalSpriteBank();
        private ActorDirectionalClips _heroClips;
        private readonly List<EnemyVisualState> _enemyViews = new List<EnemyVisualState>();
        private readonly Dictionary<Guid, StatusEffectManager> _enemyEffects =
            new Dictionary<Guid, StatusEffectManager>();
        private readonly List<(GridPos Position, GameObject Marker)> _groundLootMarkers =
            new List<(GridPos, GameObject)>();

        private Sprite _knightDown;
        private Sprite _merchantDown;
        private Sprite[] _merchantDownIdleFrames;
        private Sprite[] _merchantSideIdleFrames;
        private Sprite[] _merchantUpIdleFrames;
        private Sprite _lootGoldSprite;
        private Sprite _lootHealthPotionSprite;
        private Sprite _lootManaPotionSprite;
        private Sprite _lootScrollSprite;
        private Sprite _lootSwordSprite;
        private Sprite _lootShieldSprite;
        private Sprite _fxSlashSprite;
        private Sprite _fxElementalBurstSprite;
        private readonly List<(GameObject Obj, SpriteRenderer Renderer, float Remaining, float Total)> _activeVfx =
            new List<(GameObject, SpriteRenderer, float, float)>();
        private Font _hudFont;
        private AudioSource _audioSource;
        private AudioClip _sfxSlash;
        private AudioClip _sfxHit;
        private float _attackAnimTimer;
        private float _dashAnimTimer;
        private readonly Dictionary<Guid, float> _enemyHitFlash = new Dictionary<Guid, float>();
        private string _toastMessage = string.Empty;
        private float _toastTimer;

        // PixelLab Wang Tiles (mask 0..15: NW=8, NE=4, SW=2, SE=1)
        private readonly Sprite[] _wallWang = new Sprite[16];
        private readonly Sprite[] _mossWang = new Sprite[16];
        private readonly Dictionary<string, Sprite> _objects = new Dictionary<string, Sprite>();

        public CombatSessionContext ActiveSession => _session;
        public Floor ActiveFloor => _activeFloor;
        public ScreenManager ActiveScreenManager => _screenManager;

        private void Start()
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            LoadSharedAssets();
            _uiOverlay = new DungeonUiOverlay(_hudFont);

            InitializeStorageAndCatalogs();
            InitializeNewRunState(_floorNumber, _dungeonSeed, openIntoMainMenu: true);
        }

        private void Update()
        {
            if (_toastTimer > 0.0f)
            {
                _toastTimer = Math.Max(0.0f, _toastTimer - Time.deltaTime);
            }

            if (_screenManager == null || _screenManager.CurrentScreen == null)
            {
                return;
            }

            HandleGlobalOverlayHotkeys();

            if (!_runInitialized || _session == null)
            {
                return;
            }

            if (_screenManager.CurrentScreen.Id != ScreenId.Playing || _screenManager.IsGameplayPaused)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.R))
            {
                _dungeonSeed++;
                BuildFloorSession(_floorNumber, _dungeonSeed, preservePlayerState: true);
                ShowToast($"Da doi hat giong ban do (Seed {_dungeonSeed})");
                return;
            }

            float horizontal = Input.GetAxisRaw("Horizontal");
            float vertical = Input.GetAxisRaw("Vertical");
            _session.InputAdapter.SetMoveInput(horizontal, vertical);

            if (Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0))
            {
                _session.InputAdapter.QueueAttack();
                TriggerPlayerMeleeStrike();
            }

            if (Input.GetKeyDown(KeyCode.LeftShift))
            {
                _session.InputAdapter.QueueDash();
                _dashAnimTimer = 0.22f;
            }

            if (Input.GetKeyDown(KeyCode.E))
            {
                TryPickupNearbyLoot(radiusTiles: 1);
            }

            _session.TickFrame(Time.deltaTime);
            _floorReactionListener?.Tick(Time.deltaTime);
            TickEnemyStatusEffects(Time.deltaTime);
            TryPickupNearbyLoot(radiusTiles: 0);
            SyncVisuals(Time.deltaTime);
            CheckBossVictoryAndStairs();
        }

        private void OnGUI()
        {
            if (_uiOverlay == null || _screenManager == null)
            {
                return;
            }

            var vm = new DungeonUiViewModel
            {
                ScreenManager = _screenManager,
                MainMenuScreen = _mainMenuScreen,
                LevelSelectScreen = _levelSelectScreen,
                PauseScreen = _pauseScreen,
                InventoryScreen = _inventoryScreen,
                ShopScreen = _shopScreen,
                HighScoreScreen = _highScoreScreen,
                VictoryScreen = _victoryScreen,
                GameOverScreen = _gameOverScreen,
                HudView = _session != null ? _session.HudView : null,
                FloorNumber = _floorNumber,
                BiomeName = BiomeDisplayNames[_activeBiomeIndex],
                DungeonSeed = _dungeonSeed,
                Gold = _wallet != null ? _wallet.Gold : 0,
                EquippedWeaponName = _equipment != null && _equipment.ActiveWeapon != null
                    ? _equipment.ActiveWeapon.Name
                    : "Unarmed",
                EquippedArmorValue = _equipment != null ? _equipment.TotalArmor : 0,
                GroundLootCount = _lootDirector != null ? _lootDirector.GroundLoot.Count : 0,
                ActiveBossName = _activeBoss != null && !_activeBoss.IsDead ? _activeBoss.Name : null,
                ActiveBossHp = _activeBoss != null ? _activeBoss.CurrentHealth : 0,
                ActiveBossMaxHp = _activeBoss != null ? _activeBoss.MaxHealth : 0,
                ToastMessage = _toastMessage,
                ToastTimer = _toastTimer,
                OnStartNewGame = HandleStartNewGame,
                OnContinueGame = HandleContinueGame,
                OnOpenLevelSelect = () => _screenManager.SwitchTo(ScreenId.LevelSelect),
                OnOpenHighScores = () => _screenManager.SwitchTo(ScreenId.HighScore),
                OnQuitGame = HandleQuitGame,
                OnStartSelectedLevel = HandleStartSelectedLevel,
                OnResumeGame = HandleResumeGame,
                OnSaveGame = HandleSaveGame,
                OnToggleInventory = ToggleInventoryOverlay,
                OnToggleShop = ToggleShopOverlay,
                OnTogglePause = TogglePauseOverlay,
                OnUseInventoryIndex = HandleUseInventoryItem,
                OnBuyShopOffer = HandleBuyShopOffer,
                OnReturnToMainMenu = HandleReturnToMainMenu
            };

            _uiOverlay.Draw(vm);
        }

        private void OnDestroy()
        {
            TeardownFloorSession();
            _screenManager?.Dispose();
        }

        private void InitializeStorageAndCatalogs()
        {
            string saveDir = Path.Combine(Application.persistentDataPath, "CrystalDepthsSaves");
            var storage = new FileSaveStorage(saveDir);
            var serializer = new JsonSaveSerializer();
            _saveManager = new SaveManager(storage, serializer);
            _highScoreTracker = new HighScoreTracker(storage, serializer);

            var loader = new ContentCatalogLoader(serializer);
            _levelCatalog = TryLoadLevelsCatalog(loader);
            _balancingCatalog = TryLoadBalancingCatalog(loader);
        }

        private LevelCatalogData TryLoadLevelsCatalog(ContentCatalogLoader loader)
        {
            string path = Path.Combine(Application.streamingAssetsPath, "Data", "levels.json");
            if (File.Exists(path))
            {
                try
                {
                    return loader.ParseLevels(File.ReadAllText(path));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[CrystalDepths] Fallback levels catalog used: {ex.Message}");
                }
            }

            return BuildFallbackLevels();
        }

        private BalancingCatalogData TryLoadBalancingCatalog(ContentCatalogLoader loader)
        {
            string path = Path.Combine(Application.streamingAssetsPath, "Data", "balancing.json");
            if (File.Exists(path))
            {
                try
                {
                    return loader.ParseBalancing(File.ReadAllText(path));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[CrystalDepths] Fallback balancing catalog used: {ex.Message}");
                }
            }

            return BuildFallbackBalancing();
        }

        private void InitializeNewRunState(int startFloor, int seed, bool openIntoMainMenu)
        {
            _crystalShardsCollected = 0;
            _wallet = new Wallet(StartingGold);
            _inventory = new Inventory(capacity: 12);
            _equipment = new EquipmentSlots();
            _equipment.EquipWeapon(new Weapon("Kiem Sat Tan Thu", 18, DamageType.Physical, 0.10f, false, ItemRarity.Common));
            _inventory.AddItem(new HealthPotion(35, ItemRarity.Common));
            _inventory.AddItem(new EnchantScroll("Cuon Phep Lua", w => new FireEnchantment(w), ItemRarity.Rare));

            _shop = new ShopSystem(ContentCatalogLoader.BuildShopOffers(_balancingCatalog));
            _weaponExecutor = new WeaponAttackExecutor(_combatResolver, new System.Random(seed + 77));

            _player = new RoguePlayer("Hero", 0.5f, 0.5f, DefaultPlayerMaxHp, DefaultPlayerSpeed, DefaultPlayerMaxMana);
            BuildFloorSession(startFloor, seed, preservePlayerState: false);
            SetupScreenManager(_session.EventBus);

            _runInitialized = true;
            _screenManager.SwitchTo(openIntoMainMenu ? ScreenId.MainMenu : ScreenId.Playing);
        }

        private void SetupScreenManager(Game.Core.Contracts.IGameEventBus eventBus)
        {
            _screenManager?.Dispose();
            _screenManager = new ScreenManager(eventBus);

            _mainMenuScreen = new MainMenuScreen(_saveManager, DefaultSaveSlot);
            _levelSelectScreen = new LevelSelectScreen(_levelCatalog.Levels);
            _playingScreen = new PlayingScreen();
            _pauseScreen = new PauseScreen();
            _inventoryScreen = new InventoryScreen(_player, _equipment, _inventory);
            _shopScreen = new ShopScreen(_shop, _wallet, _inventory);
            _highScoreScreen = new HighScoreScreen(_highScoreTracker);
            _victoryScreen = new RunSummaryScreen(ScreenId.Victory, "Victory");
            _gameOverScreen = new RunSummaryScreen(ScreenId.GameOver, "Game Over");

            _screenManager.Register(_mainMenuScreen);
            _screenManager.Register(_levelSelectScreen);
            _screenManager.Register(_playingScreen);
            _screenManager.Register(_pauseScreen);
            _screenManager.Register(_inventoryScreen);
            _screenManager.Register(_shopScreen);
            _screenManager.Register(_highScoreScreen);
            _screenManager.Register(_victoryScreen);
            _screenManager.Register(_gameOverScreen);
        }

        private void BuildFloorSession(int floorNumber, int seed, bool preservePlayerState)
        {
            TeardownFloorSession();

            _floorNumber = Math.Max(1, floorNumber);
            _dungeonSeed = seed;
            _activeBiomeIndex = (_floorNumber - 1) % BiomeTilesets.Length;
            LoadBiomeWangTiles(BiomeTilesets[_activeBiomeIndex]);

            var config = new DungeonRunConfiguration(_floorNumber, _mapWidth, _mapHeight, 3, _dungeonSeed, _playerEntityKey);
            var generator = new DungeonGenerator(new System.Random(config.DungeonSeed));
            _activeFloor = generator.Generate(config.FloorNumber, config.MapWidth, config.MapHeight, config.MaxBspDepth);

            GridPos start = _activeFloor.StartPosition;
            if (!preservePlayerState || _player == null)
            {
                _player = new RoguePlayer(
                    "Hero",
                    start.X + 0.5f,
                    start.Y + 0.5f,
                    DefaultPlayerMaxHp,
                    DefaultPlayerSpeed,
                    DefaultPlayerMaxMana);
            }
            else
            {
                _player.SetPosition(start.X + 0.5f, start.Y + 0.5f);
            }

            var spriteProvider = new MasterManifestSpriteProvider(Array.Empty<SpriteClipInfo>());
            var bootstrap = new GameBootstrap();
            _session = bootstrap.CreateCombatSession(_player, _activeFloor, spriteProvider, config.PlayerEntityKey);

            // Wire TV1 <-> TV2 Observer bridges on the active EventBus
            var lootEntries = new List<LootTableEntry>
            {
                new LootTableEntry(LootCategory.HealthPotion, 35),
                new LootTableEntry(LootCategory.ManaPotion, 20),
                new LootTableEntry(LootCategory.Weapon, 20),
                new LootTableEntry(LootCategory.Armor, 15),
                new LootTableEntry(LootCategory.EnchantScroll, 10)
            };
            var lootRng = new System.Random(_dungeonSeed + 303);
            _lootDirector = new LootDirector(
                _session.EventBus,
                new LootRoller(lootEntries, lootRng),
                new StandardEnemyLootFactory(),
                new BossChestLootFactory(),
                lootRng);
            _lootDirector.SetFloor(_floorNumber);

            _highScoreListener = new HighScoreRunListener(_session.EventBus, _highScoreTracker, _player.Name);
            _floorReactionListener = new FloorReactionListener(_activeFloor, _session.EventBus);
            _session.EventBus.Subscribe<LootSpawnedEvent>(HandleLootSpawned);

            if (_screenManager != null)
            {
                SetupScreenManager(_session.EventBus);
                _screenManager.SwitchTo(ScreenId.Playing);
            }

            SpawnRoomEnemies(config.DungeonSeed);
            _session.Loop.Start();

            RenderWorldAndActors();
            SnapCameraToPlayer();
        }

        private void SpawnRoomEnemies(int seed)
        {
            _activeBoss = null;
            _enemyEffects.Clear();
            var rng = new System.Random(seed + 101);
            IReadOnlyList<RoomNode> rooms = _activeFloor.Rooms;
            int spawned = 0;

            bool shouldSpawnBoss = _floorNumber >= 3;
            RoomNode bossRoom = null;

            for (int i = 0; i < rooms.Count && spawned < 6; i++)
            {
                RoomNode room = rooms[i];
                if (room.Type == RoomType.Start)
                {
                    continue;
                }

                if (shouldSpawnBoss && (room.Type == RoomType.Boss || i == rooms.Count - 1))
                {
                    bossRoom = room;
                    continue;
                }

                GridPos c = room.Center;
                int kind = rng.Next(7);
                IEnemyAI ai;
                string enemyType;
                if (_activeBiomeIndex == 1 && kind % 2 == 0)
                {
                    ai = new SlamAI();
                    enemyType = "golem_magma";
                }
                else if (kind == 0)
                {
                    ai = new ChaseAI();
                    enemyType = "slime_blue";
                }
                else if (kind == 1)
                {
                    ai = new PatrolAI(new[] { c, new GridPos(c.X + 1, c.Y) });
                    enemyType = "goblin";
                }
                else if (kind == 2)
                {
                    ai = new KiteAI();
                    enemyType = "skeleton";
                }
                else if (kind == 3)
                {
                    ai = new KiteAI();
                    enemyType = "mage_frost";
                }
                else if (kind == 4)
                {
                    ai = new ChargeAI();
                    enemyType = "orc";
                }
                else if (kind == 5)
                {
                    ai = new AmbushAI();
                    enemyType = "mimic";
                }
                else
                {
                    ai = new SlamAI();
                    enemyType = "golem_magma";
                }
                var enemy = new Enemy(
                    Guid.NewGuid(),
                    enemyType,
                    enemyType,
                    c.X + 0.5f,
                    c.Y + 0.5f,
                    maxHealth: 45 + (_floorNumber * 12),
                    baseSpeed: 2.6f,
                    experienceReward: 25,
                    initialAI: ai,
                    eventBus: _session.EventBus);

                _session.Loop.AddEnemy(enemy);
                _enemyEffects[enemy.Id] = new StatusEffectManager(enemy);
                spawned++;
            }

            if (shouldSpawnBoss && bossRoom != null)
            {
                GridPos bc = bossRoom.Center;
                _activeBoss = new BossEnemy(
                    Guid.NewGuid(),
                    "Chua Te Pha Le",
                    "CrystalBoss",
                    bc.X + 0.5f,
                    bc.Y + 0.5f,
                    maxHealth: 160 + (_floorNumber * 30),
                    baseSpeed: 2.8f,
                    experienceReward: 150,
                    phase1AI: new ChaseAI(),
                    phase2AI: new ChargeAI(),
                    phase3AI: new KiteAI(),
                    eventBus: _session.EventBus);

                _activeBoss.PhaseChanged += (prev, next) =>
                    ShowToast($"BOSS CHUYEN PHA {next}! Tang toc & doi chien thuat!");

                _session.Loop.AddEnemy(_activeBoss);
                _enemyEffects[_activeBoss.Id] = new StatusEffectManager(_activeBoss);
            }
        }

        private void HandleGlobalOverlayHotkeys()
        {
            ScreenId current = _screenManager.CurrentScreen.Id;
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P))
            {
                if (current == ScreenId.Playing)
                {
                    TogglePauseOverlay();
                }
                else if (current == ScreenId.Pause || current == ScreenId.Inventory || current == ScreenId.Shop)
                {
                    HandleResumeGame();
                }
            }
            else if (Input.GetKeyDown(KeyCode.I))
            {
                if (current == ScreenId.Playing || current == ScreenId.Inventory)
                {
                    ToggleInventoryOverlay();
                }
            }
            else if (Input.GetKeyDown(KeyCode.B))
            {
                if (current == ScreenId.Playing || current == ScreenId.Shop)
                {
                    ToggleShopOverlay();
                }
            }
        }

        private void HandleStartNewGame()
        {
            _floorNumber = 1;
            _dungeonSeed++;
            InitializeNewRunState(_floorNumber, _dungeonSeed, openIntoMainMenu: false);
            ShowToast("Bat dau hanh trinh Ham Nguc Pha Le!");
        }

        private void HandleStartSelectedLevel(int levelIndex)
        {
            if (_levelSelectScreen == null || !_levelSelectScreen.SelectIndex(levelIndex))
            {
                return;
            }

            LevelDefinition def = _levelSelectScreen.SelectedLevel;
            if (def == null)
            {
                return;
            }

            _floorNumber = def.FloorNumber;
            _mapWidth = Math.Max(24, Math.Min(48, def.Width));
            _mapHeight = Math.Max(24, Math.Min(48, def.Height));
            InitializeNewRunState(_floorNumber, _dungeonSeed + def.FloorNumber, openIntoMainMenu: false);
            ShowToast($"Da vao Tang {def.FloorNumber}: {def.Name}");
        }

        private void HandleContinueGame()
        {
            if (!_saveManager.TryLoad(DefaultSaveSlot, out GameSaveData save, out string err))
            {
                ShowToast($"Khong the tai file luu: {err}");
                return;
            }

            _crystalShardsCollected = save.CrystalShardsCollected;
            _wallet = new Wallet(Math.Max(0, save.Gold));
            _inventory = new Inventory(capacity: 12);
            _equipment = new EquipmentSlots();
            if (save.Equipment != null)
            {
                SaveManager.RestoreEquipment(save.Equipment, _equipment);
            }

            if (save.Inventory != null)
            {
                SaveManager.RestoreInventory(save.Inventory, _inventory);
            }

            _shop = new ShopSystem(ContentCatalogLoader.BuildShopOffers(_balancingCatalog));
            _weaponExecutor = new WeaponAttackExecutor(_combatResolver, new System.Random(save.DungeonSeed + 77));
            _player = SaveManager.RestorePlayer(save.Player);

            BuildFloorSession(save.FloorNumber, save.DungeonSeed, preservePlayerState: true);
            _player.SetPosition(save.Player.PositionX, save.Player.PositionY);
            SetupScreenManager(_session.EventBus);
            _screenManager.SwitchTo(ScreenId.Playing);
            SnapCameraToPlayer();
            ShowToast($"Da tai file luu Tang {save.FloorNumber} ({_wallet.Gold} G)!");
        }

        private void HandleSaveGame()
        {
            if (_session == null || _activeFloor == null || _player == null)
            {
                return;
            }

            GameSaveData snapshot = SaveManager.CaptureSnapshot(
                _player,
                _equipment,
                _inventory,
                _activeFloor,
                _dungeonSeed,
                _session.Loop.Enemies,
                _session.Loop.ElapsedPlayTime,
                _crystalShardsCollected,
                _session.Loop.EnemiesKilled,
                _session.Loop.BossesKilled,
                _wallet.Gold);

            if (_pauseScreen.SaveRun(_saveManager, DefaultSaveSlot, snapshot))
            {
                _mainMenuScreen.Refresh();
                ShowToast("Da luu tien trinh thanh cong (slot1.json)!");
            }
        }

        private void HandleResumeGame()
        {
            if (_screenManager.StackDepth > 1)
            {
                _screenManager.PopOverlay();
            }

            if (_session != null && _session.Loop.LifecycleState == GameLifecycleState.Paused)
            {
                _session.Loop.Resume();
            }
        }

        private void TogglePauseOverlay()
        {
            if (_screenManager.CurrentScreen.Id == ScreenId.Pause)
            {
                HandleResumeGame();
                return;
            }

            if (_screenManager.CurrentScreen.Id == ScreenId.Playing)
            {
                _session?.Loop.Pause();
                _screenManager.PushOverlay(ScreenId.Pause);
            }
        }

        private void ToggleInventoryOverlay()
        {
            if (_screenManager.CurrentScreen.Id == ScreenId.Inventory)
            {
                HandleResumeGame();
                return;
            }

            if (_screenManager.CurrentScreen.Id == ScreenId.Playing)
            {
                _session?.Loop.Pause();
                _screenManager.PushOverlay(ScreenId.Inventory);
            }
        }

        private void ToggleShopOverlay()
        {
            if (_screenManager.CurrentScreen.Id == ScreenId.Shop)
            {
                HandleResumeGame();
                return;
            }

            if (_screenManager.CurrentScreen.Id == ScreenId.Playing)
            {
                _session?.Loop.Pause();
                _screenManager.PushOverlay(ScreenId.Shop);
            }
        }

        private void HandleUseInventoryItem(int index)
        {
            if (_inventoryScreen == null || index < 0 || index >= _inventoryScreen.Items.Count)
            {
                return;
            }

            string itemName = _inventoryScreen.Items[index].Name;
            if (_inventoryScreen.TryUseItemAt(index))
            {
                ShowToast($"Da dung/trang bi: {itemName}");
            }
            else
            {
                ShowToast($"Khong the dung {itemName} luc nay.");
            }
        }

        private void HandleBuyShopOffer(string offerId)
        {
            if (_shopScreen != null && _shopScreen.TryBuy(offerId))
            {
                ShowToast("Mua hang thanh cong! Kiem tra Tui do [I].");
            }
            else
            {
                ShowToast("Khong du vang hoac tui do da day!");
            }
        }

        private void HandleReturnToMainMenu()
        {
            if (_session != null && _session.Loop.LifecycleState == GameLifecycleState.Paused)
            {
                _session.Loop.Resume();
            }

            _screenManager.ResetToMainMenu();
        }

        private static void HandleQuitGame()
        {
            Application.Quit();
        }

        private void HandleLootSpawned(LootSpawnedEvent evt)
        {
            if (evt == null || _worldRoot == null)
            {
                return;
            }

            Sprite lootSprite = ResolveLootSprite(evt.Item);
            var go = new GameObject($"Loot_{evt.Position.X}_{evt.Position.Y}");
            go.transform.SetParent(_worldRoot.transform, false);
            go.transform.position = new Vector3(evt.Position.X + 0.5f, evt.Position.Y + 0.5f, 0.0f);
            go.transform.localScale = new Vector3(0.85f, 0.85f, 1.0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = lootSprite;
            sr.sortingOrder = 7;

            _groundLootMarkers.Add((evt.Position, go));
        }

        private Sprite ResolveLootSprite(Item item)
        {
            if (item == null)
            {
                return _lootGoldSprite ?? (_objects.TryGetValue("prop_chest_gold", out Sprite g) ? g : _knightDown);
            }

            string kind = item.Describe().Kind;
            if (string.Equals(kind, "HealthPotion", StringComparison.OrdinalIgnoreCase) && _lootHealthPotionSprite != null) return _lootHealthPotionSprite;
            if (string.Equals(kind, "ManaPotion", StringComparison.OrdinalIgnoreCase) && _lootManaPotionSprite != null) return _lootManaPotionSprite;
            if (string.Equals(kind, "Weapon", StringComparison.OrdinalIgnoreCase) && _lootSwordSprite != null) return _lootSwordSprite;
            if (string.Equals(kind, "Armor", StringComparison.OrdinalIgnoreCase) && _lootShieldSprite != null) return _lootShieldSprite;
            if (kind != null && kind.IndexOf("Scroll", StringComparison.OrdinalIgnoreCase) >= 0 && _lootScrollSprite != null) return _lootScrollSprite;
            return _lootGoldSprite ?? _knightDown;
        }

        private void TryPickupNearbyLoot(int radiusTiles)
        {
            if (_lootDirector == null || _lootDirector.GroundLoot.Count == 0 || _player == null)
            {
                return;
            }

            int px = (int)Math.Floor(_player.PositionX);
            int py = (int)Math.Floor(_player.PositionY);
            int totalGold = 0;
            int beforeItems = _inventory.Count;

            for (int dx = -radiusTiles; dx <= radiusTiles; dx++)
            {
                for (int dy = -radiusTiles; dy <= radiusTiles; dy++)
                {
                    GridPos cell = new GridPos(px + dx, py + dy);
                    int gained = _lootDirector.PickupAt(cell, _inventory);
                    if (gained > 0)
                    {
                        totalGold += gained;
                        RemoveLootMarkersAt(cell);
                    }
                }
            }

            if (totalGold > 0)
            {
                _wallet.AddGold(totalGold);
                _session.Loop.AddGold(totalGold);
                int newItems = _inventory.Count - beforeItems;
                string itemNote = newItems > 0 ? $" & {newItems} vat pham (Mo Tui do [I])" : string.Empty;
                ShowToast($"+{totalGold} Vang{itemNote}");
            }
        }

        private void RemoveLootMarkersAt(GridPos pos)
        {
            for (int i = _groundLootMarkers.Count - 1; i >= 0; i--)
            {
                if (_groundLootMarkers[i].Position == pos)
                {
                    if (_groundLootMarkers[i].Marker != null)
                    {
                        Destroy(_groundLootMarkers[i].Marker);
                    }

                    _groundLootMarkers.RemoveAt(i);
                }
            }
        }

        private void TriggerPlayerMeleeStrike()
        {
            _attackAnimTimer = 0.25f;
            if (_audioSource != null && _sfxSlash != null)
            {
                _audioSource.PlayOneShot(_sfxSlash, 0.65f);
            }

            SpawnSlashVfx();

            IWeapon weapon = _equipment != null && _equipment.ActiveWeapon != null
                ? _equipment.ActiveWeapon
                : new Weapon("Tay Khong", 12, DamageType.Physical, 0.05f, true, ItemRarity.Common);

            IReadOnlyList<Enemy> enemies = _session.Loop.Enemies;
            bool landedHit = false;
            for (int i = 0; i < enemies.Count; i++)
            {
                Enemy enemy = enemies[i];
                if (enemy.IsDead)
                {
                    continue;
                }

                float dx = enemy.PositionX - _player.PositionX;
                float dy = enemy.PositionY - _player.PositionY;
                if ((dx * dx) + (dy * dy) <= MeleeRangeTiles * MeleeRangeTiles)
                {
                    _enemyEffects.TryGetValue(enemy.Id, out StatusEffectManager effects);
                    int dealt = _weaponExecutor.Strike(weapon, enemy, targetArmor: 0, targetEffects: effects);
                    if (dealt > 0)
                    {
                        _enemyHitFlash[enemy.Id] = 0.16f;
                        _session.FxPlayer.SpawnFx("fx_hit", enemy.PositionX, enemy.PositionY, 0.2f, shakeTrauma: 0.25f, hitStopSeconds: 0.03f);
                        SpawnTransientVfx(_fxElementalBurstSprite, enemy.PositionX, enemy.PositionY + 0.15f, duration: 0.22f, scale: 1.05f, flipX: false);
                        landedHit = true;
                    }
                }
            }

            if (landedHit && _audioSource != null && _sfxHit != null)
            {
                _audioSource.PlayOneShot(_sfxHit, 0.8f);
            }
        }

        private void SpawnSlashVfx()
        {
            if (_fxSlashSprite == null || _worldRoot == null || _player == null)
            {
                return;
            }

            string facing = _session != null && _session.PlayerView.LastSnapshot != null
                ? _session.PlayerView.LastSnapshot.Facing
                : "down";
            float ox = 0.0f;
            float oy = -0.65f;
            bool flipX = false;
            if (string.Equals(facing, "up", StringComparison.OrdinalIgnoreCase))
            {
                oy = 0.70f;
            }
            else if (string.Equals(facing, "left", StringComparison.OrdinalIgnoreCase))
            {
                ox = -0.75f;
                oy = 0.05f;
                flipX = true;
            }
            else if (string.Equals(facing, "side", StringComparison.OrdinalIgnoreCase))
            {
                ox = 0.75f;
                oy = 0.05f;
            }

            SpawnTransientVfx(_fxSlashSprite, _player.PositionX + ox, _player.PositionY + oy, duration: 0.15f, scale: 1.15f, flipX: flipX);
        }

        private void SpawnTransientVfx(Sprite sprite, float x, float y, float duration, float scale, bool flipX)
        {
            if (sprite == null || _worldRoot == null)
            {
                return;
            }

            var go = new GameObject("TransientVfx");
            go.transform.SetParent(_worldRoot.transform, false);
            go.transform.position = new Vector3(x, y, 0.0f);
            go.transform.localScale = new Vector3(scale, scale, 1.0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.flipX = flipX;
            sr.sortingOrder = 14;
            _activeVfx.Add((go, sr, duration, duration));
        }

        private void TickEnemyStatusEffects(float dt)
        {
            IReadOnlyList<Enemy> enemies = _session.Loop.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                Enemy enemy = enemies[i];
                if (!enemy.IsDead && _enemyEffects.TryGetValue(enemy.Id, out StatusEffectManager mgr))
                {
                    mgr.TickAll(dt);
                }
            }
        }

        private void CheckBossVictoryAndStairs()
        {
            if (_activeBoss != null && _activeBoss.IsDead)
            {
                _crystalShardsCollected = Math.Max(3, _crystalShardsCollected + 1);
                _activeBoss = null;
                _session.Loop.TryTriggerVictory(finalBossDefeated: true, crystalShardsCollected: _crystalShardsCollected);
                return;
            }

            GridPos exit = _activeFloor.ExitPosition;
            int px = (int)Math.Floor(_player.PositionX);
            int py = (int)Math.Floor(_player.PositionY);
            if (px == exit.X && py == exit.Y)
            {
                _crystalShardsCollected++;
                _session.Loop.RecordFloorCleared();
                BuildFloorSession(_floorNumber + 1, _dungeonSeed + 1, preservePlayerState: true);
                ShowToast($"Da xuong Tang {_floorNumber} - {BiomeDisplayNames[_activeBiomeIndex]}!");
            }
        }

        private void RenderWorldAndActors()
        {
            _worldRoot = new GameObject("DungeonWorldRoot");
            var rng = new System.Random(_dungeonSeed);

            for (int x = 0; x < _activeFloor.Width; x++)
            {
                for (int y = 0; y < _activeFloor.Height; y++)
                {
                    int mask = ComputeWallWangMask(x, y);
                    Sprite tileSprite = _wallWang[mask] ?? _wallWang[0];
                    if (tileSprite == null) continue;

                    var go = new GameObject($"Tile_{x}_{y}");
                    go.transform.SetParent(_worldRoot.transform, false);
                    go.transform.position = new Vector3(x + 0.5f, y + 0.5f, 0.0f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = tileSprite;
                    sr.sortingOrder = mask == 0 ? 0 : 1;
                }
            }

            if (_activeBiomeIndex == 0 && _mossWang[15] != null)
            {
                IReadOnlyList<RoomNode> rooms = _activeFloor.Rooms;
                for (int i = 0; i < rooms.Count; i++)
                {
                    RoomNode room = rooms[i];
                    if (room.Width < 5 || room.Height < 5) continue;
                    int mx = room.X + 1;
                    int my = room.Y + 1;
                    if (_activeFloor.IsWalkable(mx, my) && new GridPos(mx, my) != _activeFloor.StartPosition)
                    {
                        SpawnSpriteAt("MossAccent", _mossWang[rng.Next(1, 15)] ?? _mossWang[15], mx + 0.5f, my + 0.5f, 2);
                    }
                }
            }

            GridPos start = _activeFloor.StartPosition;
            SpawnObjectAt("prop_floor_rune", start.X + 0.5f, start.Y + 0.5f, 3);

            _merchantRenderer = null;
            if (_merchantDown != null)
            {
                float mx = _activeFloor.IsWalkable(start.X + 2, start.Y) ? start.X + 2.5f : start.X - 1.5f;
                var merchantGo = new GameObject("NPC_Merchant");
                merchantGo.transform.SetParent(_worldRoot.transform, false);
                merchantGo.transform.position = new Vector3(mx, start.Y + 0.5f, 0.0f);
                _merchantRenderer = merchantGo.AddComponent<SpriteRenderer>();
                _merchantRenderer.sprite = _merchantDown;
                _merchantRenderer.sortingOrder = 9;
            }

            GridPos exit = _activeFloor.ExitPosition;
            SpawnObjectAt("stairs_down_crystal", exit.X + 0.5f, exit.Y + 0.5f, 4);
            if (exit.Y + 1 < _activeFloor.Height && !_activeFloor.IsWalkable(exit.X, exit.Y + 1))
            {
                SpawnObjectAt("gate_boss_portal", exit.X + 0.5f, exit.Y + 1.4f, 6);
            }

            RenderRoomLandmarksAndProps(rng);

            var playerGo = new GameObject("Hero_Knight");
            playerGo.transform.SetParent(_worldRoot.transform, false);
            _playerRenderer = playerGo.AddComponent<SpriteRenderer>();
            _playerRenderer.sprite = _knightDown;
            _playerRenderer.sortingOrder = 10;

            _enemyViews.Clear();
            IReadOnlyList<Enemy> enemies = _session.Loop.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                Enemy enemy = enemies[i];
                var enemyGo = new GameObject($"Enemy_{enemy.EnemyType}_{i}");
                enemyGo.transform.SetParent(_worldRoot.transform, false);
                if (enemy == _activeBoss)
                {
                    enemyGo.transform.localScale = new Vector3(1.25f, 1.25f, 1.0f);
                }

                var sr = enemyGo.AddComponent<SpriteRenderer>();
                ActorDirectionalClips clips = ResolveEnemyClips(enemy.EnemyType);
                Sprite[] initFrames = clips != null ? clips.GetFrames("down", "idle") : Array.Empty<Sprite>();
                sr.sprite = initFrames.Length > 0 ? initFrames[0] : _knightDown;
                sr.sortingOrder = 9;
                _enemyViews.Add(new EnemyVisualState(enemy, sr, clips));
            }
        }

        private void RenderRoomLandmarksAndProps(System.Random rng)
        {
            IReadOnlyList<RoomNode> rooms = _activeFloor.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomNode room = rooms[i];
                int northWallY = room.Y + room.Height;
                int midX = room.X + (room.Width / 2);

                if (northWallY < _activeFloor.Height && !_activeFloor.IsWalkable(midX, northWallY))
                {
                    if (room.Type == RoomType.Boss)
                    {
                        SpawnObjectAt("gate_boss_portal", midX + 0.5f, northWallY + 0.45f, 6);
                    }
                    else if (i % 2 == 0)
                    {
                        SpawnObjectAt("gate_arch_closed", midX + 0.5f, northWallY + 0.45f, 6);
                    }
                    else
                    {
                        SpawnObjectAt("prop_wall_banner", midX + 0.5f, northWallY + 0.35f, 6);
                    }

                    if (room.Width >= 6)
                    {
                        SpawnObjectAt("prop_wall_torch", room.X + 1.5f, northWallY + 0.35f, 6);
                        SpawnObjectAt("prop_wall_torch", room.X + room.Width - 1.5f, northWallY + 0.35f, 6);
                    }
                }

                GridPos c1 = new GridPos(room.X, room.Y + room.Height - 1);
                GridPos c2 = new GridPos(room.X + room.Width - 1, room.Y);
                if (IsFreeForProp(c1))
                {
                    string key = rng.Next(3) == 0 ? "prop_crystal_cyan" : (rng.Next(2) == 0 ? "prop_brazier_lit" : "prop_crystal_amethyst");
                    SpawnObjectAt(key, c1.X + 0.5f, c1.Y + 0.5f, 5);
                }

                if (IsFreeForProp(c2))
                {
                    string key = rng.Next(3) == 0 ? "prop_chest_gold" : (rng.Next(2) == 0 ? "prop_pillar_mossy" : "prop_altar_crystal");
                    SpawnObjectAt(key, c2.X + 0.5f, c2.Y + 0.5f, 5);
                }
            }
        }

        private bool IsFreeForProp(GridPos pos)
        {
            return _activeFloor.IsInBounds(pos.X, pos.Y) &&
                   _activeFloor.IsWalkable(pos.X, pos.Y) &&
                   pos != _activeFloor.StartPosition &&
                   pos != _activeFloor.ExitPosition;
        }

        private int ComputeWallWangMask(int x, int y)
        {
            if (!IsWallAt(x, y)) return 0;

            bool n = IsWallAt(x, y + 1);
            bool s = IsWallAt(x, y - 1);
            bool w = IsWallAt(x - 1, y);
            bool e = IsWallAt(x + 1, y);

            int nw = (n || w || IsWallAt(x - 1, y + 1)) ? 1 : 0;
            int ne = (n || e || IsWallAt(x + 1, y + 1)) ? 1 : 0;
            int sw = (s && (w || IsWallAt(x - 1, y - 1))) ? 1 : 0;
            int se = (s && (e || IsWallAt(x + 1, y - 1))) ? 1 : 0;

            int mask = (nw << 3) | (ne << 2) | (sw << 1) | se;
            return mask == 0 ? 15 : mask;
        }

        private bool IsWallAt(int x, int y)
        {
            if (!_activeFloor.IsInBounds(x, y)) return true;
            return _activeFloor.GetTile(x, y).Type == TileType.Wall;
        }

        private void SpawnObjectAt(string key, float worldX, float worldY, int sortingOrder)
        {
            if (_objects.TryGetValue(key, out Sprite sprite) && sprite != null)
            {
                SpawnSpriteAt(key, sprite, worldX, worldY, sortingOrder);
            }
        }

        private void SpawnSpriteAt(string label, Sprite sprite, float worldX, float worldY, int sortingOrder)
        {
            var go = new GameObject(label);
            go.transform.SetParent(_worldRoot.transform, false);
            go.transform.position = new Vector3(worldX, worldY, 0.0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
        }

        private void SyncVisuals(float dt)
        {
            if (_attackAnimTimer > 0.0f)
            {
                _attackAnimTimer = Math.Max(0.0f, _attackAnimTimer - dt);
            }

            if (_dashAnimTimer > 0.0f)
            {
                _dashAnimTimer = Math.Max(0.0f, _dashAnimTimer - dt);
            }

            ActorRenderSnapshot snap = _session.PlayerView.LastSnapshot;
            if (_playerRenderer != null && snap != null)
            {
                _playerRenderer.transform.position = new Vector3(snap.PositionX, snap.PositionY, 0.0f);
                _playerRenderer.sprite = ResolveKnightAnimatedSprite(snap);
                _playerRenderer.flipX = string.Equals(snap.Facing, "left", StringComparison.OrdinalIgnoreCase);
                _playerRenderer.color = snap.IsInvulnerableFlash
                    ? new Color(1.0f, 0.65f, 0.65f, 0.85f)
                    : Color.white;
            }

            SyncMerchantVisual();

            int animFrame = Mathf.FloorToInt(Time.time * EnemyAnimFps);
            for (int i = 0; i < _enemyViews.Count; i++)
            {
                EnemyVisualState ev = _enemyViews[i];
                if (ev.Renderer == null) continue;

                Enemy enemy = ev.Enemy;
                if (enemy.IsDead)
                {
                    if (!ev.DeathAnimStarted)
                    {
                        ev.DeathAnimStarted = true;
                        ev.DeathAnimElapsed = 0.0f;
                    }

                    ev.DeathAnimElapsed += dt;
                    Sprite[] deathFrames = ev.Clips != null ? ev.Clips.GetFrames(ev.Facing, "death") : Array.Empty<Sprite>();
                    if (deathFrames.Length > 0 && ev.DeathAnimElapsed < 0.65f)
                    {
                        int dIdx = Mathf.Clamp(Mathf.FloorToInt((ev.DeathAnimElapsed / 0.65f) * deathFrames.Length), 0, deathFrames.Length - 1);
                        ev.Renderer.sprite = deathFrames[dIdx];
                        ev.Renderer.color = new Color(1.0f, 1.0f, 1.0f, Mathf.Clamp01(1.0f - (ev.DeathAnimElapsed / 0.65f)));
                    }
                    else
                    {
                        ev.Renderer.gameObject.SetActive(false);
                    }

                    continue;
                }

                float dx = enemy.PositionX - ev.LastX;
                float dy = enemy.PositionY - ev.LastY;
                bool isMoving = (dx * dx) + (dy * dy) > 0.00008f;
                if (isMoving)
                {
                    if (Math.Abs(dx) >= Math.Abs(dy))
                    {
                        ev.Facing = "side";
                        ev.FlipX = dx < 0.0f;
                    }
                    else
                    {
                        ev.Facing = dy > 0.0f ? "up" : "down";
                        ev.FlipX = false;
                    }
                }

                ev.LastX = enemy.PositionX;
                ev.LastY = enemy.PositionY;
                ev.Renderer.transform.position = new Vector3(enemy.PositionX, enemy.PositionY, 0.0f);
                ev.Renderer.flipX = ev.FlipX;

                bool isHurt = _enemyHitFlash.TryGetValue(enemy.Id, out float flash) && flash > 0.0f;
                if (isHurt)
                {
                    flash = Math.Max(0.0f, flash - dt);
                    _enemyHitFlash[enemy.Id] = flash;
                    ev.Renderer.color = flash > 0.0f ? new Color(1.0f, 0.45f, 0.45f, 1.0f) : Color.white;
                }

                float distToPlayerSq = _player != null
                    ? ((_player.PositionX - enemy.PositionX) * (_player.PositionX - enemy.PositionX)) +
                      ((_player.PositionY - enemy.PositionY) * (_player.PositionY - enemy.PositionY))
                    : 999.0f;
                string action = isHurt
                    ? "hurt"
                    : (distToPlayerSq <= 2.1f ? "attack" : (isMoving ? "walk" : "idle"));

                Sprite[] frames = ev.Clips != null ? ev.Clips.GetFrames(ev.Facing, action) : Array.Empty<Sprite>();
                if (frames.Length > 0)
                {
                    ev.Renderer.sprite = frames[animFrame % frames.Length];
                }
            }

            for (int i = _activeVfx.Count - 1; i >= 0; i--)
            {
                (GameObject obj, SpriteRenderer sr, float remaining, float total) = _activeVfx[i];
                remaining -= dt;
                if (remaining <= 0.0f || obj == null)
                {
                    if (obj != null) Destroy(obj);
                    _activeVfx.RemoveAt(i);
                    continue;
                }

                float alpha = Mathf.Clamp01(remaining / Math.Max(0.01f, total));
                if (sr != null)
                {
                    sr.color = new Color(1.0f, 1.0f, 1.0f, alpha);
                }

                _activeVfx[i] = (obj, sr, remaining, total);
            }

            Camera cam = Camera.main;
            if (cam != null && snap != null)
            {
                Vector3 targetPos = new Vector3(snap.PositionX, snap.PositionY, CameraZ);
                float shake = _session.FxPlayer.CameraShakeIntensity * 0.25f;
                if (shake > 0.001f)
                {
                    targetPos.x += UnityEngine.Random.Range(-shake, shake);
                    targetPos.y += UnityEngine.Random.Range(-shake, shake);
                }

                cam.transform.position = Vector3.Lerp(cam.transform.position, targetPos, dt * CameraFollowLerp);
            }
        }

        private void SnapCameraToPlayer()
        {
            Camera cam = Camera.main;
            if (cam != null && _player != null)
            {
                cam.transform.position = new Vector3(_player.PositionX, _player.PositionY, CameraZ);
            }
        }

        private void TeardownFloorSession()
        {
            if (_session != null)
            {
                _session.EventBus.Unsubscribe<LootSpawnedEvent>(HandleLootSpawned);
            }

            _lootDirector?.Dispose();
            _lootDirector = null;
            _highScoreListener?.Dispose();
            _highScoreListener = null;
            _floorReactionListener?.Dispose();
            _floorReactionListener = null;

            if (_session != null)
            {
                _session.Dispose();
                _session = null;
            }

            if (_worldRoot != null)
            {
                Destroy(_worldRoot);
                _worldRoot = null;
            }

            _enemyViews.Clear();
            _groundLootMarkers.Clear();
            _enemyHitFlash.Clear();
            _activeVfx.Clear();
        }

        private void ShowToast(string message)
        {
            _toastMessage = message;
            _toastTimer = 3.2f;
        }

        private void SyncMerchantVisual()
        {
            if (_merchantRenderer == null || _player == null)
            {
                return;
            }

            Vector3 mp = _merchantRenderer.transform.position;
            float dx = _player.PositionX - mp.x;
            float dy = _player.PositionY - mp.y;
            int idx = Mathf.FloorToInt(Time.time * 6.0f);

            if (Math.Abs(dx) > Math.Abs(dy) && _merchantSideIdleFrames != null && _merchantSideIdleFrames.Length > 0)
            {
                _merchantRenderer.flipX = dx < 0.0f;
                _merchantRenderer.sprite = _merchantSideIdleFrames[idx % _merchantSideIdleFrames.Length];
            }
            else if (dy > 0.5f && _merchantUpIdleFrames != null && _merchantUpIdleFrames.Length > 0)
            {
                _merchantRenderer.flipX = false;
                _merchantRenderer.sprite = _merchantUpIdleFrames[idx % _merchantUpIdleFrames.Length];
            }
            else if (_merchantDownIdleFrames != null && _merchantDownIdleFrames.Length > 0)
            {
                _merchantRenderer.flipX = false;
                _merchantRenderer.sprite = _merchantDownIdleFrames[idx % _merchantDownIdleFrames.Length];
            }
        }

        private void LoadSharedAssets()
        {
            _knightDown = LoadSingleSprite("Art/Heroes/knight_down");
            _heroClips = _spriteBank.LoadHero("knight");

            _sfxSlash = Resources.Load<AudioClip>("Audio/sfx_slash");
            _sfxHit = Resources.Load<AudioClip>("Audio/sfx_hit");

            string[] enemyKeys =
            {
                "slime_blue", "goblin", "skeleton", "mage_frost",
                "orc", "golem_magma", "mimic", "dark_knight_boss"
            };
            for (int i = 0; i < enemyKeys.Length; i++)
            {
                _spriteBank.LoadEnemy(enemyKeys[i]);
            }

            _merchantDown = LoadSingleSprite("Art/NPC/merchant/merchant_down");
            _merchantDownIdleFrames = DirectionalSpriteBank.LoadStripSprites("Art/NPC/merchant/merchant_down_idle");
            _merchantSideIdleFrames = DirectionalSpriteBank.LoadStripSprites("Art/NPC/merchant/merchant_side_idle");
            _merchantUpIdleFrames = DirectionalSpriteBank.LoadStripSprites("Art/NPC/merchant/merchant_up_idle");

            _lootGoldSprite = LoadTileSprite("Art/Loot/loot_gold_pile");
            _lootHealthPotionSprite = LoadTileSprite("Art/Loot/loot_health_potion");
            _lootManaPotionSprite = LoadTileSprite("Art/Loot/loot_mana_potion");
            _lootScrollSprite = LoadTileSprite("Art/Loot/loot_enchant_scroll");
            _lootSwordSprite = LoadTileSprite("Art/Loot/loot_crystal_sword");
            _lootShieldSprite = LoadTileSprite("Art/Loot/loot_crystal_shield");
            _fxSlashSprite = LoadTileSprite("Art/Vfx/fx_slash_arc");
            _fxElementalBurstSprite = LoadTileSprite("Art/Vfx/fx_elemental_burst");
            _hudFont = Resources.Load<Font>("Fonts/VT323-Regular");

            for (int m = 0; m < 16; m++)
            {
                _mossWang[m] = LoadTileSprite($"Art/MapPixelLab/tilesets/crypt_crystal_moss/tile_m{m:00}");
            }

            string[] objNames =
            {
                "gate_arch_closed", "gate_boss_portal", "stairs_down_crystal",
                "prop_crystal_cyan", "prop_crystal_amethyst", "prop_brazier_lit",
                "prop_pillar_mossy", "prop_chest_gold", "prop_floor_rune",
                "prop_wall_torch", "prop_wall_banner", "prop_altar_crystal"
            };

            _objects.Clear();
            for (int i = 0; i < objNames.Length; i++)
            {
                Sprite s = LoadObjectSprite($"Art/MapPixelLab/objects/{objNames[i]}");
                if (s != null)
                {
                    _objects[objNames[i]] = s;
                }
            }
        }

        private void LoadBiomeWangTiles(string tilesetName)
        {
            for (int m = 0; m < 16; m++)
            {
                _wallWang[m] = LoadTileSprite($"Art/MapPixelLab/tilesets/{tilesetName}/tile_m{m:00}");
            }
        }

        private static Sprite LoadSingleSprite(string resourcePath)
        {
            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return null;
            tex.filterMode = FilterMode.Point;
            float ppu = Mathf.Max(32.0f, tex.width * 0.72f);
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.15f), ppu);
        }

        private static Sprite LoadTileSprite(string resourcePath)
        {
            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return null;
            tex.filterMode = FilterMode.Point;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
        }

        private static Sprite LoadObjectSprite(string resourcePath)
        {
            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return null;
            tex.filterMode = FilterMode.Point;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 64.0f);
        }

        private static Sprite[] LoadStripSprites(string resourcePath)
        {
            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return Array.Empty<Sprite>();
            tex.filterMode = FilterMode.Point;
            int frameHeight = tex.height;
            int frameCount = Math.Max(1, tex.width / Math.Max(1, frameHeight));
            int frameWidth = tex.width / frameCount;
            float ppu = Mathf.Max(32.0f, frameWidth * 0.75f);

            var frames = new Sprite[frameCount];
            for (int i = 0; i < frameCount; i++)
            {
                frames[i] = Sprite.Create(tex, new Rect(i * frameWidth, 0, frameWidth, frameHeight), new Vector2(0.5f, 0.15f), ppu);
            }

            return frames;
        }

        private Sprite ResolveKnightAnimatedSprite(ActorRenderSnapshot snap)
        {
            if (_heroClips == null)
            {
                return _knightDown;
            }

            string facing = snap.Facing;
            if (_player != null && _player.IsDead)
            {
                Sprite[] death = _heroClips.GetFrames(facing, "death");
                if (death.Length > 0) return death[death.Length - 1];
            }

            if (_attackAnimTimer > 0.0f)
            {
                Sprite[] atk = _heroClips.GetFrames(facing, "attack");
                if (atk.Length > 0)
                {
                    int idx = Mathf.Clamp(Mathf.FloorToInt(((0.25f - _attackAnimTimer) / 0.25f) * atk.Length), 0, atk.Length - 1);
                    return atk[idx];
                }
            }

            if (_dashAnimTimer > 0.0f)
            {
                Sprite[] dash = _heroClips.GetFrames(facing, "dash");
                if (dash.Length > 0)
                {
                    int idx = Mathf.Clamp(Mathf.FloorToInt(((0.22f - _dashAnimTimer) / 0.22f) * dash.Length), 0, dash.Length - 1);
                    return dash[idx];
                }
            }

            if (snap.IsInvulnerableFlash)
            {
                Sprite[] hurt = _heroClips.GetFrames(facing, "hurt");
                if (hurt.Length > 0) return hurt[Mathf.FloorToInt(Time.time * 10.0f) % hurt.Length];
            }

            string action = string.Equals(snap.AnimationKey, "walk", StringComparison.OrdinalIgnoreCase) ? "walk" : "idle";
            Sprite[] frames = _heroClips.GetFrames(facing, action);
            if (frames.Length > 0)
            {
                float fps = action == "walk" ? 9.0f : 6.0f;
                return frames[Mathf.FloorToInt(Time.time * fps) % frames.Length];
            }

            return _knightDown;
        }

        private ActorDirectionalClips ResolveEnemyClips(string enemyType)
        {
            if (string.Equals(enemyType, "CrystalBoss", StringComparison.OrdinalIgnoreCase))
            {
                return _spriteBank.Get("dark_knight_boss");
            }

            return _spriteBank.Get(enemyType) ?? _spriteBank.Get("slime_blue");
        }

        private static LevelCatalogData BuildFallbackLevels()
        {
            return new LevelCatalogData
            {
                Levels = new List<LevelDefinition>
                {
                    new LevelDefinition { Id = "F1", FloorNumber = 1, Name = "Ham Mo Pha Le", Biome = "Crypt", Width = 40, Height = 40, MaxBspDepth = 3 },
                    new LevelDefinition { Id = "F2", FloorNumber = 2, Name = "Lo Ren Dung Nham", Biome = "Magma", Width = 40, Height = 40, MaxBspDepth = 3 },
                    new LevelDefinition { Id = "F3", FloorNumber = 3, Name = "Thanh Dien Hoang Gia", Biome = "Sanctum", Width = 40, Height = 40, MaxBspDepth = 3, HasBoss = true, BossType = "CrystalBoss" }
                }
            };
        }

        private static BalancingCatalogData BuildFallbackBalancing()
        {
            return new BalancingCatalogData
            {
                Enemies = new List<EnemyBalanceEntry>
                {
                    new EnemyBalanceEntry { EnemyType = "slime_blue", MaxHealth = 45, BaseSpeed = 2.5f }
                },
                Items = new List<ItemBalanceEntry>
                {
                    new ItemBalanceEntry { Id = "hp_pot", Kind = "HealthPotion", Name = "Binh Mau Lon", PrimaryValue = 40, ShopPrice = 20, ShopStock = 5 },
                    new ItemBalanceEntry { Id = "fire_scroll", Kind = "FireScroll", Name = "Cuon Phep Lua", PrimaryValue = 1, ShopPrice = 35, ShopStock = 2 },
                    new ItemBalanceEntry { Id = "frost_scroll", Kind = "FrostScroll", Name = "Cuon Phep Bang", PrimaryValue = 1, ShopPrice = 35, ShopStock = 2 },
                    new ItemBalanceEntry { Id = "crystal_blade", Kind = "Weapon", Name = "Kiem Pha Le", PrimaryValue = 28, DamageType = 0, CritChance = 0.18f, ShopPrice = 55, ShopStock = 1 }
                }
            };
        }
    }
#endif
}
