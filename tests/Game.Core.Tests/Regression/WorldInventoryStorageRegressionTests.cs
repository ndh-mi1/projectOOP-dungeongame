using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Entities;
using Game.Core.Events;
using Game.Core.Exceptions;
using Game.Core.Items;
using Game.Core.Loop;
using Game.Core.Storage;
using Game.Core.Tests.Fakes;
using Game.Core.ValueObjects;
using Game.Core.World;
using NUnit.Framework;

namespace Game.Core.Tests.Regression
{
    /// <summary>
    /// Regression tests locking TV2 bug fixes and verifying isolated TV2 logic
    /// using TV1 Mocks/Stubs (<see cref="SpyGameEventBus"/>, <see cref="StubDamageableTarget"/>, <see cref="StubEnemyAI"/>).
    /// Satisfies Checklist 5.1 &amp; 5.2.
    /// </summary>
    [TestFixture]
    public sealed class WorldInventoryStorageRegressionTests
    {
        [Test]
        public void Regression_BugTv2_01_FloorOutOfBoundsQuery_NeverThrowsAndReturnsOpaqueVoid()
        {
            // Arrange
            var floor = new Floor(1, 8, 8);

            // Act
            TileKind negative = floor.GetTile(-5, -1);
            TileKind oversize = floor.GetTile(100, 100);

            // Assert
            Assert.AreSame(TileKind.Void, negative);
            Assert.AreSame(TileKind.Void, oversize);
            Assert.IsFalse(floor.IsWalkable(-1, 0));
            Assert.IsTrue(floor.IsOpaque(8, 8));
        }

        [Test]
        public void Regression_BugTv2_02_Blob47_StripsOrphanDiagonalBitsToPreventCornerPinch()
        {
            // Arrange: bitmask has NE(16) and SE(32) set, but East(2) is NOT set -> both diagonals must be cleared
            int rawInvalidMask = 1 | 4 | 16 | 32; // N + S + NE + SE (missing E)

            // Act
            int cleaned = Blob47Autotiler.BitmaskToSpriteIndex(rawInvalidMask);

            // Assert: only N(1) and S(4) remain
            Assert.AreEqual(1 | 4, cleaned);
        }

        [Test]
        public void Regression_BugTv2_03_ShopBuyWhenInventoryFull_IsAtomicAndPublishesNoPurchaseEvent()
        {
            // Arrange: use SpyGameEventBus (Mock of TV1 IGameEventBus)
            var spyBus = new SpyGameEventBus();
            var wallet = new Wallet(200, spyBus);
            var inventory = new Inventory(capacity: 1, spyBus);
            inventory.AddItem(new HealthPotion());

            var offer = new ShopOffer("axe", "Battle Axe", price: 80, stock: 2, () => new Weapon("Battle Axe", 15));
            var shop = new ShopSystem(new[] { offer }, spyBus);
            int eventsBefore = spyBus.PublishedEvents.Count;

            // Act
            bool bought = shop.TryBuy("axe", wallet, inventory);

            // Assert
            Assert.IsFalse(bought);
            Assert.AreEqual(200, wallet.Gold);
            Assert.AreEqual(2, offer.Stock);
            Assert.AreEqual(eventsBefore, spyBus.PublishedEvents.Count);
        }

        [Test]
        public void Regression_BugTv2_04_SaveManager_CorruptOrNegativeHealthSave_RejectedSafely()
        {
            // Arrange
            var storage = new InMemorySaveStorage();
            var serializer = new TestJsonSerializer();
            var saveManager = new SaveManager(storage, serializer);

            var invalidData = new GameSaveData
            {
                SchemaVersion = GameSaveData.CurrentSchemaVersion,
                FloorNumber = 1,
                Player = new PlayerSaveData
                {
                    Name = "Huy",
                    CurrentHealth = -10,
                    MaxHealth = 100,
                    CurrentMana = 20,
                    MaxMana = 50,
                    BaseSpeed = 5f,
                    Level = 1
                }
            };

            storage.Write("save_tampered", serializer.Serialize(invalidData));

            // Act & Assert
            Assert.Throws<SaveDataCorruptedException>(() => saveManager.Load("tampered"));
            Assert.IsFalse(saveManager.TryLoad("tampered", out GameSaveData loaded, out string error));
            Assert.IsNull(loaded);
            Assert.IsFalse(string.IsNullOrWhiteSpace(error));
        }

