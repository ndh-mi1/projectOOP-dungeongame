using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Contracts;
using Game.Core.Events;
using Game.Core.Loop;
using Game.Core.ValueObjects;

#if UNITY_5_3_OR_NEWER
using UnityEngine;
#endif

namespace Game.Presentation.UnityBridge
{
#if UNITY_5_3_OR_NEWER
    /// <summary>
    /// Pooled floating combat number (zero GC churn via <see cref="ObjectPool{T}"/>).
    /// </summary>
    public sealed class FloatingDamageNumber : IPoolable
    {
        public string Text { get; private set; } = string.Empty;
        public float WorldX { get; private set; }
        public float WorldY { get; private set; }
        public float Elapsed { get; private set; }
        public float Duration { get; private set; }
        public bool IsCritical { get; private set; }
        public Color Color { get; private set; }

        public bool IsFinished => Elapsed >= Duration;

        public void Configure(string text, float x, float y, Color color, bool isCritical, float duration = 0.72f)
        {
            Text = text;
            WorldX = x;
            WorldY = y;
            Color = color;
            IsCritical = isCritical;
            Duration = duration;
            Elapsed = 0.0f;
        }

        public void Advance(float dt)
        {
            Elapsed += dt;
            WorldY += (IsCritical ? 1.35f : 0.95f) * dt;
        }

        public void OnSpawn()
        {
            Elapsed = 0.0f;
        }

        public void OnDespawn()
        {
            Text = string.Empty;
            Elapsed = 0.0f;
            Duration = 0.0f;
            IsCritical = false;
        }
    }

    /// <summary>
    /// Pooled lightweight screen-projected world FX cue (shockwaves, sparks, smoke, ice shards, solidify warning, telegraphs).
    /// Drawn without allocating per-frame GameObjects.
    /// </summary>
    public sealed class WorldVisualCue : IPoolable
    {
        public string Kind { get; private set; } = string.Empty;
        public float WorldX { get; private set; }
        public float WorldY { get; private set; }
        public float VelocityX { get; private set; }
        public float VelocityY { get; private set; }
        public float SizePx { get; private set; }
        public float Elapsed { get; private set; }
        public float Duration { get; private set; }
        public Color Color { get; private set; }

        public bool IsFinished => Elapsed >= Duration;

        public void Configure(string kind, float x, float y, float vx, float vy, float sizePx, Color color, float duration)
        {
            Kind = kind;
            WorldX = x;
            WorldY = y;
            VelocityX = vx;
            VelocityY = vy;
            SizePx = sizePx;
            Color = color;
            Duration = Math.Max(0.05f, duration);
            Elapsed = 0.0f;
        }

        public void Advance(float dt)
        {
            Elapsed += dt;
            WorldX += VelocityX * dt;
            WorldY += VelocityY * dt;
        }

        public void OnSpawn()
        {
            Elapsed = 0.0f;
        }

        public void OnDespawn()
        {
            Kind = string.Empty;
            Elapsed = 0.0f;
            Duration = 0.0f;
        }
    }

    /// <summary>
    /// Unified Presentation-layer Game Feel &amp; Elemental Reaction Feedback coordinator.
    /// Reuses <see cref="ObjectPool{T}"/> and subscribes directly to <see cref="IGameEventBus"/>
    /// without modifying any <c>Game.Core</c> gameplay rules.
    /// </summary>
    public sealed class DungeonFeelFeedback : IDisposable
    {
        private const int AmbientParticleCount = 22;

        private readonly IGameEventBus _eventBus;
        private readonly Action<ReactionType> _onReactionAudio;
        private readonly Action _onEnemyDeathAudio;
        private readonly Action<ReactionType, float, float> _onReactionVisual;
        private readonly ObjectPool<FloatingDamageNumber> _damagePool;
        private readonly ObjectPool<WorldVisualCue> _cuePool;
        private readonly List<FloatingDamageNumber> _activeNumbers = new List<FloatingDamageNumber>();
        private readonly List<WorldVisualCue> _activeCues = new List<WorldVisualCue>();
        private readonly List<GridPos> _activeElectrocuteChain = new List<GridPos>();
        private float _electrocuteChainTimer;

        private readonly Vector2[] _ambientPos = new Vector2[AmbientParticleCount];
        private readonly float[] _ambientSpeed = new float[AmbientParticleCount];
        private readonly float[] _ambientPhase = new float[AmbientParticleCount];

