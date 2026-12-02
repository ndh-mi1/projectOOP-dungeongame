using System;
using Game.Core.Loop;
using NUnit.Framework;

namespace Game.Core.Tests.Loop
{
    [TestFixture]
    public sealed class ObjectPoolTests
    {
        private sealed class FakePoolableItem : IPoolable
        {
            public int SpawnCount { get; private set; }
            public int DespawnCount { get; private set; }
            public bool IsActive { get; private set; }

            public void OnSpawn()
            {
                SpawnCount++;
                IsActive = true;
            }

            public void OnDespawn()
            {
                DespawnCount++;
                IsActive = false;
            }
        }

        [Test]
        public void Prewarm_AllocatesInitialInstances_AndRentReusesWithoutExtraAllocation()
        {
            // Arrange
            ObjectPool<FakePoolableItem> pool = ObjectPoolFactory.CreatePoolable(() => new FakePoolableItem(), initialCapacity: 4, maxCapacity: 8);

            // Act
            FakePoolableItem a = pool.Rent();
            FakePoolableItem b = pool.Rent();
            pool.Return(a);
            FakePoolableItem reused = pool.Rent();

            // Assert
            Assert.That(pool.TotalCreatedCount, Is.EqualTo(4), "Prewarmed pool must not allocate extra objects while idle instances exist.");
            Assert.That(reused, Is.SameAs(a));
            Assert.That(a.SpawnCount, Is.EqualTo(2));
            Assert.That(a.DespawnCount, Is.EqualTo(1));
            Assert.That(pool.ActiveCount, Is.EqualTo(2));
            Assert.That(pool.AvailableCount, Is.EqualTo(2));
            Assert.That(b.IsActive, Is.True);
        }

        [Test]
        public void Return_IgnoresDuplicateReturn_WithoutCorruptingCounts()
        {
            // Arrange
            ObjectPool<FakePoolableItem> pool = ObjectPoolFactory.CreatePoolable(() => new FakePoolableItem(), initialCapacity: 1, maxCapacity: 4);
            FakePoolableItem item = pool.Rent();

            // Act
            bool firstReturn = pool.Return(item);
            bool duplicateReturn = pool.Return(item);

            // Assert
            Assert.That(firstReturn, Is.True);
            Assert.That(duplicateReturn, Is.False);
            Assert.That(pool.AvailableCount, Is.EqualTo(1));
            Assert.That(pool.ActiveCount, Is.EqualTo(0));
            Assert.That(item.DespawnCount, Is.EqualTo(1));
        }

        [Test]
        public void Return_DropsExcessInstance_WhenPoolReachedMaxCapacity()
        {
            // Arrange
            ObjectPool<FakePoolableItem> pool = ObjectPoolFactory.CreatePoolable(() => new FakePoolableItem(), initialCapacity: 0, maxCapacity: 2);
            FakePoolableItem i1 = pool.Rent();
            FakePoolableItem i2 = pool.Rent();
            FakePoolableItem i3 = pool.Rent();

            // Act
            bool r1 = pool.Return(i1);
            bool r2 = pool.Return(i2);
            bool r3 = pool.Return(i3);

            // Assert
            Assert.That(r1, Is.True);
            Assert.That(r2, Is.True);
            Assert.That(r3, Is.False, "Third return must be discarded when MaxCapacity is 2.");
            Assert.That(pool.AvailableCount, Is.EqualTo(2));
            Assert.That(pool.ActiveCount, Is.EqualTo(0));
        }

        [Test]
        public void Constructor_ThrowsArgumentOutOfRange_WhenInitialExceedsMaxCapacity()
        {
            // Act & Assert
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new ObjectPool<FakePoolableItem>(() => new FakePoolableItem(), initialCapacity: 5, maxCapacity: 3));
        }

        [Test]
        public void Return_ThrowsArgumentNull_WhenItemIsNull()
        {
            // Arrange
            var pool = new ObjectPool<FakePoolableItem>(() => new FakePoolableItem());

            // Act & Assert
            Assert.Throws<ArgumentNullException>(() => pool.Return(null));
        }
    }
}