        [Test]
        public void Regression_BugTv2_05_WeaponSwap_ClearsOldEnchantmentsAndRespectsMaxCap()
        {
            // Arrange
            var slots = new EquipmentSlots();
            var sword = new Weapon("Sword", 10);
            var hammer = new Weapon("Hammer", 14, isBlunt: true);

            slots.EquipWeapon(sword);
            Assert.IsTrue(slots.Enchant(w => new FireEnchantment(w)));
            Assert.IsTrue(slots.Enchant(w => new PoisonEnchantment(w)));
            Assert.IsTrue(slots.Enchant(w => new SharpnessEnchantment(w)));
            Assert.IsFalse(slots.Enchant(w => new FrostEnchantment(w)), "4th enchantment must be blocked.");

            // Act: swap to Hammer
            Weapon previous = slots.EquipWeapon(hammer);

            // Assert: old weapon returned, enchantments reset cleanly
            Assert.AreSame(sword, previous);
            Assert.AreEqual(0, slots.EnchantmentCount);
            Assert.AreEqual(14, slots.ActiveWeapon.BaseDamage);
            Assert.AreEqual(0, slots.ActiveWeapon.EnchantmentNames.Count);
        }

        [Test]
        public void Regression_BugTv2_06_DisposedListeners_UnsubscribeCleanlyWithZeroLeaks()
        {
            // Arrange: SpyGameEventBus tracks exact Subscribe/Unsubscribe counts
            var spyBus = new SpyGameEventBus();
            var floor = new Floor(1, 10, 10);
            floor.SetTile(2, 2, TileKind.Lava);

            var roller = new LootRoller(new[] { new LootTableEntry(LootCategory.HealthPotion, 100) }, new Random(1));
            var director = new LootDirector(spyBus, roller, new StandardEnemyLootFactory(), new BossChestLootFactory(), new Random(1));
            var floorListener = new FloorReactionListener(floor, spyBus);
            var scoreListener = new HighScoreRunListener(spyBus, new HighScoreTracker(new InMemorySaveStorage(), new TestJsonSerializer()), "Huy");

            Assert.AreEqual(3, spyBus.SubscribeCount);

            // Act: dispose all 3 TV2 listeners
            director.Dispose();
            floorListener.Dispose();
            scoreListener.Dispose();

            // Publish events after disposal -> must be ignored
            spyBus.Publish(new EnemyKilledEvent(Guid.NewGuid(), "Goblin", new GridPos(1, 1), 10));
            spyBus.Publish(new ReactionTriggeredEvent(ReactionType.Solidify, new GridPos(2, 2), new[] { new GridPos(2, 2) }, 0, transformDuration: 5f));
            spyBus.Publish(new RunEndedEvent(true, 1000, 60f, 3, 10, 1));

            // Assert: 0 leaks and stale events ignored
            Assert.AreEqual(spyBus.SubscribeCount, spyBus.UnsubscribeCount);
            Assert.AreEqual(0, director.GroundLoot.Count);
            Assert.AreEqual(TileType.Lava, floor.GetTile(2, 2).Type);
        }

        [Test]
        public void IsolatedTV2_StubDamageableAndStubEnemyAI_WorkWithoutTV1ConcreteImplementations()
        {
            // Arrange: pure TV2 logic tested against TV1 interface stubs
            var stubTarget = new StubDamageableTarget(maxHealth: 50);
            var stubAI = new StubEnemyAI("StubKite", new GridPos(3, 4));
            var enemy = new Enemy("StubGoblin", "Goblin", 1f, 1f, 30, 3f, 15, stubAI);
            IWeapon enchanted = new FireEnchantment(new Weapon("Blade", 10, critChance: 0f));

            // Act
            DamageInfo rolled = enchanted.RollDamage(new Random(1));
            stubTarget.TakeDamage(rolled);
            GameSaveData snapshot = SaveManager.CaptureSnapshot(
                new RoguePlayer("Huy", 0f, 0f, 100, 5f, 50),
                new EquipmentSlots(),
                new Inventory(4),
                new Floor(1, 10, 10),
                dungeonSeed: 7,
                enemies: new[] { enemy });

            // Assert
            Assert.AreEqual(35, stubTarget.CurrentHealth);
            Assert.AreEqual(1, stubTarget.ReceivedDamages.Count);
            Assert.AreEqual(DamageType.Fire, stubTarget.ReceivedDamages[0].Type);
            Assert.AreEqual("StubKite", snapshot.Enemies[0].BehaviorName);
        }
    }
}
