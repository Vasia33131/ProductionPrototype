using NUnit.Framework;
using Production.Core;

namespace Production.Tests
{
    [TestFixture]
    public sealed class InventoryTests
    {
        private ProductionCatalog _catalog;
        private Inventory _inventory;

        [SetUp]
        public void SetUp()
        {
            _catalog = TestData.SimpleCatalog();
            _inventory = new Inventory(_catalog);
        }

        [Test]
        public void AddBasic_IncreasesAmountAndVersion()
        {
            var versionBefore = _inventory.Version;

            Assert.IsTrue(_inventory.AddBasic(TestData.Id(TestData.Wood), 3).Success);

            Assert.AreEqual(3, _inventory.Get(TestData.Id(TestData.Wood)));
            Assert.AreNotEqual(versionBefore, _inventory.Version);
        }

        [Test]
        public void RemoveBasic_CannotDriveAmountBelowZero()
        {
            _inventory.AddBasic(TestData.Id(TestData.Wood), 2);

            var result = _inventory.RemoveBasic(TestData.Id(TestData.Wood), 5);

            Assert.AreEqual(InventoryOperationStatus.NotEnough, result.Status);
            Assert.AreEqual(2, _inventory.Get(TestData.Id(TestData.Wood)));
        }

        [Test]
        public void CraftableResource_CannotBeAddedManually()
        {
            var result = _inventory.AddBasic(TestData.Id(TestData.Plank), 1);

            Assert.AreEqual(InventoryOperationStatus.NotBasicResource, result.Status);
            Assert.AreEqual(0, _inventory.Get(TestData.Id(TestData.Plank)));
        }

        [Test]
        public void UnknownResource_IsRejected()
        {
            var result = _inventory.AddBasic(TestData.Id("nonexistent"), 1);

            Assert.AreEqual(InventoryOperationStatus.UnknownResource, result.Status);
        }

        [Test]
        public void NonPositiveAmount_IsRejected()
        {
            Assert.AreEqual(InventoryOperationStatus.InvalidAmount,
                _inventory.AddBasic(TestData.Id(TestData.Wood), 0).Status);
            Assert.AreEqual(InventoryOperationStatus.InvalidAmount,
                _inventory.RemoveBasic(TestData.Id(TestData.Wood), -2).Status);
        }

        [Test]
        public void Snapshot_IsDetachedFromLaterChanges()
        {
            _inventory.AddBasic(TestData.Id(TestData.Wood), 5);
            var snapshot = _inventory.CreateSnapshot();

            _inventory.AddBasic(TestData.Id(TestData.Wood), 5);

            Assert.AreEqual(5, snapshot.Get(TestData.Id(TestData.Wood)), "снимок не должен меняться вслед за инвентарём");
            Assert.AreEqual(10, _inventory.Get(TestData.Id(TestData.Wood)));
        }

        [Test]
        public void ChangedEvent_FiresOnEveryModification()
        {
            var calls = 0;
            _inventory.Changed += () => calls++;

            _inventory.AddBasic(TestData.Id(TestData.Wood), 1);
            _inventory.RemoveBasic(TestData.Id(TestData.Wood), 1);

            Assert.AreEqual(2, calls);
        }
    }
}
