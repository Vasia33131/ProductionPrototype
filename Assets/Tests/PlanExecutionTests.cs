using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Production.Core;

namespace Production.Tests
{
    [TestFixture]
    public sealed class PlanExecutionTests
    {
        private static ProductionPlan BuildPlan(ProductionCatalog catalog, Inventory inventory, string target, int amount)
        {
            var result = new ProductionPlanner(catalog).CreatePlan(inventory.CreateSnapshot(), TestData.Id(target), amount);
            Assert.IsTrue(result.Success, "Ожидался успешный план, получено: " + result.Error);
            return result.Plan;
        }

        private static void RunToEnd(PlanExecutor executor, float step = 0.1f)
        {
            const int maxIterations = 100000;
            var iterations = 0;

            while (executor.State == ExecutionState.Running && iterations++ < maxIterations)
            {
                executor.Tick(step);
            }

            Assert.Less(iterations, maxIterations, "исполнитель не завершил план за отведённое число тиков");
        }

        [Test]
        public void PredictedDelta_MatchesInventoryAfterExecution()
        {
            var catalog = TestData.ChainCatalog();
            var inventory = TestData.InventoryWith(catalog, (TestData.Wood, 10), (TestData.Ore, 10));
            var before = inventory.CreateSnapshot();

            var plan = BuildPlan(catalog, inventory, TestData.Box, 1);
            var executor = new PlanExecutor(catalog, inventory);

            Assert.IsTrue(executor.TryStart(plan).Success);
            RunToEnd(executor);

            Assert.AreEqual(ExecutionState.Completed, executor.State);

            foreach (var definition in catalog.Resources)
            {
                var expected = before.Get(definition.Id)
                               - TestData.AmountOf(plan.Consumed, definition.Id.Value)
                               + TestData.AmountOf(plan.Produced, definition.Id.Value);

                Assert.AreEqual(expected, inventory.Get(definition.Id),
                    $"расхождение прогноза и факта по ресурсу «{definition.Id}»");
            }
        }

        [Test]
        public void Operations_RunInPlannedOrder()
        {
            var catalog = TestData.ChainCatalog();
            var inventory = TestData.InventoryWith(catalog, (TestData.Wood, 10), (TestData.Ore, 10));
            var plan = BuildPlan(catalog, inventory, TestData.Box, 1);
            var executor = new PlanExecutor(catalog, inventory);

            var observed = new List<string>();
            executor.Progressed += () =>
            {
                var step = executor.CurrentStep;
                if (step == null)
                {
                    return;
                }

                if (observed.Count == 0 || observed[observed.Count - 1] != step.Recipe.RecipeId)
                {
                    observed.Add(step.Recipe.RecipeId);
                }
            };

            Assert.IsTrue(executor.TryStart(plan).Success);
            RunToEnd(executor);

            CollectionAssert.AreEqual(plan.Steps.Select(s => s.Recipe.RecipeId).ToArray(), observed.ToArray());
        }

        [Test]
        public void Inventory_NeverGoesNegativeDuringExecution()
        {
            var catalog = TestData.ChainCatalog();
            var inventory = TestData.InventoryWith(catalog, (TestData.Wood, 10), (TestData.Ore, 10));
            var plan = BuildPlan(catalog, inventory, TestData.Box, 1);
            var executor = new PlanExecutor(catalog, inventory);

            executor.TryStart(plan);

            var guard = 0;
            while (executor.State == ExecutionState.Running && guard++ < 100000)
            {
                executor.Tick(0.25f);
                foreach (var definition in catalog.Resources)
                {
                    Assert.GreaterOrEqual(inventory.Get(definition.Id), 0, $"«{definition.Id}» ушёл в минус");
                }
            }

            Assert.AreEqual(ExecutionState.Completed, executor.State);
        }

        [Test]
        public void Pause_FreezesProgressAndResumeContinuesFromIt()
        {
            var catalog = TestData.SimpleCatalog();
            var inventory = TestData.InventoryWith(catalog, (TestData.Wood, 4));
            var plan = BuildPlan(catalog, inventory, TestData.Plank, 1);
            var executor = new PlanExecutor(catalog, inventory);

            executor.TryStart(plan);
            executor.Tick(0.4f);
            var progressAtPause = executor.OperationProgress;
            Assert.AreEqual(0.4f, progressAtPause, 0.001f);

            Assert.IsTrue(executor.Pause());
            Assert.AreEqual(ExecutionState.Paused, executor.State);

            executor.Tick(10f);
            Assert.AreEqual(progressAtPause, executor.OperationProgress, 0.001f,
                "на паузе прогресс не должен двигаться");
            Assert.AreEqual(ExecutionState.Paused, executor.State);

            Assert.IsTrue(executor.Resume());
            Assert.AreEqual(progressAtPause, executor.OperationProgress, 0.001f,
                "после продолжения прогресс сохраняется");

            RunToEnd(executor);
            Assert.AreEqual(ExecutionState.Completed, executor.State);
            Assert.AreEqual(2, inventory.Get(TestData.Id(TestData.Plank)));
        }