        private Texture2D _pixelTex;
        private GUIStyle _normalDmgStyle;
        private GUIStyle _critDmgStyle;
        private GUIStyle _shadowStyle;
        private bool _stylesReady;
        private bool _disposed;
        private ReactionTriggeredEvent _lastHandledReaction;

        public string ReactionBannerTitle { get; private set; } = string.Empty;
        public string ReactionBannerSubtitle { get; private set; } = string.Empty;
        public Color ReactionBannerColor { get; private set; } = Color.white;
        public float ReactionBannerTimer { get; private set; }
        public int TotalReactionsTriggered { get; private set; }

        public DungeonFeelFeedback(
            IGameEventBus eventBus,
            Action<ReactionType> onReactionAudio,
            Action onEnemyDeathAudio,
            Action<ReactionType, float, float> onReactionVisual = null)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _onReactionAudio = onReactionAudio;
            _onEnemyDeathAudio = onEnemyDeathAudio;
            _onReactionVisual = onReactionVisual;

            _damagePool = ObjectPoolFactory.CreatePoolable(() => new FloatingDamageNumber(), initialCapacity: 24, maxCapacity: 96);
            _cuePool = ObjectPoolFactory.CreatePoolable(() => new WorldVisualCue(), initialCapacity: 64, maxCapacity: 256);

            _eventBus.Subscribe<ReactionTriggeredEvent>(HandleReactionTriggered);
            _eventBus.Subscribe<EnemyKilledEvent>(HandleEnemyKilled);

            for (int i = 0; i < AmbientParticleCount; i++)
            {
                _ambientPos[i] = new Vector2(UnityEngine.Random.value, UnityEngine.Random.value);
                _ambientSpeed[i] = UnityEngine.Random.Range(0.015f, 0.045f);
                _ambientPhase[i] = UnityEngine.Random.Range(0.0f, 6.28f);
            }
        }

        public void SpawnDamageNumber(int amount, float worldX, float worldY, DamageType damageType, bool isCritical, bool isShatter = false)
        {
            if (_disposed || amount <= 0) return;

            FloatingDamageNumber num = _damagePool.Rent();
            Color c = isShatter ? new Color(0.55f, 0.95f, 1.0f, 1.0f) : ResolveElementColor(damageType, isCritical);
            string text = isShatter ? $"SHATTER -{amount}!" : (isCritical ? $"-{amount}!" : $"-{amount}");
            float jitterX = UnityEngine.Random.Range(-0.22f, 0.22f);
            num.Configure(text, worldX + jitterX, worldY + 0.55f, c, isCritical || isShatter, duration: isCritical || isShatter ? 0.90f : 0.68f);
            _activeNumbers.Add(num);

            // Spawn crisp hit sparks
            int sparks = isCritical || isShatter ? 7 : 4;
            for (int i = 0; i < sparks; i++)
            {
                float angle = (i / (float)sparks) * 6.28f + UnityEngine.Random.Range(-0.25f, 0.25f);
                float spd = UnityEngine.Random.Range(1.2f, isCritical ? 3.0f : 2.1f);
                SpawnCue("spark", worldX, worldY + 0.2f, Mathf.Cos(angle) * spd, Mathf.Sin(angle) * spd, isCritical ? 7.0f : 5.0f, c, 0.28f);
            }
        }

        public void SpawnTelegraphPulse(float worldX, float worldY, Color color, float sizePx = 44.0f, float duration = 0.24f)
        {
            if (_disposed) return;
            SpawnCue("ring", worldX, worldY, 0.0f, 0.0f, sizePx, color, duration);
        }

        public void SpawnBossPhaseBurst(float worldX, float worldY, int newPhase)
        {
            if (_disposed) return;
            Color c = newPhase >= 3 ? new Color(1.0f, 0.22f, 0.35f, 1.0f) : new Color(0.75f, 0.35f, 1.0f, 1.0f);
            SpawnCue("ring", worldX, worldY, 0.0f, 0.0f, 92.0f, c, 0.55f);
            for (int i = 0; i < 12; i++)
            {
                float angle = (i / 12.0f) * 6.28f;
                SpawnCue("spark", worldX, worldY, Mathf.Cos(angle) * 2.8f, Mathf.Sin(angle) * 2.8f, 8.0f, c, 0.45f);
            }
        }

