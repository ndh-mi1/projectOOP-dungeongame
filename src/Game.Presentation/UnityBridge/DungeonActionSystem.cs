using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Entities;
using Game.Core.Loop;
using Game.Core.ValueObjects;
using Game.Core.World;

#if UNITY_5_3_OR_NEWER
using UnityEngine;
#endif

namespace Game.Presentation.UnityBridge
{
#if UNITY_5_3_OR_NEWER
    /// <summary>
    /// Pooled real-time projectile (player elemental spells, enemy frost bolts/arrows, boss crystal barrages).
    /// </summary>
    public sealed class ActiveProjectile : IPoolable
    {
        public bool FromPlayer { get; private set; }
        public DamageType Element { get; private set; }
        public int Damage { get; private set; }
        public float WorldX { get; private set; }
        public float WorldY { get; private set; }
        public float VelX { get; private set; }
        public float VelY { get; private set; }
        public float Radius { get; private set; }
        public float RemainingLife { get; private set; }
        public float SizePx { get; private set; }
        public Color Color { get; private set; }
        public bool IsDead { get; private set; }

        public void Configure(
            bool fromPlayer,
            DamageType element,
            int damage,
            float x,
            float y,
            float dirX,
            float dirY,
            float speed,
            float radius,
            float lifeSeconds,
            float sizePx,
            Color color)
        {
            FromPlayer = fromPlayer;
            Element = element;
            Damage = damage;
            WorldX = x;
            WorldY = y;
            VelX = dirX * speed;
            VelY = dirY * speed;
            Radius = radius;
            RemainingLife = lifeSeconds;
            SizePx = sizePx;
            Color = color;
            IsDead = false;
        }

        public void Advance(float dt)
        {
            WorldX += VelX * dt;
            WorldY += VelY * dt;
            RemainingLife -= dt;
            if (RemainingLife <= 0.0f)
            {
                IsDead = true;
            }
        }

        public void Kill()
        {
            IsDead = true;
        }

        public void OnSpawn()
        {
            IsDead = false;
        }

        public void OnDespawn()
        {
            IsDead = true;
            RemainingLife = 0.0f;
        }
    }

    /// <summary>
    /// Handles pooled projectiles, combo counter, enemy overhead HP/status bars, and crisp pixel-art minimap.
    /// Keeps <see cref="DungeonRunController"/> modular and avoids per-frame GameObject churn.
    /// </summary>
    public sealed class DungeonActionSystem : IDisposable
    {
        private readonly ObjectPool<ActiveProjectile> _projectilePool;
        private readonly List<ActiveProjectile> _projectiles = new List<ActiveProjectile>();

        private Texture2D _pixelTex;
        private Texture2D _texFireball;
        private Texture2D _texFrostLance;
        private Texture2D _texLightningOrb;
        private Texture2D _texPoisonBolt;
        private Texture2D _texCrosshair;
        private GUIStyle _comboStyle;
        private GUIStyle _miniLabelStyle;
        private bool _stylesReady;
        private bool _disposed;

        public int ComboCount { get; private set; }
        public float ComboTimer { get; private set; }
        public int ActiveProjectileCount => _projectiles.Count;

        public DungeonActionSystem()
        {
            _projectilePool = ObjectPoolFactory.CreatePoolable(() => new ActiveProjectile(), initialCapacity: 32, maxCapacity: 160);
        }

        public void RegisterComboHit()
        {
            ComboCount++;
            ComboTimer = 3.2f;
        }

        public void SpawnProjectile(
            bool fromPlayer,
            DamageType element,
            int damage,
            float x,
            float y,
            float dirX,
            float dirY,
            float speed,
            float radius = 0.48f,
            float lifeSeconds = 2.4f,
            float sizePx = 14.0f,
            Color? colorOverride = null)
        {
            if (_disposed) return;

            float len = Mathf.Sqrt((dirX * dirX) + (dirY * dirY));
            if (len < 0.001f)
            {
                dirX = 0.0f;
                dirY = -1.0f;
            }
            else
            {
                dirX /= len;
                dirY /= len;
            }

            ActiveProjectile p = _projectilePool.Rent();
            Color c = colorOverride ?? ResolveElementColor(element);
            p.Configure(fromPlayer, element, damage, x, y, dirX, dirY, speed, radius, lifeSeconds, sizePx, c);
            _projectiles.Add(p);
        }

