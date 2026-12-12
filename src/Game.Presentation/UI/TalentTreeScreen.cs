using System;
using System.Collections.Generic;
using Game.Core.Contracts;
using Game.Core.Storage;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Presentation ViewModel for the persistent Roguelite Talent Tree screen.
    /// Automatically persists upgrades and full respecs via <see cref="ISaveStorage"/>.
    /// </summary>
    public sealed class TalentTreeScreen : ScreenBase
    {
        private readonly TalentTree _tree;
        private readonly ISaveStorage _storage;
        private readonly ISaveSerializer _serializer;

        public override bool PausesGameplay => true;
        public int AvailableSouls => _tree.SoulShards;
        public IReadOnlyList<TalentNode> Nodes => _tree.Nodes;
        public PermanentTalentBonuses CurrentBonuses => _tree.ComputePermanentBonuses();

        public TalentTreeScreen(TalentTree tree, ISaveStorage storage, ISaveSerializer serializer)
            : base(ScreenId.MainMenu, "Crystal Talent Tree")
        {
            _tree = tree ?? throw new ArgumentNullException(nameof(tree));
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        }

        public bool CanUpgrade(string talentId) => _tree.CanUpgrade(talentId);

        public bool TryUpgradeAndSave(string talentId)
        {
            if (!_tree.TryUpgrade(talentId))
            {
                return false;
            }

            _tree.Save(_storage, _serializer);
            return true;
        }

        public int RespecAndSave()
        {
            int refunded = _tree.RespecAll();
            _tree.Save(_storage, _serializer);
            return refunded;
        }
    }
}
