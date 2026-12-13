using System;
using System.Collections.Generic;
using Game.Core.Entities;
using Game.Core.ValueObjects;
using Game.Core.World;

#if UNITY_5_3_OR_NEWER
using UnityEngine;
#endif

namespace Game.Presentation.UnityBridge
{
#if UNITY_5_3_OR_NEWER
    /// <summary>
    /// Soul Knight / Hades-style room encounter controller with Fog-of-War shrouds and sleeping enemies.
    /// - Unvisited rooms are veiled in dark fog and their enemies remain asleep (never wandering out or attacking).
    /// - Entering a room dissolves its fog, wakes all enemies inside, and physically seals doorways via
    ///   <see cref="Floor.SetTile"/> ONLY if the room actually contains living enemies.
    /// - Empty rooms NEVER lock the player. Defeating all room enemies unseals doorways and grants a clear reward.
    /// </summary>
    public sealed class DungeonRoomLockdown : IDisposable
    {
        private sealed class RoomEncounter
        {
            public RoomNode Room { get; }
            public bool IsBossRoom { get; }
            public List<GridPos> Doorways { get; } = new List<GridPos>();
            public List<Enemy> Enemies { get; } = new List<Enemy>();
            public List<SpriteRenderer> BarrierRenderers { get; } = new List<SpriteRenderer>();
            public SpriteRenderer FogShroudRenderer { get; set; }
            public List<(SpriteRenderer Renderer, Vector3 BasePos, float Phase, float Speed)> FogMistWisps { get; } =
                new List<(SpriteRenderer, Vector3, float, float)>();
            public SpriteRenderer FogSigilRenderer { get; set; }
            public float FogAlpha { get; set; } = 1.0f;
            public bool IsVisited { get; set; }
            public bool IsLocked { get; set; }
            public bool IsCleared { get; set; }

            public RoomEncounter(RoomNode room, bool isBossRoom)
            {
                Room = room;
                IsBossRoom = isBossRoom;
            }

            public int CountAliveEnemies()
            {
                int alive = 0;
                for (int i = 0; i < Enemies.Count; i++)
                {
                    if (!Enemies[i].IsDead) alive++;
                }

                return alive;
            }
        }

        private readonly Floor _floor;
        private readonly Transform _worldRoot;
        private readonly List<RoomEncounter> _encounters = new List<RoomEncounter>();
        private readonly HashSet<GridPos> _allDoorways = new HashSet<GridPos>();
        private readonly HashSet<Guid> _awakeEnemyIds = new HashSet<Guid>();
        private Sprite _barrierHorizSprite;
        private Sprite _barrierVertSprite;
        private Sprite _fogShroudSprite;
        private Sprite _fogMistSprite;
        private Sprite _fogCombatSigilSprite;
        private Sprite _fogBossSigilSprite;
        private bool _disposed;

        public bool IsAnyRoomLocked { get; private set; }
        public int LockedRoomEnemiesRemaining { get; private set; }
        public bool IsLockedRoomBoss { get; private set; }
        public bool IsBossAwake { get; private set; }

        public DungeonRoomLockdown(Floor floor, Transform worldRoot, IReadOnlyList<Enemy> allSpawnedEnemies, BossEnemy activeBoss)
        {
            _floor = floor ?? throw new ArgumentNullException(nameof(floor));
            _worldRoot = worldRoot;
            BuildSprites();

            IReadOnlyList<RoomNode> rooms = floor.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomNode rm = rooms[i];
                if (rm.Type == RoomType.Start)
                {
                    CollectDoorways(rm, null);
                    continue;
                }

                bool isBoss = rm.Type == RoomType.Boss || (activeBoss != null && IsInsideRoom(rm, activeBoss.PositionX, activeBoss.PositionY));
                var enc = new RoomEncounter(rm, isBoss);
                CollectDoorways(rm, enc.Doorways);

                if (allSpawnedEnemies != null)
                {
                    for (int e = 0; e < allSpawnedEnemies.Count; e++)
                    {
                        Enemy enemy = allSpawnedEnemies[e];
                        if (enemy != null && !enemy.IsDead && IsInsideRoom(rm, enemy.PositionX, enemy.PositionY))
                        {
                            enc.Enemies.Add(enemy);
                        }
                    }
                }

                // Every unvisited non-Start room gets a Fog-of-War cover
                CreateFogOverlay(enc);

                // Only create lock barriers for rooms that actually have enemies AND doorways
                if (enc.Enemies.Count > 0 && enc.Doorways.Count > 0)
                {
                    CreateBarrierVisuals(enc);
                }

                _encounters.Add(enc);
            }
        }

