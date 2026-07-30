using System.Linq;
using NUnit.Framework;
using Production.Core;

namespace Production.Tests
{
    [TestFixture]
    public sealed class ProductionPlannerTests
    {
        private static ProductionPlan RequirePlan(PlanResult result)
        {
            Assert.IsTrue(result.Success, "Ожидался успешный план, получено: " + result.Error);
            return result.Plan;
        }

        private static PlanError RequireError(PlanResult result)
        {
            Assert.IsFalse(result.Success, "Ожидалась ошибка планирования, но план построен.");
            return result.Error;
        }

        [Test]
        public void SimpleChain_BuildsSingleStepWithExpectedRunsAndDelta()
        {
            var catalog = TestData.SimpleCatalog();
            var planner = new ProductionPlanner(catalog);

            var plan = RequirePlan(planner.CreatePlan(
                TestData.Snapshot((TestData.Wood, 4)),
                TestData.Id(TestData.Plank),
                2));

            Assert.AreEqual(1, plan.Steps.Count, TestData.Describe(plan));
            Assert.AreEqual("plank_from_wood", plan.Steps[0].Recipe.RecipeId);
            Assert.AreEqual(1, plan.Steps[0].Runs, "2 доски получаются за один запуск рецепта");
            Assert.AreEqual(1, plan.TotalOperations);

            Assert.AreEqual(1, TestData.AmountOf(plan.Consumed, TestData.Wood));
            Assert.AreEqual(2, TestData.AmountOf(plan.Produced, TestData.Plank));
            Assert.IsEmpty(plan.Leftovers);
        }

        [Test]
        public void MultiLevelChain_OrdersOperationsSoInputsExistBeforeUse()
        {
            var catalog = TestData.ChainCatalog();
            var planner = new ProductionPlanner(catalog);

            var plan = RequirePlan(planner.CreatePlan(
                TestData.Snapshot((TestData.Wood, 10), (TestData.Ore, 10)),
                TestData.Id(TestData.Box),
                1));

            var order = plan.Steps.Select(s => s.Recipe.RecipeId).ToArray();
            CollectionAssert.AreEqual(
                new[] { "plank_from_wood", "charcoal_from_wood", "ingot_from_ore", "nails_from_ingot", "box_from_parts" },
                order,
                TestData.Describe(plan));

            CollectionAssert.AreEqual(new[] { 2, 2, 2, 2, 1 }, plan.Steps.Select(s => s.Runs).ToArray());
            Assert.AreEqual(9, plan.TotalOperations);
            Assert.AreEqual(20f, plan.TotalDurationSeconds, 0.001f);
        }

        [Test]
        public void MultiLevelChain_ReportsExactDeltaIncludingLeftovers()
        {
            var catalog = TestData.ChainCatalog();
            var planner = new ProductionPlanner(catalog);

            var plan = RequirePlan(planner.CreatePlan(
                TestData.Snapshot((TestData.Wood, 10), (TestData.Ore, 10)),
                TestData.Id(TestData.Box),
                1));

            Assert.AreEqual(6, TestData.AmountOf(plan.Consumed, TestData.Wood));
            Assert.AreEqual(4, TestData.AmountOf(plan.Consumed, TestData.Ore));

            Assert.AreEqual(1, TestData.AmountOf(plan.Produced, TestData.Box));
            Assert.AreEqual(2, TestData.AmountOf(plan.Produced, TestData.Nails),
                "рецепт даёт 4 гвоздя за запуск, 8 произведено, 6 израсходовано");

            // Полностью израсходованные промежуточные предметы в дельту не попадают.
            Assert.AreEqual(0, TestData.AmountOf(plan.Produced, TestData.Plank));
            Assert.AreEqual(0, TestData.AmountOf(plan.Consumed, TestData.Plank));

            CollectionAssert.AreEqual(
                new[] { TestData.Id(TestData.Nails) },
                plan.Leftovers.Select(l => l.Resource).ToArray());
        }

        [Test]
        public void ExistingIntermediates_ReduceNumberOfOperations()
        {
            var catalog = TestData.ChainCatalog();
            var planner = new ProductionPlanner(catalog);

            var plan = RequirePlan(planner.CreatePlan(
                TestData.Snapshot(
                    (TestData.Wood, 10),
                    (TestData.Ore, 10),
                    (TestData.Plank, 4),
                    (TestData.Ingot, 2)),
                TestData.Id(TestData.Box),
                1));

            CollectionAssert.AreEqual(
                new[] { "nails_from_ingot", "box_from_parts" },
                plan.Steps.Select(s => s.Recipe.RecipeId).ToArray(),
                TestData.Describe(plan));

            Assert.AreEqual(0, TestData.AmountOf(plan.Consumed, TestData.Wood), "дерево не понадобилось");
            Assert.AreEqual(0, TestData.AmountOf(plan.Consumed, TestData.Ore), "руда не понадобилась");
            Assert.AreEqual(4, TestData.AmountOf(plan.Consumed, TestData.Plank));
            Assert.AreEqual(2, TestData.AmountOf(plan.Consumed, TestData.Ingot));
        }

