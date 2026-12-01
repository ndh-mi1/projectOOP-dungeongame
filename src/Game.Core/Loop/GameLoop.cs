using System;
using System.Collections.Generic;
using Game.Core.Contracts;
using Game.Core.Entities;
using Game.Core.Events;

namespace Game.Core.Loop
{
    /// <summary>
    /// Bộ điều phối chu trình vòng lặp cố định 60Hz (Blueprint #21, Tiêu chí 2.3 & 3.1).
    /// Tách bạch hoàn toàn khỏi MonoBehaviour.Update() nhờ bộ tích lũy Fixed Timestep (accumulator).
    /// Thực thi chuỗi tuần tự Tick chuẩn Blueprint 7.4 và Guard vòng đời game Blueprint 7.1.
    /// </summary>
    public sealed class GameLoop : IDisposable
    {
        public const float FixedDeltaTime = 1.0f / 60.0f;
        public const float MaxFrameDeltaTime = 0.25f;

        private readonly ITileQuery _tileQuery;
        private readonly IInputProvider _inputProvider;
        private readonly IGameEventBus _eventBus;
        private readonly RuleEngine _ruleEngine;
        private readonly List<Enemy> _enemies = new List<Enemy>();
        private readonly HashSet<Guid> _countedKilledEnemies = new HashSet<Guid>();

        private float _accumulator;
        private bool _disposed;

        public GameLifecycleState LifecycleState { get; private set; }
        public float ElapsedPlayTime { get; private set; }
        public long FixedTickCount { get; private set; }
        public float Accumulator => _accumulator;
        public RoguePlayer Player { get; }
        public IReadOnlyList<Enemy> Enemies => _enemies;

        public int EnemiesKilled { get; private set; }
        public int BossesKilled { get; private set; }
        public int GoldCollected { get; private set; }
        public int FloorsCleared { get; private set; }

        public GameLoop(
            RoguePlayer player,
            ITileQuery tileQuery,
            IInputProvider inputProvider,
            IGameEventBus eventBus,
            RuleEngine ruleEngine)
        {
            Player = player ?? throw new ArgumentNullException(nameof(player));
            _tileQuery = tileQuery ?? throw new ArgumentNullException(nameof(tileQuery));
            _inputProvider = inputProvider ?? throw new ArgumentNullException(nameof(inputProvider));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _ruleEngine = ruleEngine ?? throw new ArgumentNullException(nameof(ruleEngine));

            LifecycleState = GameLifecycleState.Title;
            _eventBus.Subscribe<EnemyKilledEvent>(HandleEnemyKilled);
        }

        public bool Start()
        {
            if (_disposed || LifecycleState != GameLifecycleState.Title)
            {
                return false;
            }

            LifecycleState = GameLifecycleState.Playing;
            return true;
        }

        public bool Pause()
        {
            if (_disposed || LifecycleState != GameLifecycleState.Playing)
            {
                return false;
            }

            LifecycleState = GameLifecycleState.Paused;
            return true;
        }

        public bool Resume()
        {
            if (_disposed || LifecycleState != GameLifecycleState.Paused)
            {
                return false;
            }

            LifecycleState = GameLifecycleState.Playing;
            return true;
        }

        public void AddEnemy(Enemy enemy)
        {
            if (enemy == null)
            {
                throw new ArgumentNullException(nameof(enemy));
            }

            if (!_enemies.Contains(enemy))
            {
                _enemies.Add(enemy);
            }
        }

        public void AddGold(int amount)
        {
            if (amount > 0 && LifecycleState == GameLifecycleState.Playing)
            {
                GoldCollected += amount;
            }
        }

        public void RecordFloorCleared()
        {
            if (LifecycleState == GameLifecycleState.Playing)
            {
                FloorsCleared++;
            }
        }

