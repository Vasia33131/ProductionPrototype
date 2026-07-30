using System;
using System.Collections.Generic;

namespace Production.Core
{
    /// <summary>
    /// Один шаг плана: рецепт и количество его выполнений.
    /// Исполнитель проигрывает шаг как <see cref="Runs"/> последовательных операций.
    /// </summary>
    public sealed class PlanStep
    {
        private readonly ResourceAmount[] _totalInputs;

        public PlanStep(RecipeDefinition recipe, int runs)
        {
            Recipe = recipe ?? throw new ArgumentNullException(nameof(recipe));
            Runs = runs;

            _totalInputs = new ResourceAmount[recipe.Inputs.Count];
            for (var i = 0; i < recipe.Inputs.Count; i++)
            {
                var input = recipe.Inputs[i];
                _totalInputs[i] = new ResourceAmount(input.Resource, input.Amount * runs);
            }
        }

        public RecipeDefinition Recipe { get; }

        public int Runs { get; }

        /// <summary>Суммарные входы за все выполнения шага.</summary>
        public IReadOnlyList<ResourceAmount> TotalInputs => _totalInputs;

        public ResourceAmount TotalOutput => new ResourceAmount(Recipe.Output, Recipe.OutputAmount * Runs);

        public float TotalDurationSeconds => Recipe.DurationSeconds * Runs;
    }

    /// <summary>
    /// Готовый план производства. Неизменяем: пересчёт создаёт новый экземпляр.
    /// </summary>
    public sealed class ProductionPlan
    {
        public ProductionPlan(
            ResourceId target,
            int requestedAmount,
            IReadOnlyList<PlanStep> steps,
            IReadOnlyList<ResourceAmount> consumed,
            IReadOnlyList<ResourceAmount> produced,
            int sourceInventoryVersion)
        {
            Target = target;
            RequestedAmount = requestedAmount;
            Steps = steps;
            Consumed = consumed;
            Produced = produced;
            SourceInventoryVersion = sourceInventoryVersion;

            var leftovers = new List<ResourceAmount>();
            foreach (var item in produced)
            {
                if (item.Resource != target)
                {
                    leftovers.Add(item);
                }
            }

            Leftovers = leftovers;

            var totalOperations = 0;
            var totalDuration = 0f;
            foreach (var step in steps)
            {
                totalOperations += step.Runs;
                totalDuration += step.TotalDurationSeconds;
            }

            TotalOperations = totalOperations;
            TotalDurationSeconds = totalDuration;
        }

        public ResourceId Target { get; }

        public int RequestedAmount { get; }

        /// <summary>Операции в порядке выполнения.</summary>
        public IReadOnlyList<PlanStep> Steps { get; }

        /// <summary>Что будет потрачено относительно текущего состояния (положительные величины).</summary>
        public IReadOnlyList<ResourceAmount> Consumed { get; }

        /// <summary>Что будет получено относительно текущего состояния, включая целевой ресурс.</summary>
        public IReadOnlyList<ResourceAmount> Produced { get; }

        /// <summary>Дополнительные результаты, остающиеся после выполнения цепочки, кроме целевого ресурса.</summary>
        public IReadOnlyList<ResourceAmount> Leftovers { get; }

        /// <summary>Версия инвентаря, для которой считался план. Основа проверки актуальности.</summary>
        public int SourceInventoryVersion { get; }

        public int TotalOperations { get; }

        public float TotalDurationSeconds { get; }

        public bool IsUpToDateFor(Inventory inventory) =>
            inventory != null && inventory.Version == SourceInventoryVersion;
    }
}