        public bool IsEnemyAwake(Guid enemyId)
        {
            return _awakeEnemyIds.Contains(enemyId);
        }

        /// <summary>
        /// Hard-clamps the player inside the currently locked combat room's walkable interior
        /// so high-speed dashes or knockback can never phase past the 1-tile lockdown barriers.
        /// </summary>
        public void ClampPlayerInsideLockedRoom(RoguePlayer player, float halfCollider = 0.35f)
        {
            if (_disposed || player == null || player.IsDead)
            {
                return;
            }

            for (int i = 0; i < _encounters.Count; i++)
            {
                RoomEncounter enc = _encounters[i];
                if (!enc.IsLocked)
                {
                    continue;
                }

                RoomNode rm = enc.Room;
                float minX = rm.X + halfCollider + 0.01f;
                float maxX = rm.X + rm.Width - halfCollider - 0.01f;
                float minY = rm.Y + halfCollider + 0.01f;
                float maxY = rm.Y + rm.Height - halfCollider - 0.01f;

                if (minX > maxX) { minX = maxX = rm.X + (rm.Width * 0.5f); }
                if (minY > maxY) { minY = maxY = rm.Y + (rm.Height * 0.5f); }

                float clampedX = Mathf.Clamp(player.PositionX, minX, maxX);
                float clampedY = Mathf.Clamp(player.PositionY, minY, maxY);
                if (Mathf.Abs(clampedX - player.PositionX) > 0.0001f || Mathf.Abs(clampedY - player.PositionY) > 0.0001f)
                {
                    player.SetPosition(clampedX, clampedY);
                }

                return;
            }
        }

        public List<GridPos> GetUnvisitedCombatRoomCenters()
        {
            var result = new List<GridPos>();
            for (int i = 0; i < _encounters.Count; i++)
            {
                RoomEncounter enc = _encounters[i];
                if (!enc.IsCleared && enc.CountAliveEnemies() > 0)
                {
                    result.Add(enc.Room.Center);
                }
            }

            return result;
        }

        public int CountAllAliveEnemies(IReadOnlyList<Enemy> activeLoopEnemies)
        {
            var counted = new HashSet<Guid>();
            int alive = 0;
            if (activeLoopEnemies != null)
            {
                for (int i = 0; i < activeLoopEnemies.Count; i++)
                {
                    Enemy e = activeLoopEnemies[i];
                    if (e != null && !e.IsDead && counted.Add(e.Id)) alive++;
                }
            }

            for (int i = 0; i < _encounters.Count; i++)
            {
                List<Enemy> list = _encounters[i].Enemies;
                for (int j = 0; j < list.Count; j++)
                {
                    Enemy e = list[j];
                    if (e != null && !e.IsDead && counted.Add(e.Id)) alive++;
                }
            }

            return alive;
        }

        /// <summary>
        /// Marks all detected room doorways plus a 1-tile interior clearance buffer into
        /// <paramref name="occupiedCells"/> so props, chests, hazards, and altars never block entrances.
        /// </summary>
        public void ReserveDoorwaysAndBuffers(HashSet<GridPos> occupiedCells)
        {
            if (occupiedCells == null) return;
            foreach (GridPos d in _allDoorways)
            {
                occupiedCells.Add(d);
                occupiedCells.Add(new GridPos(d.X + 1, d.Y));
                occupiedCells.Add(new GridPos(d.X - 1, d.Y));
                occupiedCells.Add(new GridPos(d.X, d.Y + 1));
                occupiedCells.Add(new GridPos(d.X, d.Y - 1));
            }
        }

