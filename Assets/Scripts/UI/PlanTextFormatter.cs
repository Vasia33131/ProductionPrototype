using System.Collections.Generic;
using System.Text;
using Production.Core;

namespace Production.UI
{
    /// <summary>
    /// Превращает результат расчёта в текст. Вынесено отдельно от панелей,
    /// чтобы форматирование не смешивалось с жизненным циклом MonoBehaviour.
    /// </summary>
    public static class PlanTextFormatter
    {
        public static string DescribeOperation(PlanStep step, ProductionCatalog catalog)
        {
            var inputs = Join(step.Recipe.Inputs, catalog);
            return $"{catalog.DisplayNameOf(step.Recipe.Output)} x{step.Recipe.OutputAmount} " +
                   $"из {inputs} ({step.Recipe.DurationSeconds:0.##} с)";
        }

        public static string DescribePlan(ProductionPlan plan, ProductionCatalog catalog)
        {
            var builder = new StringBuilder();

            builder.AppendLine(
                $"{catalog.DisplayNameOf(plan.Target)} x{plan.RequestedAmount}, " +
                $"{plan.TotalOperations} оп., {plan.TotalDurationSeconds:0.##} с");
            builder.AppendLine();

            for (var i = 0; i < plan.Steps.Count; i++)
            {
                var step = plan.Steps[i];
                builder.AppendLine(
                    $"{i + 1}. {catalog.DisplayNameOf(step.Recipe.Output)} ×{step.Runs}, " +
                    $"{step.Recipe.DurationSeconds:0.##} с");
                builder.AppendLine($"   − {Join(step.TotalInputs, catalog)}");
                builder.AppendLine($"   + {Describe(step.TotalOutput, catalog)}");
            }

            builder.AppendLine();
            builder.AppendLine($"− {JoinOrDash(plan.Consumed, catalog)}");
            builder.AppendLine($"+ {JoinOrDash(plan.Produced, catalog)}");

            if (plan.Leftovers.Count > 0)
            {
                builder.AppendLine($"~ {Join(plan.Leftovers, catalog)}");
            }

            return builder.ToString();
        }

        public static string DescribeError(PlanError error, ProductionCatalog catalog)
        {
            var builder = new StringBuilder();
            builder.AppendLine(error.Message);

            if (error.Code == PlanErrorCode.InsufficientBasicResources && error.MissingResources.Count > 0)
            {
                builder.AppendLine();
                foreach (var missing in error.MissingResources)
                {
                    builder.AppendLine($"− {catalog.DisplayNameOf(missing.Resource)} x{missing.Amount}");
                }
            }

            if (error.Code == PlanErrorCode.CyclicDependency && error.CyclePath.Count > 0)
            {
                builder.AppendLine();
                var names = new List<string>();
                foreach (var id in error.CyclePath)
                {
                    names.Add(catalog.DisplayNameOf(id));
                }

                builder.AppendLine(string.Join(" → ", names));
            }

            return builder.ToString();
        }

        private static string Describe(ResourceAmount amount, ProductionCatalog catalog) =>
            $"{catalog.DisplayNameOf(amount.Resource)} x{amount.Amount}";

        private static string Join(IReadOnlyList<ResourceAmount> amounts, ProductionCatalog catalog)
        {
            var parts = new List<string>(amounts.Count);
            foreach (var amount in amounts)
            {
                parts.Add(Describe(amount, catalog));
            }

            return string.Join(", ", parts);
        }

        private static string JoinOrDash(IReadOnlyList<ResourceAmount> amounts, ProductionCatalog catalog) =>
            amounts.Count == 0 ? "—" : Join(amounts, catalog);
    }
}