        [Test]
        public void OutdatedPlan_CannotBeStarted()
        {
            var catalog = TestData.SimpleCatalog();
            var inventory = TestData.InventoryWith(catalog, (TestData.Wood, 4));
            var plan = BuildPlan(catalog, inventory, TestData.Plank, 1);

            inventory.AddBasic(TestData.Id(TestData.Wood), 1);

            var executor = new PlanExecutor(catalog, inventory);
            var result = executor.TryStart(plan);

            Assert.AreEqual(ExecutionStartStatus.PlanOutdated, result.Status);
            Assert.AreEqual(ExecutionState.Idle, executor.State);
        }

        [Test]
        public void SecondPlan_CannotStartWhileAnotherIsRunning()
        {
            var catalog = TestData.SimpleCatalog();
            var inventory = TestData.InventoryWith(catalog, (TestData.Wood, 10));
            var plan = BuildPlan(catalog, inventory, TestData.Plank, 4);
            var executor = new PlanExecutor(catalog, inventory);

            Assert.IsTrue(executor.TryStart(plan).Success);
            executor.Tick(0.1f);

            var second = executor.TryStart(plan);
            Assert.AreEqual(ExecutionStartStatus.AlreadyRunning, second.Status);
        }

        [Test]
        public void Inventory_IsLockedWhileExecuting_AndUnlockedAfterwards()
        {
            var catalog = TestData.SimpleCatalog();
            var inventory = TestData.InventoryWith(catalog, (TestData.Wood, 4));
            var plan = BuildPlan(catalog, inventory, TestData.Plank, 1);
            var executor = new PlanExecutor(catalog, inventory);

            executor.TryStart(plan);
            Assert.IsTrue(inventory.IsLocked);
            Assert.AreEqual(InventoryOperationStatus.Locked,
                inventory.AddBasic(TestData.Id(TestData.Wood), 1).Status);

            RunToEnd(executor);

            Assert.IsFalse(inventory.IsLocked);
            Assert.IsTrue(inventory.AddBasic(TestData.Id(TestData.Wood), 1).Success);
        }

        [Test]
        public void AfterCompletion_NextPlanCanBeExecuted()
        {
            var catalog = TestData.SimpleCatalog();
            var inventory = TestData.InventoryWith(catalog, (TestData.Wood, 10));
            var executor = new PlanExecutor(catalog, inventory);

            executor.TryStart(BuildPlan(catalog, inventory, TestData.Plank, 1));
            RunToEnd(executor);
            Assert.AreEqual(ExecutionState.Completed, executor.State);

            var secondPlan = BuildPlan(catalog, inventory, TestData.Plank, 1);
            Assert.IsTrue(executor.TryStart(secondPlan).Success, "после завершения должен запускаться следующий план");

            RunToEnd(executor);
            Assert.AreEqual(ExecutionState.Completed, executor.State);
            Assert.AreEqual(4, inventory.Get(TestData.Id(TestData.Plank)));
        }

        [Test]
        public void Cancel_ReturnsInFlightInputsAndUnlocksInventory()
        {
            var catalog = TestData.SimpleCatalog();
            var inventory = TestData.InventoryWith(catalog, (TestData.Wood, 4));
            var plan = BuildPlan(catalog, inventory, TestData.Plank, 1);
            var executor = new PlanExecutor(catalog, inventory);

            executor.TryStart(plan);
            executor.Tick(0.2f);
            Assert.AreEqual(3, inventory.Get(TestData.Id(TestData.Wood)), "входы списываются в начале операции");

            executor.Cancel();

            Assert.AreEqual(ExecutionState.Failed, executor.State);
            Assert.AreEqual(4, inventory.Get(TestData.Id(TestData.Wood)), "незавершённая операция возвращает входы");
            Assert.AreEqual(0, inventory.Get(TestData.Id(TestData.Plank)));
            Assert.IsFalse(inventory.IsLocked);
        }

        [Test]
        public void ZeroDurationRecipes_CompleteWithoutHanging()
        {
            var catalog = TestData.Build(
                new[] { TestData.Basic("wood"), TestData.Craftable("plank") },
                new[] { TestData.Recipe("instant", "plank", 1, 0f, ("wood", 1)) });

            var inventory = TestData.InventoryWith(catalog, ("wood", 3));
            var plan = BuildPlan(catalog, inventory, "plank", 3);
            var executor = new PlanExecutor(catalog, inventory);

            executor.TryStart(plan);
            executor.Tick(0.016f);

            Assert.AreEqual(ExecutionState.Completed, executor.State);
            Assert.AreEqual(3, inventory.Get(TestData.Id("plank")));
            Assert.AreEqual(0, inventory.Get(TestData.Id("wood")));
        }

        [Test]
        public void ExecutionProgress_ReportsOperationNumbers()
        {
            var catalog = TestData.SimpleCatalog();
            var inventory = TestData.InventoryWith(catalog, (TestData.Wood, 10));
            var plan = BuildPlan(catalog, inventory, TestData.Plank, 6);
            var executor = new PlanExecutor(catalog, inventory);

            Assert.AreEqual(3, plan.TotalOperations, "6 досок по 2 за запуск");

            executor.TryStart(plan);
            Assert.AreEqual(1, executor.CurrentOperationNumber);
            Assert.AreEqual(3, executor.TotalOperations);

            RunToEnd(executor);
            Assert.AreEqual(6, inventory.Get(TestData.Id(TestData.Plank)));
        }
    }
}
