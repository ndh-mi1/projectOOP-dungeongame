using System;
using System.Collections.Generic;
using Game.Core.Storage;
using Game.Core.World;

namespace Game.Presentation.UI
{
    public sealed class CodexDisplayRow
    {
        public string Id { get; }
        public CodexCategory Category { get; }
        public string DisplayTitle { get; }
        public string DisplayLore { get; }
        public string DisplayHint { get; }
        public bool IsUnlocked { get; }
        public int EncounterCount { get; }

        public CodexDisplayRow(CodexEntry entry)
        {
            Id = entry.Id;
            Category = entry.Category;
            IsUnlocked = entry.IsUnlocked;
            EncounterCount = entry.EncounterCount;
            DisplayTitle = entry.IsUnlocked ? entry.Title : "??? (Undiscovered)";
            DisplayLore = entry.IsUnlocked ? entry.LoreText : "Encounter in the dungeon to unlock lore.";
            DisplayHint = entry.IsUnlocked ? entry.TacticalHint : string.Empty;
        }
    }

    /// <summary>
    /// Presentation ViewModel for the Bestiary &amp; Lore Compendium screen.
    /// Masks locked entries as "???" and exposes category filtering and completion percentage.
    /// </summary>
    public sealed class CodexScreen : ScreenBase
    {
        private readonly BestiaryAndCodex _codex;

        public override bool PausesGameplay => true;
        public CodexCategory? SelectedCategory { get; private set; }
        public int UnlockedCount => _codex.UnlockedCount;
        public int TotalCount => _codex.TotalCount;
        public float CompletionPercent => _codex.CompletionPercent;

        public CodexScreen(BestiaryAndCodex codex)
            : base(ScreenId.HighScore, "Bestiary & Codex")
        {
            _codex = codex ?? throw new ArgumentNullException(nameof(codex));
        }

        public void SetCategoryFilter(CodexCategory? category) => SelectedCategory = category;

        public IReadOnlyList<CodexDisplayRow> GetVisibleRows()
        {
            IReadOnlyList<CodexEntry> source = SelectedCategory.HasValue
                ? _codex.GetByCategory(SelectedCategory.Value)
                : _codex.AllEntries;

            var rows = new List<CodexDisplayRow>(source.Count);
            for (int i = 0; i < source.Count; i++)
            {
                rows.Add(new CodexDisplayRow(source[i]));
            }

            return rows.AsReadOnly();
        }
    }

    /// <summary>
    /// Presentation ViewModel for interactive NPC dialogue overlays.
    /// </summary>
    public sealed class DialogueScreen : ScreenBase
    {
        private DialogueSession _session;

        public override bool PausesGameplay => true;
        public bool IsActive => _session != null && !_session.IsEnded;
        public string Speaker => IsActive ? _session.CurrentNode.Speaker : string.Empty;
        public string Text => IsActive ? _session.CurrentNode.Text : string.Empty;

        public DialogueScreen()
            : base(ScreenId.Pause, "NPC Dialogue")
        {
        }

        public void StartSession(DialogueSession session)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
        }

        public IReadOnlyList<string> GetOptionLabels()
        {
            if (!IsActive) return Array.Empty<string>();

            IReadOnlyList<DialogueOption> options = _session.GetAvailableOptions();
            var labels = new List<string>(options.Count);
            for (int i = 0; i < options.Count; i++)
            {
                labels.Add(options[i].Label);
            }

            return labels.AsReadOnly();
        }

        public bool SelectOption(int index)
        {
            return IsActive && _session.ChooseOption(index);
        }
    }
}
