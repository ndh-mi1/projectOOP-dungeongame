using System;
using System.Collections.Generic;
using System.IO;
using Game.Core.Events;
using Game.Core.Exceptions;
using Game.Core.Items;
using Game.Core.Storage;
using Game.Core.Tests.Fakes;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    [TestFixture]
    public class WalletAndShopTests
    {
        [Test]
        public void Wallet_TrySpend_InsufficientGold_ReturnsFalseAndLeavesBalanceUnchanged()
        {
            // Arrange
            var wallet = new Wallet(30);

            // Act
            bool spent = wallet.TrySpend(50);

            // Assert
            Assert.IsFalse(spent);
            Assert.AreEqual(30, wallet.Gold);
        }

        [Test]
        public void Wallet_AddAndSpend_PublishesGoldChangedEvents()
        {
            // Arrange
            var bus = new GameEventBus();
            var wallet = new Wallet(10, bus);
            GoldChangedEvent lastEvent = null;
            bus.Subscribe<GoldChangedEvent>(e => lastEvent = e);

            // Act
            wallet.AddGold(25);
            bool ok = wallet.TrySpend(15);

            // Assert
            Assert.IsTrue(ok);
            Assert.AreEqual(20, wallet.Gold);
            Assert.IsNotNull(lastEvent);
            Assert.AreEqual(20, lastEvent.CurrentGold);
            Assert.AreEqual(-15, lastEvent.Delta);
        }

        [Test]
        public void ShopSystem_TryBuy_SucceedsAndDecrementsStockAndGold()
        {
            // Arrange
            var bus = new GameEventBus();
            var wallet = new Wallet(100, bus);
            var inventory = new Inventory(4);
            var shop = new ShopSystem(new[]
            {
                new ShopOffer("hp_potion", "Health Potion", price: 25, stock: 1, () => new HealthPotion(30))
            }, bus);

            ShopPurchaseEvent purchased = null;
            bus.Subscribe<ShopPurchaseEvent>(e => purchased = e);

            // Act
            bool firstBuy = shop.TryBuy("hp_potion", wallet, inventory);
            bool secondBuy = shop.TryBuy("hp_potion", wallet, inventory);

            // Assert
            Assert.IsTrue(firstBuy);
            Assert.IsFalse(secondBuy, "Sold-out offer must reject second purchase.");
            Assert.AreEqual(75, wallet.Gold);
            Assert.AreEqual(1, inventory.Count);
            Assert.IsNotNull(purchased);
            Assert.AreEqual("hp_potion", purchased.OfferId);
        }

        [Test]
        public void ShopSystem_TryBuy_WhenInventoryFull_DoesNotDeductGoldOrStock()
        {
            // Arrange
            var wallet = new Wallet(100);
            var inventory = new Inventory(capacity: 1);
            inventory.AddItem(new ManaPotion());

            var offer = new ShopOffer("sword", "Sword", price: 40, stock: 2, () => new Weapon("Sword", 10));
            var shop = new ShopSystem(new[] { offer });

            // Act
            bool bought = shop.TryBuy("sword", wallet, inventory);

            // Assert
            Assert.IsFalse(bought);
            Assert.AreEqual(100, wallet.Gold);
            Assert.AreEqual(2, offer.Stock);
        }

        [Test]
        public void ShopSystem_Sell_RemovesItemAndRefundsHalfPrice()
        {
            // Arrange
            var wallet = new Wallet(0);
            var inventory = new Inventory(3);
            var sword = new Weapon("Old Sword", 8);
            inventory.AddItem(sword);
            var shop = new ShopSystem(Array.Empty<ShopOffer>());

            // Act
            int refund = shop.Sell(sword, basePrice: 50, wallet, inventory);

            // Assert
            Assert.AreEqual(25, refund);
            Assert.AreEqual(25, wallet.Gold);
            Assert.IsFalse(inventory.Contains(sword));
        }
    }

    [TestFixture]
    public class ContentCatalogTests
    {
        private ContentCatalogLoader _loader;

        [SetUp]
        public void SetUp()
        {
            _loader = new ContentCatalogLoader(new TestJsonSerializer());
        }

        [Test]
        public void ParseLevels_RealStreamingAssetsFile_Contains10DistinctPCUs()
        {
            // Arrange
            string path = FindRepoFile("StreamingAssets", "Data", "levels.json");
            string json = File.ReadAllText(path);

            // Act
            LevelCatalogData catalog = _loader.ParseLevels(json);

            // Assert: 8 Story floors + Endless + BossRush = 10 PCUs
            Assert.AreEqual(10, catalog.Levels.Count);
            Assert.AreEqual("Story", catalog.Levels[0].Mode);
            Assert.AreEqual("Endless", catalog.Levels[8].Mode);
            Assert.AreEqual("BossRush", catalog.Levels[9].Mode);
        }

        [Test]
        public void ParseBalancing_RealStreamingAssetsFile_BuildsWorkingShopOffers()
        {
            // Arrange
            string path = FindRepoFile("StreamingAssets", "Data", "balancing.json");
            string json = File.ReadAllText(path);

            // Act
            BalancingCatalogData balancing = _loader.ParseBalancing(json);
            List<ShopOffer> offers = ContentCatalogLoader.BuildShopOffers(balancing);
            var shop = new ShopSystem(offers);
            var wallet = new Wallet(500);
            var inventory = new Inventory(8);

            // Assert: >= 4 enemies & >= 4 items, and buying an offer creates a real Item
            Assert.GreaterOrEqual(balancing.Enemies.Count, 7);
            Assert.GreaterOrEqual(balancing.Items.Count, 7);
            Assert.IsTrue(shop.TryBuy("crystal_hammer", wallet, inventory));
            Assert.AreEqual(1, inventory.Count);
            Assert.AreEqual("Crystal Warhammer", inventory.Items[0].Name);
        }

        [Test]
        public void ParseLevels_DuplicateIds_ThrowsInvalidConfigDataException()
        {
            // Arrange
            string duplicateJson = @"{
                ""SchemaVersion"": 1,
                ""Levels"": [
                    { ""Id"": ""dup"", ""FloorNumber"": 1, ""Name"": ""A"", ""Width"": 30, ""Height"": 30, ""MaxBspDepth"": 3, ""EnemyBudget"": 5 },
                    { ""Id"": ""dup"", ""FloorNumber"": 2, ""Name"": ""B"", ""Width"": 30, ""Height"": 30, ""MaxBspDepth"": 3, ""EnemyBudget"": 5 }
                ]
            }";

            // Act & Assert
            Assert.Throws<InvalidConfigDataException>(() => _loader.ParseLevels(duplicateJson));
        }

        private static string FindRepoFile(params string[] segments)
        {
            string cwdCandidate = Path.Combine(new[] { Directory.GetCurrentDirectory() }.ConcatWith(segments));
            if (File.Exists(cwdCandidate))
            {
                return cwdCandidate;
            }

            string dir = TestContext.CurrentContext.TestDirectory;
            for (int i = 0; i < 8 && dir != null; i++)
            {
                string candidate = Path.Combine(new[] { dir }.ConcatWith(segments));
                if (File.Exists(candidate))
                {
                    return candidate;
                }

                dir = Directory.GetParent(dir)?.FullName;
            }

            Assert.Fail($"Could not locate {string.Join("/", segments)}");
            return string.Empty;
        }
    }

    internal static class PathHelperExtensions
    {
        public static string[] ConcatWith(this string[] prefix, string[] suffix)
        {
            var result = new string[prefix.Length + suffix.Length];
            Array.Copy(prefix, 0, result, 0, prefix.Length);
            Array.Copy(suffix, 0, result, prefix.Length, suffix.Length);
            return result;
        }
    }
}