        [Test]
        public void MultiUnitRecipe_RoundsRunsUpAndKeepsSurplus()
        {
            var catalog = TestData.SimpleCatalog();
            var planner = new ProductionPlanner(catalog);

            var plan = RequirePlan(planner.CreatePlan(
                TestData.Snapshot((TestData.Wood, 5)),
                TestData.Id(TestData.Plank),
                3));

            Assert.AreEqual(2, plan.Steps[0].Runs, "3 доски требуют двух запусков рецепта на 2 доски");
            Assert.AreEqual(2, TestData.AmountOf(plan.Consumed, TestData.Wood));
            Assert.AreEqual(4, TestData.AmountOf(plan.Produced, TestData.Plank),
                "произведено 4 при запрошенных 3, одна остаётся в излишке");
        }

        [Test]
        public void ExistingStockOfTarget_DoesNotCountTowardsRequest()
        {
            var catalog = TestData.SimpleCatalog();
            var planner = new ProductionPlanner(catalog);

            var plan = RequirePlan(planner.CreatePlan(
                TestData.Snapshot((TestData.Wood, 10), (TestData.Plank, 5)),
                TestData.Id(TestData.Plank),
                2));

            Assert.AreEqual(1, plan.Steps.Count, "запрошены новые единицы, имеющийся запас цели не засчитывается");
            Assert.AreEqual(2, TestData.AmountOf(plan.Produced, TestData.Plank));
        }

        [Test]
        public void InsufficientBasics_ReportsEveryMissingResourceWithTotals()
        {
            var catalog = TestData.ChainCatalog();
            var planner = new ProductionPlanner(catalog);

            var error = RequireError(planner.CreatePlan(
                TestData.Snapshot(),
                TestData.Id(TestData.Box),
                1));

            Assert.AreEqual(PlanErrorCode.InsufficientBasicResources, error.Code);
            Assert.AreEqual(2, error.MissingResources.Count, error.Message);
            Assert.AreEqual(6, TestData.AmountOf(error.MissingResources, TestData.Wood),
                "2 бревна на доски и 4 на уголь");
            Assert.AreEqual(4, TestData.AmountOf(error.MissingResources, TestData.Ore));
        }

        [Test]
        public void PartiallyAvailableBasics_ReportOnlyTheShortfall()
        {
            var catalog = TestData.ChainCatalog();
            var planner = new ProductionPlanner(catalog);

            var error = RequireError(planner.CreatePlan(
                TestData.Snapshot((TestData.Wood, 4), (TestData.Ore, 10)),
                TestData.Id(TestData.Box),
                1));

            Assert.AreEqual(PlanErrorCode.InsufficientBasicResources, error.Code);
            CollectionAssert.AreEqual(
                new[] { TestData.Id(TestData.Wood) },
                error.MissingResources.Select(m => m.Resource).ToArray());
            Assert.AreEqual(2, error.MissingResources[0].Amount, "из 6 брёвен есть 4");
        }

        [Test]
        public void MissingRecipe_IsReportedAsExplicitError()
        {
            var catalog = TestData.MissingRecipeCatalog();
            var planner = new ProductionPlanner(catalog);

            var error = RequireError(planner.CreatePlan(
                TestData.Snapshot((TestData.Wood, 100)),
                TestData.Id("widget"),
                1));

            Assert.AreEqual(PlanErrorCode.MissingRecipe, error.Code);
            StringAssert.Contains("gizmo", error.Message);
        }

        [Test]
        public void CyclicDependency_IsDetectedAndPathReported()
        {
            var catalog = TestData.CyclicCatalog();
            var planner = new ProductionPlanner(catalog);

            var error = RequireError(planner.CreatePlan(
                TestData.Snapshot(),
                TestData.Id("alpha"),
                1));

            Assert.AreEqual(PlanErrorCode.CyclicDependency, error.Code);
            CollectionAssert.AreEqual(
                new[] { TestData.Id("alpha"), TestData.Id("beta"), TestData.Id("alpha") },
                error.CyclePath.ToArray());
        }

        [Test]
        public void SharedIntermediateInTwoBranches_IsNotMistakenForCycle()
        {
            // Дерево используется и досками, и углём: повтор ресурса в соседних ветках циклом не является.
            var catalog = TestData.ChainCatalog();
            var planner = new ProductionPlanner(catalog);

            var result = planner.CreatePlan(
                TestData.Snapshot((TestData.Wood, 10), (TestData.Ore, 10)),
                TestData.Id(TestData.Box),
                1);

            Assert.IsTrue(result.Success, "Ожидался план, получено: " + result.Error);
        }