        public void Update(float dt, int biomeIndex)
        {
            if (_disposed || dt <= 0.0f) return;

            if (ReactionBannerTimer > 0.0f)
            {
                ReactionBannerTimer = Math.Max(0.0f, ReactionBannerTimer - dt);
            }

            if (_electrocuteChainTimer > 0.0f)
            {
                _electrocuteChainTimer = Math.Max(0.0f, _electrocuteChainTimer - dt);
                if (_electrocuteChainTimer <= 0.0f)
                {
                    _activeElectrocuteChain.Clear();
                }
            }

            for (int i = _activeNumbers.Count - 1; i >= 0; i--)
            {
                FloatingDamageNumber n = _activeNumbers[i];
                n.Advance(dt);
                if (n.IsFinished)
                {
                    _activeNumbers.RemoveAt(i);
                    _damagePool.Return(n);
                }
            }

            for (int i = _activeCues.Count - 1; i >= 0; i--)
            {
                WorldVisualCue cue = _activeCues[i];
                cue.Advance(dt);
                if (cue.IsFinished)
                {
                    _activeCues.RemoveAt(i);
                    _cuePool.Return(cue);
                }
            }

            // Update subtle biome ambient motes
            float dirY = biomeIndex == 1 ? -1.0f : 0.35f; // Magma embers rise upward; Crypt/Sanctum dust drifts gently
            for (int i = 0; i < AmbientParticleCount; i++)
            {
                _ambientPhase[i] += dt * 1.4f;
                float nx = _ambientPos[i].x + (Mathf.Sin(_ambientPhase[i]) * 0.012f * dt);
                float ny = _ambientPos[i].y + (dirY * _ambientSpeed[i] * dt);
                if (ny < 0.0f) ny += 1.0f;
                if (ny > 1.0f) ny -= 1.0f;
                if (nx < 0.0f) nx += 1.0f;
                if (nx > 1.0f) nx -= 1.0f;
                _ambientPos[i] = new Vector2(nx, ny);
            }
        }

        public void DrawWorldOverlay(Camera cam, Font font, int biomeIndex)
        {
            if (_disposed || cam == null) return;
            EnsureStyles(font);

            DrawBiomeAtmosphere(biomeIndex);
            DrawElectrocuteChain(cam);
            DrawWorldCues(cam);
            DrawFloatingNumbers(cam);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _eventBus.Unsubscribe<ReactionTriggeredEvent>(HandleReactionTriggered);
            _eventBus.Unsubscribe<EnemyKilledEvent>(HandleEnemyKilled);

            for (int i = _activeNumbers.Count - 1; i >= 0; i--)
            {
                _damagePool.Return(_activeNumbers[i]);
            }

            _activeNumbers.Clear();

            for (int i = _activeCues.Count - 1; i >= 0; i--)
            {
                _cuePool.Return(_activeCues[i]);
            }

            _activeCues.Clear();
            _activeElectrocuteChain.Clear();
        }

        private void HandleEnemyKilled(EnemyKilledEvent evt)
        {
            if (_disposed || evt == null) return;
            _onEnemyDeathAudio?.Invoke();

            float wx = evt.Position.X + 0.5f;
            float wy = evt.Position.Y + 0.5f;
            Color c = new Color(0.85f, 0.55f, 1.0f, 1.0f);
            SpawnCue("ring", wx, wy, 0.0f, 0.0f, 56.0f, c, 0.38f);
            for (int i = 0; i < 8; i++)
            {
                float angle = (i / 8.0f) * 6.28f;
                SpawnCue("smoke", wx, wy, Mathf.Cos(angle) * 1.1f, Mathf.Sin(angle) * 1.1f + 0.5f, 9.0f, new Color(0.8f, 0.85f, 0.95f, 0.85f), 0.48f);
            }
        }

