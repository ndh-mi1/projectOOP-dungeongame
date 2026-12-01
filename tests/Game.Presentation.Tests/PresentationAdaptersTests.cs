using System;
using System.Collections.Generic;
using Game.Core.AI;
using Game.Core.Combat;
using Game.Core.Entities;
using Game.Core.Events;
using Game.Core.Loop;
using Game.Core.ValueObjects;
using Game.Presentation.CombatViews;
using Game.Presentation.Player;
using NUnit.Framework;

namespace Game.Presentation.Tests
{
    [TestFixture]
    public sealed class PresentationAdaptersTests
    {
        private static MasterManifestSpriteProvider CreateSampleSpriteProvider()
        {
            var clips = new List<SpriteClipInfo>
            {
                new SpriteClipInfo("knight", "down", "idle", "heroes/knight_down_idle.png", 64, 64, 4, new[] { 150, 150, 150, 150 }),
                new SpriteClipInfo("knight", "side", "walk", "heroes/knight_side_walk.png", 64, 64, 6, new[] { 100, 100, 100, 100, 100, 100 }),
                new SpriteClipInfo("knight", "side", "idle", "heroes/knight_side_idle.png", 64, 64, 4, new[] { 150, 150, 150, 150 }),
                new SpriteClipInfo("knight", "down", "attack", "heroes/knight_down_attack.png", 64, 64, 4, new[] { 80, 80, 80, 80 }),
                new SpriteClipInfo("knight", "down", "death", "heroes/knight_down_death.png", 64, 64, 4, new[] { 120, 120, 120, 120 })
            };

            return new MasterManifestSpriteProvider(clips);
        }

        [Test]
        public void MasterManifestSpriteProvider_MapsLeftFacingToSide_WithMirrorTrue()
        {
            // Arrange
            MasterManifestSpriteProvider provider = CreateSampleSpriteProvider();

            // Act
            bool found = provider.TryGetClip("knight", "left", "walk", out SpriteClipInfo clip);

            // Assert
            Assert.That(found, Is.True);
            Assert.That(clip, Is.Not.Null);
            Assert.That(clip.Facing, Is.EqualTo("left"));
            Assert.That(clip.MirrorForLeft, Is.True);
            Assert.That(clip.SheetRelativePath, Is.EqualTo("heroes/knight_side_walk.png"));
        }

        [Test]
        public void ActorView_SyncView_UpdatesFacingLeftAndMirrorFlag_WhenActorMovesWest()
        {
            // Arrange
            var player = new RoguePlayer("Hero", 5.0f, 5.0f, maxHealth: 100, baseSpeed: 5.0f, maxMana: 50);
            MasterManifestSpriteProvider provider = CreateSampleSpriteProvider();
            var view = new ActorView(player, "knight", provider);

            // Act
            player.Move(-1.0f, 0.0f, 0.2f);
            ActorRenderSnapshot snapshot = view.SyncView();

            // Assert
            Assert.That(snapshot.Facing, Is.EqualTo("left"));
            Assert.That(snapshot.AnimationKey, Is.EqualTo("walk"));
            Assert.That(snapshot.FlipX, Is.True);
            Assert.That(snapshot.Clip, Is.Not.Null);
        }

        [Test]
        public void ActorView_SyncView_SetsInvulnerableFlash_WhenActorInHurtIFrames()
        {
            // Arrange
            var player = new RoguePlayer("Hero", 5.0f, 5.0f, maxHealth: 100, baseSpeed: 5.0f, maxMana: 50);
            MasterManifestSpriteProvider provider = CreateSampleSpriteProvider();
            var view = new ActorView(player, "knight", provider);
            player.TriggerInvulnerability(0.3f);

            // Act
            ActorRenderSnapshot snapshot = view.SyncView();

            // Assert
            Assert.That(snapshot.IsInvulnerableFlash, Is.True);
            Assert.That(snapshot.AnimationKey, Is.EqualTo("hurt"));
            Assert.That(snapshot.Clip, Is.Not.Null, "Missing hurt clip should safely fall back to idle clip.");
        }

        [Test]
        public void PlayerInputAdapter_PrioritizesDiscreteAction_OverContinuousMovement()
        {
            // Arrange
            var adapter = new PlayerInputAdapter();
            adapter.SetMoveInput(1.0f, 0.0f);
            adapter.QueueAttack();
            adapter.QueueDash();

            // Act
            IPlayerCommand first = adapter.PollCommand();
            IPlayerCommand second = adapter.PollCommand();
            IPlayerCommand third = adapter.PollCommand();

            // Assert
            Assert.That(first, Is.InstanceOf<AttackCommand>());
            Assert.That(second, Is.InstanceOf<DashCommand>());
            Assert.That(third, Is.InstanceOf<MoveCommand>());
        }

        [Test]
        public void PlayerInputAdapter_IgnoresDeadZoneInput_AndReturnsNull()
        {
            // Arrange
            var adapter = new PlayerInputAdapter();
            adapter.SetMoveInput(0.01f, -0.02f);

            // Act
            IPlayerCommand command = adapter.PollCommand();

            // Assert
            Assert.That(command, Is.Null);
        }

