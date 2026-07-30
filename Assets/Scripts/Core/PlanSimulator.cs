using System.Collections.Generic;

namespace Production.Core
{
    public sealed class SimulationResult
    {
        public SimulationResult(
            bool feasible,
            IReadOnlyList<ResourceAmount> consumed,
            IReadOnlyList<ResourceAmount> produced,
            IReadOnlyDictionary<ResourceId, int> finalAmounts,
            ResourceAmount shortage,
            int failedStepIndex)
        {
            Feasible = feasible;
            Consumed = consumed;
            Produced = produced;
            FinalAmounts = finalAmounts;
            Shortage = shortage;
            FailedStepIndex = failedStepIndex;
        }

        public bool Feasible { get; }

        /// <summary>Отрицательная часть дельты, приведённая к положительным величинам.</summary>
        public IReadOnlyList<ResourceAmount> Consumed { get; }

        /// <summary>Положительная часть дельты.</summary>
        public IReadOnlyList<ResourceAmount> Produced { get; }

        public IReadOnlyDictionary<ResourceId, int> FinalAmounts { get; }

        /// <summary>Ресурс, которого не хватило, если план оказался невыполнимым.</summary>
        public ResourceAmount Shortage { get; }

        public int FailedStepIndex { get; }
    }

    /// <summary>
    /// Проигрывает план над снимком инвентаря операция за операцией — ровно так же,
    /// как это делает <see cref="PlanExecutor"/>.
    ///
    /// Единственный источник истины для ответа «что сделает этот план»: им пользуется и планировщик
    /// (для самопроверки и расчёта дельты), и тесты (для сверки прогноза с фактическим исполнением).
    /// </summary>
    public static class PlanSimulator
    {
        public static SimulationResult Simulate(
            ProductionCatalog catalog,
            InventorySnapshot snapshot,
            IReadOnlyList<PlanStep> steps)
        {
            var state = snapshot.ToMutableCopy();

            for (var stepIndex = 0; stepIndex < steps.Count; stepIndex++)
            {
                var step = steps[stepIndex];
                for (var run = 0; run < step.Runs; run++)
                {
                    foreach (var input in step.Recipe.Inputs)
                    {
                        var available = state.TryGetValue(input.Resource, out var value) ? value : 0;
                        if (available < input.Amount)
                        {
                            return new SimulationResult(
                                false,
                                new List<ResourceAmount>(),
                                new List<ResourceAmount>(),
                                state,
                                new ResourceAmount(input.Resource, input.Amount - available),
                                stepIndex);
                        }
                    }

                    foreach (var input in step.Recipe.Inputs)
                    {
                        state[input.Resource] = state[input.Resource] - input.Amount;
                    }

                    var output = step.Recipe.Output;
                    state[output] = (state.TryGetValue(output, out var produced) ? produced : 0) + step.Recipe.OutputAmount;
                }
            }

            BuildDelta(catalog, snapshot, state, out var consumedList, out var producedList);

            return new SimulationResult(true, consumedList, producedList, state, default, -1);
        }

        /// <summary>
        /// Дельта относительно исходного состояния. Порядок — как в каталоге,
        /// чтобы одинаковые входные данные давали одинаковый вывод.
        /// </summary>
        private static void BuildDelta(
            ProductionCatalog catalog,
            InventorySnapshot before,
            IReadOnlyDictionary<ResourceId, int> after,
            out List<ResourceAmount> consumed,
            out List<ResourceAmount> produced)
        {
            consumed = new List<ResourceAmount>();
            produced = new List<ResourceAmount>();

            foreach (var definition in catalog.Resources)
            {
                var initial = before.Get(definition.Id);
                var final = after.TryGetValue(definition.Id, out var value) ? value : 0;
                var delta = final - initial;

                if (delta < 0)
                {
                    consumed.Add(new ResourceAmount(definition.Id, -delta));
                }
                else if (delta > 0)
                {
                    produced.Add(new ResourceAmount(definition.Id, delta));
                }
            }
        }
    }
}
