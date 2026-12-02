using System;
using Game.Core.Contracts;
using Game.Core.Entities;
using Game.Core.Events;
using Game.Core.Loop;
using Game.Presentation.CombatViews;
using Game.Presentation.Player;

namespace Game.Presentation.Bootstrap
{
    /// <summary>
    /// Disposable runtime container holding TV1's wired Combat, Loop, Input, HUD, and FX adapters.
    /// Guarantees deterministic Observer teardown via <see cref="Dispose"/>.
    /// </summary>
    public sealed class CombatSessionContext : IDisposable
    {
        private bool _disposed;

        public IGameEventBus EventBus { get; }
        public GameLoop Loop { get; }
        public PlayerInputAdapter InputAdapter { get; }
        public ActorView PlayerView { get; }
        public CombatHudView HudView { get; }
        public FxPlayer FxPlayer { get; }

        public CombatSessionContext(
            IGameEventBus eventBus,
            GameLoop loop,
            PlayerInputAdapter inputAdapter,
            ActorView playerView,
            CombatHudView hudView,
            FxPlayer fxPlayer)
        {
            EventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            Loop = loop ?? throw new ArgumentNullException(nameof(loop));
            InputAdapter = inputAdapter ?? throw new ArgumentNullException(nameof(inputAdapter));
            PlayerView = playerView ?? throw new ArgumentNullException(nameof(playerView));
            HudView = hudView ?? throw new ArgumentNullException(nameof(hudView));
            FxPlayer = fxPlayer ?? throw new ArgumentNullException(nameof(fxPlayer));
        }

        /// <summary>
        /// Steps simulation (respecting hit-stop pause on FX) and refreshes visual snapshots in one clean call.
        /// </summary>
        public int TickFrame(float frameDeltaTime)
        {
            if (_disposed || frameDeltaTime <= 0.0f)
            {
                return 0;
            }

            FxPlayer.Update(frameDeltaTime);
            int ticks = FxPlayer.IsHitStopActive ? 0 : Loop.Step(frameDeltaTime);

            PlayerView.SyncView();
            HudView.SyncPlayer(Loop.Player);
            return ticks;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            FxPlayer.Dispose();
            HudView.Dispose();
            Loop.Dispose();
        }
    }

    /// <summary>
    /// Partial Composition Root (TV1 side: Combat, Loop, Input, HUD, FX).
    /// TV2 extends this same partial class in <c>GameBootstrap.World.cs</c> without file conflicts.
    /// </summary>
    public partial class GameBootstrap
    {
        /// <summary>
        /// Composes all TV1 core & presentation subsystems via pure Constructor DI (zero Singletons).
        /// </summary>
        public CombatSessionContext CreateCombatSession(
            RoguePlayer player,
            ITileQuery tileQuery,
            ISpriteFrameProvider spriteProvider,
            string playerEntityKey = "knight",
            IGameEventBus sharedEventBus = null)
        {
            if (player == null)
            {
                throw new ArgumentNullException(nameof(player));
            }

            if (tileQuery == null)
            {
                throw new ArgumentNullException(nameof(tileQuery));
            }

            if (spriteProvider == null)
            {
                throw new ArgumentNullException(nameof(spriteProvider));
            }

            IGameEventBus eventBus = sharedEventBus ?? new GameEventBus();
            var inputAdapter = new PlayerInputAdapter();
            var ruleEngine = new RuleEngine();
            var loop = new GameLoop(player, tileQuery, inputAdapter, eventBus, ruleEngine);
            var playerView = new ActorView(player, playerEntityKey, spriteProvider);
            var hudView = new CombatHudView(eventBus);
            var fxPlayer = new FxPlayer(eventBus);

            return new CombatSessionContext(eventBus, loop, inputAdapter, playerView, hudView, fxPlayer);
        }
    }
}