        private void HandleReactionTriggered(ReactionTriggeredEvent evt)
        {
            if (_disposed || evt == null || ReferenceEquals(evt, _lastHandledReaction))
            {
                return;
            }

            _lastHandledReaction = evt;
            TotalReactionsTriggered++;
            _onReactionAudio?.Invoke(evt.Type);

            float ox = evt.Origin.X + 0.5f;
            float oy = evt.Origin.Y + 0.5f;
            _onReactionVisual?.Invoke(evt.Type, ox, oy);

            switch (evt.Type)
            {
                case ReactionType.Extinguish:
                    SetBanner("EXTINGUISH", "DAP HOA - Xoa Chay & Khoi trang", new Color(0.82f, 0.90f, 0.96f, 1.0f));
                    float smokeDur = evt.SmokeDuration > 0.0f ? evt.SmokeDuration : 2.0f;
                    for (int i = 0; i < 6; i++)
                    {
                        SpawnCue("smoke", ox + UnityEngine.Random.Range(-0.3f, 0.3f), oy, UnityEngine.Random.Range(-0.25f, 0.25f), UnityEngine.Random.Range(0.55f, 1.05f), 12.0f, new Color(0.92f, 0.95f, 0.98f, 0.85f), smokeDur);
                    }
                    break;

                case ReactionType.Electrocute:
                    SetBanner("ELECTROCUTE", $"THUY DIEN KICH - {evt.DamageDealt} sat thuong & Choang", new Color(1.0f, 0.92f, 0.32f, 1.0f));
                    _activeElectrocuteChain.Clear();
                    for (int i = 0; i < evt.AffectedTiles.Count && i < 16; i++)
                    {
                        GridPos cell = evt.AffectedTiles[i];
                        _activeElectrocuteChain.Add(cell);
                        SpawnCue("spark", cell.X + 0.5f, cell.Y + 0.5f, UnityEngine.Random.Range(-0.8f, 0.8f), UnityEngine.Random.Range(-0.8f, 0.8f), 8.0f, new Color(0.45f, 0.95f, 1.0f, 1.0f), 0.42f);
                    }
                    _electrocuteChainTimer = 0.45f;
                    break;

                case ReactionType.Combustion:
                    SetBanner("COMBUSTION", $"BUNG NO DOC HOA - {evt.DamageDealt} sat thuong dien rong!", new Color(1.0f, 0.42f, 0.16f, 1.0f));
                    SpawnCue("ring", ox, oy, 0.0f, 0.0f, 110.0f, new Color(1.0f, 0.45f, 0.15f, 1.0f), 0.45f);
                    SpawnCue("ring", ox, oy, 0.0f, 0.0f, 70.0f, new Color(1.0f, 0.85f, 0.25f, 1.0f), 0.35f);
                    for (int i = 0; i < 10; i++)
                    {
                        float a = (i / 10.0f) * 6.28f;
                        SpawnCue("spark", ox, oy, Mathf.Cos(a) * 2.5f, Mathf.Sin(a) * 2.5f, 9.0f, new Color(1.0f, 0.55f, 0.18f, 1.0f), 0.50f);
                    }
                    break;

                case ReactionType.Shatter:
                    SetBanner("SHATTER x2.5", $"BANG TOAI - Pha bang {evt.DamageDealt} sat thuong!", new Color(0.45f, 0.92f, 1.0f, 1.0f));
                    SpawnDamageNumber(evt.DamageDealt, ox, oy, DamageType.Ice, isCritical: true, isShatter: true);
                    for (int i = 0; i < 10; i++)
                    {
                        float a = (i / 10.0f) * 6.28f;
                        SpawnCue("shard", ox, oy, Mathf.Cos(a) * 2.4f, Mathf.Sin(a) * 2.4f, 8.0f, new Color(0.65f, 0.96f, 1.0f, 1.0f), 0.48f);
                    }
                    break;

                case ReactionType.Solidify:
                    float transDur = evt.TransformDuration > 0.0f ? evt.TransformDuration : 5.0f;
                    SetBanner("SOLIDIFY", $"DONG CUNG DUNG NHAM ({transDur:F0}s)", new Color(0.65f, 0.82f, 0.96f, 1.0f));
                    SpawnCue("solidify_tile", ox, oy, 0.0f, 0.0f, 34.0f, new Color(0.45f, 0.52f, 0.62f, 0.85f), transDur);
                    for (int i = 0; i < 5; i++)
                    {
                        SpawnCue("smoke", ox + UnityEngine.Random.Range(-0.25f, 0.25f), oy, 0.0f, 0.7f, 10.0f, new Color(0.88f, 0.92f, 0.96f, 0.75f), 0.75f);
                    }
                    break;
            }
        }

        private void SetBanner(string title, string subtitle, Color color)
        {
            ReactionBannerTitle = title;
            ReactionBannerSubtitle = subtitle;
            ReactionBannerColor = color;
            ReactionBannerTimer = 2.4f;
        }

