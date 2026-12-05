using System;
using Game.Core.Loop;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Identifiers for every primary and auxiliary screen in Crystal Depths (Checklist 2.1).
    /// </summary>
    public enum ScreenId
    {
        MainMenu = 0,
        LevelSelect = 1,
        Playing = 2,
        Pause = 3,
        Inventory = 4,
        Shop = 5,
        Victory = 6,
        GameOver = 7,
        HighScore = 8
    }

    /// <summary>
    /// Contract for all UI screens managed by <see cref="ScreenManager"/>.
    /// Keeps presentation state testable without Unity MonoBehaviour dependencies.
    /// </summary>
    public interface IScreen
    {
        ScreenId Id { get; }
        string Title { get; }
        bool IsVisible { get; }
        bool PausesGameplay { get; }

        void OnEnter();
        void OnExit();
        void Refresh();
        void OnRunEnded(RunEndedEvent evt);
    }

    /// <summary>
    /// Base class implementing shared visibility and lifecycle tracking for screens.
    /// </summary>
    public abstract class ScreenBase : IScreen
    {
        public ScreenId Id { get; }
        public string Title { get; }
        public bool IsVisible { get; private set; }
        public virtual bool PausesGameplay => false;
        public int EnterCount { get; private set; }
        public int ExitCount { get; private set; }

        protected ScreenBase(ScreenId id, string title)
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                throw new ArgumentException("Screen title cannot be empty.", nameof(title));
            }

            Id = id;
            Title = title;
        }

        public virtual void OnEnter()
        {
            IsVisible = true;
            EnterCount++;
            Refresh();
        }

        public virtual void OnExit()
        {
            IsVisible = false;
            ExitCount++;
        }

        public virtual void Refresh()
        {
        }

        public virtual void OnRunEnded(RunEndedEvent evt)
        {
        }
    }
}