        public void Tick(
            float dt,
            RoguePlayer player,
            Action<Enemy> onWakeEnemy,
            Action<RoomNode, bool, int> onRoomLocked,
            Action<RoomNode, bool> onRoomCleared)
        {
            if (_disposed || player == null || player.IsDead)
            {
                return;
            }

            IsAnyRoomLocked = false;
            LockedRoomEnemiesRemaining = 0;
            IsLockedRoomBoss = false;

            float pulse = 0.72f + (0.28f * Mathf.Abs(Mathf.Sin(Time.time * 5.2f)));

            for (int i = 0; i < _encounters.Count; i++)
            {
                RoomEncounter enc = _encounters[i];

                // Animate living mist wisps while shrouded, or part & dissolve smoothly once visited
                UpdateRoomFogVisuals(enc, dt);

                if (enc.IsCleared)
                {
                    continue;
                }

                int alive = enc.CountAliveEnemies();

                if (!enc.IsVisited)
                {
                    // Reveal room as soon as player steps inside its interior
                    if (IsPlayerCommittedInside(enc.Room, player.PositionX, player.PositionY))
                    {
                        enc.IsVisited = true;

                        // Wake all sleeping enemies in this room
                        for (int e = 0; e < enc.Enemies.Count; e++)
                        {
                            Enemy enemy = enc.Enemies[e];
                            if (enemy != null && !enemy.IsDead && _awakeEnemyIds.Add(enemy.Id))
                            {
                                onWakeEnemy?.Invoke(enemy);
                            }
                        }

                        if (enc.IsBossRoom && alive > 0)
                        {
                            IsBossAwake = true;
                        }

                        // CRITICAL: ONLY lock if there are actually living enemies inside this room!
                        if (alive > 0 && enc.Doorways.Count > 0)
                        {
                            LockRoom(enc);
                            onRoomLocked?.Invoke(enc.Room, enc.IsBossRoom, alive);
                        }
                        else
                        {
                            enc.IsCleared = true;
                        }
                    }
                }
                else if (enc.IsLocked)
                {
                    if (alive <= 0)
                    {
                        UnlockRoom(enc);
                        enc.IsCleared = true;
                        onRoomCleared?.Invoke(enc.Room, enc.IsBossRoom);
                        continue;
                    }

                    IsAnyRoomLocked = true;
                    LockedRoomEnemiesRemaining = alive;
                    IsLockedRoomBoss = enc.IsBossRoom;

                    Color c = enc.IsBossRoom
                        ? new Color(1.0f, 0.55f, 0.22f, pulse)
                        : new Color(0.95f, 0.24f, 0.42f, pulse);
                    for (int b = 0; b < enc.BarrierRenderers.Count; b++)
                    {
                        if (enc.BarrierRenderers[b] != null)
                        {
                            enc.BarrierRenderers[b].color = c;
                        }
                    }
                }
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            for (int i = 0; i < _encounters.Count; i++)
            {
                if (_encounters[i].IsLocked)
                {
                    UnlockRoom(_encounters[i]);
                }
            }

            _encounters.Clear();
            _awakeEnemyIds.Clear();
        }

        private void LockRoom(RoomEncounter enc)
        {
            enc.IsLocked = true;
            for (int i = 0; i < enc.Doorways.Count; i++)
            {
                GridPos d = enc.Doorways[i];
                if (_floor.IsInBounds(d.X, d.Y))
                {
                    _floor.SetTile(d.X, d.Y, TileKind.Wall);
                }
            }

            for (int i = 0; i < enc.BarrierRenderers.Count; i++)
            {
                if (enc.BarrierRenderers[i] != null)
                {
                    enc.BarrierRenderers[i].gameObject.SetActive(true);
                }
            }
        }

        private void UnlockRoom(RoomEncounter enc)
        {
            enc.IsLocked = false;
            for (int i = 0; i < enc.Doorways.Count; i++)
            {
                GridPos d = enc.Doorways[i];
                if (_floor.IsInBounds(d.X, d.Y))
                {
                    _floor.SetTile(d.X, d.Y, TileKind.Floor);
                }
            }

            for (int i = 0; i < enc.BarrierRenderers.Count; i++)
            {
                if (enc.BarrierRenderers[i] != null)
                {
                    enc.BarrierRenderers[i].gameObject.SetActive(false);
                }
            }
        }

        private void CollectDoorways(RoomNode room, List<GridPos> targetList)
        {
            for (int x = room.X; x < room.X + room.Width; x++)
            {
                TryAddDoorway(x, room.Y - 1, targetList);
                TryAddDoorway(x, room.Y + room.Height, targetList);
            }

            for (int y = room.Y; y < room.Y + room.Height; y++)
            {
                TryAddDoorway(room.X - 1, y, targetList);
                TryAddDoorway(room.X + room.Width, y, targetList);
            }
        }

        private void TryAddDoorway(int x, int y, List<GridPos> targetList)
        {
            if (!_floor.IsInBounds(x, y) || !_floor.IsWalkable(x, y))
            {
                return;
            }

            var pos = new GridPos(x, y);
            _allDoorways.Add(pos);
            if (targetList != null && !targetList.Contains(pos))
            {
                targetList.Add(pos);
            }
        }

        private void CreateFogOverlay(RoomEncounter enc)
        {
            if (_worldRoot == null || _fogShroudSprite == null) return;
            RoomNode rm = enc.Room;
            float cx = rm.X + (rm.Width * 0.5f);
            float cy = rm.Y + (rm.Height * 0.5f);

            // Layer 1: Bayer-dithered dark shroud (soft pixel-art edge, no harsh flat rectangle)
            var shroudGo = new GameObject($"RoomFogShroud_{rm.X}_{rm.Y}");
            shroudGo.transform.SetParent(_worldRoot.transform, false);
            shroudGo.transform.position = new Vector3(cx, cy, 0.0f);
            shroudGo.transform.localScale = new Vector3(rm.Width + 0.8f, rm.Height + 0.8f, 1.0f);
            var ssr = shroudGo.AddComponent<SpriteRenderer>();
            ssr.sprite = _fogShroudSprite;
            ssr.color = enc.IsBossRoom
                ? new Color(0.09f, 0.03f, 0.11f, 0.92f)
                : new Color(0.04f, 0.06f, 0.12f, 0.90f);
            ssr.sortingOrder = 14;
            enc.FogShroudRenderer = ssr;

            // Layer 2: 3 drifting pixel-art mist wisps inside the shrouded room
            if (_fogMistSprite != null)
            {
                Vector2[] offsets =
                {
                    new Vector2(-rm.Width * 0.22f, rm.Height * 0.14f),
                    new Vector2(rm.Width * 0.20f, -rm.Height * 0.15f),
                    new Vector2(0.0f, 0.05f)
                };
                for (int w = 0; w < offsets.Length; w++)
                {
                    var wispGo = new GameObject($"RoomFogMist_{rm.X}_{rm.Y}_{w}");
                    wispGo.transform.SetParent(_worldRoot.transform, false);
                    Vector3 basePos = new Vector3(cx + offsets[w].x, cy + offsets[w].y, 0.0f);
                    wispGo.transform.position = basePos;
                    wispGo.transform.localScale = new Vector3(rm.Width * 0.55f, rm.Height * 0.48f, 1.0f);
                    var wsr = wispGo.AddComponent<SpriteRenderer>();
                    wsr.sprite = _fogMistSprite;
                    wsr.color = enc.IsBossRoom
                        ? new Color(0.45f, 0.14f, 0.42f, 0.26f)
                        : new Color(0.22f, 0.42f, 0.62f, 0.24f);
                    wsr.sortingOrder = 15;
                    enc.FogMistWisps.Add((wsr, basePos, (rm.X * 0.7f) + (w * 2.1f), 0.75f + (w * 0.25f)));
                }
            }

            // Layer 3: Subtle pulsing pixel-art Mystery / Boss Skull Sigil at room center
            Sprite sigil = enc.IsBossRoom ? _fogBossSigilSprite : (enc.Enemies.Count > 0 ? _fogCombatSigilSprite : null);
            if (sigil != null)
            {
                var sigGo = new GameObject($"RoomFogSigil_{rm.X}_{rm.Y}");
                sigGo.transform.SetParent(_worldRoot.transform, false);
                sigGo.transform.position = new Vector3(cx, cy, 0.0f);
                sigGo.transform.localScale = enc.IsBossRoom ? new Vector3(1.55f, 1.55f, 1.0f) : new Vector3(1.15f, 1.15f, 1.0f);
                var gsr = sigGo.AddComponent<SpriteRenderer>();
                gsr.sprite = sigil;
                gsr.color = enc.IsBossRoom
                    ? new Color(1.0f, 0.35f, 0.55f, 0.78f)
                    : new Color(0.45f, 0.85f, 1.0f, 0.65f);
                gsr.sortingOrder = 16;
                enc.FogSigilRenderer = gsr;
            }
        }

        private static void UpdateRoomFogVisuals(RoomEncounter enc, float dt)
        {
            if (enc.FogShroudRenderer == null) return;

            if (!enc.IsVisited)
            {
                // Gentle living drift on mist wisps + breathing sigil
                float t = Time.time;
                for (int w = 0; w < enc.FogMistWisps.Count; w++)
                {
                    (SpriteRenderer r, Vector3 basePos, float phase, float spd) = enc.FogMistWisps[w];
                    if (r == null) continue;
                    float dx = Mathf.Sin((t * spd) + phase) * 0.45f;
                    float dy = Mathf.Cos((t * spd * 0.7f) + phase) * 0.22f;
                    r.transform.position = new Vector3(basePos.x + dx, basePos.y + dy, 0.0f);
                    float a = (enc.IsBossRoom ? 0.24f : 0.20f) + (0.08f * Mathf.Sin((t * 1.4f) + phase));
                    Color cur = r.color;
                    r.color = new Color(cur.r, cur.g, cur.b, a);
                }

                if (enc.FogSigilRenderer != null)
                {
                    float pulse = 0.45f + (0.40f * Mathf.Abs(Mathf.Sin(t * (enc.IsBossRoom ? 3.2f : 2.0f))));
                    Color sc = enc.FogSigilRenderer.color;
                    enc.FogSigilRenderer.color = new Color(sc.r, sc.g, sc.b, pulse);
                }

                return;
            }

            if (enc.FogAlpha <= 0.0f) return;

            // Dramatic parting reveal animation when player enters room
            enc.FogAlpha = Math.Max(0.0f, enc.FogAlpha - (dt * 2.3f));
            float aNorm = enc.FogAlpha;

            Color shCol = enc.FogShroudRenderer.color;
            enc.FogShroudRenderer.color = new Color(shCol.r, shCol.g, shCol.b, 0.90f * aNorm);
            if (aNorm <= 0.01f) enc.FogShroudRenderer.gameObject.SetActive(false);

            for (int w = 0; w < enc.FogMistWisps.Count; w++)
            {
                (SpriteRenderer r, Vector3 basePos, float phase, float spd) = enc.FogMistWisps[w];
                if (r == null) continue;
                float expand = 1.0f + ((1.0f - aNorm) * 0.35f);
                r.transform.localScale = new Vector3(enc.Room.Width * 0.55f * expand, enc.Room.Height * 0.48f * expand, 1.0f);
                Color wc = r.color;
                r.color = new Color(wc.r, wc.g, wc.b, 0.28f * aNorm);
                if (aNorm <= 0.01f) r.gameObject.SetActive(false);
            }

            if (enc.FogSigilRenderer != null)
            {
                Color gc = enc.FogSigilRenderer.color;
                enc.FogSigilRenderer.color = new Color(gc.r, gc.g, gc.b, aNorm);
                if (aNorm <= 0.01f) enc.FogSigilRenderer.gameObject.SetActive(false);
            }
        }

        private void CreateBarrierVisuals(RoomEncounter enc)
        {
            if (_worldRoot == null) return;
            for (int i = 0; i < enc.Doorways.Count; i++)
            {
                GridPos d = enc.Doorways[i];
                bool isHorizontalDoor = d.Y == enc.Room.Y - 1 || d.Y == enc.Room.Y + enc.Room.Height;
                var go = new GameObject($"RoomBarrier_{d.X}_{d.Y}");
                go.transform.SetParent(_worldRoot.transform, false);
                go.transform.position = new Vector3(d.X + 0.5f, d.Y + 0.5f, 0.0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = isHorizontalDoor ? _barrierHorizSprite : _barrierVertSprite;
                sr.sortingOrder = 12;
                go.SetActive(false);
                enc.BarrierRenderers.Add(sr);
            }
        }

        private static bool IsInsideRoom(RoomNode rm, float wx, float wy)
        {
            return wx >= rm.X && wx < rm.X + rm.Width && wy >= rm.Y && wy < rm.Y + rm.Height;
        }

        private static bool IsPlayerCommittedInside(RoomNode rm, float wx, float wy)
        {
            float marginX = rm.Width >= 5 ? 0.75f : 0.30f;
            float marginY = rm.Height >= 5 ? 0.75f : 0.30f;
            return wx >= rm.X + marginX &&
                   wx <= rm.X + rm.Width - marginX &&
                   wy >= rm.Y + marginY &&
                   wy <= rm.Y + rm.Height - marginY;
        }

        private void BuildSprites()
        {
            _barrierHorizSprite = CreateEnergyGateSprite(horizontal: true);
            _barrierVertSprite = CreateEnergyGateSprite(horizontal: false);
            _fogShroudSprite = CreateDitheredFogShroudSprite();
            _fogMistSprite = CreatePixelMistWispSprite();
            _fogCombatSigilSprite = CreatePixelSigilSprite(isBoss: false);
            _fogBossSigilSprite = CreatePixelSigilSprite(isBoss: true);
        }

        private static Sprite CreateDitheredFogShroudSprite()
        {
            const int sz = 48;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            int[,] bayer4 =
            {
                { 0, 8, 2, 10 },
                { 12, 4, 14, 6 },
                { 3, 11, 1, 9 },
                { 15, 7, 13, 5 }
            };

            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    int edgeDist = Math.Min(Math.Min(x, sz - 1 - x), Math.Min(y, sz - 1 - y));
                    float t = Mathf.Clamp01(edgeDist / 7.0f);
                    float threshold = (bayer4[y & 3, x & 3] + 0.5f) / 16.0f;
                    float alpha = t >= 1.0f ? 1.0f : (t > threshold ? 0.92f : (t > threshold * 0.5f ? 0.42f : 0.0f));
                    tex.SetPixel(x, y, new Color(1.0f, 1.0f, 1.0f, alpha));
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), sz);
        }