        public void Update(
            float dt,
            Floor floor,
            RoguePlayer player,
            IReadOnlyList<Enemy> enemies,
            Action<ActiveProjectile, Enemy> onPlayerProjectileHitEnemy,
            Action<ActiveProjectile, GridPos> onPlayerProjectileHitTile,
            Action<ActiveProjectile> onEnemyProjectileHitPlayer)
        {
            if (_disposed || dt <= 0.0f) return;

            if (ComboTimer > 0.0f)
            {
                ComboTimer = Math.Max(0.0f, ComboTimer - dt);
                if (ComboTimer <= 0.0f)
                {
                    ComboCount = 0;
                }
            }

            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                ActiveProjectile p = _projectiles[i];
                p.Advance(dt);

                int tx = (int)Math.Floor(p.WorldX);
                int ty = (int)Math.Floor(p.WorldY);
                if (floor != null && (!floor.IsInBounds(tx, ty) || floor.GetTile(tx, ty).Type == TileType.Wall))
                {
                    if (p.FromPlayer)
                    {
                        onPlayerProjectileHitTile?.Invoke(p, new GridPos(tx, ty));
                    }

                    p.Kill();
                }
                else if (p.FromPlayer && floor != null && floor.IsInBounds(tx, ty))
                {
                    TileType tileType = floor.GetTile(tx, ty).Type;
                    if ((p.Element == DamageType.Ice && tileType == TileType.Lava) ||
                        (p.Element == DamageType.Lightning && tileType == TileType.Water))
                    {
                        onPlayerProjectileHitTile?.Invoke(p, new GridPos(tx, ty));
                        p.Kill();
                    }
                }

                if (!p.IsDead && p.FromPlayer && enemies != null)
                {
                    float rSq = p.Radius * p.Radius;
                    for (int e = 0; e < enemies.Count; e++)
                    {
                        Enemy enemy = enemies[e];
                        if (enemy.IsDead) continue;
                        float dx = enemy.PositionX - p.WorldX;
                        float dy = enemy.PositionY - p.WorldY;
                        if ((dx * dx) + (dy * dy) <= rSq)
                        {
                            onPlayerProjectileHitEnemy?.Invoke(p, enemy);
                            p.Kill();
                            break;
                        }
                    }
                }
                else if (!p.IsDead && !p.FromPlayer && player != null && !player.IsDead)
                {
                    float rSq = p.Radius * p.Radius;
                    float dx = player.PositionX - p.WorldX;
                    float dy = player.PositionY - p.WorldY;
                    if ((dx * dx) + (dy * dy) <= rSq)
                    {
                        onEnemyProjectileHitPlayer?.Invoke(p);
                        p.Kill();
                    }
                }

                if (p.IsDead)
                {
                    _projectiles.RemoveAt(i);
                    _projectilePool.Return(p);
                }
            }
        }