        [Test]
        public void CombatHudView_SubscribesToEvents_AndStopsReceivingAfterDispose()
        {
            // Arrange
            var eventBus = new GameEventBus();
            var hud = new CombatHudView(eventBus);

            // Act
            eventBus.Publish(new EnemyKilledEvent(Guid.NewGuid(), "slime", new GridPos(2, 2), 30));
            eventBus.Publish(new ReactionTriggeredEvent(ReactionType.Shatter, new GridPos(3, 3), new[] { new GridPos(3, 3) }, 45));
            eventBus.Publish(new RunEndedEvent(isVictory: true, finalScore: 1500, elapsedSeconds: 95.0f, floorsCleared: 3, enemiesKilled: 12, bossesKilled: 1));

            hud.Dispose();

            // Publish after Dispose — must NOT mutate HUD state (leak prevention check)
            eventBus.Publish(new EnemyKilledEvent(Guid.NewGuid(), "bat", new GridPos(4, 4), 50));

            // Assert
            Assert.That(hud.TotalKillsObserved, Is.EqualTo(1));
            Assert.That(hud.TotalExperienceObserved, Is.EqualTo(30));
            Assert.That(hud.HasReactionBanner, Is.True);
            Assert.That(hud.LastReactionType, Is.EqualTo(ReactionType.Shatter));
            Assert.That(hud.LastReactionDamage, Is.EqualTo(45));
            Assert.That(hud.IsRunEnded, Is.True);
            Assert.That(hud.IsVictory, Is.True);
            Assert.That(hud.FinalScore, Is.EqualTo(1500));
        }

        [Test]
        public void CombatHudView_SyncPlayerAndBoss_TracksHealthAndPhase()
        {
            // Arrange
            var eventBus = new GameEventBus();
            using (var hud = new CombatHudView(eventBus))
            {
                var player = new RoguePlayer("Hero", 1.0f, 1.0f, maxHealth: 100, baseSpeed: 5.0f, maxMana: 80);
                player.TakeDamage(new DamageInfo(25, DamageType.Physical, false));
                player.ConsumeMana(20);

                var boss = new BossEnemy(
                    Guid.NewGuid(),
                    "Dark Knight",
                    "dark_knight_boss",
                    initialX: 8.0f,
                    initialY: 8.0f,
                    maxHealth: 200,
                    baseSpeed: 4.0f,
                    experienceReward: 200,
                    phase1AI: new ChaseAI(),
                    eventBus: eventBus);

                boss.TakeDamage(new DamageInfo(100, DamageType.Fire, false)); // 50% HP -> Phase 2

                // Act
                hud.SyncPlayer(player);
                hud.SyncBoss(boss);

                // Assert
                Assert.That(hud.PlayerCurrentHealth, Is.EqualTo(75));
                Assert.That(hud.PlayerHealthRatio, Is.EqualTo(0.75f).Within(0.001f));
                Assert.That(hud.PlayerCurrentMana, Is.EqualTo(60));
                Assert.That(hud.HasActiveBoss, Is.True);
                Assert.That(hud.ActiveBossName, Is.EqualTo("Dark Knight"));
                Assert.That(hud.ActiveBossPhase, Is.EqualTo(2));
                Assert.That(hud.ActiveBossHealthRatio, Is.EqualTo(0.50f).Within(0.001f));
            }
        }

        [Test]
        public void AtlasAnimationBuilder_BuildsLoopingWalkAndOneShotAttackDescriptors()
        {
            // Arrange
            var builder = new AtlasAnimationBuilder();
            var walkClip = new SpriteClipInfo("knight", "side", "walk", "heroes/knight_side_walk.png", 64, 64, 4, new[] { 100, 100, 100, 100 });
            var attackClip = new SpriteClipInfo("knight", "down", "attack", "heroes/knight_down_attack.png", 64, 64, 4, new[] { 125, 125, 125, 125 });

            // Act
            AnimationClipDescriptor walkDesc = builder.BuildDescriptor(walkClip);
            AnimationClipDescriptor attackDesc = builder.BuildDescriptor(attackClip);

            // Assert
            Assert.That(walkDesc.ClipName, Is.EqualTo("knight_side_walk"));
            Assert.That(walkDesc.IsLooping, Is.True);
            Assert.That(walkDesc.SampleRate, Is.EqualTo(10.0f).Within(0.01f));
            Assert.That(walkDesc.Frames.Count, Is.EqualTo(4));
            Assert.That(walkDesc.Frames[3].X, Is.EqualTo(192));

            Assert.That(attackDesc.ClipName, Is.EqualTo("knight_down_attack"));
            Assert.That(attackDesc.IsLooping, Is.False);
            Assert.That(attackDesc.SampleRate, Is.EqualTo(8.0f).Within(0.01f));
            Assert.That(attackDesc.PixelsPerUnit, Is.EqualTo(32));
        }
    }
}