        private static Sprite CreatePixelMistWispSprite()
        {
            const int sz = 32;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            Vector2[] puffs =
            {
                new Vector2(10, 16), new Vector2(16, 18), new Vector2(22, 15),
                new Vector2(14, 13), new Vector2(19, 13)
            };
            float[] radii = { 7.5f, 8.5f, 7.0f, 6.5f, 6.0f };

            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float best = 0.0f;
                    for (int p = 0; p < puffs.Length; p++)
                    {
                        float d = Vector2.Distance(new Vector2(x, y), puffs[p]) / radii[p];
                        if (d < 1.0f)
                        {
                            float step = d < 0.45f ? 0.95f : (d < 0.78f ? 0.55f : 0.25f);
                            if (step > best) best = step;
                        }
                    }

                    // Crisp horizontal pixel scanline texture for stylized mist
                    if ((y & 1) == 1) best *= 0.75f;
                    tex.SetPixel(x, y, new Color(1.0f, 1.0f, 1.0f, best));
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), sz);
        }

        private static Sprite CreatePixelSigilSprite(bool isBoss)
        {
            // 12x12 crisp pixel-art icon: Boss Horned Skull vs Combat Diamond "?"
            string[] pattern = isBoss
                ? new[]
                {
                    "..#......#..",
                    ".###....###.",
                    "..########..",
                    ".##########.",
                    ".##..##..##.",
                    ".##..##..##.",
                    ".##########.",
                    "..########..",
                    "...#.##.#...",
                    "...#.##.#...",
                    "....####....",
                    "............"
                }
                : new[]
                {
                    ".....##.....",
                    "....####....",
                    "...##..##...",
                    "..##.##.##..",
                    ".##....#.##.",
                    "##....##..##",
                    "##...##...##",
                    ".##..#...##.",
                    "..##....##..",
                    "...##..##...",
                    "....####....",
                    ".....##....."
                };

            int sz = pattern.Length;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < sz; y++)
            {
                string row = pattern[sz - 1 - y];
                for (int x = 0; x < sz; x++)
                {
                    bool on = x < row.Length && row[x] == '#';
                    tex.SetPixel(x, y, on ? Color.white : new Color(0, 0, 0, 0));
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 12.0f);
        }

        private static Sprite CreateEnergyGateSprite(bool horizontal)
        {
            const int sz = 16;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            Color clear = new Color(0, 0, 0, 0);
            Color metal = new Color(0.22f, 0.26f, 0.36f, 1.0f);
            Color core = new Color(1.0f, 0.92f, 0.96f, 0.95f);
            Color glow = new Color(1.0f, 0.35f, 0.45f, 0.72f);

            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    int mainAxis = horizontal ? x : y;
                    int crossAxis = horizontal ? y : x;

                    Color c = clear;
                    if (mainAxis <= 1 || mainAxis >= sz - 2)
                    {
                        c = (crossAxis >= 3 && crossAxis <= sz - 4) ? metal : clear;
                    }
                    else if (crossAxis == 7 || crossAxis == 8)
                    {
                        c = core;
                    }
                    else if (crossAxis == 5 || crossAxis == 6 || crossAxis == 9 || crossAxis == 10)
                    {
                        c = (mainAxis % 4 == 0) ? core : glow;
                    }

                    tex.SetPixel(x, y, c);
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 16.0f);
        }
    }
#endif
}