        public void DrawProjectilesAndOverheadBars(
            Camera cam,
            Font font,
            IReadOnlyList<Enemy> enemies,
            Dictionary<Guid, StatusEffectManager> enemyEffects,
            BossEnemy activeBoss)
        {
            if (_disposed || cam == null) return;
            EnsureStyles(font);

            Color prev = GUI.color;

            // 1. Draw crisp PixelLab projectile sprites rotated along flight direction
            for (int i = 0; i < _projectiles.Count; i++)
            {
                ActiveProjectile p = _projectiles[i];
                if (!TryWorldToGui(cam, p.WorldX, p.WorldY, out Vector2 pt)) continue;

                Texture2D tex = ResolveProjectileTexture(p.Element);
                if (tex != null)
                {
                    float sz = p.SizePx * 1.95f;
                    float angleDeg = -Mathf.Atan2(p.VelY, p.VelX) * Mathf.Rad2Deg;
                    Matrix4x4 prevMatrix = GUI.matrix;
                    GUIUtility.RotateAroundPivot(angleDeg, pt);
                    GUI.color = p.FromPlayer ? Color.white : p.Color;
                    GUI.DrawTexture(new Rect(pt.x - (sz * 0.5f), pt.y - (sz * 0.5f), sz, sz), tex, ScaleMode.ScaleToFit);
                    GUI.matrix = prevMatrix;
                }
                else
                {
                    float outer = p.SizePx;
                    GUI.color = p.Color;
                    GUI.DrawTexture(new Rect(pt.x - (outer * 0.5f), pt.y - (outer * 0.5f), outer, outer), _pixelTex);
                }
            }

            // 1b. Draw crisp pixel-art crystal crosshair at mouse cursor
            if (_texCrosshair != null)
            {
                Vector2 mPos = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
                bool hoveringEnemy = false;
                if (enemies != null)
                {
                    for (int i = 0; i < enemies.Count; i++)
                    {
                        if (!enemies[i].IsDead && TryWorldToGui(cam, enemies[i].PositionX, enemies[i].PositionY + 0.35f, out Vector2 ep))
                        {
                            if ((ep - mPos).sqrMagnitude <= 1150.0f)
                            {
                                hoveringEnemy = true;
                                break;
                            }
                        }
                    }
                }

                float cSize = hoveringEnemy ? 30.0f : 26.0f;
                GUI.color = hoveringEnemy ? new Color(1.0f, 0.35f, 0.38f, 0.95f) : new Color(0.75f, 0.96f, 1.0f, 0.88f);
                GUI.DrawTexture(new Rect(mPos.x - cSize * 0.5f, mPos.y - cSize * 0.5f, cSize, cSize), _texCrosshair, ScaleMode.ScaleToFit);
            }

            // 2. Draw compact overhead HP & Status bars on wounded/status-affected enemies
            if (enemies != null)
            {
                for (int i = 0; i < enemies.Count; i++)
                {
                    Enemy enemy = enemies[i];
                    if (enemy.IsDead || enemy == activeBoss) continue;

                    bool hasStatus = enemyEffects != null &&
                                     enemyEffects.TryGetValue(enemy.Id, out StatusEffectManager mgr) &&
                                     mgr.ActiveEffects.Count > 0;
                    bool damaged = enemy.CurrentHealth < enemy.MaxHealth;
                    if (!damaged && !hasStatus) continue;

                    if (!TryWorldToGui(cam, enemy.PositionX, enemy.PositionY + 0.92f, out Vector2 pt)) continue;

                    float barW = 42.0f;
                    float barH = 6.0f;
                    float ratio = enemy.MaxHealth > 0 ? Mathf.Clamp01((float)enemy.CurrentHealth / enemy.MaxHealth) : 0.0f;

                    GUI.color = new Color(0.05f, 0.05f, 0.08f, 0.88f);
                    GUI.DrawTexture(new Rect(pt.x - barW * 0.5f - 1, pt.y - 1, barW + 2, barH + 2), _pixelTex);

                    GUI.color = new Color(0.88f, 0.20f, 0.24f, 1.0f);
                    GUI.DrawTexture(new Rect(pt.x - barW * 0.5f, pt.y, barW * ratio, barH), _pixelTex);

                    if (hasStatus)
                    {
                        StatusEffect first = enemyEffects[enemy.Id].ActiveEffects[0];
                        GUI.color = ResolveStatusColor(first.EffectType);
                        GUI.Label(new Rect(pt.x - 40, pt.y - 17, 80, 16), first.EffectType.ToString().ToUpperInvariant(), _miniLabelStyle);
                    }
                }
            }

            // 3. Draw Combo counter on mid-right when Combo >= 2
            if (ComboCount >= 2 && ComboTimer > 0.0f)
            {
                float alpha = Mathf.Clamp01(ComboTimer);
                string tier = ComboCount >= 8 ? "UNSTOPPABLE!" : (ComboCount >= 5 ? "BLAZING!" : "COMBO!");
                GUI.color = new Color(1.0f, ComboCount >= 5 ? 0.65f : 0.92f, 0.28f, alpha);
                GUI.Label(new Rect(Screen.width - 210, 88, 196, 40), $"{ComboCount} HIT  {tier}", _comboStyle);
            }

            GUI.color = prev;
        }

