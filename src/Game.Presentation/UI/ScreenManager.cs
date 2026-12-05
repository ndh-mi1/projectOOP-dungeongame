using System;
using System.Collections.Generic;
using Game.Core.Contracts;
using Game.Core.Loop;

namespace Game.Presentation.UI
{
    public sealed class ScreenChangedEvent
    {
        public ScreenId? PreviousScreen { get; }
        public ScreenId CurrentScreen { get; }
        public bool IsOverlay { get; }

        public ScreenChangedEvent(ScreenId? previousScreen, ScreenId currentScreen, bool isOverlay)
        {
            PreviousScreen = previousScreen;
            CurrentScreen = currentScreen;
            IsOverlay = isOverlay;
        }
    }

    /// <summary>
    /// Stack-based UI navigation manager coordinating Menu -> Playing -> Pause/Inventory/Shop -> Victory/GameOver -> Replay.
    /// Enforces Blueprint 7.1 lifecycle guards (e.g. cannot transition directly from Pause to GameOver without resuming).
    /// Subscribes to <see cref="RunEndedEvent"/> on <see cref="IGameEventBus"/> when provided.
    /// </summary>
    public sealed class ScreenManager : IDisposable
    {
        private readonly Dictionary<ScreenId, IScreen> _registry = new Dictionary<ScreenId, IScreen>();
        private readonly Stack<IScreen> _stack = new Stack<IScreen>();
        private readonly IGameEventBus _eventBus;
        private bool _disposed;

        public IScreen CurrentScreen => _stack.Count > 0 ? _stack.Peek() : null;
        public int StackDepth => _stack.Count;
        public bool IsGameplayPaused => CurrentScreen != null && CurrentScreen.PausesGameplay;

        public ScreenManager(IGameEventBus eventBus = null)
        {
            _eventBus = eventBus;
            _eventBus?.Subscribe<RunEndedEvent>(HandleRunEnded);
        }

        public void Register(IScreen screen)
        {
            if (screen == null)
            {
                throw new ArgumentNullException(nameof(screen));
            }

            _registry[screen.Id] = screen;
        }

        /// <summary>
        /// Replaces the entire screen stack with the target screen, enforcing lifecycle transition guards.
        /// </summary>
        public bool SwitchTo(ScreenId targetId)
        {
            if (!_registry.TryGetValue(targetId, out IScreen next))
            {
                throw new InvalidOperationException($"Screen '{targetId}' is not registered.");
            }

            ScreenId? previousId = CurrentScreen?.Id;
            if (previousId.HasValue && !IsTransitionAllowed(previousId.Value, targetId))
            {
                return false;
            }

            while (_stack.Count > 0)
            {
                _stack.Pop().OnExit();
            }

            _stack.Push(next);
            next.OnEnter();
            _eventBus?.Publish(new ScreenChangedEvent(previousId, targetId, isOverlay: false));
            return true;
        }

        /// <summary>
        /// Pushes an auxiliary overlay screen (Pause, Inventory, Shop) on top of the current screen.
        /// </summary>
        public bool PushOverlay(ScreenId overlayId)
        {
            if (!_registry.TryGetValue(overlayId, out IScreen overlay))
            {
                throw new InvalidOperationException($"Screen '{overlayId}' is not registered.");
            }

            if (CurrentScreen != null && CurrentScreen.Id == overlayId)
            {
                return false;
            }

            ScreenId? previousId = CurrentScreen?.Id;
            _stack.Push(overlay);
            overlay.OnEnter();
            _eventBus?.Publish(new ScreenChangedEvent(previousId, overlayId, isOverlay: true));
            return true;
        }

        /// <summary>
        /// Closes the top overlay and refreshes the underlying screen.
        /// </summary>
        public bool PopOverlay()
        {
            if (_stack.Count <= 1)
            {
                return false;
            }

            IScreen popped = _stack.Pop();
            popped.OnExit();

            IScreen resumed = _stack.Peek();
            resumed.Refresh();
            _eventBus?.Publish(new ScreenChangedEvent(popped.Id, resumed.Id, isOverlay: false));
            return true;
        }

        /// <summary>
        /// Resets navigation cleanly back to MainMenu for Replay (Checklist 2.1).
        /// </summary>
        public bool ResetToMainMenu()
        {
            return SwitchTo(ScreenId.MainMenu);
        }

        /// <summary>
        /// Blueprint 7.1 Guard: blocks direct transition from Pause to Victory/GameOver without returning to Playing.
        /// </summary>
        public static bool IsTransitionAllowed(ScreenId from, ScreenId to)
        {
            if (from == ScreenId.Pause && (to == ScreenId.GameOver || to == ScreenId.Victory))
            {
                return false;
            }

            return true;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _eventBus?.Unsubscribe<RunEndedEvent>(HandleRunEnded);
        }

        private void HandleRunEnded(RunEndedEvent evt)
        {
            if (evt == null) return;

            ScreenId target = evt.IsVictory ? ScreenId.Victory : ScreenId.GameOver;
            if (_registry.TryGetValue(target, out IScreen screen))
            {
                screen.OnRunEnded(evt);
                SwitchTo(target);
            }
        }
    }
}