        /// <summary>
        /// Thử kích hoạt thắng lợi (Luật R-19); bị Guard chặn nếu đang Paused/Title hoặc chưa đủ 3 Mảnh Pha Lê.
        /// </summary>
        public bool TryTriggerVictory(bool finalBossDefeated, int crystalShardsCollected)
        {
            if (_disposed || LifecycleState != GameLifecycleState.Playing)
            {
                return false;
            }

            if (!_ruleEngine.ShouldTriggerVictory(finalBossDefeated, crystalShardsCollected))
            {
                return false;
            }

            LifecycleState = GameLifecycleState.Victory;
            PublishRunEnded(isVictory: true);
            return true;
        }

        /// <summary>
        /// Tiến hành một bước thời gian khung hình; chỉ chạy Fixed Tick khi đang Playing và kẹp MaxFrameDeltaTime.
        /// </summary>
        public int Step(float frameDeltaTime)
        {
            if (_disposed || LifecycleState != GameLifecycleState.Playing || frameDeltaTime <= 0.0f)
            {
                return 0;
            }

            float clampedDelta = Math.Min(frameDeltaTime, MaxFrameDeltaTime);
            _accumulator += clampedDelta;

            int ticksExecuted = 0;

            while (_accumulator >= FixedDeltaTime && LifecycleState == GameLifecycleState.Playing)
            {
                _accumulator -= FixedDeltaTime;
                ExecuteFixedTick(FixedDeltaTime);
                ticksExecuted++;
            }

            return ticksExecuted;
        }

        private void ExecuteFixedTick(float dt)
        {
            // 1. Thu nhận & thực thi Command người chơi
            IPlayerCommand command = _inputProvider.PollCommand();
            command?.Execute(Player, _tileQuery, dt);

            // 2. Cập nhật FSM & trạng thái người chơi
            Player.Update(dt);

            // 3. Cập nhật quái vật theo snapshot hiện tại
            for (int i = 0; i < _enemies.Count; i++)
            {
                Enemy enemy = _enemies[i];
                if (enemy == null || enemy.IsDead)
                {
                    continue;
                }

                enemy.Update(dt);
                if (!Player.IsDead && !enemy.IsDead)
                {
                    enemy.PerformAITurn(Player, _tileQuery, dt);
                }
            }

            ElapsedPlayTime += dt;
            FixedTickCount++;

            // 4. Kiểm tra điều kiện kết thúc thất bại (Luật R-18)
            if (_ruleEngine.ShouldTriggerGameOver(Player))
            {
                LifecycleState = GameLifecycleState.GameOver;
                PublishRunEnded(isVictory: false);
            }
        }

        private void HandleEnemyKilled(EnemyKilledEvent killedEvent)
        {
            if (_disposed || killedEvent == null || LifecycleState != GameLifecycleState.Playing)
            {
                return;
            }

            if (!_countedKilledEnemies.Add(killedEvent.EnemyId))
            {
                return;
            }

            EnemiesKilled++;
            if (IsBossType(killedEvent.EnemyType))
            {
                BossesKilled++;
            }
        }

        private static bool IsBossType(string enemyType)
        {
            return string.Equals(enemyType, "orc_chieftain", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(enemyType, "golem_magma", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(enemyType, "dark_knight", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(enemyType, "dark_knight_boss", StringComparison.OrdinalIgnoreCase);
        }

        private void PublishRunEnded(bool isVictory)
        {
            int finalScore = _ruleEngine.CalculateRunScore(
                EnemiesKilled,
                BossesKilled,
                GoldCollected,
                FloorsCleared,
                ElapsedPlayTime);

            _eventBus.Publish(new RunEndedEvent(
                isVictory,
                finalScore,
                ElapsedPlayTime,
                FloorsCleared,
                EnemiesKilled,
                BossesKilled));
        }

        /// <summary>
        /// Hủy đăng ký khỏi GameEventBus để triệt tiêu nguy cơ rò rỉ bộ nhớ Observer (02_OOP_BLUEPRINT Mục 5).
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _eventBus.Unsubscribe<EnemyKilledEvent>(HandleEnemyKilled);
        }
    }
}