        public void DrawMinimap(
            Floor floor,
            RoguePlayer player,
            IReadOnlyList<Enemy> enemies,
            BossEnemy activeBoss,
            IReadOnlyList<GridPos> chests,
            GridPos? merchantPos,
            IReadOnlyList<GridPos> unclearedRooms = null)
        {
            if (_disposed || floor == null || player == null) return;
            EnsureStyles(null);

            const float cellPx = 3.2f;
            float mapW = floor.Width * cellPx;
            float mapH = floor.Height * cellPx;
            float pad = 8.0f;
            float ox = Screen.width - mapW - pad - 14.0f;
            float oy = Screen.height - mapH - pad - 14.0f;

            Color prev = GUI.color;
            Rect frame = new Rect(ox - pad, oy - pad, mapW + pad * 2, mapH + pad * 2);
            GUI.color = new Color(0.02f, 0.03f, 0.05f, 0.96f);
            GUI.DrawTexture(new Rect(frame.x - 2, frame.y - 2, frame.width + 4, frame.height + 4), _pixelTex);
            GUI.color = new Color(0.24f, 0.36f, 0.56f, 0.95f);
            GUI.DrawTexture(new Rect(frame.x - 1, frame.y - 1, frame.width + 2, frame.height + 2), _pixelTex);
            GUI.color = new Color(0.05f, 0.07f, 0.12f, 0.90f);
            GUI.DrawTexture(frame, _pixelTex);

            for (int x = 0; x < floor.Width; x++)
            {
                for (int y = 0; y < floor.Height; y++)
                {
                    TileType t = floor.GetTile(x, y).Type;
                    if (t == TileType.Wall || t == TileType.Void) continue;

                    if (t == TileType.Water) GUI.color = new Color(0.20f, 0.65f, 0.95f, 0.85f);
                    else if (t == TileType.Lava) GUI.color = new Color(0.95f, 0.35f, 0.12f, 0.90f);
                    else if (t == TileType.Basalt) GUI.color = new Color(0.55f, 0.60f, 0.68f, 0.90f);
                    else GUI.color = new Color(0.28f, 0.33f, 0.44f, 0.85f);

                    float py = oy + ((floor.Height - 1 - y) * cellPx);
                    GUI.DrawTexture(new Rect(ox + (x * cellPx), py, cellPx, cellPx), _pixelTex);
                }
            }

            // Uncleared / fogged combat room beacons (pulsing amber) so player always knows where remaining enemies are
            if (unclearedRooms != null)
            {
                float beaconPulse = 0.60f + (0.40f * Mathf.Abs(Mathf.Sin(Time.time * 4.0f)));
                Color beaconCol = new Color(1.0f, 0.65f, 0.20f, beaconPulse);
                for (int i = 0; i < unclearedRooms.Count; i++)
                {
                    DrawMapDot(ox, oy, floor.Height, cellPx, unclearedRooms[i].X, unclearedRooms[i].Y, 6.5f, beaconCol);
                }
            }

            // Exit Stairs (bright gold)
            DrawMapDot(ox, oy, floor.Height, cellPx, floor.ExitPosition.X, floor.ExitPosition.Y, 6.0f, new Color(1.0f, 0.88f, 0.20f, 1.0f));

            // Merchant (green)
            if (merchantPos.HasValue)
            {
                DrawMapDot(ox, oy, floor.Height, cellPx, merchantPos.Value.X, merchantPos.Value.Y, 5.0f, new Color(0.30f, 0.95f, 0.45f, 1.0f));
            }

            // Treasure Chests (orange)
            if (chests != null)
            {
                for (int i = 0; i < chests.Count; i++)
                {
                    DrawMapDot(ox, oy, floor.Height, cellPx, chests[i].X, chests[i].Y, 5.0f, new Color(1.0f, 0.62f, 0.18f, 1.0f));
                }
            }

            // Enemies (red) & Boss (magenta)
            if (enemies != null)
            {
                for (int i = 0; i < enemies.Count; i++)
                {
                    Enemy e = enemies[i];
                    if (e.IsDead) continue;
                    bool isBoss = e == activeBoss;
                    DrawMapDot(
                        ox, oy, floor.Height, cellPx,
                        e.PositionX, e.PositionY,
                        isBoss ? 7.5f : 4.5f,
                        isBoss ? new Color(0.95f, 0.25f, 1.0f, 1.0f) : new Color(0.95f, 0.24f, 0.28f, 1.0f));
                }
            }

            // Player (bright cyan)
            DrawMapDot(ox, oy, floor.Height, cellPx, player.PositionX, player.PositionY, 6.5f, new Color(0.35f, 0.98f, 1.0f, 1.0f));

            GUI.color = prev;
        }