        [Test]
        public void RepeatedPlanning_WithSameInputGivesIdenticalResult()
        {
            var catalog = TestData.ChainCatalog();
            var planner = new ProductionPlanner(catalog);
            var snapshot = TestData.Snapshot((TestData.Wood, 10), (TestData.Ore, 10));

            var first = RequirePlan(planner.CreatePlan(snapshot, TestData.Id(TestData.Box), 2));
            var second = RequirePlan(planner.CreatePlan(snapshot, TestData.Id(TestData.Box), 2));

            CollectionAssert.AreEqual(
                first.Steps.Select(s => $"{s.Recipe.RecipeId}:{s.Runs}").ToArray(),
                second.Steps.Select(s => $"{s.Recipe.RecipeId}:{s.Runs}").ToArray());
            CollectionAssert.AreEqual(
                first.Consumed.Select(c => $"{c.Resource}:{c.Amount}").ToArray(),
                second.Consumed.Select(c => $"{c.Resource}:{c.Amount}").ToArray());
            CollectionAssert.AreEqual(
                first.Produced.Select(p => $"{p.Resource}:{p.Amount}").ToArray(),
                second.Produced.Select(p => $"{p.Resource}:{p.Amount}").ToArray());
        }

        [Test]
        public void Planning_DoesNotTouchActualInventory()
        {
            var catalog = TestData.ChainCatalog();
            var inventory = TestData.InventoryWith(catalog, (TestData.Wood, 10), (TestData.Ore, 10));
            var versionBefore = inventory.Version;
            var planner = new ProductionPlanner(catalog);

            RequirePlan(planner.CreatePlan(inventory.CreateSnapshot(), TestData.Id(TestData.Box), 1));

            Assert.AreEqual(10, inventory.Get(TestData.Id(TestData.Wood)));
            Assert.AreEqual(10, inventory.Get(TestData.Id(TestData.Ore)));
            Assert.AreEqual(0, inventory.Get(TestData.Id(TestData.Box)));
            Assert.AreEqual(versionBefore, inventory.Version, "расчёт не должен менять версию инвентаря");
        }

        [Test]
        public void FailedPlanning_LeavesInventoryUntouched()
        {
            var catalog = TestData.ChainCatalog();
            var inventory = TestData.InventoryWith(catalog, (TestData.Wood, 1));
            var versionBefore = inventory.Version;
            var planner = new ProductionPlanner(catalog);

            var result = planner.CreatePlan(inventory.CreateSnapshot(), TestData.Id(TestData.Box), 1);

            Assert.IsFalse(result.Success);
            Assert.AreEqual(1, inventory.Get(TestData.Id(TestData.Wood)));
            Assert.AreEqual(versionBefore, inventory.Version);
        }

        [Test]
        public void SnapshotPassedToPlanner_IsNotModified()
        {
            var catalog = TestData.ChainCatalog();
            var planner = new ProductionPlanner(catalog);
            var snapshot = TestData.Snapshot((TestData.Wood, 10), (TestData.Ore, 10));

            RequirePlan(planner.CreatePlan(snapshot, TestData.Id(TestData.Box), 1));

            Assert.AreEqual(10, snapshot.Get(TestData.Id(TestData.Wood)));
            Assert.AreEqual(10, snapshot.Get(TestData.Id(TestData.Ore)));
        }

        [Test]
        public void NonPositiveAmount_IsRejected()
        {
            var catalog = TestData.SimpleCatalog();
            var planner = new ProductionPlanner(catalog);

            Assert.AreEqual(PlanErrorCode.InvalidAmount,
                RequireError(planner.CreatePlan(TestData.Snapshot(), TestData.Id(TestData.Plank), 0)).Code);
            Assert.AreEqual(PlanErrorCode.InvalidAmount,
                RequireError(planner.CreatePlan(TestData.Snapshot(), TestData.Id(TestData.Plank), -5)).Code);
        }

        [Test]
        public void UnknownTarget_IsRejected()
        {
            var catalog = TestData.SimpleCatalog();
            var planner = new ProductionPlanner(catalog);

            var error = RequireError(planner.CreatePlan(TestData.Snapshot(), TestData.Id("nonexistent"), 1));
            Assert.AreEqual(PlanErrorCode.UnknownResource, error.Code);
        }

        [Test]
        public void BasicResourceAsTarget_IsRejected()
        {
            var catalog = TestData.SimpleCatalog();
            var planner = new ProductionPlanner(catalog);

            var error = RequireError(planner.CreatePlan(
                TestData.Snapshot((TestData.Wood, 10)),
                TestData.Id(TestData.Wood),
                1));

            Assert.AreEqual(PlanErrorCode.TargetIsBasic, error.Code);
        }

        [Test]
        public void PlanCarriesInventoryVersionItWasBuiltFor()
        {
            var catalog = TestData.SimpleCatalog();
            var planner = new ProductionPlanner(catalog);

            var plan = RequirePlan(planner.CreatePlan(
                TestData.SnapshotWithVersion(7, (TestData.Wood, 10)),
                TestData.Id(TestData.Plank),
                1));

            Assert.AreEqual(7, plan.SourceInventoryVersion);
        }
    }
}
