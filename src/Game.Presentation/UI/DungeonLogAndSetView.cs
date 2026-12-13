using System;
using System.Collections.Generic;
using Game.Core.Items;
using Game.Core.World;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Presentation ViewModel for the live Adventure/Combat Event Log panel and Active Set Bonus HUD badge.
    /// </summary>
    public sealed class DungeonLogAndSetView
    {
        private readonly DungeonEventLog _eventLog;
        private readonly EquipmentSlots _equipment;
        private readonly RelicSlots _relics;

        public LogCategory? ActiveFilter { get; private set; }
        public IReadOnlyList<ActiveSetBonus> ActiveSetBonuses { get; private set; } = Array.Empty<ActiveSetBonus>();
        public int TotalSetBonusDamage => ItemSetBonusEvaluator.SumBonusDamage(ActiveSetBonuses);
        public int TotalSetBonusArmor => ItemSetBonusEvaluator.SumBonusArmor(ActiveSetBonuses);

        public DungeonLogAndSetView(DungeonEventLog eventLog, EquipmentSlots equipment, RelicSlots relics = null)
        {
            _eventLog = eventLog ?? throw new ArgumentNullException(nameof(eventLog));
            _equipment = equipment ?? throw new ArgumentNullException(nameof(equipment));
            _relics = relics;
            RefreshSetBonuses();
        }

        public void SetCategoryFilter(LogCategory? category)
        {
            ActiveFilter = category;
        }

        public IReadOnlyList<RunEventEntry> GetVisibleLogEntries(int maxLines = 8)
        {
            IReadOnlyList<RunEventEntry> filtered = _eventLog.GetEntries(ActiveFilter);
            if (maxLines < 1 || filtered.Count <= maxLines)
            {
                return filtered;
            }

            var tail = new List<RunEventEntry>(maxLines);
            for (int i = filtered.Count - maxLines; i < filtered.Count; i++)
            {
                tail.Add(filtered[i]);
            }

            return tail.AsReadOnly();
        }

        public void RefreshSetBonuses()
        {
            ActiveSetBonuses = ItemSetBonusEvaluator.Evaluate(_equipment, _relics);
        }
    }
}
