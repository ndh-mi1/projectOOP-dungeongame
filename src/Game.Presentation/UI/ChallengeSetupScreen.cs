using System;
using System.Collections.Generic;
using Game.Core.World;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Presentation ViewModel for configuring Run Mutators / Ascension modifiers or loading Today's Daily Challenge.
    /// </summary>
    public sealed class ChallengeSetupScreen : ScreenBase
    {
        private readonly RunMutatorProfile _profile;

        public IReadOnlyList<RunMutator> AllMutators => _profile.AllMutators;
        public int ActiveMutatorCount => _profile.ActiveCount;
        public float TotalScoreMultiplier => _profile.TotalScoreMultiplier;
        public float EffectivePlayerHpScale => _profile.EffectivePlayerHpScale;
        public bool IsShopAllowed => _profile.IsShopAllowed;
        public DailyChallengeSpec LoadedDailyChallenge { get; private set; }

        public ChallengeSetupScreen(RunMutatorProfile profile)
            : base(ScreenId.LevelSelect, "Challenge & Mutators")
        {
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        }

        public bool IsMutatorEnabled(string mutatorId) => _profile.IsEnabled(mutatorId);

        public bool ToggleMutator(string mutatorId)
        {
            LoadedDailyChallenge = null;
            return _profile.Toggle(mutatorId);
        }

        public DailyChallengeSpec ApplyDailyChallenge(DateTime utcDate)
        {
            DailyChallengeSpec spec = DailyChallengeGenerator.CreateForDate(utcDate);
            _profile.ClearAll();
            for (int i = 0; i < spec.MutatorIds.Count; i++)
            {
                _profile.Enable(spec.MutatorIds[i]);
            }

            LoadedDailyChallenge = spec;
            return spec;
        }

        public void ResetAllMutators()
        {
            _profile.ClearAll();
            LoadedDailyChallenge = null;
        }
    }
}