        private void SpawnCue(string kind, float x, float y, float vx, float vy, float sizePx, Color color, float duration)
        {
            WorldVisualCue cue = _cuePool.Rent();
            cue.Configure(kind, x, y, vx, vy, sizePx, color, duration);
            _activeCues.Add(cue);
        }

        private void DrawBiomeAtmosphere(int biomeIndex)
        {
            Color moteColor;
            Color tint;
            if (biomeIndex == 1)
            {
                moteColor = new Color(1.0f, 0.52f, 0.16f, 0.55f); // Magma Forge embers
                tint = new Color(0.35f, 0.08f, 0.02f, 0.06f);
            }
            else if (biomeIndex == 2)
            {
                moteColor = new Color(1.0f, 0.88f, 0.45f, 0.42f); // Royal Sanctum golden motes
                tint = new Color(0.14f, 0.08f, 0.22f, 0.06f);
            }
            else
            {
                moteColor = new Color(0.45f, 0.92f, 1.0f, 0.45f); // Crystal Crypt cyan dust
                tint = new Color(0.03f, 0.12f, 0.22f, 0.06f);
            }

            Color prev = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _pixelTex);

            for (int i = 0; i < AmbientParticleCount; i++)
            {
                float sx = _ambientPos[i].x * Screen.width;
                float sy = _ambientPos[i].y * Screen.height;
                float pulse = 0.55f + (0.45f * Mathf.Sin(_ambientPhase[i] * 1.5f));
                float sz = (i % 3 == 0) ? 4.0f : 3.0f;
                GUI.color = new Color(moteColor.r, moteColor.g, moteColor.b, moteColor.a * pulse);
                GUI.DrawTexture(new Rect(sx, sy, sz, sz), _pixelTex);
            }

