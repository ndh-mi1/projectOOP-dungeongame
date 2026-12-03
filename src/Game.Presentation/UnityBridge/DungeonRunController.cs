using System;
using System.Collections.Generic;
using Game.Core.AI;
using Game.Core.Combat;
using Game.Core.Entities;
using Game.Core.ValueObjects;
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
    /// Thin Unity MonoBehaviour visual runner for Scene DungeonRun.unity (W4.12 / P5).
    /// Renders TV2's BSP/MST Floor using the PixelLab AI Wang Tilesets (3 Biomes + chained Moss/Water)
    /// and 12 hand-crafted PixelLab Map Objects (Gates, Boss Portal, Stairs, Crystals, Torches, Banners,
    /// Pillars, Braziers, Chest, Altar, Floor Rune). Contains ZERO gameplay rules.
    /// </summary>
    public sealed class DungeonRunController : MonoBehaviour
    {
        private const int DefaultPlayerMaxHp = 100;
        private const float DefaultPlayerSpeed = 5.5f;
        private const int DefaultPlayerMaxMana = 60;
        private const float MeleeRangeTiles = 1.85f;
        private const int PlayerMeleeDamage = 18;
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

        private CombatSessionContext _session;
        private Floor _activeFloor;
        private readonly CombatResolver _combatResolver = new CombatResolver();
        private int _activeBiomeIndex;

        private GameObject _worldRoot;
        private SpriteRenderer _playerRenderer;
        private readonly List<(Enemy Enemy, SpriteRenderer Renderer, Sprite[] Frames)> _enemyViews =
            new List<(Enemy, SpriteRenderer, Sprite[])>();

        private Sprite _knightDown;
        private Sprite _knightSide;
        private Sprite _knightUp;
        private Sprite[] _knightDownWalk;
        private Sprite[] _knightSideWalk;
        private Sprite[] _knightUpWalk;
        private Sprite[] _knightDownAttack;
        private Sprite[] _knightSideAttack;
        private Sprite[] _knightUpAttack;
        private Sprite[] _slimeFrames;
        private Sprite[] _goblinFrames;
        private Sprite[] _skeletonFrames;
        private Font _hudFont;
        private AudioSource _audioSource;
        private AudioClip _sfxSlash;
        private AudioClip _sfxHit;
        private float _attackAnimTimer;
        private readonly Dictionary<Guid, float> _enemyHitFlash = new Dictionary<Guid, float>();

        // PixelLab Wang Tiles (mask 0..15: NW=8, NE=4, SW=2, SE=1)
        private readonly Sprite[] _wallWang = new Sprite[16];
        private readonly Sprite[] _mossWang = new Sprite[16];
        private readonly Dictionary<string, Sprite> _objects = new Dictionary<string, Sprite>();

        public CombatSessionContext ActiveSession => _session;
        public Floor ActiveFloor => _activeFloor;

        private void Start()
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            LoadSharedAssets();
            BuildAndStartFloor(_floorNumber, _dungeonSeed);
        }

        private void Update()
        {
            if (_session == null)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.R))
            {
                _dungeonSeed++;
                BuildAndStartFloor(_floorNumber, _dungeonSeed);
                return;
            }

            if (Input.GetKeyDown(KeyCode.B))
            {
                BuildAndStartFloor(_floorNumber + 1, _dungeonSeed + 1);
                return;
            }

            float horizontal = Input.GetAxisRaw("Horizontal");
            float vertical = Input.GetAxisRaw("Vertical");
            _session.InputAdapter.SetMoveInput(horizontal, vertical);

            if (Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0))
            {
                _session.InputAdapter.QueueAttack();
                TriggerPlayerMeleeVisualStrike();
            }

            if (Input.GetKeyDown(KeyCode.LeftShift))
            {
                _session.InputAdapter.QueueDash();
            }

            _session.TickFrame(Time.deltaTime);
            SyncVisuals(Time.deltaTime);
            CheckStairsTransition();
        }

        private void OnGUI()
        {
            if (_session == null)
            {
                return;
            }

            var style = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 20,
                padding = new RectOffset(12, 12, 8, 8)
            };

            if (_hudFont != null)
            {
                style.font = _hudFont;
            }

            style.normal.textColor = new Color(0.95f, 0.94f, 0.90f, 1.0f);

            CombatHudView hud = _session.HudView;
            string hudText =
                $"CRYSTAL DEPTHS  |  TANG {_floorNumber} [{BiomeDisplayNames[_activeBiomeIndex]}] (Seed {_dungeonSeed})\n" +
                $"HP: {hud.PlayerCurrentHealth}/{hud.PlayerMaxHealth}   MP: {hud.PlayerCurrentMana}/{hud.PlayerMaxMana}   LV: {hud.PlayerLevel}   KILLS: {hud.TotalKillsObserved}\n" +
                "[WASD] Di chuyen   [Space/Click] Tan cong   [Shift] Luot   [R] Doi seed   [B] Doi Biome";

            GUI.Box(new Rect(14, 14, 680, 92), hudText, style);
        }

        private void OnDestroy()
        {
            TeardownSession();
        }

        private void BuildAndStartFloor(int floorNumber, int seed)
        {
            TeardownSession();

            _floorNumber = floorNumber;
            _dungeonSeed = seed;
            _activeBiomeIndex = (_floorNumber - 1) % BiomeTilesets.Length;
            LoadBiomeWangTiles(BiomeTilesets[_activeBiomeIndex]);

            var config = new DungeonRunConfiguration(_floorNumber, _mapWidth, _mapHeight, 3, _dungeonSeed, _playerEntityKey);
            var generator = new DungeonGenerator(new System.Random(config.DungeonSeed));
            _activeFloor = generator.Generate(config.FloorNumber, config.MapWidth, config.MapHeight, config.MaxBspDepth);

            GridPos start = _activeFloor.StartPosition;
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

            SpawnRoomEnemies(config.DungeonSeed);
            _session.Loop.Start();

            RenderWorldAndActors();
            SnapCameraToPlayer();
        }

        private void SpawnRoomEnemies(int seed)
        {
            var rng = new System.Random(seed + 101);
            IReadOnlyList<RoomNode> rooms = _activeFloor.Rooms;
            int spawned = 0;

            for (int i = 0; i < rooms.Count && spawned < 6; i++)
            {
                RoomNode room = rooms[i];
                if (room.Type == RoomType.Start)
                {
                    continue;
                }

                GridPos c = room.Center;
                int kind = rng.Next(3);
                IEnemyAI ai = kind == 0
                    ? (IEnemyAI)new ChaseAI()
                    : (kind == 1 ? (IEnemyAI)new PatrolAI(new[] { c, new GridPos(c.X + 1, c.Y) }) : new KiteAI());
                string enemyType = kind == 0 ? "slime_blue" : (kind == 1 ? "goblin" : "skeleton");
                var enemy = new Enemy(
                    Guid.NewGuid(),
                    enemyType,
                    enemyType,
                    c.X + 0.5f,
                    c.Y + 0.5f,
                    maxHealth: 45 + (_floorNumber * 10),
                    baseSpeed: 2.6f,
                    experienceReward: 25,
                    initialAI: ai,
                    eventBus: _session.EventBus);

                _session.Loop.AddEnemy(enemy);
                spawned++;
            }
        }

        private void RenderWorldAndActors()
        {
            _worldRoot = new GameObject("DungeonWorldRoot");
            var rng = new System.Random(_dungeonSeed);

            // 1. Render seamless PixelLab Wang autotiled Floor + 3D Walls
            for (int x = 0; x < _activeFloor.Width; x++)
            {
                for (int y = 0; y < _activeFloor.Height; y++)
                {
                    int mask = ComputeWallWangMask(x, y);
                    Sprite tileSprite = _wallWang[mask] ?? _wallWang[0];
                    if (tileSprite == null)
                    {
                        continue;
                    }

                    var go = new GameObject($"Tile_{x}_{y}");
                    go.transform.SetParent(_worldRoot.transform, false);
                    go.transform.position = new Vector3(x + 0.5f, y + 0.5f, 0.0f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = tileSprite;
                    sr.sortingOrder = mask == 0 ? 0 : 1;
                }
            }

            // 2. Render chained Moss accent tiles on Primary Crypt Biome
            if (_activeBiomeIndex == 0 && _mossWang[15] != null)
            {
                IReadOnlyList<RoomNode> rooms = _activeFloor.Rooms;
                for (int i = 0; i < rooms.Count; i++)
                {
                    RoomNode room = rooms[i];
                    if (room.Width < 5 || room.Height < 5)
                    {
                        continue;
                    }

                    int mx = room.X + 1;
                    int my = room.Y + 1;
                    if (_activeFloor.IsWalkable(mx, my) && new GridPos(mx, my) != _activeFloor.StartPosition)
                    {
                        SpawnSpriteAt("MossAccent", _mossWang[rng.Next(1, 15)] ?? _mossWang[15], mx + 0.5f, my + 0.5f, sortingOrder: 2);
                    }
                }
            }

            // 3. Render PixelLab Landmarks & Props (Rune at Start, Stairs + Boss Portal at Exit, Torches/Banners/Props per room)
            GridPos start = _activeFloor.StartPosition;
            SpawnObjectAt("prop_floor_rune", start.X + 0.5f, start.Y + 0.5f, sortingOrder: 3);

            GridPos exit = _activeFloor.ExitPosition;
            SpawnObjectAt("stairs_down_crystal", exit.X + 0.5f, exit.Y + 0.5f, sortingOrder: 4);
            if (exit.Y + 1 < _activeFloor.Height && !_activeFloor.IsWalkable(exit.X, exit.Y + 1))
            {
                SpawnObjectAt("gate_boss_portal", exit.X + 0.5f, exit.Y + 1.4f, sortingOrder: 6);
            }

            RenderRoomLandmarksAndProps(rng);

            // 4. Spawn Hero Knight & AI Enemies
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
                var sr = enemyGo.AddComponent<SpriteRenderer>();
                Sprite[] frames = ResolveEnemyFrames(enemy.EnemyType);
                sr.sprite = frames != null && frames.Length > 0 ? frames[0] : _knightDown;
                sr.sortingOrder = 9;
                _enemyViews.Add((enemy, sr, frames));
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

                // Mount torches, banners, and archway gates on the north wall of each room
                if (northWallY < _activeFloor.Height && !_activeFloor.IsWalkable(midX, northWallY))
                {
                    if (room.Type == RoomType.Boss)
                    {
                        SpawnObjectAt("gate_boss_portal", midX + 0.5f, northWallY + 0.45f, sortingOrder: 6);
                    }
                    else if (i % 2 == 0)
                    {
                        SpawnObjectAt("gate_arch_closed", midX + 0.5f, northWallY + 0.45f, sortingOrder: 6);
                    }
                    else
                    {
                        SpawnObjectAt("prop_wall_banner", midX + 0.5f, northWallY + 0.35f, sortingOrder: 6);
                    }

                    if (room.Width >= 6)
                    {
                        SpawnObjectAt("prop_wall_torch", room.X + 1.5f, northWallY + 0.35f, sortingOrder: 6);
                        SpawnObjectAt("prop_wall_torch", room.X + room.Width - 1.5f, northWallY + 0.35f, sortingOrder: 6);
                    }
                }

                // Place aesthetic props in non-blocking corners
                GridPos c1 = new GridPos(room.X, room.Y + room.Height - 1);
                GridPos c2 = new GridPos(room.X + room.Width - 1, room.Y);
                if (IsFreeForProp(c1))
                {
                    string key = rng.Next(3) == 0 ? "prop_crystal_cyan" : (rng.Next(2) == 0 ? "prop_brazier_lit" : "prop_crystal_amethyst");
                    SpawnObjectAt(key, c1.X + 0.5f, c1.Y + 0.5f, sortingOrder: 5);
                }

                if (IsFreeForProp(c2))
                {
                    string key = rng.Next(3) == 0 ? "prop_chest_gold" : (rng.Next(2) == 0 ? "prop_pillar_mossy" : "prop_altar_crystal");
                    SpawnObjectAt(key, c2.X + 0.5f, c2.Y + 0.5f, sortingOrder: 5);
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

        /// <summary>
        /// Computes 4-corner Wang autotile mask (NW=8, NE=4, SW=2, SE=1) matching PixelLab metadata.
        /// Note: Unity Y increases upward, so North = y+1 and South = y-1.
        /// </summary>
        private int ComputeWallWangMask(int x, int y)
        {
            bool selfWall = IsWallAt(x, y);
            if (!selfWall)
            {
                return 0;
            }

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
            if (!_activeFloor.IsInBounds(x, y))
            {
                return true;
            }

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

            int frameIndex = Mathf.FloorToInt(Time.time * EnemyAnimFps);
            for (int i = 0; i < _enemyViews.Count; i++)
            {
                (Enemy enemy, SpriteRenderer sr, Sprite[] frames) = _enemyViews[i];
                if (sr == null)
                {
                    continue;
                }

                if (enemy.IsDead)
                {
                    sr.gameObject.SetActive(false);
                    continue;
                }

                sr.transform.position = new Vector3(enemy.PositionX, enemy.PositionY, 0.0f);
                if (frames != null && frames.Length > 0)
                {
                    sr.sprite = frames[frameIndex % frames.Length];
                }

                if (_enemyHitFlash.TryGetValue(enemy.Id, out float flash) && flash > 0.0f)
                {
                    flash = Math.Max(0.0f, flash - dt);
                    _enemyHitFlash[enemy.Id] = flash;
                    sr.color = flash > 0.0f ? new Color(1.0f, 0.35f, 0.35f, 1.0f) : Color.white;
                }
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

        private void TriggerPlayerMeleeVisualStrike()
        {
            _attackAnimTimer = 0.25f;
            if (_audioSource != null && _sfxSlash != null)
            {
                _audioSource.PlayOneShot(_sfxSlash, 0.65f);
            }

            RoguePlayer player = _session.Loop.Player;
            IReadOnlyList<Enemy> enemies = _session.Loop.Enemies;
            bool landedHit = false;
            for (int i = 0; i < enemies.Count; i++)
            {
                Enemy enemy = enemies[i];
                if (enemy.IsDead)
                {
                    continue;
                }

                float dx = enemy.PositionX - player.PositionX;
                float dy = enemy.PositionY - player.PositionY;
                if ((dx * dx) + (dy * dy) <= MeleeRangeTiles * MeleeRangeTiles)
                {
                    _combatResolver.ExecuteAttack(enemy, new DamageInfo(PlayerMeleeDamage, DamageType.Physical, false));
                    _enemyHitFlash[enemy.Id] = 0.16f;
                    _session.FxPlayer.SpawnFx("fx_hit", enemy.PositionX, enemy.PositionY, 0.2f, shakeTrauma: 0.25f, hitStopSeconds: 0.03f);
                    landedHit = true;
                }
            }

            if (landedHit && _audioSource != null && _sfxHit != null)
            {
                _audioSource.PlayOneShot(_sfxHit, 0.8f);
            }
        }

        private void CheckStairsTransition()
        {
            RoguePlayer player = _session.Loop.Player;
            GridPos exit = _activeFloor.ExitPosition;
            int px = (int)Math.Floor(player.PositionX);
            int py = (int)Math.Floor(player.PositionY);
            if (px == exit.X && py == exit.Y)
            {
                _session.Loop.RecordFloorCleared();
                BuildAndStartFloor(_floorNumber + 1, _dungeonSeed + 1);
            }
        }

        private void SnapCameraToPlayer()
        {
            Camera cam = Camera.main;
            if (cam != null && _session != null)
            {
                cam.transform.position = new Vector3(_session.Loop.Player.PositionX, _session.Loop.Player.PositionY, CameraZ);
            }
        }

        private void TeardownSession()
        {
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
        }

        private void LoadSharedAssets()
        {
            _knightDown = LoadSingleSprite("Art/Heroes/knight_down");
            _knightSide = LoadSingleSprite("Art/Heroes/knight_side");
            _knightUp = LoadSingleSprite("Art/Heroes/knight_up");
            _knightDownWalk = LoadStripSprites("Art/Heroes/knight_down_walk");
            _knightSideWalk = LoadStripSprites("Art/Heroes/knight_side_walk");
            _knightUpWalk = LoadStripSprites("Art/Heroes/knight_up_walk");
            _knightDownAttack = LoadStripSprites("Art/Heroes/knight_down_attack");
            _knightSideAttack = LoadStripSprites("Art/Heroes/knight_side_attack");
            _knightUpAttack = LoadStripSprites("Art/Heroes/knight_up_attack");

            _sfxSlash = Resources.Load<AudioClip>("Audio/sfx_slash");
            _sfxHit = Resources.Load<AudioClip>("Audio/sfx_hit");

            _slimeFrames = LoadStripSprites("Art/Enemies/slime_blue_idle");
            _goblinFrames = LoadStripSprites("Art/Enemies/goblin_idle");
            _skeletonFrames = LoadStripSprites("Art/Enemies/skeleton_idle");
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
            string facing = snap.Facing;
            bool isUp = string.Equals(facing, "up", StringComparison.OrdinalIgnoreCase);
            bool isSide = string.Equals(facing, "side", StringComparison.OrdinalIgnoreCase) ||
                          string.Equals(facing, "left", StringComparison.OrdinalIgnoreCase);

            if (_attackAnimTimer > 0.0f)
            {
                Sprite[] atk = isUp ? _knightUpAttack : (isSide ? _knightSideAttack : _knightDownAttack);
                if (atk != null && atk.Length > 0)
                {
                    int idx = Mathf.Clamp(Mathf.FloorToInt(((0.25f - _attackAnimTimer) / 0.25f) * atk.Length), 0, atk.Length - 1);
                    return atk[idx];
                }
            }

            if (string.Equals(snap.AnimationKey, "walk", StringComparison.OrdinalIgnoreCase))
            {
                Sprite[] walk = isUp ? _knightUpWalk : (isSide ? _knightSideWalk : _knightDownWalk);
                if (walk != null && walk.Length > 0)
                {
                    return walk[Mathf.FloorToInt(Time.time * 9.0f) % walk.Length];
                }
            }

            return ResolveKnightSprite(facing);
        }

        private Sprite ResolveKnightSprite(string facing)
        {
            if (string.Equals(facing, "up", StringComparison.OrdinalIgnoreCase) && _knightUp != null) return _knightUp;
            if ((string.Equals(facing, "side", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(facing, "left", StringComparison.OrdinalIgnoreCase)) && _knightSide != null) return _knightSide;
            return _knightDown;
        }

        private Sprite[] ResolveEnemyFrames(string enemyType)
        {
            if (string.Equals(enemyType, "goblin", StringComparison.OrdinalIgnoreCase)) return _goblinFrames;
            if (string.Equals(enemyType, "skeleton", StringComparison.OrdinalIgnoreCase)) return _skeletonFrames;
            return _slimeFrames;
        }
    }
#endif
}