        public void ClearProjectiles()
        {
            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                _projectilePool.Return(_projectiles[i]);
            }

            _projectiles.Clear();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            ClearProjectiles();
        }

        private void DrawMapDot(float ox, float oy, int mapH, float cellPx, float wx, float wy, float size, Color color)
        {
            GUI.color = color;
            float px = ox + (wx * cellPx) - (size * 0.5f);
            float py = oy + ((mapH - wy) * cellPx) - (size * 0.5f);
            GUI.DrawTexture(new Rect(px, py, size, size), _pixelTex);
        }

        private static bool TryWorldToGui(Camera cam, float wx, float wy, out Vector2 guiPoint)
        {
            Vector3 sp = cam.WorldToScreenPoint(new Vector3(wx, wy, 0.0f));
            if (sp.z < 0.0f)
            {
                guiPoint = Vector2.zero;
                return false;
            }

            guiPoint = new Vector2(sp.x, Screen.height - sp.y);
            return true;
        }

        private static Color ResolveElementColor(DamageType type)
        {
            switch (type)
            {
                case DamageType.Fire: return new Color(1.0f, 0.45f, 0.14f, 1.0f);
                case DamageType.Ice: return new Color(0.40f, 0.90f, 1.0f, 1.0f);
                case DamageType.Lightning: return new Color(1.0f, 0.95f, 0.30f, 1.0f);
                case DamageType.Poison: return new Color(0.45f, 0.95f, 0.35f, 1.0f);
                default: return new Color(0.95f, 0.85f, 0.72f, 1.0f);
            }
        }

        private static Color ResolveStatusColor(StatusEffectType type)
        {
            switch (type)
            {
                case StatusEffectType.Burn: return new Color(1.0f, 0.48f, 0.18f, 1.0f);
                case StatusEffectType.Poison: return new Color(0.48f, 0.95f, 0.38f, 1.0f);
                case StatusEffectType.Freeze: return new Color(0.45f, 0.92f, 1.0f, 1.0f);
                default: return Color.white;
            }
        }

        private Texture2D ResolveProjectileTexture(DamageType element)
        {
            switch (element)
            {
                case DamageType.Fire: return _texFireball;
                case DamageType.Ice: return _texFrostLance;
                case DamageType.Lightning: return _texLightningOrb;
                case DamageType.Poison: return _texPoisonBolt;
                default: return _texFrostLance;
            }
        }

        private void EnsureStyles(Font font)
        {
            if (_stylesReady) return;

            _pixelTex = new Texture2D(1, 1);
            _pixelTex.SetPixel(0, 0, Color.white);
            _pixelTex.Apply();

            _texFireball = LoadCrisp("Art/Vfx/fx_fireball");
            _texFrostLance = LoadCrisp("Art/Vfx/fx_frost_lance");
            _texLightningOrb = LoadCrisp("Art/Vfx/fx_lightning_orb");
            _texPoisonBolt = LoadCrisp("Art/Vfx/fx_poison_bolt");
            _texCrosshair = LoadCrisp("Art/UI/ui_crosshair");

            _comboStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleRight,
                fontSize = 26,
                fontStyle = FontStyle.Bold
            };
            _comboStyle.normal.textColor = Color.white;

            _miniLabelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 13,
                fontStyle = FontStyle.Bold
            };
            _miniLabelStyle.normal.textColor = Color.white;

            if (font != null)
            {
                _comboStyle.font = font;
                _miniLabelStyle.font = font;
            }

            _stylesReady = true;
        }

        private static Texture2D LoadCrisp(string path)
        {
            Texture2D tex = Resources.Load<Texture2D>(path);
            if (tex != null) tex.filterMode = FilterMode.Point;
            return tex;
        }
    }
#endif
}