            GUI.color = prev;
        }

        private void DrawElectrocuteChain(Camera cam)
        {
            if (_activeElectrocuteChain.Count == 0 || _electrocuteChainTimer <= 0.0f) return;

            Color prev = GUI.color;
            float alpha = Mathf.Clamp01(_electrocuteChainTimer / 0.45f);
            Vector2? prevPt = null;

            for (int i = 0; i < _activeElectrocuteChain.Count; i++)
            {
                GridPos cell = _activeElectrocuteChain[i];
                if (!TryWorldToGui(cam, cell.X + 0.5f, cell.Y + 0.5f, out Vector2 pt))
                {
                    continue;
                }

                // Draw connected lightning arc segment between consecutive shocked water tiles
                if (prevPt.HasValue)
                {
                    Vector2 a = prevPt.Value;
                    Vector2 diff = pt - a;
                    float len = diff.magnitude;
                    if (len > 4.0f && len < 260.0f)
                    {
                        float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;
                        Matrix4x4 prevMatrix = GUI.matrix;
                        GUIUtility.RotateAroundPivot(angle, a);
                        GUI.color = new Color(0.42f, 0.92f, 1.0f, alpha * 0.72f);
                        GUI.DrawTexture(new Rect(a.x, a.y - 3.0f, len, 6.0f), _pixelTex);
                        GUI.color = new Color(1.0f, 0.98f, 0.75f, alpha * 0.95f);
                        GUI.DrawTexture(new Rect(a.x, a.y - 1.0f, len, 2.0f), _pixelTex);
                        GUI.matrix = prevMatrix;
                    }
                }

                // Crisp pixel cross spark on each electrified water tile
                GUI.color = new Color(0.65f, 0.96f, 1.0f, alpha * 0.90f);
                GUI.DrawTexture(new Rect(pt.x - 9, pt.y - 2, 18, 4), _pixelTex);
                GUI.DrawTexture(new Rect(pt.x - 2, pt.y - 9, 4, 18), _pixelTex);
                prevPt = pt;
            }

            GUI.color = prev;
        }

        private void DrawWorldCues(Camera cam)
        {
            if (_activeCues.Count == 0) return;

            Color prev = GUI.color;
            for (int i = 0; i < _activeCues.Count; i++)
            {
                WorldVisualCue cue = _activeCues[i];
                if (!TryWorldToGui(cam, cue.WorldX, cue.WorldY, out Vector2 pt)) continue;

                float t = Mathf.Clamp01(cue.Elapsed / cue.Duration);
                float alpha = 1.0f - t;

                if (string.Equals(cue.Kind, "ring", StringComparison.Ordinal))
                {
                    float r = cue.SizePx * (0.45f + (0.75f * t));
                    GUI.color = new Color(cue.Color.r, cue.Color.g, cue.Color.b, alpha * 0.85f);
                    DrawHollowSquare(pt.x - r * 0.5f, pt.y - r * 0.5f, r, thickness: 3.0f);
                }
                else if (string.Equals(cue.Kind, "solidify_tile", StringComparison.Ordinal))
                {
                    float remaining = cue.Duration - cue.Elapsed;
                    float blink = remaining < 1.5f ? (0.35f + 0.65f * Mathf.Abs(Mathf.Sin(Time.time * 14.0f))) : 0.85f;
                    Color tileCol = remaining < 1.5f
                        ? new Color(1.0f, 0.45f, 0.15f, blink)
                        : new Color(cue.Color.r, cue.Color.g, cue.Color.b, blink);
                    GUI.color = tileCol;
                    DrawHollowSquare(pt.x - 16, pt.y - 16, 32, thickness: 3.0f);
                }
                else
                {
                    float sz = cue.SizePx * (string.Equals(cue.Kind, "smoke", StringComparison.Ordinal) ? (0.8f + t * 0.6f) : (1.0f - t * 0.4f));
                    GUI.color = new Color(cue.Color.r, cue.Color.g, cue.Color.b, alpha * cue.Color.a);
                    GUI.DrawTexture(new Rect(pt.x - sz * 0.5f, pt.y - sz * 0.5f, sz, sz), _pixelTex);
                }
            }

            GUI.color = prev;
        }

        private void DrawFloatingNumbers(Camera cam)
        {
            if (_activeNumbers.Count == 0) return;

            Color prev = GUI.color;
            for (int i = 0; i < _activeNumbers.Count; i++)
            {
                FloatingDamageNumber n = _activeNumbers[i];
                if (!TryWorldToGui(cam, n.WorldX, n.WorldY, out Vector2 pt)) continue;

                float alpha = Mathf.Clamp01(1.0f - (n.Elapsed / n.Duration) * 0.85f);
                GUIStyle style = n.IsCritical ? _critDmgStyle : _normalDmgStyle;
                Rect r = new Rect(pt.x - 70, pt.y - 18, 140, 32);

                GUI.color = new Color(0.0f, 0.0f, 0.0f, alpha * 0.85f);
                GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), n.Text, _shadowStyle);

                GUI.color = new Color(n.Color.r, n.Color.g, n.Color.b, alpha);
                GUI.Label(r, n.Text, style);
            }

            GUI.color = prev;
        }

        private void DrawHollowSquare(float x, float y, float size, float thickness)
        {
            GUI.DrawTexture(new Rect(x, y, size, thickness), _pixelTex);
            GUI.DrawTexture(new Rect(x, y + size - thickness, size, thickness), _pixelTex);
            GUI.DrawTexture(new Rect(x, y, thickness, size), _pixelTex);
            GUI.DrawTexture(new Rect(x + size - thickness, y, thickness, size), _pixelTex);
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

        private static Color ResolveElementColor(DamageType type, bool isCritical)
        {
            if (isCritical) return new Color(1.0f, 0.90f, 0.28f, 1.0f);
            switch (type)
            {
                case DamageType.Fire: return new Color(1.0f, 0.48f, 0.20f, 1.0f);
                case DamageType.Ice: return new Color(0.45f, 0.88f, 1.0f, 1.0f);
                case DamageType.Lightning: return new Color(1.0f, 0.95f, 0.42f, 1.0f);
                case DamageType.Poison: return new Color(0.45f, 0.95f, 0.45f, 1.0f);
                default: return Color.white;
            }
        }

        private void EnsureStyles(Font font)
        {
            if (_stylesReady) return;

            _pixelTex = new Texture2D(1, 1);
            _pixelTex.SetPixel(0, 0, Color.white);
            _pixelTex.Apply();

            _normalDmgStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 20,
                fontStyle = FontStyle.Bold
            };
            _normalDmgStyle.normal.textColor = Color.white;

            _critDmgStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 25,
                fontStyle = FontStyle.Bold
            };
            _critDmgStyle.normal.textColor = Color.white;

            _shadowStyle = new GUIStyle(_normalDmgStyle);
            _shadowStyle.normal.textColor = Color.black;

            if (font != null)
            {
                _normalDmgStyle.font = font;
                _critDmgStyle.font = font;
                _shadowStyle.font = font;
            }

            _stylesReady = true;
        }
    }
#endif
}
