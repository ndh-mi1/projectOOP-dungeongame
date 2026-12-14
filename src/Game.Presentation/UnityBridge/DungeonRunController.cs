using System;
using System.Collections.Generic;
using Game.Core.AI;
using Game.Core.Combat;
using Game.Core.Entities;
using Game.Core.Events;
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
        private ReactionResolver _reactionResolver;
        private DungeonFeelFeedback _feelFeedback;
        private DungeonActionSystem _actionSystem;
        private StatusEffectManager _playerEffects;
        private readonly CombatResolver _combatResolver = new CombatResolver();
        private readonly TreasureChestLootFactory _chestLootFactory = new TreasureChestLootFactory();
        private WeaponAttackExecutor _weaponExecutor;
        private BossEnemy _activeBoss;
        private int _activeBiomeIndex;
        private string _activeGameMode = "Story";
        private int _activeMaxBspDepth = 3;
        private int _targetVictoryFloor = 3;
        private float _exitStepGraceTimer;
        private int _crystalShardsCollected;
        private bool _runInitialized;
        private string _selectedHeroKey = "knight";
        private float _bossPhaseFlashTimer;
        private float _runSummaryRevealElapsed;
        private int _lastPlayerHp = DefaultPlayerMaxHp;
        private float _telegraphCooldown;
        private int _meleeComboStep;
        private float _meleeComboResetTimer;
        private float _manaRegenAccum;
        private float _fireCooldown;
        private float _iceCooldown;
        private float _lightningCooldown;
        private float _poisonCooldown;
        private float _dashCooldown;
        private float _lavaBurnCooldown;
        private float _castAnimTimer;
        private float _interactAnimTimer;
        private float _afterimageSpawnTimer;
        private bool _isMuted;
        private string _centerBannerTitle = string.Empty;
        private string _centerBannerSubtitle = string.Empty;
        private float _centerBannerTimer;
        private bool _isBoonChoiceOpen;
        private int _pendingNextFloor;
        private int _pendingNextSeed;
        private bool _boonVampireSoul;
        private bool _boonElementalStorm;
        private bool _boonWindStep;
        private float _boonSpellMultiplier = 1.0f;
        private int _previousAliveEnemies;
        private bool _bossDeathPending;
        private float _bossDeathSequenceTimer;
        private float _bossDeathX;
        private float _bossDeathY;
        private GridPos? _merchantPos;
        private GridPos? _altarPos;
        private bool _altarUsedThisFloor;
        private bool _isGuarding;
        private float _guardParryWindow;
        private int _lastBossPhase = 1;
        private float _meleeAttackCooldown;
        private float _meleeAttackMaxCooldown = 0.38f;
        private float _dashActiveTimer;
        private float _dashDirX;
        private float _dashDirY = -1.0f;
        private bool _exitUnlocked;
        private int _totalFloorEnemies;
        private float _exitLockToastCooldown;
        private GameObject _exitSealObject;
        private GameObject _exitHaloObject;
        private DungeonRoomLockdown _roomLockdown;
        private readonly HashSet<GridPos> _occupiedCells = new HashSet<GridPos>();
        private readonly List<Enemy> _allFloorEnemies = new List<Enemy>();
        private readonly Dictionary<Guid, float> _enemyMeleeCooldowns = new Dictionary<Guid, float>();
        private Sprite _groundShadowSprite;
        private Sprite _wallShadowSprite;
        private Sprite _pixelLightHaloSprite;
        private readonly Dictionary<Guid, float> _enemyAttackCooldowns = new Dictionary<Guid, float>();
        private readonly List<(GridPos Pos, GameObject Obj)> _treasureChests = new List<(GridPos, GameObject)>();
        private readonly Dictionary<GridPos, SpriteRenderer> _hazardTileRenderers = new Dictionary<GridPos, SpriteRenderer>();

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
            public bool MimicRevealed { get; set; }
            public float AttackFlashTimer { get; set; }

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
        private AudioSource _bgmSource;
        private AudioClip _bgmCrypt;
        private AudioClip _bgmForge;
        private AudioClip _bgmBoss;
        private AudioClip _sfxSlash;
        private AudioClip _sfxHit;
        private AudioClip _sfxHeavyImpact;
        private AudioClip _sfxDash;
        private AudioClip _sfxEnemyDeath;
        private AudioClip _sfxPlayerHurt;
        private AudioClip _sfxCoinPickup;
        private AudioClip _sfxItemPickup;
        private AudioClip _sfxButtonClick;
        private AudioClip _sfxDoorOpen;
        private AudioClip _sfxReactionExtinguish;
        private AudioClip _sfxReactionElectrocute;
        private AudioClip _sfxReactionCombustion;
        private AudioClip _sfxReactionShatter;
        private AudioClip _sfxReactionSolidify;
        private AudioClip _sfxFireballCast;
        private AudioClip _sfxFrostCast;
        private AudioClip _sfxBowShot;
        private AudioClip _sfxChestOpen;
        private AudioClip _sfxLightningCast;
        private float _attackAnimTimer;
        private float _dashAnimTimer;
        private readonly Dictionary<Guid, float> _enemyHitFlash = new Dictionary<Guid, float>();
        private string _toastMessage = string.Empty;
        private float _toastTimer;

        // PixelLab Wang Tiles (mask 0..15: NW=8, NE=4, SW=2, SE=1)
        private readonly Sprite[] _wallWang = new Sprite[16];
        private readonly Sprite[] _mossWang = new Sprite[16];
        private readonly Sprite[] _waterWang = new Sprite[16];
        private readonly Dictionary<string, Sprite> _objects = new Dictionary<string, Sprite>();

        public CombatSessionContext ActiveSession => _session;
        public Floor ActiveFloor => _activeFloor;
        public ScreenManager ActiveScreenManager => _screenManager;

        private void Start()
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _bgmSource = gameObject.AddComponent<AudioSource>();
            _bgmSource.playOnAwake = false;
            _bgmSource.loop = true;
            _bgmSource.volume = 0.28f;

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

            if (_bossPhaseFlashTimer > 0.0f)
            {
                _bossPhaseFlashTimer = Math.Max(0.0f, _bossPhaseFlashTimer - Time.deltaTime);
            }

            if (_centerBannerTimer > 0.0f)
            {
                _centerBannerTimer = Math.Max(0.0f, _centerBannerTimer - Time.deltaTime);
            }

            if (Input.GetKeyDown(KeyCode.M))
            {
                ToggleAudioMute();
            }

            if (_isBoonChoiceOpen)
            {
                return;
            }

            if (_screenManager == null || _screenManager.CurrentScreen == null)
            {
                return;
            }

            ScreenId curScreen = _screenManager.CurrentScreen.Id;
            if (curScreen == ScreenId.Victory || curScreen == ScreenId.GameOver)
            {
                _runSummaryRevealElapsed += Time.deltaTime;
            }
            else
            {
                _runSummaryRevealElapsed = 0.0f;
            }

            HandleGlobalOverlayHotkeys();

            if (!_runInitialized || _session == null)
            {
                return;
            }

            if (curScreen != ScreenId.Playing || _screenManager.IsGameplayPaused)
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

            if ((Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0)) && _meleeAttackCooldown <= 0.0f)
            {
                _session.InputAdapter.QueueAttack();
                TriggerPlayerMeleeStrike();
            }

            if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Alpha1))
            {
                TryCastFireball();
            }

            if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.Alpha2))
            {
                TryCastFrostLance();
            }

            if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.Alpha3))
            {
                TryCastLightning();
            }

            if (Input.GetKeyDown(KeyCode.Alpha4))
            {
                TryCastVenomNova();
            }

            if (Input.GetKeyDown(KeyCode.LeftShift) && _dashCooldown <= 0.0f)
            {
                Vector2 dashVec = new Vector2(horizontal, vertical);
                if (dashVec.sqrMagnitude < 0.01f)
                {
                    dashVec = GetAimDirection();
                }

                dashVec.Normalize();
                _dashDirX = dashVec.x;
                _dashDirY = dashVec.y;
                _dashActiveTimer = 0.24f;
                _dashAnimTimer = 0.24f;
                _dashCooldown = _boonWindStep ? 0.95f : 1.80f;
                _afterimageSpawnTimer = 0.0f;
                _player.TriggerInvulnerability(0.32f);
                PlaySfx(_sfxDash, 0.58f);
            }

            if (Input.GetKeyDown(KeyCode.C))
            {
                _guardParryWindow = 0.28f;
                PlaySfx(_sfxButtonClick, 0.45f);
            }

            _isGuarding = Input.GetKey(KeyCode.C) && _attackAnimTimer <= 0.0f && _dashAnimTimer <= 0.0f && _castAnimTimer <= 0.0f;

            if (Input.GetKeyDown(KeyCode.H))
            {
                TryQuickHealPotion();
            }

            if (Input.GetKeyDown(KeyCode.E))
            {
                _interactAnimTimer = 0.26f;
                TryPrayAtAltar();
                TryOpenNearbyChest();
                TryPickupNearbyLoot(radiusTiles: 1);
            }

            TickSkillCooldownsAndMana(Time.deltaTime);

            // Safe Hit-Stop via FxPlayer (never mutates Time.timeScale, preserves Pause/Inventory/FixedTimestep)
            bool hitStop = _session.FxPlayer.IsHitStopActive;
            if (hitStop)
            {
                _session.FxPlayer.Update(Time.deltaTime);
            }
            else
            {
                if (_dashActiveTimer > 0.0f && _player != null && !_player.IsDead && _activeFloor != null)
                {
                    float dashDt = Math.Min(Time.deltaTime, _dashActiveTimer);
                    _dashActiveTimer = Math.Max(0.0f, _dashActiveTimer - Time.deltaTime);
                    const float dashSpeedTilesPerSec = 13.5f;
                    const float playerColliderSize = 0.70f;
                    const float halfPlayerCollider = playerColliderSize * 0.5f;
                    var pBox = Game.Core.Physics.AABB2D.FromCenter(_player.PositionX, _player.PositionY, playerColliderSize, playerColliderSize);
                    var resolvedDash = Game.Core.Physics.CollisionDetector.ResolveTileMovement(
                        pBox,
                        _dashDirX * dashSpeedTilesPerSec * dashDt,
                        _dashDirY * dashSpeedTilesPerSec * dashDt,
                        _activeFloor);
                    _player.SetPosition(resolvedDash.FinalX + halfPlayerCollider, resolvedDash.FinalY + halfPlayerCollider);
                    _roomLockdown?.ClampPlayerInsideLockedRoom(_player, halfPlayerCollider);
                }

                _session.TickFrame(Time.deltaTime);
                _roomLockdown?.Tick(Time.deltaTime, _player, HandleWakeEnemy, HandleRoomLocked, HandleRoomCleared);
                _roomLockdown?.ClampPlayerInsideLockedRoom(_player, 0.35f);
                _floorReactionListener?.Tick(Time.deltaTime);
                _playerEffects?.TickAll(Time.deltaTime);
                TickEnemyStatusEffects(Time.deltaTime);
                TickEnemyMeleeAttacks(Time.deltaTime);
                TickEnemyRangedAttacks(Time.deltaTime);
                TickFloorHazardEffects(Time.deltaTime);
                _actionSystem?.Update(
                    Time.deltaTime,
                    _activeFloor,
                    _player,
                    _session.Loop.Enemies,
                    HandlePlayerProjectileHitEnemy,
                    HandlePlayerProjectileHitTile,
                    HandleEnemyProjectileHitPlayer);
            }

            DetectPlayerDamageFeedback();
            _feelFeedback?.Update(Time.deltaTime, _activeBiomeIndex);
            TryPickupNearbyLoot(radiusTiles: 0);
            SyncHazardTileColors();
            SyncVisuals(Time.deltaTime);
            CheckBossVictoryAndStairs();
        }

        private void OnGUI()
        {
            if (_uiOverlay == null || _screenManager == null)
            {
                return;
            }

            if (_screenManager.CurrentScreen != null && _screenManager.CurrentScreen.Id == ScreenId.Playing)
            {
                _feelFeedback?.DrawWorldOverlay(Camera.main, _hudFont, _activeBiomeIndex);
                _actionSystem?.DrawProjectilesAndOverheadBars(Camera.main, _hudFont, _session?.Loop.Enemies, _enemyEffects, _activeBoss);

                var chestPositions = new List<GridPos>(_treasureChests.Count);
                for (int i = 0; i < _treasureChests.Count; i++) chestPositions.Add(_treasureChests[i].Pos);
                var unclearedRooms = _roomLockdown != null ? _roomLockdown.GetUnvisitedCombatRoomCenters() : null;
                _actionSystem?.DrawMinimap(_activeFloor, _player, _session?.Loop.Enemies, _activeBoss, chestPositions, _merchantPos, unclearedRooms);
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
                CrystalShards = _crystalShardsCollected,
                PlayerStateLabel = _player != null && _player.StateMachine.CurrentState != null
                    ? _player.StateMachine.CurrentState.StateName
                    : string.Empty,
                PlayerStatusEffects = _playerEffects != null ? _playerEffects.ActiveEffects : null,
                EquippedWeapon = _equipment != null ? _equipment.ActiveWeapon : null,
                EquippedWeaponName = _equipment != null && _equipment.ActiveWeapon != null
                    ? _equipment.ActiveWeapon.Name
                    : "Unarmed",
                EquippedArmorValue = _equipment != null ? _equipment.TotalArmor : 0,
                GroundLootCount = _lootDirector != null ? _lootDirector.GroundLoot.Count : 0,
                ActiveBossName = _activeBoss != null && !_activeBoss.IsDead && (_roomLockdown == null || _roomLockdown.IsBossAwake)
                    ? _activeBoss.Name
                    : null,
                ActiveBossHp = _activeBoss != null ? _activeBoss.CurrentHealth : 0,
                ActiveBossMaxHp = _activeBoss != null ? _activeBoss.MaxHealth : 0,
                ActiveBossPhase = _activeBoss != null ? _activeBoss.CurrentPhase : 0,
                BossPhaseFlashTimer = _bossPhaseFlashTimer,
                ReactionBannerTitle = _feelFeedback != null ? _feelFeedback.ReactionBannerTitle : string.Empty,
                ReactionBannerSubtitle = _feelFeedback != null ? _feelFeedback.ReactionBannerSubtitle : string.Empty,
                ReactionBannerColor = _feelFeedback != null ? _feelFeedback.ReactionBannerColor : Color.white,
                ReactionBannerTimer = _feelFeedback != null ? _feelFeedback.ReactionBannerTimer : 0.0f,
                TotalReactionsTriggered = _feelFeedback != null ? _feelFeedback.TotalReactionsTriggered : 0,
                RunSummaryRevealElapsed = _runSummaryRevealElapsed,
                FireCooldown = _fireCooldown,
                IceCooldown = _iceCooldown,
                LightningCooldown = _lightningCooldown,
                PoisonCooldown = _poisonCooldown,
                DashCooldown = _dashCooldown,
                DashMaxCooldown = _boonWindStep ? 0.95f : 1.80f,
                MeleeCooldown = _meleeAttackCooldown,
                MeleeMaxCooldown = _meleeAttackMaxCooldown,
                AliveEnemyCount = CountAliveEnemies(),
                TotalFloorEnemies = _totalFloorEnemies,
                ExitUnlocked = _exitUnlocked,
                IsRoomLocked = _roomLockdown != null && _roomLockdown.IsAnyRoomLocked,
                LockedRoomEnemiesLeft = _roomLockdown != null ? _roomLockdown.LockedRoomEnemiesRemaining : 0,
                IsGuarding = _isGuarding,
                BoonVampireSoul = _boonVampireSoul,
                BoonElementalStorm = _boonElementalStorm,
                BoonWindStep = _boonWindStep,
                PlayerExperience = _player != null ? _player.Experience : 0,
                PlayerExperienceToNext = _player != null ? _player.ExperienceToNextLevel : 100,
                SelectedHeroKey = _selectedHeroKey,
                OnStartWithHero = HandleStartWithHero,
                IsMuted = _isMuted,
                CenterBannerTitle = _centerBannerTitle,
                CenterBannerSubtitle = _centerBannerSubtitle,
                CenterBannerTimer = _centerBannerTimer,
                IsBoonChoiceOpen = _isBoonChoiceOpen,
                BoonTitles = new[] { "HÚT HỒN PHA LÊ", "BÃO NGUYÊN TỐ", "BƯỚC CHÂN GIÓ" },
                BoonDescriptions = new[]
                {
                    "Hồi ngay +8 HP mỗi khi hạ gục 1 quái vật. Bền bỉ vượt qua mọi tầng sâu!",
                    "Cầu Lửa & Mũi Băng bắn thêm 2 tia phụ hình quạt + tăng 30% sát thương phép!",
                    "Giảm 50% hồi chiêu Lướt [Shift] & tăng tốc độ hồi Mana +60%!"
                },
                OnSelectBoon = HandleSelectBoon,
                OnToggleMute = ToggleAudioMute,
                OnQuickHeal = TryQuickHealPotion,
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
            _boonVampireSoul = false;
            _boonElementalStorm = false;
            _boonWindStep = false;
            bool isMage = string.Equals(_selectedHeroKey, "mage", StringComparison.OrdinalIgnoreCase);
            bool isDarkKnight = string.Equals(_selectedHeroKey, "dark_knight", StringComparison.OrdinalIgnoreCase);
            _boonSpellMultiplier = isMage ? 1.35f : 1.0f;
            _isBoonChoiceOpen = false;
            _bossDeathPending = false;
            _wallet = new Wallet(StartingGold);
            _inventory = new Inventory(capacity: 12);
            _equipment = new EquipmentSlots();

            int startHp = isDarkKnight ? 130 : (isMage ? 80 : DefaultPlayerMaxHp);
            int startMp = isMage ? 110 : (isDarkKnight ? 45 : 65);
            float startSpeed = isMage ? 5.7f : (isDarkKnight ? 5.1f : DefaultPlayerSpeed);
            string heroDisplayName = isMage ? "Pháp Sư" : (isDarkKnight ? "Hắc Kỵ Sĩ" : "Hiệp Sĩ");

            if (isMage)
            {
                _equipment.EquipWeapon(new Weapon("Trượng Băng Giá", 14, DamageType.Ice, 0.12f, false, ItemRarity.Rare));
                _inventory.AddItem(new ManaPotion(35, ItemRarity.Common));
            }
            else if (isDarkKnight)
            {
                _equipment.EquipWeapon(new Weapon("Đại Kiếm Hắc Ám", 24, DamageType.Physical, 0.18f, true, ItemRarity.Rare));
            }
            else
            {
                _equipment.EquipWeapon(new Weapon("Kiếm Pha Lê", 18, DamageType.Physical, 0.10f, false, ItemRarity.Common));
            }

            _inventory.AddItem(new HealthPotion(35, ItemRarity.Common));
            _inventory.AddItem(new EnchantScroll("Cuộn Phép Lửa", w => new FireEnchantment(w), ItemRarity.Rare));

            _shop = new ShopSystem(ContentCatalogLoader.BuildShopOffers(_balancingCatalog));
            _weaponExecutor = new WeaponAttackExecutor(_combatResolver, new System.Random(seed + 77));

            _heroClips = _spriteBank.Get(_selectedHeroKey) ?? _heroClips;
            _player = new RoguePlayer(heroDisplayName, 0.5f, 0.5f, startHp, startSpeed, startMp);
            BuildFloorSession(startFloor, seed, preservePlayerState: true);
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

            var config = new DungeonRunConfiguration(_floorNumber, _mapWidth, _mapHeight, _activeMaxBspDepth, _dungeonSeed, _playerEntityKey);
            var generator = new DungeonGenerator(new System.Random(config.DungeonSeed));
            _activeFloor = generator.Generate(config.FloorNumber, config.MapWidth, config.MapHeight, config.MaxBspDepth);
            WidenCorridorsToTwoTiles();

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

            // Tiered floor-balanced loot table (higher gear/scroll rate on deeper floors)
            List<LootTableEntry> lootEntries = _floorNumber <= 1
                ? new List<LootTableEntry>
                {
                    new LootTableEntry(LootCategory.HealthPotion, 38),
                    new LootTableEntry(LootCategory.ManaPotion, 24),
                    new LootTableEntry(LootCategory.Weapon, 18),
                    new LootTableEntry(LootCategory.Armor, 12),
                    new LootTableEntry(LootCategory.EnchantScroll, 8)
                }
                : (_floorNumber == 2
                    ? new List<LootTableEntry>
                    {
                        new LootTableEntry(LootCategory.HealthPotion, 32),
                        new LootTableEntry(LootCategory.ManaPotion, 20),
                        new LootTableEntry(LootCategory.Weapon, 22),
                        new LootTableEntry(LootCategory.Armor, 16),
                        new LootTableEntry(LootCategory.EnchantScroll, 10)
                    }
                    : new List<LootTableEntry>
                    {
                        new LootTableEntry(LootCategory.HealthPotion, 32),
                        new LootTableEntry(LootCategory.ManaPotion, 18),
                        new LootTableEntry(LootCategory.Weapon, 22),
                        new LootTableEntry(LootCategory.Armor, 16),
                        new LootTableEntry(LootCategory.EnchantScroll, 12)
                    });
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
            _reactionResolver = new ReactionResolver(_session.EventBus);
            _feelFeedback = new DungeonFeelFeedback(_session.EventBus, PlayReactionSfx, HandleEnemyDeathFeedback, HandleReactionVisualBurst);
            _actionSystem = new DungeonActionSystem();
            _playerEffects = new StatusEffectManager(_player);
            _lastPlayerHp = _player.CurrentHealth;
            _lastBossPhase = 1;
            _meleeAttackCooldown = 0.0f;
            _dashActiveTimer = 0.0f;
            _exitUnlocked = false;
            _exitLockToastCooldown = 0.0f;
            _exitStepGraceTimer = 0.0f;
            _exitSealObject = null;
            _exitHaloObject = null;
            _altarUsedThisFloor = false;
            _bossDeathPending = false;
            _enemyAttackCooldowns.Clear();
            _enemyMeleeCooldowns.Clear();
            _allFloorEnemies.Clear();
            _session.EventBus.Subscribe<LootSpawnedEvent>(HandleLootSpawned);
            _session.EventBus.Subscribe<EnemyKilledEvent>(HandleEnemyKilledForProgression);

            PlaceInteractiveHazards();

            if (_screenManager != null)
            {
                SetupScreenManager(_session.EventBus);
                _screenManager.SwitchTo(ScreenId.Playing);
            }

            SpawnRoomEnemies(config.DungeonSeed);
            _totalFloorEnemies = _allFloorEnemies.Count;
            _previousAliveEnemies = _totalFloorEnemies;
            _session.Loop.Start();

            RenderWorldAndActors();
            SnapCameraToPlayer();
            UpdateBiomeMusic();
        }

        private void SpawnRoomEnemies(int seed)
        {
            _activeBoss = null;
            _enemyEffects.Clear();
            var rng = new System.Random(seed + 101);
            IReadOnlyList<RoomNode> rooms = _activeFloor.Rooms;
            int spawned = 0;

            bool isBossRush = string.Equals(_activeGameMode, "BossRush", StringComparison.OrdinalIgnoreCase);
            int maxRegularEnemies = isBossRush ? 2 : (_floorNumber <= 1 ? 7 : (_floorNumber == 2 ? 8 : 7));
            int mimicsSpawned = 0;
            RoomNode bossRoom = FindBossRoom(rooms);

            for (int i = 0; i < rooms.Count && spawned < maxRegularEnemies; i++)
            {
                RoomNode room = rooms[i];
                if (room.Type == RoomType.Start || room == bossRoom)
                {
                    continue;
                }

                int countInRoom = room.Width >= 7 && room.Height >= 7 ? 2 : 1;
                for (int r = 0; r < countInRoom && spawned < maxRegularEnemies; r++)
                {
                    GridPos c = r == 0 ? room.Center : new GridPos(Math.Min(room.X + room.Width - 2, room.Center.X + 2), room.Center.Y);
                    if (!_activeFloor.IsWalkable(c.X, c.Y)) c = room.Center;

                    IEnemyAI ai;
                    string enemyType;
                    if (_floorNumber <= 1)
                    {
                        // Floor 1 (Crystal Crypt): 6 distinct enemy types
                        int roll = rng.Next(6);
                        if (roll == 0) { ai = new ChaseAI(); enemyType = "slime_blue"; }
                        else if (roll == 1) { ai = new PatrolAI(new[] { c, new GridPos(c.X + 1, c.Y) }); enemyType = "goblin"; }
                        else if (roll == 2) { ai = new ChargeAI(); enemyType = "hobgoblin"; }
                        else if (roll == 3) { ai = new KiteAI(); enemyType = "skeleton"; }
                        else if (roll == 4) { ai = new KiteAI(); enemyType = "mage_frost"; }
                        else { ai = new SlamAI(); enemyType = "golem"; }
                    }
                    else if (_floorNumber == 2)
                    {
                        // Floor 2 (Magma Forge): introduces Scorpion, Red Scorpion, Orc, Magma Golem & Mimic
                        int roll = rng.Next(6);
                        if (roll == 0) { ai = new SlamAI(); enemyType = "golem_magma"; }
                        else if (roll == 1) { ai = new ChargeAI(); enemyType = "orc"; }
                        else if (roll == 2) { ai = new ChaseAI(); enemyType = "scorpion"; }
                        else if (roll == 3) { ai = new KiteAI(); enemyType = "scorpion_red"; }
                        else if (roll == 4 && mimicsSpawned < 1) { ai = new AmbushAI(); enemyType = "mimic"; mimicsSpawned++; }
                        else { ai = new ChargeAI(); enemyType = "hobgoblin"; }
                    }
                    else
                    {
                        // Floor 3 (Royal Sanctum): elite guard roster + Gold Mimic
                        int roll = rng.Next(5);
                        if (roll == 0) { ai = new ChargeAI(); enemyType = "orc"; }
                        else if (roll == 1) { ai = new KiteAI(); enemyType = "scorpion_red"; }
                        else if (roll == 2) { ai = new KiteAI(); enemyType = "mage_frost"; }
                        else if (roll == 3 && mimicsSpawned < 1) { ai = new AmbushAI(); enemyType = "mimic_gold"; mimicsSpawned++; }
                        else { ai = new SlamAI(); enemyType = "golem"; }
                    }
                    (int roleHp, float roleSpeed, int roleXp) = ResolveEnemyRoleStats(enemyType, _floorNumber);
                    var enemy = new Enemy(
                        Guid.NewGuid(),
                        enemyType,
                        enemyType,
                        c.X + 0.5f,
                        c.Y + 0.5f,
                        maxHealth: roleHp,
                        baseSpeed: roleSpeed,
                        experienceReward: roleXp,
                        initialAI: ai,
                        eventBus: _session.EventBus);

                    _allFloorEnemies.Add(enemy);
                    _enemyEffects[enemy.Id] = new StatusEffectManager(enemy);
                    _enemyAttackCooldowns[enemy.Id] = 0.75f + (float)rng.NextDouble() * 0.8f;
                    _enemyMeleeCooldowns[enemy.Id] = 0.35f;
                    spawned++;
                }
            }

            if (bossRoom != null)
            {
                GridPos bc = bossRoom.Center;
                string bossName = _floorNumber <= 1
                    ? "Tù Trưởng Orc"
                    : (_floorNumber == 2 ? "Cự Nhân Dung Nham" : "Hắc Kỵ Sĩ Pha Lê");
                string bossType = _floorNumber <= 1
                    ? "orc_chieftain"
                    : (_floorNumber == 2 ? "golem_magma" : "dark_knight_boss");
                int bossHp = _floorNumber <= 1 ? 155 : (_floorNumber == 2 ? 210 : 265 + ((_floorNumber - 3) * 35));
                float bossSpeed = _floorNumber <= 1 ? 2.7f : (_floorNumber == 2 ? 2.4f : 2.9f);
                _activeBoss = new BossEnemy(
                    Guid.NewGuid(),
                    bossName,
                    bossType,
                    bc.X + 0.5f,
                    bc.Y + 0.5f,
                    maxHealth: bossHp,
                    baseSpeed: bossSpeed,
                    experienceReward: 150,
                    phase1AI: new ChaseAI(),
                    phase2AI: new ChargeAI(),
                    phase3AI: new KiteAI(),
                    eventBus: _session.EventBus);

                _activeBoss.PhaseChanged += (prev, next) =>
                {
                    _bossPhaseFlashTimer = 1.2f;
                    _feelFeedback?.SpawnBossPhaseBurst(_activeBoss.PositionX, _activeBoss.PositionY, next);
                    _session?.FxPlayer.SpawnFx("fx_boss_phase", _activeBoss.PositionX, _activeBoss.PositionY, 0.45f, shakeTrauma: 0.45f, hitStopSeconds: 0.05f);
                    PlaySfx(_sfxHeavyImpact, 0.85f);
                    ShowToast($"BOSS CHUYEN PHA {next}! Tang toc & doi chien thuat!");
                };

                _allFloorEnemies.Add(_activeBoss);
                _enemyEffects[_activeBoss.Id] = new StatusEffectManager(_activeBoss);
                _enemyAttackCooldowns[_activeBoss.Id] = 1.0f;
                _enemyMeleeCooldowns[_activeBoss.Id] = 0.55f;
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
            HandleStartWithHero(_selectedHeroKey);
        }

        private void HandleStartWithHero(string heroKey)
        {
            _selectedHeroKey = string.IsNullOrWhiteSpace(heroKey) ? "knight" : heroKey;
            _heroClips = _spriteBank.Get(_selectedHeroKey) ?? _heroClips;
            _floorNumber = 1;
            _mapWidth = 40;
            _mapHeight = 40;
            _activeMaxBspDepth = 3;
            _activeGameMode = "Story";
            _targetVictoryFloor = 3;
            _dungeonSeed++;
            InitializeNewRunState(_floorNumber, _dungeonSeed, openIntoMainMenu: false);
            string roleTitle = string.Equals(_selectedHeroKey, "mage", StringComparison.OrdinalIgnoreCase)
                ? "PHÁP SƯ NGUYÊN TỐ"
                : (string.Equals(_selectedHeroKey, "dark_knight", StringComparison.OrdinalIgnoreCase) ? "HẮC KỴ SĨ" : "HIỆP SĨ PHA LÊ");
            ShowToast($"Bắt đầu hành trình với {roleTitle}!");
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

            _activeGameMode = string.IsNullOrWhiteSpace(def.Mode) ? "Story" : def.Mode;
            _activeMaxBspDepth = Math.Max(2, Math.Min(4, def.MaxBspDepth));

            if (string.Equals(_activeGameMode, "BossRush", StringComparison.OrdinalIgnoreCase))
            {
                _floorNumber = 3;
                _targetVictoryFloor = 3;
            }
            else if (string.Equals(_activeGameMode, "Endless", StringComparison.OrdinalIgnoreCase))
            {
                _floorNumber = 1;
                _targetVictoryFloor = int.MaxValue;
            }
            else
            {
                _floorNumber = def.FloorNumber;
                _targetVictoryFloor = def.FloorNumber > 3 ? 8 : 3;
            }

            _mapWidth = Math.Max(24, Math.Min(48, def.Width));
            _mapHeight = Math.Max(24, Math.Min(48, def.Height));
            InitializeNewRunState(_floorNumber, _dungeonSeed + levelIndex + 1, openIntoMainMenu: false);
            if (string.Equals(_activeGameMode, "Story", StringComparison.OrdinalIgnoreCase))
            {
                ShowToast($"Đã vào Tầng {_floorNumber}: {def.Name}");
            }
            else
            {
                ShowToast($"Đã vào {def.Name}!");
            }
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

            _activeGameMode = "Story";
            _targetVictoryFloor = save.FloorNumber > 3 ? 8 : 3;
            _mapWidth = 40;
            _mapHeight = 40;
            _activeMaxBspDepth = 3;
            if (_levelCatalog != null && _levelCatalog.Levels != null)
            {
                for (int i = 0; i < _levelCatalog.Levels.Count; i++)
                {
                    LevelDefinition lv = _levelCatalog.Levels[i];
                    if (lv != null && lv.FloorNumber == save.FloorNumber &&
                        string.Equals(lv.Mode, "Story", StringComparison.OrdinalIgnoreCase))
                    {
                        _mapWidth = Math.Max(24, Math.Min(48, lv.Width));
                        _mapHeight = Math.Max(24, Math.Min(48, lv.Height));
                        _activeMaxBspDepth = Math.Max(2, Math.Min(4, lv.MaxBspDepth));
                        break;
                    }
                }
            }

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
                _allFloorEnemies,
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
                PlaySfx(_sfxButtonClick, 0.65f);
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
                PlaySfx(_sfxCoinPickup, 0.72f);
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
                PlaySfx(newItems > 0 ? _sfxItemPickup : _sfxCoinPickup, 0.70f);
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
            _meleeComboStep = (_meleeComboResetTimer > 0.0f) ? ((_meleeComboStep % 3) + 1) : 1;
            _meleeComboResetTimer = 1.15f;
            bool isFinisher = _meleeComboStep == 3;
            _meleeAttackMaxCooldown = isFinisher ? 0.54f : 0.38f;
            _meleeAttackCooldown = _meleeAttackMaxCooldown;

            if (_audioSource != null && _sfxSlash != null)
            {
                _audioSource.PlayOneShot(_sfxSlash, isFinisher ? 0.82f : 0.62f);
            }

            SpawnSlashVfx(isFinisher ? 1.45f : 1.12f);

            IWeapon weapon = _equipment != null && _equipment.ActiveWeapon != null
                ? _equipment.ActiveWeapon
                : new Weapon("Tay Khong", 12, DamageType.Physical, 0.05f, true, ItemRarity.Common);

            float range = isFinisher ? MeleeRangeTiles + 0.45f : MeleeRangeTiles;
            IReadOnlyList<Enemy> enemies = _session.Loop.Enemies;
            bool landedHit = false;
            for (int i = 0; i < enemies.Count; i++)
            {
                Enemy enemy = enemies[i];
                if (enemy.IsDead) continue;

                float dx = enemy.PositionX - _player.PositionX;
                float dy = enemy.PositionY - _player.PositionY;
                float distSq = (dx * dx) + (dy * dy);
                float hitRange = enemy == _activeBoss ? range + 0.45f : range;
                if (distSq <= hitRange * hitRange)
                {
                    _enemyEffects.TryGetValue(enemy.Id, out StatusEffectManager effects);
                    bool wasFrozen = effects != null && effects.HasEffect(StatusEffectType.Freeze);

                    int levelBonus = _player.BonusAttackDamage;
                    int dealt;
                    if (wasFrozen && (weapon.IsBlunt || isFinisher) && _reactionResolver != null)
                    {
                        dealt = _reactionResolver.TryResolveShatter(enemy, effects, weapon.BaseDamage + levelBonus, isBluntImpact: true);
                    }
                    else
                    {
                        dealt = _weaponExecutor.Strike(weapon, enemy, targetArmor: 0, targetEffects: effects);
                        if (levelBonus > 0 && !enemy.IsDead)
                        {
                            dealt += _combatResolver.ExecuteAttack(enemy, new DamageInfo(levelBonus, weapon.DamageType, false), 0, false, null);
                        }
                    }

                    if (dealt > 0)
                    {
                        bool isHeavyOrCrit = dealt > weapon.BaseDamage || isFinisher || wasFrozen || enemy == _activeBoss;
                        _enemyHitFlash[enemy.Id] = 0.16f;
                        _actionSystem?.RegisterComboHit();
                        _player.RestoreMana(5);
                        if (!wasFrozen)
                        {
                            _feelFeedback?.SpawnDamageNumber(dealt, enemy.PositionX, enemy.PositionY, weapon.DamageType, isCritical: dealt > weapon.BaseDamage || isFinisher);
                        }

                        // Physical knockback safely constrained by Swept AABB
                        float dist = Mathf.Max(0.1f, Mathf.Sqrt(distSq));
                        float kb = isFinisher ? 0.65f : 0.32f;
                        var bodyBox = Game.Core.Physics.AABB2D.FromCenter(enemy.PositionX, enemy.PositionY, 0.65f, 0.65f);
                        var resolved = Game.Core.Physics.CollisionDetector.ResolveTileMovement(
                            bodyBox, (dx / dist) * kb, (dy / dist) * kb, _activeFloor);
                        enemy.SetPosition(resolved.FinalX + 0.325f, resolved.FinalY + 0.325f);

                        _session.FxPlayer.SpawnFx(
                            "fx_hit",
                            enemy.PositionX,
                            enemy.PositionY,
                            0.2f,
                            shakeTrauma: isHeavyOrCrit ? 0.36f : 0.18f,
                            hitStopSeconds: isHeavyOrCrit ? 0.045f : 0.0f);
                        SpawnTransientVfx(_fxElementalBurstSprite, enemy.PositionX, enemy.PositionY + 0.15f, duration: 0.22f, scale: isHeavyOrCrit ? 1.3f : 1.0f, flipX: false);
                        if (isHeavyOrCrit) PlaySfx(_sfxHeavyImpact, 0.72f);
                        landedHit = true;
                    }
                }
            }

            if (landedHit && _audioSource != null && _sfxHit != null)
            {
                _audioSource.PlayOneShot(_sfxHit, 0.8f);
            }
        }

        private void SpawnSlashVfx(float scale = 1.15f)
        {
            if (_fxSlashSprite == null || _worldRoot == null || _player == null)
            {
                return;
            }

            Vector2 aim = GetAimDirection();
            bool flipX = aim.x < -0.15f;
            SpawnTransientVfx(_fxSlashSprite, _player.PositionX + (aim.x * 0.75f), _player.PositionY + (aim.y * 0.75f), duration: 0.15f, scale: scale, flipX: flipX);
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
            if (_exitStepGraceTimer > 0.0f)
            {
                _exitStepGraceTimer = Math.Max(0.0f, _exitStepGraceTimer - Time.deltaTime);
            }

            if (_bossDeathPending)
            {
                _bossDeathSequenceTimer -= Time.deltaTime;
                if (UnityEngine.Random.value < 0.35f)
                {
                    SpawnTransientVfx(
                        _fxElementalBurstSprite,
                        _bossDeathX + UnityEngine.Random.Range(-0.9f, 0.9f),
                        _bossDeathY + UnityEngine.Random.Range(-0.7f, 0.9f),
                        duration: 0.30f,
                        scale: UnityEngine.Random.Range(0.9f, 1.5f),
                        flipX: false);
                }

                if (_bossDeathSequenceTimer <= 0.0f)
                {
                    _bossDeathPending = false;
                    _crystalShardsCollected = Math.Max(3, _crystalShardsCollected + 1);
                    _session.Loop.TryTriggerVictory(finalBossDefeated: true, crystalShardsCollected: _crystalShardsCollected);
                }

                return;
            }

            if (_activeBoss != null && _activeBoss.IsDead)
            {
                string defeatedName = _activeBoss.Name;
                float bx = _activeBoss.PositionX;
                float by = _activeBoss.PositionY;
                _activeBoss = null;

                bool isFinalVictoryBoss = !string.Equals(_activeGameMode, "Endless", StringComparison.OrdinalIgnoreCase) &&
                    _floorNumber >= _targetVictoryFloor;
                if (isFinalVictoryBoss)
                {
                    _bossDeathX = bx;
                    _bossDeathY = by;
                    _bossDeathPending = true;
                    _bossDeathSequenceTimer = 0.85f;
                    PlaySfx(_sfxReactionCombustion, 0.95f);
                    ShowCenterBanner("ĐÃ HẠ GỤC CHÚA TỂ PHA LÊ!", "Trái Tim Pha Lê đang được khôi phục...", 2.0f);
                    return;
                }

                // Non-final Bosses: award Boss bounty & continue to stairs!
                _wallet?.AddGold(50);
                _session.Loop.AddGold(50);
                SpawnTransientVfx(_fxElementalBurstSprite, bx, by + 0.25f, 0.45f, 1.8f, false);
                PlaySfx(_sfxReactionCombustion, 0.90f);
                ShowCenterBanner($"ĐÃ HẠ GỤC {defeatedName.ToUpperInvariant()}!", "+50 Vàng chiến lợi phẩm · Tiến tới cầu thang xuống tầng sau!", 2.6f);
            }

            int aliveEnemies = CountAliveEnemies();
            if (!_exitUnlocked && aliveEnemies == 0 && !_bossDeathPending)
            {
                _exitUnlocked = true;
                _exitStepGraceTimer = 0.85f;
                if (_exitSealObject != null) _exitSealObject.SetActive(false);
                if (_exitHaloObject != null) _exitHaloObject.SetActive(true);
                PlaySfx(_sfxDoorOpen, 0.85f);
                ShowCenterBanner("CỔNG TẦNG SAU ĐÃ MỞ!", "Toàn bộ quái vật đã bị tiêu diệt! Hãy tiến tới cầu thang pha lê.", 2.6f);
            }

            GridPos exit = _activeFloor.ExitPosition;
            int px = (int)Math.Floor(_player.PositionX);
            int py = (int)Math.Floor(_player.PositionY);
            if (px == exit.X && py == exit.Y && !_isBoonChoiceOpen && _exitStepGraceTimer <= 0.0f)
            {
                if (!_exitUnlocked)
                {
                    if (_exitLockToastCooldown <= 0.0f)
                    {
                        PlaySfx(_sfxButtonClick, 0.65f);
                        ShowToast($"Cổng đang phong ấn! Còn {aliveEnemies} quái vật cần tiêu diệt.");
                        _exitLockToastCooldown = 1.6f;
                    }

                    return;
                }

                _crystalShardsCollected++;
                _session.Loop.RecordFloorCleared();
                PlaySfx(_sfxDoorOpen, 0.75f);
                _pendingNextFloor = _floorNumber + 1;
                _pendingNextSeed = _dungeonSeed + 1;
                _isBoonChoiceOpen = true;
            }
        }

        private int CountAliveEnemies()
        {
            if (_roomLockdown != null && _session != null && _session.Loop != null)
            {
                return _roomLockdown.CountAllAliveEnemies(_session.Loop.Enemies);
            }

            int alive = 0;
            for (int i = 0; i < _allFloorEnemies.Count; i++)
            {
                if (!_allFloorEnemies[i].IsDead) alive++;
            }

            return alive;
        }

        private void RenderWorldAndActors()
        {
            _worldRoot = new GameObject("DungeonWorldRoot");
            var rng = new System.Random(_dungeonSeed);

            _hazardTileRenderers.Clear();
            _treasureChests.Clear();
            _occupiedCells.Clear();

            // Initialize Soul Knight Room Lockdown (Fog-of-War + sleeping enemies + doorways)
            _roomLockdown?.Dispose();
            _roomLockdown = new DungeonRoomLockdown(_activeFloor, _worldRoot.transform, _allFloorEnemies, _activeBoss);
            _roomLockdown.ReserveDoorwaysAndBuffers(_occupiedCells);
            _occupiedCells.Add(_activeFloor.StartPosition);
            _occupiedCells.Add(_activeFloor.ExitPosition);

            EnsureProceduralMapSprites();
            for (int x = 0; x < _activeFloor.Width; x++)
            {
                for (int y = 0; y < _activeFloor.Height; y++)
                {
                    TileType tileType = _activeFloor.GetTile(x, y).Type;
                    bool isWall = tileType == TileType.Wall;
                    if (isWall && !HasAdjacentWalkable(x, y))
                    {
                        // Outer void wall: skip sprite clutter so dark backdrop frames the dungeon cleanly
                        continue;
                    }

                    int mask = ComputeWallWangMask(x, y);
                    Sprite tileSprite = _wallWang[mask] ?? _wallWang[0];
                    if (tileSprite == null) continue;

                    var go = new GameObject($"Tile_{x}_{y}");
                    go.transform.SetParent(_worldRoot.transform, false);
                    go.transform.position = new Vector3(x + 0.5f, y + 0.5f, 0.0f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    if (tileType == TileType.Water)
                    {
                        int wMask = ComputeWaterWangMask(x, y);
                        sr.sprite = _waterWang[wMask] ?? _waterWang[15] ?? tileSprite;
                        sr.sortingOrder = 1;
                        _hazardTileRenderers[new GridPos(x, y)] = sr;
                        _occupiedCells.Add(new GridPos(x, y));
                    }
                    else if (tileType == TileType.Lava)
                    {
                        sr.sprite = _wallWang[0];
                        sr.color = new Color(1.0f, 0.36f, 0.12f, 1.0f);
                        sr.sortingOrder = 1;
                        _hazardTileRenderers[new GridPos(x, y)] = sr;
                        _occupiedCells.Add(new GridPos(x, y));
                        SpawnPixelLightHalo(x + 0.5f, y + 0.5f, new Color(1.0f, 0.38f, 0.10f, 0.24f), 1.45f, 2);
                    }
                    else
                    {
                        sr.sprite = tileSprite;
                        sr.sortingOrder = mask == 0 ? 0 : 1;
                        if (mask == 0)
                        {
                            // Clean contrast: rooms brighter with subtle checker, 2-tile corridors slightly cooler
                            bool inRoom = IsInsideAnyRoom(x, y);
                            float checker = ((x + y) & 1) == 0 ? 1.0f : 0.96f;
                            sr.color = inRoom
                                ? new Color(checker, checker, checker, 1.0f)
                                : new Color(0.84f * checker, 0.87f * checker, 0.93f * checker, 1.0f);

                            // Crisp 2.5D Wall Drop-Shadow along north wall edge
                            if (IsWallAt(x, y + 1) && _wallShadowSprite != null)
                            {
                                SpawnSpriteAt($"WallAO_{x}_{y}", _wallShadowSprite, x + 0.5f, y + 0.84f, 2);
                            }
                        }
                        else if (IsWallAt(x, y - 1))
                        {
                            // Roof/side walls slightly darker than south-facing front walls for instant 2.5D depth
                            sr.color = new Color(0.80f, 0.82f, 0.88f, 1.0f);
                        }
                    }
                }
            }

            if (_activeBiomeIndex == 0 && _mossWang[1] != null && _mossWang[2] != null && _mossWang[4] != null && _mossWang[8] != null)
            {
                IReadOnlyList<RoomNode> rooms = _activeFloor.Rooms;
                for (int i = 0; i < rooms.Count; i++)
                {
                    RoomNode room = rooms[i];
                    if (room.Width < 6 || room.Height < 6) continue;
                    int mx = room.X + 1;
                    int my = room.Y + 1;
                    if (IsFreeForProp(new GridPos(mx, my)) &&
                        IsFreeForProp(new GridPos(mx + 1, my)) &&
                        IsFreeForProp(new GridPos(mx, my + 1)) &&
                        IsFreeForProp(new GridPos(mx + 1, my + 1)))
                    {
                        // Seamless 2x2 rounded Wang moss patch (NW=8, NE=4, SW=2, SE=1)
                        SpawnSpriteAt("MossPatch_TL", _mossWang[1], mx + 0.5f, my + 1.5f, 2);
                        SpawnSpriteAt("MossPatch_TR", _mossWang[2], mx + 1.5f, my + 1.5f, 2);
                        SpawnSpriteAt("MossPatch_BL", _mossWang[4], mx + 0.5f, my + 0.5f, 2);
                        SpawnSpriteAt("MossPatch_BR", _mossWang[8], mx + 1.5f, my + 0.5f, 2);
                    }
                }
            }

            GridPos start = _activeFloor.StartPosition;
            SpawnObjectAt("prop_floor_rune", start.X + 0.5f, start.Y + 0.5f, 3);

            _merchantRenderer = null;
            _merchantPos = null;
            if (_merchantDown != null)
            {
                int mTileX = _activeFloor.IsWalkable(start.X + 2, start.Y) ? start.X + 2 : start.X - 2;
                _merchantPos = new GridPos(mTileX, start.Y);
                _occupiedCells.Add(_merchantPos.Value);
                var merchantGo = new GameObject("NPC_Merchant");
                merchantGo.transform.SetParent(_worldRoot.transform, false);
                merchantGo.transform.position = new Vector3(mTileX + 0.5f, start.Y + 0.5f, 0.0f);
                _merchantRenderer = merchantGo.AddComponent<SpriteRenderer>();
                _merchantRenderer.sprite = _merchantDown;
                _merchantRenderer.sortingOrder = 9;
                AttachGroundShadow(merchantGo.transform, scaleX: 0.9f, scaleY: 0.85f);
            }

            // Spawn 1 interactive Healing Crystal Altar in a non-start room
            _altarPos = null;
            if (_objects.TryGetValue("prop_altar_crystal", out Sprite altarSpr) && altarSpr != null)
            {
                for (int i = 0; i < _activeFloor.Rooms.Count; i++)
                {
                    RoomNode rm = _activeFloor.Rooms[i];
                    if (rm.Type == RoomType.Start || rm.Width < 5) continue;
                    GridPos ap = new GridPos(rm.X + 1, rm.Y + rm.Height - 2);
                    if (!IsFreeForProp(ap)) continue;
                    var altarGo = new GameObject("InteractiveAltar");
                    altarGo.transform.SetParent(_worldRoot.transform, false);
                    altarGo.transform.position = new Vector3(ap.X + 0.5f, ap.Y + 0.5f, 0.0f);
                    var asr = altarGo.AddComponent<SpriteRenderer>();
                    asr.sprite = altarSpr;
                    asr.sortingOrder = 6;
                    AttachGroundShadow(altarGo.transform, scaleX: 1.1f, scaleY: 0.9f);
                    SpawnPixelLightHalo(ap.X + 0.5f, ap.Y + 0.5f, new Color(0.35f, 0.92f, 1.0f, 0.30f), 1.9f, 3);
                    _altarPos = ap;
                    _occupiedCells.Add(ap);
                    break;
                }
            }

            // Spawn interactive treasure chests (2 on Floors 1-2, 3 on Floor 3 for Boss prep)
            int maxChests = _floorNumber >= 3 ? 3 : 2;
            if (_objects.TryGetValue("prop_chest_gold", out Sprite chestSpr) && chestSpr != null)
            {
                int placedChests = 0;
                for (int i = 0; i < _activeFloor.Rooms.Count && placedChests < maxChests; i++)
                {
                    RoomNode rm = _activeFloor.Rooms[i];
                    if (rm.Type == RoomType.Start || rm.Width < 5) continue;
                    GridPos cp = new GridPos(rm.X + rm.Width - 2, rm.Y + 1);
                    if (!IsFreeForProp(cp)) continue;
                    var chestGo = new GameObject($"TreasureChest_{placedChests}");
                    chestGo.transform.SetParent(_worldRoot.transform, false);
                    chestGo.transform.position = new Vector3(cp.X + 0.5f, cp.Y + 0.5f, 0.0f);
                    var csr = chestGo.AddComponent<SpriteRenderer>();
                    csr.sprite = chestSpr;
                    csr.sortingOrder = 6;
                    AttachGroundShadow(chestGo.transform, scaleX: 0.95f, scaleY: 0.8f);
                    _treasureChests.Add((cp, chestGo));
                    _occupiedCells.Add(cp);
                    placedChests++;
                }
            }

            GridPos exit = _activeFloor.ExitPosition;
            SpawnObjectAt("stairs_down_crystal", exit.X + 0.5f, exit.Y + 0.5f, 4);
            _exitHaloObject = SpawnPixelLightHalo(exit.X + 0.5f, exit.Y + 0.5f, new Color(0.35f, 0.95f, 1.0f, 0.42f), 2.1f, 3);
            if (_exitHaloObject != null) _exitHaloObject.SetActive(_exitUnlocked);

            if (_objects.TryGetValue("gate_arch_closed", out Sprite sealSpr) && sealSpr != null)
            {
                _exitSealObject = new GameObject("ExitSealGate");
                _exitSealObject.transform.SetParent(_worldRoot.transform, false);
                _exitSealObject.transform.position = new Vector3(exit.X + 0.5f, exit.Y + 0.65f, 0.0f);
                var ssr = _exitSealObject.AddComponent<SpriteRenderer>();
                ssr.sprite = sealSpr;
                ssr.color = new Color(1.0f, 0.55f, 0.55f, 0.95f);
                ssr.sortingOrder = 7;
                _exitSealObject.SetActive(!_exitUnlocked);
            }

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
            AttachGroundShadow(playerGo.transform, scaleX: 0.92f, scaleY: 0.85f);

            _enemyViews.Clear();
            for (int i = 0; i < _allFloorEnemies.Count; i++)
            {
                Enemy enemy = _allFloorEnemies[i];
                var enemyGo = new GameObject($"Enemy_{enemy.EnemyType}_{i}");
                enemyGo.transform.SetParent(_worldRoot.transform, false);
                bool isBoss = enemy == _activeBoss;
                if (isBoss)
                {
                    float bossScale = _floorNumber <= 1 ? 2.0f : (_floorNumber == 2 ? 2.2f : 2.1f);
                    enemyGo.transform.localScale = new Vector3(bossScale, bossScale, 1.0f);
                }

                var sr = enemyGo.AddComponent<SpriteRenderer>();
                ActorDirectionalClips clips = ResolveEnemyClips(enemy.EnemyType);
                Sprite[] initFrames = clips != null ? clips.GetFrames("down", "idle") : Array.Empty<Sprite>();
                sr.sprite = initFrames.Length > 0 ? initFrames[0] : _knightDown;
                sr.sortingOrder = isBoss ? 11 : 9;
                AttachGroundShadow(enemyGo.transform, scaleX: isBoss ? 1.75f : 0.85f, scaleY: isBoss ? 1.40f : 0.80f);
                if (isBoss && _pixelLightHaloSprite != null)
                {
                    var aura = new GameObject("BossFloorAura");
                    aura.transform.SetParent(enemyGo.transform, false);
                    aura.transform.localPosition = new Vector3(0.0f, -0.22f, 0.0f);
                    aura.transform.localScale = new Vector3(1.55f, 1.20f, 1.0f);
                    var asr = aura.AddComponent<SpriteRenderer>();
                    asr.sprite = _pixelLightHaloSprite;
                    asr.color = _floorNumber <= 1
                        ? new Color(1.0f, 0.35f, 0.16f, 0.36f)
                        : (_floorNumber == 2 ? new Color(1.0f, 0.45f, 0.10f, 0.40f) : new Color(0.85f, 0.20f, 0.72f, 0.38f));
                    asr.sortingOrder = 3;
                }

                _enemyViews.Add(new EnemyVisualState(enemy, sr, clips));
            }
        }

        private static RoomNode FindBossRoom(IReadOnlyList<RoomNode> rooms)
        {
            if (rooms == null || rooms.Count == 0)
            {
                return null;
            }

            for (int i = 0; i < rooms.Count; i++)
            {
                if (rooms[i].Type == RoomType.Boss)
                {
                    return rooms[i];
                }
            }

            return rooms.Count > 1 ? rooms[rooms.Count - 1] : null;
        }

        private void RenderRoomLandmarksAndProps(System.Random rng)
        {
            IReadOnlyList<RoomNode> rooms = _activeFloor.Rooms;
            RoomNode bossRoom = FindBossRoom(rooms);
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomNode room = rooms[i];
                int northWallY = room.Y + room.Height;
                int midX = room.X + (room.Width / 2);
                int midY = room.Y + (room.Height / 2);
                bool isBossRoom = room == bossRoom;

                if (northWallY < _activeFloor.Height && !_activeFloor.IsWalkable(midX, northWallY))
                {
                    if (isBossRoom)
                    {
                        SpawnObjectAt("gate_boss_portal", midX + 0.5f, northWallY + 0.45f, 6);
                        if (room.Width >= 6)
                        {
                            SpawnObjectAt("prop_wall_banner", room.X + 1.5f, northWallY + 0.35f, 6);
                            SpawnObjectAt("prop_wall_banner", room.X + room.Width - 1.5f, northWallY + 0.35f, 6);
                        }
                    }
                    else
                    {
                        string centerProp = _activeBiomeIndex == 2
                            ? (i % 2 == 0 ? "prop_wall_banner" : "gate_arch_closed")
                            : (i % 3 == 0 ? "gate_arch_closed" : "prop_wall_banner");
                        SpawnObjectAt(centerProp, midX + 0.5f, northWallY + 0.40f, 6);

                        if (room.Width >= 6)
                        {
                            SpawnObjectAt("prop_wall_torch", room.X + 1.5f, northWallY + 0.35f, 6);
                            SpawnObjectAt("prop_wall_torch", room.X + room.Width - 1.5f, northWallY + 0.35f, 6);
                        }
                    }
                }

                // Distinctive Boss Arena ritual circle & flanking braziers (non-obstructive)
                if (isBossRoom)
                {
                    if (_activeFloor.IsWalkable(midX, midY))
                    {
                        SpawnObjectAt("prop_floor_rune", midX + 0.5f, midY + 0.5f, 2);
                    }

                    GridPos[] bossCorners =
                    {
                        new GridPos(room.X, room.Y + room.Height - 1),
                        new GridPos(room.X + room.Width - 1, room.Y + room.Height - 1),
                        new GridPos(room.X, room.Y),
                        new GridPos(room.X + room.Width - 1, room.Y)
                    };
                    for (int c = 0; c < bossCorners.Length; c++)
                    {
                        if (IsFreeForProp(bossCorners[c]))
                        {
                            SpawnObjectAt(c < 2 ? "prop_brazier_lit" : "prop_crystal_amethyst", bossCorners[c].X + 0.5f, bossCorners[c].Y + 0.5f, 5);
                            _occupiedCells.Add(bossCorners[c]);
                        }
                    }

                    continue;
                }

                // Biome-curated corner props (zero overlap enforced via _occupiedCells)
                GridPos c1 = new GridPos(room.X, room.Y + room.Height - 1);
                GridPos c2 = new GridPos(room.X + room.Width - 1, room.Y);
                if (IsFreeForProp(c1))
                {
                    string key = PickBiomeCornerProp(_activeBiomeIndex, (i + rng.Next(3)) % 3, primary: true);
                    SpawnObjectAt(key, c1.X + 0.5f, c1.Y + 0.5f, 5);
                    _occupiedCells.Add(c1);
                }

                if (IsFreeForProp(c2) && (i % 2 == 0 || rng.Next(2) == 0))
                {
                    string key = PickBiomeCornerProp(_activeBiomeIndex, (i + 1 + rng.Next(3)) % 3, primary: false);
                    SpawnObjectAt(key, c2.X + 0.5f, c2.Y + 0.5f, 5);
                    _occupiedCells.Add(c2);
                }
            }
        }

        private static string PickBiomeCornerProp(int biomeIndex, int variant, bool primary)
        {
            if (biomeIndex == 1) // Magma Forge
            {
                return variant == 0 ? "prop_brazier_lit" : (variant == 1 ? "prop_floor_rune" : "prop_pillar_mossy");
            }

            if (biomeIndex == 2) // Royal Sanctum
            {
                return variant == 0 ? "prop_crystal_amethyst" : (variant == 1 ? "prop_brazier_lit" : "prop_floor_rune");
            }

            // Crystal Crypt
            return primary
                ? (variant == 0 ? "prop_crystal_cyan" : (variant == 1 ? "prop_crystal_amethyst" : "prop_pillar_mossy"))
                : (variant == 0 ? "prop_pillar_mossy" : (variant == 1 ? "prop_crystal_cyan" : "prop_floor_rune"));
        }

        private bool IsFreeForProp(GridPos pos)
        {
            return _activeFloor.IsInBounds(pos.X, pos.Y) &&
                   _activeFloor.IsWalkable(pos.X, pos.Y) &&
                   pos != _activeFloor.StartPosition &&
                   pos != _activeFloor.ExitPosition &&
                   !_occupiedCells.Contains(pos);
        }

        private int ComputeWallWangMask(int x, int y)
        {
            if (!IsWallAt(x, y)) return 0;

            bool n = IsWallAt(x, y + 1);
            bool s = IsWallAt(x, y - 1);
            bool w = IsWallAt(x - 1, y);
            bool e = IsWallAt(x + 1, y);

            // Clean symmetric Wang corner mask so wall edges align smoothly with rooms & 2-tile corridors
            int nw = (n && w) ? 1 : 0;
            int ne = (n && e) ? 1 : 0;
            int sw = (s && w) ? 1 : 0;
            int se = (s && e) ? 1 : 0;

            int mask = (nw << 3) | (ne << 2) | (sw << 1) | se;
            return mask == 0 ? 15 : mask;
        }

        private bool HasAdjacentWalkable(int x, int y)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = x + dx;
                    int ny = y + dy;
                    if (_activeFloor.IsInBounds(nx, ny) && _activeFloor.IsWalkable(nx, ny))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private void WidenCorridorsToTwoTiles()
        {
            if (_activeFloor == null) return;
            var toCarve = new List<GridPos>();
            for (int x = 1; x < _activeFloor.Width - 2; x++)
            {
                for (int y = 1; y < _activeFloor.Height - 2; y++)
                {
                    if (!_activeFloor.IsWalkable(x, y) || IsInsideAnyRoom(x, y))
                    {
                        continue;
                    }

                    bool horiz = _activeFloor.IsWalkable(x - 1, y) || _activeFloor.IsWalkable(x + 1, y);
                    bool vert = _activeFloor.IsWalkable(x, y - 1) || _activeFloor.IsWalkable(x, y + 1);
                    if (horiz && !_activeFloor.IsWalkable(x, y + 1))
                    {
                        toCarve.Add(new GridPos(x, y + 1));
                    }

                    if (vert && !_activeFloor.IsWalkable(x + 1, y))
                    {
                        toCarve.Add(new GridPos(x + 1, y));
                    }
                }
            }

            for (int i = 0; i < toCarve.Count; i++)
            {
                GridPos p = toCarve[i];
                if (_activeFloor.IsInBounds(p.X, p.Y) && _activeFloor.GetTile(p.X, p.Y).Type == TileType.Wall)
                {
                    _activeFloor.SetTile(p.X, p.Y, TileKind.Floor);
                }
            }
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
                if (string.Equals(key, "prop_wall_torch", StringComparison.Ordinal))
                {
                    SpawnPixelLightHalo(worldX, worldY - 0.15f, new Color(1.0f, 0.72f, 0.28f, 0.26f), 1.8f, 3);
                }
                else if (string.Equals(key, "prop_brazier_lit", StringComparison.Ordinal))
                {
                    SpawnPixelLightHalo(worldX, worldY, new Color(1.0f, 0.48f, 0.14f, 0.30f), 2.1f, 3);
                }
                else if (string.Equals(key, "prop_crystal_cyan", StringComparison.Ordinal))
                {
                    SpawnPixelLightHalo(worldX, worldY, new Color(0.32f, 0.92f, 1.0f, 0.25f), 1.7f, 3);
                }
                else if (string.Equals(key, "prop_crystal_amethyst", StringComparison.Ordinal))
                {
                    SpawnPixelLightHalo(worldX, worldY, new Color(0.76f, 0.38f, 1.0f, 0.25f), 1.7f, 3);
                }
            }
        }

        private bool IsInsideAnyRoom(int x, int y)
        {
            IReadOnlyList<RoomNode> rooms = _activeFloor.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomNode r = rooms[i];
                if (x >= r.X && x < r.X + r.Width && y >= r.Y && y < r.Y + r.Height)
                {
                    return true;
                }
            }

            return false;
        }

        private int ComputeWaterWangMask(int x, int y)
        {
            bool IsWater(int gx, int gy) =>
                _activeFloor.IsInBounds(gx, gy) && _activeFloor.GetTile(gx, gy).Type == TileType.Water;

            bool n = IsWater(x, y + 1);
            bool s = IsWater(x, y - 1);
            bool w = IsWater(x - 1, y);
            bool e = IsWater(x + 1, y);

            int nw = (n && w && IsWater(x - 1, y + 1)) ? 1 : 0;
            int ne = (n && e && IsWater(x + 1, y + 1)) ? 1 : 0;
            int sw = (s && w && IsWater(x - 1, y - 1)) ? 1 : 0;
            int se = (s && e && IsWater(x + 1, y - 1)) ? 1 : 0;
            int mask = (nw << 3) | (ne << 2) | (sw << 1) | se;
            return mask == 0 ? 15 : mask;
        }

        private GameObject SpawnPixelLightHalo(float worldX, float worldY, Color color, float scale, int sortingOrder)
        {
            if (_pixelLightHaloSprite == null || _worldRoot == null) return null;
            var go = new GameObject("PixelLightHalo");
            go.transform.SetParent(_worldRoot.transform, false);
            go.transform.position = new Vector3(worldX, worldY, 0.0f);
            go.transform.localScale = new Vector3(scale, scale, 1.0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _pixelLightHaloSprite;
            sr.color = color;
            sr.sortingOrder = sortingOrder;
            return go;
        }

        private void EnsureProceduralMapSprites()
        {
            if (_wallShadowSprite == null)
            {
                var tex = new Texture2D(16, 6, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                for (int y = 0; y < 6; y++)
                {
                    // Top rows (y=5..0) fade smoothly in stepped pixel bands
                    float a = y >= 4 ? 0.34f : (y >= 2 ? 0.18f : 0.07f);
                    Color c = new Color(0.02f, 0.03f, 0.07f, a);
                    for (int x = 0; x < 16; x++) tex.SetPixel(x, y, c);
                }

                tex.Apply();
                _wallShadowSprite = Sprite.Create(tex, new Rect(0, 0, 16, 6), new Vector2(0.5f, 0.5f), 16.0f);
            }

            if (_pixelLightHaloSprite == null)
            {
                const int sz = 32;
                var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                float center = (sz - 1) * 0.5f;
                for (int y = 0; y < sz; y++)
                {
                    for (int x = 0; x < sz; x++)
                    {
                        float d = Mathf.Sqrt(((x - center) * (x - center)) + ((y - center) * (y - center))) / (sz * 0.5f);
                        float a = d < 0.35f ? 0.85f : (d < 0.65f ? 0.45f : (d < 0.92f ? 0.18f : 0.0f));
                        tex.SetPixel(x, y, new Color(1.0f, 1.0f, 1.0f, a));
                    }
                }

                tex.Apply();
                _pixelLightHaloSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 32.0f);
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
                _afterimageSpawnTimer -= dt;
                if (_afterimageSpawnTimer <= 0.0f && _playerRenderer != null && _playerRenderer.sprite != null)
                {
                    SpawnDashAfterimage(_playerRenderer.sprite, _playerRenderer.transform.position, _playerRenderer.flipX);
                    _afterimageSpawnTimer = 0.055f;
                }
            }

            if (_castAnimTimer > 0.0f) _castAnimTimer = Math.Max(0.0f, _castAnimTimer - dt);
            if (_interactAnimTimer > 0.0f) _interactAnimTimer = Math.Max(0.0f, _interactAnimTimer - dt);

            ActorRenderSnapshot snap = _session.PlayerView.LastSnapshot;
            if (_playerRenderer != null && snap != null)
            {
                _playerRenderer.transform.position = new Vector3(snap.PositionX, snap.PositionY, 0.0f);
                _playerRenderer.sprite = ResolveKnightAnimatedSprite(snap);
                _playerRenderer.flipX = string.Equals(snap.Facing, "left", StringComparison.OrdinalIgnoreCase);
                _playerRenderer.color = snap.IsInvulnerableFlash
                    ? new Color(1.0f, 0.65f, 0.65f, 0.85f)
                    : (_isGuarding ? new Color(0.82f, 0.94f, 1.0f, 1.0f) : Color.white);
            }

            if (_activeBoss != null && !_activeBoss.IsDead && _activeBoss.CurrentPhase != _lastBossPhase)
            {
                _lastBossPhase = _activeBoss.CurrentPhase;
                _feelFeedback?.SpawnBossPhaseBurst(_activeBoss.PositionX, _activeBoss.PositionY, _lastBossPhase);
                SpawnTransientVfx(_fxElementalBurstSprite, _activeBoss.PositionX, _activeBoss.PositionY + 0.25f, 0.42f, 1.6f, false);
                PlaySfx(_sfxHeavyImpact, 0.92f);
                _session.FxPlayer.SpawnFx("boss_phase", _activeBoss.PositionX, _activeBoss.PositionY, 0.35f, shakeTrauma: 0.60f, hitStopSeconds: 0.04f);
                ShowCenterBanner(
                    $"{_activeBoss.Name.ToUpperInvariant()} — PHA {_lastBossPhase}!",
                    _lastBossPhase >= 3 ? "Cơn bão đạn cuồng nộ! Hãy lướt né thông minh!" : "Boss đang bùng nổ sức mạnh mới!",
                    2.2f);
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

                if (ev.AttackFlashTimer > 0.0f)
                {
                    ev.AttackFlashTimer = Math.Max(0.0f, ev.AttackFlashTimer - dt);
                }

                // Mimic & Gold Mimic presentation: disguise as gold chest until player approaches or attacks
                if (string.Equals(enemy.EnemyType, "mimic", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(enemy.EnemyType, "mimic_gold", StringComparison.OrdinalIgnoreCase))
                {
                    bool shouldReveal = ev.MimicRevealed || enemy.CurrentHealth < enemy.MaxHealth || distToPlayerSq <= 14.0f;
                    if (!shouldReveal && _objects.TryGetValue("prop_chest_gold", out Sprite chestSprite) && chestSprite != null)
                    {
                        ev.Renderer.sprite = chestSprite;
                        ev.Renderer.flipX = false;
                        continue;
                    }

                    if (!ev.MimicRevealed)
                    {
                        ev.MimicRevealed = true;
                        ev.AttackFlashTimer = 0.45f;
                        PlaySfx(_sfxChestOpen, 0.80f);
                        _feelFeedback?.SpawnTelegraphPulse(enemy.PositionX, enemy.PositionY, new Color(1.0f, 0.30f, 0.25f, 0.95f), sizePx: 54.0f, duration: 0.42f);
                        ShowToast("CANH BAO: Ruong gia MIMIC phuc kich!");
                    }
                }

                string action = isHurt
                    ? "hurt"
                    : (ev.AttackFlashTimer > 0.0f || distToPlayerSq <= 2.1f ? "attack" : (isMoving ? "walk" : "idle"));

                if ((action == "attack" || (isMoving && string.Equals(enemy.EnemyType, "orc", StringComparison.OrdinalIgnoreCase) && distToPlayerSq <= 24.0f)) &&
                    _telegraphCooldown <= 0.0f &&
                    (string.Equals(enemy.EnemyType, "golem_magma", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(enemy.EnemyType, "orc", StringComparison.OrdinalIgnoreCase) ||
                     enemy == _activeBoss))
                {
                    Color warnCol = enemy == _activeBoss
                        ? new Color(1.0f, 0.25f, 0.45f, 0.9f)
                        : new Color(1.0f, 0.58f, 0.18f, 0.85f);
                    _feelFeedback?.SpawnTelegraphPulse(enemy.PositionX, enemy.PositionY, warnCol, sizePx: enemy == _activeBoss ? 72.0f : 50.0f);
                    _telegraphCooldown = 0.65f;
                }

                Sprite[] frames = ev.Clips != null ? ev.Clips.GetFrames(ev.Facing, action) : Array.Empty<Sprite>();
                if (frames.Length > 0)
                {
                    ev.Renderer.sprite = frames[animFrame % frames.Length];
                }
            }

            if (_telegraphCooldown > 0.0f)
            {
                _telegraphCooldown = Math.Max(0.0f, _telegraphCooldown - dt);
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
                _session.EventBus.Unsubscribe<EnemyKilledEvent>(HandleEnemyKilledForProgression);
            }

            _lootDirector?.Dispose();
            _lootDirector = null;
            _highScoreListener?.Dispose();
            _highScoreListener = null;
            _floorReactionListener?.Dispose();
            _floorReactionListener = null;
            _feelFeedback?.Dispose();
            _feelFeedback = null;
            _actionSystem?.Dispose();
            _actionSystem = null;
            _roomLockdown?.Dispose();
            _roomLockdown = null;
            _occupiedCells.Clear();
            _allFloorEnemies.Clear();
            _enemyMeleeCooldowns.Clear();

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
            _spriteBank.LoadHero("mage");
            _spriteBank.LoadHero("dark_knight");

            _bgmCrypt = Resources.Load<AudioClip>("Audio/bgm_crypt");
            _bgmForge = Resources.Load<AudioClip>("Audio/bgm_forge");
            _bgmBoss = Resources.Load<AudioClip>("Audio/bgm_boss");
            _sfxSlash = Resources.Load<AudioClip>("Audio/sfx_slash");
            _sfxHit = Resources.Load<AudioClip>("Audio/sfx_hit");
            _sfxHeavyImpact = Resources.Load<AudioClip>("Audio/sfx_heavy_impact");
            _sfxDash = Resources.Load<AudioClip>("Audio/sfx_dash_whoosh");
            _sfxEnemyDeath = Resources.Load<AudioClip>("Audio/sfx_enemy_death");
            _sfxPlayerHurt = Resources.Load<AudioClip>("Audio/sfx_player_hurt");
            _sfxCoinPickup = Resources.Load<AudioClip>("Audio/sfx_coin_pickup");
            _sfxItemPickup = Resources.Load<AudioClip>("Audio/sfx_pickup");
            _sfxButtonClick = Resources.Load<AudioClip>("Audio/sfx_button_click");
            _sfxDoorOpen = Resources.Load<AudioClip>("Audio/sfx_door_open");
            _sfxReactionExtinguish = Resources.Load<AudioClip>("Audio/sfx_hiss");
            _sfxReactionElectrocute = Resources.Load<AudioClip>("Audio/sfx_lightning_zap");
            _sfxReactionCombustion = Resources.Load<AudioClip>("Audio/sfx_explosion_boom");
            _sfxReactionShatter = Resources.Load<AudioClip>("Audio/sfx_ice_break");
            _sfxReactionSolidify = Resources.Load<AudioClip>("Audio/sfx_steam");
            _sfxFireballCast = Resources.Load<AudioClip>("Audio/sfx_fireball_cast");
            _sfxFrostCast = Resources.Load<AudioClip>("Audio/sfx_frost_cast");
            _sfxBowShot = Resources.Load<AudioClip>("Audio/sfx_bow_shot");
            _sfxChestOpen = Resources.Load<AudioClip>("Audio/sfx_chest_open");
            _sfxLightningCast = Resources.Load<AudioClip>("Audio/sfx_lightning");

            string[] enemyKeys =
            {
                "slime_blue", "goblin", "hobgoblin", "skeleton", "mage_frost",
                "orc", "orc_chieftain", "golem", "golem_magma",
                "scorpion", "scorpion_red", "mimic", "mimic_gold", "dark_knight_boss"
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
            _groundShadowSprite = LoadTileSprite("Art/Vfx/ground_shadow");
            _hudFont = Resources.Load<Font>("Fonts/VT323-Regular");

            for (int m = 0; m < 16; m++)
            {
                _mossWang[m] = LoadTileSprite($"Art/MapPixelLab/tilesets/crypt_crystal_moss/tile_m{m:00}");
                _waterWang[m] = LoadTileSprite($"Art/MapPixelLab/tilesets/crypt_crystal_water/tile_m{m:00}");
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

        private void PlaceInteractiveHazards()
        {
            if (_activeFloor == null) return;
            IReadOnlyList<RoomNode> rooms = _activeFloor.Rooms;
            int placed = 0;
            for (int i = 0; i < rooms.Count && placed < 3; i++)
            {
                RoomNode rm = rooms[i];
                if (rm.Type == RoomType.Start || rm.Width < 6 || rm.Height < 6) continue;
                int hx = rm.X + 2;
                int hy = rm.Y + 2;
                TileKind hazard = (_activeBiomeIndex == 1 || (placed == 1 && _activeBiomeIndex == 2))
                    ? TileKind.Lava
                    : TileKind.Water;
                for (int dx = 0; dx < 2; dx++)
                {
                    for (int dy = 0; dy < 2; dy++)
                    {
                        GridPos p = new GridPos(hx + dx, hy + dy);
                        if (IsFreeForProp(p))
                        {
                            _activeFloor.SetTile(p.X, p.Y, hazard);
                        }
                    }
                }

                placed++;
            }
        }

        private void SyncHazardTileColors()
        {
            if (_activeFloor == null || _hazardTileRenderers.Count == 0) return;
            foreach (KeyValuePair<GridPos, SpriteRenderer> kv in _hazardTileRenderers)
            {
                if (kv.Value == null) continue;
                TileType t = _activeFloor.GetTile(kv.Key.X, kv.Key.Y).Type;
                if (t == TileType.Basalt)
                {
                    kv.Value.color = new Color(0.55f, 0.62f, 0.72f, 1.0f);
                }
                else if (t == TileType.Lava)
                {
                    float pulse = 0.88f + (0.12f * Mathf.Sin(Time.time * 5.0f + kv.Key.X));
                    kv.Value.color = new Color(1.0f * pulse, 0.36f * pulse, 0.12f, 1.0f);
                }
                else if (t == TileType.Water)
                {
                    kv.Value.color = Color.white;
                }
            }
        }

        private void TickSkillCooldownsAndMana(float dt)
        {
            if (_guardParryWindow > 0.0f) _guardParryWindow = Math.Max(0.0f, _guardParryWindow - dt);
            if (_meleeAttackCooldown > 0.0f) _meleeAttackCooldown = Math.Max(0.0f, _meleeAttackCooldown - dt);
            if (_exitLockToastCooldown > 0.0f) _exitLockToastCooldown = Math.Max(0.0f, _exitLockToastCooldown - dt);
            if (_meleeComboResetTimer > 0.0f) _meleeComboResetTimer = Math.Max(0.0f, _meleeComboResetTimer - dt);
            if (_fireCooldown > 0.0f) _fireCooldown = Math.Max(0.0f, _fireCooldown - dt);
            if (_iceCooldown > 0.0f) _iceCooldown = Math.Max(0.0f, _iceCooldown - dt);
            if (_lightningCooldown > 0.0f) _lightningCooldown = Math.Max(0.0f, _lightningCooldown - dt);
            if (_poisonCooldown > 0.0f) _poisonCooldown = Math.Max(0.0f, _poisonCooldown - dt);
            if (_dashCooldown > 0.0f) _dashCooldown = Math.Max(0.0f, _dashCooldown - dt);
            if (_lavaBurnCooldown > 0.0f) _lavaBurnCooldown = Math.Max(0.0f, _lavaBurnCooldown - dt);

            float baseManaRate = string.Equals(_selectedHeroKey, "mage", StringComparison.OrdinalIgnoreCase) ? 5.4f : 3.5f;
            _manaRegenAccum += dt * (_boonWindStep ? baseManaRate * 1.6f : baseManaRate);
            if (_manaRegenAccum >= 1.0f && _player != null && !_player.IsDead)
            {
                int pts = (int)_manaRegenAccum;
                _manaRegenAccum -= pts;
                _player.RestoreMana(pts);
            }
        }

        private Vector2 GetAimDirection()
        {
            Camera cam = Camera.main;
            if (cam != null && _player != null)
            {
                Vector3 mouseWorld = cam.ScreenToWorldPoint(new Vector3(Input.mousePosition.x, Input.mousePosition.y, -cam.transform.position.z));
                Vector2 dir = new Vector2(mouseWorld.x - _player.PositionX, mouseWorld.y - _player.PositionY);
                if (dir.sqrMagnitude > 0.04f)
                {
                    return dir.normalized;
                }
            }

            return Vector2.down;
        }

        private float GetEffectiveSpellMultiplier()
        {
            float levelMult = _player != null ? _player.LevelDamageMultiplier : 1.0f;
            return _boonSpellMultiplier * levelMult;
        }

        private void TryCastFireball()
        {
            if (_fireCooldown > 0.0f || _player == null || !_player.ConsumeMana(12)) return;
            _fireCooldown = 0.65f;
            _castAnimTimer = 0.26f;
            Vector2 aim = GetAimDirection();
            int dmg = Mathf.RoundToInt(22 * GetEffectiveSpellMultiplier());
            _actionSystem?.SpawnProjectile(true, DamageType.Fire, dmg, _player.PositionX, _player.PositionY + 0.2f, aim.x, aim.y, speed: 11.5f, sizePx: 16.0f);
            if (_boonElementalStorm)
            {
                float ba = Mathf.Atan2(aim.y, aim.x);
                _actionSystem?.SpawnProjectile(true, DamageType.Fire, dmg, _player.PositionX, _player.PositionY + 0.2f, Mathf.Cos(ba + 0.22f), Mathf.Sin(ba + 0.22f), speed: 11.5f, sizePx: 14.0f);
                _actionSystem?.SpawnProjectile(true, DamageType.Fire, dmg, _player.PositionX, _player.PositionY + 0.2f, Mathf.Cos(ba - 0.22f), Mathf.Sin(ba - 0.22f), speed: 11.5f, sizePx: 14.0f);
            }

            PlaySfx(_sfxFireballCast, 0.72f);
        }

        private void TryCastFrostLance()
        {
            if (_iceCooldown > 0.0f || _player == null || !_player.ConsumeMana(12)) return;
            _iceCooldown = 0.75f;
            _castAnimTimer = 0.26f;
            Vector2 aim = GetAimDirection();
            int dmg = Mathf.RoundToInt(16 * GetEffectiveSpellMultiplier());
            _actionSystem?.SpawnProjectile(true, DamageType.Ice, dmg, _player.PositionX, _player.PositionY + 0.2f, aim.x, aim.y, speed: 13.0f, sizePx: 15.0f);
            if (_boonElementalStorm)
            {
                float ba = Mathf.Atan2(aim.y, aim.x);
                _actionSystem?.SpawnProjectile(true, DamageType.Ice, dmg, _player.PositionX, _player.PositionY + 0.2f, Mathf.Cos(ba + 0.18f), Mathf.Sin(ba + 0.18f), speed: 13.0f, sizePx: 13.0f);
                _actionSystem?.SpawnProjectile(true, DamageType.Ice, dmg, _player.PositionX, _player.PositionY + 0.2f, Mathf.Cos(ba - 0.18f), Mathf.Sin(ba - 0.18f), speed: 13.0f, sizePx: 13.0f);
            }

            PlaySfx(_sfxFrostCast, 0.72f);
        }

        private void TryCastLightning()
        {
            if (_lightningCooldown > 0.0f || _player == null || !_player.ConsumeMana(15)) return;
            _lightningCooldown = 1.10f;
            _castAnimTimer = 0.26f;
            Vector2 aim = GetAimDirection();
            int dmg = Mathf.RoundToInt(24 * GetEffectiveSpellMultiplier());
            _actionSystem?.SpawnProjectile(true, DamageType.Lightning, dmg, _player.PositionX, _player.PositionY + 0.2f, aim.x, aim.y, speed: 16.5f, sizePx: 14.0f);
            PlaySfx(_sfxLightningCast, 0.78f);
        }

        private void TryCastVenomNova()
        {
            if (_poisonCooldown > 0.0f || _player == null || !_player.ConsumeMana(14)) return;
            _poisonCooldown = 1.40f;
            _castAnimTimer = 0.26f;
            Vector2 aim = GetAimDirection();
            float baseAngle = Mathf.Atan2(aim.y, aim.x);
            int dmg = Mathf.RoundToInt(12 * GetEffectiveSpellMultiplier());
            float[] offsets = { -0.26f, 0.0f, 0.26f };
            for (int i = 0; i < offsets.Length; i++)
            {
                float a = baseAngle + offsets[i];
                _actionSystem?.SpawnProjectile(true, DamageType.Poison, dmg, _player.PositionX, _player.PositionY + 0.2f, Mathf.Cos(a), Mathf.Sin(a), speed: 10.5f, sizePx: 13.0f);
            }

            PlaySfx(_sfxDash, 0.65f);
        }

        private void HandleSelectBoon(int boonIndex)
        {
            _isBoonChoiceOpen = false;
            PlaySfx(_sfxChestOpen, 0.85f);
            if (boonIndex == 0)
            {
                _boonVampireSoul = true;
                ShowToast("Da chon: HUT HON PHA LE (+8 HP moi lan ha quai)!");
            }
            else if (boonIndex == 1)
            {
                _boonElementalStorm = true;
                _boonSpellMultiplier += 0.30f;
                ShowToast("Da chon: BAO NGUYEN TO (Da tia phep +30% sat thuong)!");
            }
            else
            {
                _boonWindStep = true;
                ShowToast("Da chon: BUOC CHAN GIO (-50% hoi chieu Luot & +60% hoi MP)!");
            }

            BuildFloorSession(_pendingNextFloor, _pendingNextSeed, preservePlayerState: true);
        }

        private void HandleEnemyDeathFeedback()
        {
            PlaySfx(_sfxEnemyDeath, 0.72f);
            if (_boonVampireSoul && _player != null && !_player.IsDead)
            {
                _player.Heal(8);
            }

            if (_session != null)
            {
                int alive = CountAliveEnemies();

                if (_previousAliveEnemies > 0 && alive == 0)
                {
                    _wallet?.AddGold(25);
                    _session.Loop.AddGold(25);
                    PlaySfx(_sfxChestOpen, 0.80f);
                    ShowCenterBanner("DA QUET SACH TANG HAM!", "Thuong +25 Vang! Tien toi Cau thang Pha Le.", 2.4f);
                }

                _previousAliveEnemies = alive;
            }
        }

        private void TryQuickHealPotion()
        {
            if (_inventory == null || _inventoryScreen == null || _player == null || _player.IsDead) return;
            for (int i = 0; i < _inventory.Items.Count; i++)
            {
                if (string.Equals(_inventory.Items[i].Describe().Kind, "HealthPotion", StringComparison.OrdinalIgnoreCase))
                {
                    if (_inventoryScreen.TryUseItemAt(i))
                    {
                        PlaySfx(_sfxItemPickup, 0.78f);
                        ShowToast("Da uong nhanh Binh Mau [H]!");
                        return;
                    }
                }
            }

            ShowToast("Het Binh Mau trong tui! Mua them o Cua hang [B].");
        }

        private void TryPrayAtAltar()
        {
            if (!_altarPos.HasValue || _altarUsedThisFloor || _player == null) return;
            float dx = (_altarPos.Value.X + 0.5f) - _player.PositionX;
            float dy = (_altarPos.Value.Y + 0.5f) - _player.PositionY;
            if ((dx * dx) + (dy * dy) <= 2.6f)
            {
                _altarUsedThisFloor = true;
                _player.Heal(40);
                _player.RestoreMana(30);
                PlaySfx(_sfxChestOpen, 0.85f);
                SpawnTransientVfx(_fxElementalBurstSprite, _player.PositionX, _player.PositionY + 0.2f, duration: 0.35f, scale: 1.4f, flipX: false);
                ShowToast("CAU NGUYEN BAN THO PHA LE! Hoi +40 HP & +30 MP!");
            }
        }

        private void ToggleAudioMute()
        {
            _isMuted = !_isMuted;
            if (_bgmSource != null) _bgmSource.mute = _isMuted;
            if (_audioSource != null) _audioSource.mute = _isMuted;
            ShowToast(_isMuted ? "Da TAT am thanh [M]" : "Da BAT am thanh [M]");
        }

        private void ShowCenterBanner(string title, string subtitle, float duration)
        {
            _centerBannerTitle = title;
            _centerBannerSubtitle = subtitle;
            _centerBannerTimer = duration;
        }

        private void AttachGroundShadow(Transform parent, float scaleX, float scaleY)
        {
            if (_groundShadowSprite == null || parent == null) return;
            var shGo = new GameObject("ContactShadow");
            shGo.transform.SetParent(parent, false);
            shGo.transform.localPosition = new Vector3(0.0f, -0.04f, 0.0f);
            shGo.transform.localScale = new Vector3(scaleX, scaleY, 1.0f);
            var sr = shGo.AddComponent<SpriteRenderer>();
            sr.sprite = _groundShadowSprite;
            sr.sortingOrder = 5;
        }

        private void SpawnDashAfterimage(Sprite sprite, Vector3 worldPos, bool flipX)
        {
            if (sprite == null || _worldRoot == null) return;
            var go = new GameObject("DashAfterimage");
            go.transform.SetParent(_worldRoot.transform, false);
            go.transform.position = worldPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.flipX = flipX;
            sr.color = new Color(0.40f, 0.92f, 1.0f, 0.65f);
            sr.sortingOrder = 8;
            _activeVfx.Add((go, sr, 0.24f, 0.24f));
        }

        private void HandlePlayerProjectileHitEnemy(ActiveProjectile proj, Enemy enemy)
        {
            _enemyEffects.TryGetValue(enemy.Id, out StatusEffectManager effects);
            int dealt = _combatResolver.ExecuteAttack(enemy, new DamageInfo(proj.Damage, proj.Element, false), 0, false, effects);
            if (dealt > 0)
            {
                _enemyHitFlash[enemy.Id] = 0.16f;
                _actionSystem?.RegisterComboHit();
                _feelFeedback?.SpawnDamageNumber(dealt, enemy.PositionX, enemy.PositionY, proj.Element, isCritical: false);
                PlaySfx(_sfxHit, 0.7f);
            }

            if (effects != null && !enemy.IsDead)
            {
                if (proj.Element == DamageType.Fire)
                {
                    if (effects.HasEffect(StatusEffectType.Poison) && _reactionResolver != null)
                    {
                        var actors = new List<Actor>(_session.Loop.Enemies);
                        _reactionResolver.ResolveCombustion(enemy.GridPosition, DamageType.Fire, hasPoisonSource: true, actors);
                    }
                    else
                    {
                        effects.ApplyEffect(new BurnEffect());
                    }
                }
                else if (proj.Element == DamageType.Ice)
                {
                    effects.ApplyEffect(new FreezeEffect(2.2f));
                }
                else if (proj.Element == DamageType.Poison)
                {
                    effects.ApplyEffect(new PoisonEffect());
                }
                else if (proj.Element == DamageType.Lightning)
                {
                    GridPos cell = enemy.GridPosition;
                    if (_activeFloor.IsInBounds(cell.X, cell.Y) && _activeFloor.GetTile(cell.X, cell.Y).Type == TileType.Water)
                    {
                        TriggerElectrocuteAt(cell);
                    }
                }
            }
        }

        private void HandlePlayerProjectileHitTile(ActiveProjectile proj, GridPos cell)
        {
            if (_activeFloor == null || !_activeFloor.IsInBounds(cell.X, cell.Y) || _reactionResolver == null) return;
            TileType tt = _activeFloor.GetTile(cell.X, cell.Y).Type;

            if (proj.Element == DamageType.Ice && tt == TileType.Lava)
            {
                _reactionResolver.TryResolveSolidify(cell, DamageType.Ice, LookupSurface);
            }
            else if (proj.Element == DamageType.Lightning && tt == TileType.Water)
            {
                TriggerElectrocuteAt(cell);
            }
        }

        private void TriggerElectrocuteAt(GridPos cell)
        {
            var candidates = new List<Actor>(_session.Loop.Enemies);
            _reactionResolver?.ResolveElectrocute(cell, DamageType.Lightning, LookupSurface, candidates);
        }

        private SurfaceKind LookupSurface(int x, int y)
        {
            if (_activeFloor == null || !_activeFloor.IsInBounds(x, y)) return SurfaceKind.None;
            TileType t = _activeFloor.GetTile(x, y).Type;
            if (t == TileType.Water) return SurfaceKind.Water;
            if (t == TileType.Lava) return SurfaceKind.Lava;
            if (t == TileType.Basalt) return SurfaceKind.Basalt;
            return SurfaceKind.None;
        }

        private void HandleEnemyProjectileHitPlayer(ActiveProjectile proj)
        {
            if (_player == null || _player.IsDead) return;
            int finalDmg = ApplyGuardOrParryDamageReduction(proj.Damage);
            _combatResolver.ExecuteAttack(_player, new DamageInfo(finalDmg, proj.Element, false), _equipment != null ? _equipment.TotalArmor : 0, false, _playerEffects);
            if (proj.Element == DamageType.Ice && !_isGuarding)
            {
                _playerEffects?.ApplyEffect(new FreezeEffect(0.75f));
            }
        }

        private void TickEnemyMeleeAttacks(float dt)
        {
            if (_player == null || _player.IsDead || _session == null) return;
            IReadOnlyList<Enemy> enemies = _session.Loop.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                Enemy e = enemies[i];
                if (e == null || e.IsDead) continue;

                float cd = _enemyMeleeCooldowns.TryGetValue(e.Id, out float existing) ? existing : 0.4f;
                if (cd > 0.0f)
                {
                    _enemyMeleeCooldowns[e.Id] = Math.Max(0.0f, cd - dt);
                    continue;
                }

                bool isBoss = e == _activeBoss;
                float reach = isBoss ? 2.05f : 1.42f;
                float dx = _player.PositionX - e.PositionX;
                float dy = _player.PositionY - e.PositionY;
                if ((dx * dx) + (dy * dy) > reach * reach)
                {
                    continue;
                }

                int baseDmg = isBoss
                    ? 14 + (_floorNumber * 3)
                    : (string.Equals(e.EnemyType, "orc", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(e.EnemyType, "golem", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(e.EnemyType, "golem_magma", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(e.EnemyType, "mimic", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(e.EnemyType, "mimic_gold", StringComparison.OrdinalIgnoreCase)
                        ? 11 + (_floorNumber * 2)
                        : 7 + (_floorNumber * 2));

                DamageType elem = DamageType.Physical;
                if (string.Equals(e.EnemyType, "golem_magma", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(e.EnemyType, "MagmaBoss", StringComparison.OrdinalIgnoreCase))
                {
                    elem = DamageType.Fire;
                }
                else if (string.Equals(e.EnemyType, "scorpion", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(e.EnemyType, "scorpion_red", StringComparison.OrdinalIgnoreCase))
                {
                    elem = DamageType.Poison;
                }
                else if (string.Equals(e.EnemyType, "mage_frost", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(e.EnemyType, "CrystalBoss", StringComparison.OrdinalIgnoreCase))
                {
                    elem = DamageType.Ice;
                }

                int finalDmg = ApplyGuardOrParryDamageReduction(baseDmg);
                int armor = _equipment != null ? _equipment.TotalArmor : 0;
                _combatResolver.ExecuteAttack(_player, new DamageInfo(finalDmg, elem, false), armor, false, _playerEffects);

                if (!_isGuarding)
                {
                    if (elem == DamageType.Fire) _playerEffects?.ApplyEffect(new BurnEffect(2.0f, 3));
                    else if (elem == DamageType.Poison) _playerEffects?.ApplyEffect(new PoisonEffect(2.5f, 3));
                    else if (elem == DamageType.Ice) _playerEffects?.ApplyEffect(new FreezeEffect(0.65f));
                }

                SetEnemyAttackFlash(e.Id, 0.35f);
                SpawnTransientVfx(_fxSlashSprite, _player.PositionX, _player.PositionY + 0.1f, 0.18f, isBoss ? 1.4f : 1.0f, dx < 0.0f);
                PlaySfx(isBoss ? _sfxHeavyImpact : _sfxSlash, isBoss ? 0.78f : 0.55f);
                _enemyMeleeCooldowns[e.Id] = isBoss ? 1.15f : 1.35f;
            }
        }

        private void HandleWakeEnemy(Enemy enemy)
        {
            if (enemy == null || enemy.IsDead || _session == null) return;
            _session.Loop.AddEnemy(enemy);
            _enemyAttackCooldowns[enemy.Id] = 0.55f;
            _enemyMeleeCooldowns[enemy.Id] = 0.35f;
            if (enemy == _activeBoss)
            {
                UpdateBiomeMusic();
            }
        }

        private void TickEnemyRangedAttacks(float dt)
        {
            if (_player == null || _player.IsDead || _actionSystem == null) return;
            IReadOnlyList<Enemy> enemies = _session.Loop.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                Enemy e = enemies[i];
                if (e.IsDead) continue;

                bool isBoss = e == _activeBoss;
                bool isRanged = isBoss ||
                                string.Equals(e.EnemyType, "mage_frost", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(e.EnemyType, "skeleton", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(e.EnemyType, "golem_magma", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(e.EnemyType, "scorpion_red", StringComparison.OrdinalIgnoreCase);
                if (!isRanged) continue;

                float cd = _enemyAttackCooldowns.TryGetValue(e.Id, out float existing) ? existing : 1.8f;
                cd -= dt;
                if (cd > 0.0f)
                {
                    _enemyAttackCooldowns[e.Id] = cd;
                    continue;
                }

                float dx = _player.PositionX - e.PositionX;
                float dy = _player.PositionY - e.PositionY;
                float distSq = (dx * dx) + (dy * dy);
                if (distSq > 110.0f)
                {
                    _enemyAttackCooldowns[e.Id] = 0.6f;
                    continue;
                }

                float baseAngle = Mathf.Atan2(dy, dx);
                if (isBoss)
                {
                    int phase = _activeBoss.CurrentPhase;
                    if (string.Equals(e.EnemyType, "orc_chieftain", StringComparison.OrdinalIgnoreCase))
                    {
                        // Floor 1 Boss: Orc Chieftain — 3-shot Axe Fan (P1) / 8-shot Radial Shockwave (P2+)
                        int count = phase >= 2 ? 8 : 3;
                        float spread = phase >= 2 ? 6.28f : 0.80f;
                        float startA = phase >= 2 ? 0.0f : (baseAngle - spread * 0.5f);
                        for (int k = 0; k < count; k++)
                        {
                            float a = startA + (count > 1 ? (spread * k / (phase >= 2 ? count : count - 1)) : 0.0f);
                            _actionSystem.SpawnProjectile(false, DamageType.Physical, 11 + phase, e.PositionX, e.PositionY + 0.25f, Mathf.Cos(a), Mathf.Sin(a), speed: 6.4f + (phase * 0.6f), sizePx: 14.0f, colorOverride: new Color(1.0f, 0.52f, 0.22f, 1.0f));
                        }

                        PlaySfx(_sfxHeavyImpact, 0.72f);
                    }
                    else if (string.Equals(e.EnemyType, "golem_magma", StringComparison.OrdinalIgnoreCase))
                    {
                        // Floor 2 Boss: Magma Golem Colossus — 4-way Cross (P1) / 8-way Rotating Fire Spiral (P2+)
                        int count = phase >= 2 ? 8 : 4;
                        float startA = phase >= 2 ? (Time.time * 1.1f) : 0.0f;
                        for (int k = 0; k < count; k++)
                        {
                            float a = startA + (6.283f * k / count);
                            _actionSystem.SpawnProjectile(false, DamageType.Fire, 12 + phase, e.PositionX, e.PositionY + 0.25f, Mathf.Cos(a), Mathf.Sin(a), speed: 5.6f + (phase * 0.5f), sizePx: 16.0f);
                        }

                        PlaySfx(_sfxHeavyImpact, 0.80f);
                        _session.FxPlayer.SpawnFx("boss_magma_slam", e.PositionX, e.PositionY, 0.30f, shakeTrauma: 0.35f, hitStopSeconds: 0.0f);
                    }
                    else
                    {
                        // Floor 3 Final Boss: Dark Knight — 3-Phase Crystal Bullet-Hell
                        int count = phase >= 3 ? 8 : (phase == 2 ? 6 : 3);
                        float spread = phase >= 2 ? 6.28f : 0.75f;
                        float startA = phase >= 2 ? (Time.time * 0.85f) : (baseAngle - spread * 0.5f);
                        for (int k = 0; k < count; k++)
                        {
                            float a = startA + (count > 1 ? (spread * k / (phase >= 2 ? count : count - 1)) : 0.0f);
                            _actionSystem.SpawnProjectile(false, DamageType.Ice, 12 + (phase * 2), e.PositionX, e.PositionY + 0.25f, Mathf.Cos(a), Mathf.Sin(a), speed: 6.2f + phase, sizePx: 15.0f, colorOverride: new Color(0.85f, 0.28f, 1.0f, 1.0f));
                        }

                        PlaySfx(_sfxFrostCast, 0.65f);
                    }

                    SetEnemyAttackFlash(e.Id, 0.42f);
                    _enemyAttackCooldowns[e.Id] = phase >= 3 ? 1.75f : 2.30f;
                }
                else if (string.Equals(e.EnemyType, "scorpion_red", StringComparison.OrdinalIgnoreCase))
                {
                    _actionSystem.SpawnProjectile(false, DamageType.Poison, 10, e.PositionX, e.PositionY + 0.2f, Mathf.Cos(baseAngle), Mathf.Sin(baseAngle), speed: 6.8f, sizePx: 12.0f);
                    PlaySfx(_sfxBowShot, 0.50f);
                    SetEnemyAttackFlash(e.Id, 0.32f);
                    _enemyAttackCooldowns[e.Id] = 2.2f;
                }
                else if (string.Equals(e.EnemyType, "golem_magma", StringComparison.OrdinalIgnoreCase))
                {
                    for (int k = 0; k < 4; k++)
                    {
                        float a = k * 1.5707f;
                        _actionSystem.SpawnProjectile(false, DamageType.Fire, 11, e.PositionX, e.PositionY + 0.2f, Mathf.Cos(a), Mathf.Sin(a), speed: 5.2f, sizePx: 15.0f);
                    }

                    _feelFeedback?.SpawnTelegraphPulse(e.PositionX, e.PositionY, new Color(1.0f, 0.45f, 0.12f, 0.92f), sizePx: 68.0f, duration: 0.45f);
                    PlaySfx(_sfxHeavyImpact, 0.72f);
                    _session.FxPlayer.SpawnFx("golem_slam", e.PositionX, e.PositionY, 0.30f, shakeTrauma: 0.38f, hitStopSeconds: 0.0f);
                    SetEnemyAttackFlash(e.Id, 0.45f);
                    _enemyAttackCooldowns[e.Id] = 2.8f;
                }
                else if (string.Equals(e.EnemyType, "mage_frost", StringComparison.OrdinalIgnoreCase))
                {
                    _actionSystem.SpawnProjectile(false, DamageType.Ice, 10, e.PositionX, e.PositionY + 0.2f, Mathf.Cos(baseAngle), Mathf.Sin(baseAngle), speed: 6.5f, sizePx: 13.0f);
                    _feelFeedback?.SpawnTelegraphPulse(e.PositionX, e.PositionY, new Color(0.45f, 0.90f, 1.0f, 0.90f), sizePx: 42.0f, duration: 0.32f);
                    PlaySfx(_sfxFrostCast, 0.45f);
                    SetEnemyAttackFlash(e.Id, 0.35f);
                    _enemyAttackCooldowns[e.Id] = 2.4f;
                }
                else
                {
                    _actionSystem.SpawnProjectile(false, DamageType.Physical, 9, e.PositionX, e.PositionY + 0.2f, Mathf.Cos(baseAngle), Mathf.Sin(baseAngle), speed: 7.8f, sizePx: 10.0f, colorOverride: new Color(0.95f, 0.90f, 0.70f, 1.0f));
                    PlaySfx(_sfxBowShot, 0.45f);
                    SetEnemyAttackFlash(e.Id, 0.30f);
                    _enemyAttackCooldowns[e.Id] = 2.1f;
                }
            }
        }

        private void TickFloorHazardEffects(float dt)
        {
            if (_activeFloor == null || _reactionResolver == null) return;

            if (_player != null && !_player.IsDead)
            {
                GridPos pc = _player.GridPosition;
                if (_activeFloor.IsInBounds(pc.X, pc.Y))
                {
                    TileType pt = _activeFloor.GetTile(pc.X, pc.Y).Type;
                    if (pt == TileType.Lava && _lavaBurnCooldown <= 0.0f)
                    {
                        _playerEffects?.ApplyEffect(new BurnEffect(3.0f, 4));
                        _lavaBurnCooldown = 1.5f;
                    }
                    else if (pt == TileType.Water)
                    {
                        _reactionResolver.TryResolveExtinguish(_player, _playerEffects, SurfaceKind.Water);
                    }
                }
            }

            IReadOnlyList<Enemy> enemies = _session.Loop.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                Enemy e = enemies[i];
                if (e.IsDead) continue;
                GridPos ec = e.GridPosition;
                if (_activeFloor.IsInBounds(ec.X, ec.Y) &&
                    _activeFloor.GetTile(ec.X, ec.Y).Type == TileType.Water &&
                    _enemyEffects.TryGetValue(e.Id, out StatusEffectManager mgr))
                {
                    _reactionResolver.TryResolveExtinguish(e, mgr, SurfaceKind.Water);
                }
            }
        }

        private void TryOpenNearbyChest()
        {
            if (_player == null || _treasureChests.Count == 0) return;
            var rng = new System.Random(_dungeonSeed + _treasureChests.Count * 31);
            for (int i = _treasureChests.Count - 1; i >= 0; i--)
            {
                GridPos cp = _treasureChests[i].Pos;
                float dx = (cp.X + 0.5f) - _player.PositionX;
                float dy = (cp.Y + 0.5f) - _player.PositionY;
                if ((dx * dx) + (dy * dy) <= 2.4f)
                {
                    Item reward = _chestLootFactory.CreateLoot(rng, _floorNumber);
                    int gold = _chestLootFactory.RollGold(rng, _floorNumber);
                    _wallet.AddGold(gold);
                    _session.Loop.AddGold(gold);
                    bool added = _inventory.AddItem(reward);
                    PlaySfx(_sfxChestOpen, 0.85f);
                    if (_treasureChests[i].Obj != null) Destroy(_treasureChests[i].Obj);
                    _treasureChests.RemoveAt(i);
                    ShowToast(added ? $"MO RUONG BAU! +{gold}G & {reward.Name} (Mo [I])" : $"MO RUONG BAU! +{gold}G (Tui do day)");
                    return;
                }
            }
        }

        private void DetectPlayerDamageFeedback()
        {
            if (_player == null) return;
            if (_player.CurrentHealth < _lastPlayerHp)
            {
                int lost = _lastPlayerHp - _player.CurrentHealth;
                _feelFeedback?.SpawnDamageNumber(lost, _player.PositionX, _player.PositionY, DamageType.Physical, isCritical: false);
                PlaySfx(_sfxPlayerHurt, 0.78f);
                _session?.FxPlayer.SpawnFx("fx_player_hurt", _player.PositionX, _player.PositionY, 0.18f, shakeTrauma: 0.28f, hitStopSeconds: 0.0f);
            }

            _lastPlayerHp = _player.CurrentHealth;
        }

        private void UpdateBiomeMusic()
        {
            if (_bgmSource == null) return;
            bool bossFighting = _activeBoss != null && _roomLockdown != null && _roomLockdown.IsBossAwake;
            AudioClip target = bossFighting
                ? _bgmBoss
                : (_activeBiomeIndex == 1 ? _bgmForge : _bgmCrypt);
            if (target == null || _bgmSource.clip == target) return;

            _bgmSource.clip = target;
            _bgmSource.Play();
        }

        private int ApplyGuardOrParryDamageReduction(int rawDamage)
        {
            if (!_isGuarding || _player == null) return rawDamage;

            if (_guardParryWindow > 0.0f)
            {
                // Perfect Timed Parry: -90% damage + +12 MP + crisp Hit-Stop & cyan shockwave!
                _guardParryWindow = 0.0f;
                _player.RestoreMana(12);
                _feelFeedback?.SpawnTelegraphPulse(_player.PositionX, _player.PositionY, new Color(0.35f, 0.96f, 1.0f, 1.0f), sizePx: 64.0f, duration: 0.35f);
                _session?.FxPlayer.SpawnFx("fx_parry", _player.PositionX, _player.PositionY, 0.25f, shakeTrauma: 0.28f, hitStopSeconds: 0.04f);
                PlaySfx(_sfxHeavyImpact, 0.72f);
                ShowToast("✦ PHẢN ĐÒN HOÀN HẢO! (-90% DMG · +12 MP)");
                return Math.Max(1, Mathf.RoundToInt(rawDamage * 0.10f));
            }

            // Active Shield Guard: Knight blocks 70%, others block 60%
            bool isKnight = string.Equals(_selectedHeroKey, "knight", StringComparison.OrdinalIgnoreCase);
            _feelFeedback?.SpawnTelegraphPulse(_player.PositionX, _player.PositionY, new Color(0.55f, 0.85f, 1.0f, 0.85f), sizePx: 42.0f, duration: 0.22f);
            PlaySfx(_sfxButtonClick, 0.65f);
            return Math.Max(1, Mathf.RoundToInt(rawDamage * (isKnight ? 0.30f : 0.40f)));
        }

        private void HandleEnemyKilledForProgression(EnemyKilledEvent evt)
        {
            if (evt == null || _player == null || _player.IsDead) return;
            int prevLevel = _player.Level;
            int xpGain = Math.Max(10, evt.ExperienceReward);
            _player.GainExperience(xpGain);

            if (_player.Level > prevLevel)
            {
                // Presentation-only celebration: Core RoguePlayer.LevelUp() already applied +10 MaxHP, +5 MaxMP, +2 Attack, +8% Spell & full restore.
                int gainedLevels = _player.Level - prevLevel;
                SpawnTransientVfx(_fxElementalBurstSprite, _player.PositionX, _player.PositionY + 0.2f, 0.45f, 1.55f, false);
                _feelFeedback?.SpawnTelegraphPulse(_player.PositionX, _player.PositionY, new Color(1.0f, 0.85f, 0.28f, 1.0f), sizePx: 76.0f, duration: 0.50f);
                PlaySfx(_sfxDoorOpen, 0.88f);
                ShowCenterBanner(
                    $"THĂNG CẤP LV.{_player.Level}!",
                    $"+{10 * gainedLevels} MaxHP  ·  +{5 * gainedLevels} MaxMP  ·  +{2 * gainedLevels} Sát thương  ·  +{8 * gainedLevels}% Phép  ·  Hồi đầy!",
                    2.6f);
            }
        }

        private static (int Hp, float Speed, int Xp) ResolveEnemyRoleStats(string enemyType, int floorNumber)
        {
            // Glass-cannon ranged threats: low HP, must be prioritized first!
            if (string.Equals(enemyType, "mage_frost", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(enemyType, "skeleton", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(enemyType, "scorpion_red", StringComparison.OrdinalIgnoreCase))
            {
                return (34 + (floorNumber * 8), 2.80f, 30);
            }

            // Fast melee skirmishers: nimble swarm pressure
            if (string.Equals(enemyType, "slime_blue", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(enemyType, "goblin", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(enemyType, "scorpion", StringComparison.OrdinalIgnoreCase))
            {
                return (38 + (floorNumber * 9), 3.15f, 25);
            }

            // Heavy bruisers / tanks: high HP, slower stride, reward Shatter x2.5 & kiting
            if (string.Equals(enemyType, "golem", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(enemyType, "golem_magma", StringComparison.OrdinalIgnoreCase))
            {
                return (82 + (floorNumber * 18), 1.95f, 45);
            }

            // Mid-heavy fighters & ambushers (Orc, Hobgoblin, Mimic)
            return (62 + (floorNumber * 14), 2.35f, 35);
        }

        private void HandleReactionVisualBurst(ReactionType type, float worldX, float worldY)
        {
            if (type == ReactionType.Combustion)
            {
                _player?.RestoreMana(8);
                SpawnTransientVfx(_fxElementalBurstSprite, worldX, worldY + 0.15f, 0.36f, 1.55f, false);
                _session.FxPlayer.SpawnFx("reaction_combustion", worldX, worldY, 0.35f, shakeTrauma: 0.45f, hitStopSeconds: 0.045f);
            }
            else if (type == ReactionType.Shatter)
            {
                _player?.RestoreMana(8);
                SpawnTransientVfx(_fxElementalBurstSprite, worldX, worldY + 0.15f, 0.30f, 1.25f, false);
                _session.FxPlayer.SpawnFx("reaction_shatter", worldX, worldY, 0.30f, shakeTrauma: 0.35f, hitStopSeconds: 0.055f);
            }
            else if (type == ReactionType.Electrocute)
            {
                _player?.RestoreMana(8);
                SpawnTransientVfx(_fxElementalBurstSprite, worldX, worldY + 0.15f, 0.26f, 1.10f, false);
                _session.FxPlayer.SpawnFx("reaction_electrocute", worldX, worldY, 0.25f, shakeTrauma: 0.24f, hitStopSeconds: 0.0f);
            }
        }

        private void SetEnemyAttackFlash(Guid enemyId, float duration)
        {
            for (int i = 0; i < _enemyViews.Count; i++)
            {
                if (_enemyViews[i].Enemy.Id == enemyId)
                {
                    _enemyViews[i].AttackFlashTimer = Math.Max(_enemyViews[i].AttackFlashTimer, duration);
                    break;
                }
            }
        }

        private void PlayReactionSfx(ReactionType type)
        {
            switch (type)
            {
                case ReactionType.Extinguish: PlaySfx(_sfxReactionExtinguish, 0.80f); break;
                case ReactionType.Electrocute: PlaySfx(_sfxReactionElectrocute, 0.85f); break;
                case ReactionType.Combustion: PlaySfx(_sfxReactionCombustion, 0.90f); break;
                case ReactionType.Shatter: PlaySfx(_sfxReactionShatter, 0.90f); break;
                case ReactionType.Solidify: PlaySfx(_sfxReactionSolidify, 0.82f); break;
            }
        }

        private void PlaySfx(AudioClip clip, float volume)
        {
            if (_audioSource != null && clip != null)
            {
                _audioSource.PlayOneShot(clip, volume);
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

            if (_castAnimTimer > 0.0f)
            {
                Sprite[] cast = _heroClips.GetFrames(facing, "cast");
                if (cast.Length > 0)
                {
                    int idx = Mathf.Clamp(Mathf.FloorToInt(((0.26f - _castAnimTimer) / 0.26f) * cast.Length), 0, cast.Length - 1);
                    return cast[idx];
                }
            }

            if (_interactAnimTimer > 0.0f)
            {
                Sprite[] interact = _heroClips.GetFrames(facing, "interact");
                if (interact.Length > 0)
                {
                    int idx = Mathf.Clamp(Mathf.FloorToInt(((0.26f - _interactAnimTimer) / 0.26f) * interact.Length), 0, interact.Length - 1);
                    return interact[idx];
                }
            }

            if (_isGuarding)
            {
                Sprite[] guard = _heroClips.GetFrames(facing, "guard");
                if (guard.Length > 0) return guard[Mathf.FloorToInt(Time.time * 6.0f) % guard.Length];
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

        private void HandleRoomLocked(RoomNode room, bool isBossRoom, int enemyCount)
        {
            PlaySfx(_sfxDoorOpen, 0.82f);
            if (isBossRoom)
            {
                ShowCenterBanner("⚔ ĐẤU TRƯỜNG BOSS ĐÃ KHÓA!", "Hạ gục Boss để mở rào chắn năng lượng!", 2.2f);
            }
            else
            {
                ShowToast($"🔒 PHÒNG ĐÃ KHÓA! Tiêu diệt {enemyCount} quái vật để mở cửa!");
            }
        }

        private void HandleRoomCleared(RoomNode room, bool isBossRoom)
        {
            int rewardGold = isBossRoom ? 45 : 20;
            _wallet?.AddGold(rewardGold);
            _session?.Loop.AddGold(rewardGold);
            _player?.Heal(isBossRoom ? 25 : 10);
            _player?.RestoreMana(isBossRoom ? 30 : 15);
            PlaySfx(_sfxCoinPickup, 0.85f);
            PlaySfx(_sfxDoorOpen, 0.65f);
            ShowCenterBanner(
                "✦ ĐÃ DỌN SẠCH PHÒNG!",
                $"+{rewardGold} Vàng  ·  Hồi +{(isBossRoom ? 25 : 10)} HP & +{(isBossRoom ? 30 : 15)} MP",
                2.0f);
        }

        private ActorDirectionalClips ResolveEnemyClips(string enemyType)
        {
            if (string.Equals(enemyType, "OrcBoss", StringComparison.OrdinalIgnoreCase))
            {
                return _spriteBank.Get("orc_chieftain");
            }

            if (string.Equals(enemyType, "MagmaBoss", StringComparison.OrdinalIgnoreCase))
            {
                return _spriteBank.Get("golem_magma");
            }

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
