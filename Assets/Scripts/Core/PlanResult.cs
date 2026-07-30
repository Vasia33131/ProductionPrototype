using System;
using System.Collections.Generic;

namespace Production.Core
{
    public enum PlanErrorCode
    {
        /// <summary>Запрошено неположительное или слишком большое количество.</summary>
        InvalidAmount,

        /// <summary>Целевого ресурса нет в каталоге.</summary>
        UnknownResource,

        /// <summary>Базовые ресурсы не производятся, их добавляют вручную.</summary>
        TargetIsBasic,

        /// <summary>Для производимого ресурса в цепочке нет рецепта.</summary>
        MissingRecipe,

        /// <summary>Рецепты образуют цикл.</summary>
        CyclicDependency,

        /// <summary>Не хватает базовых ресурсов.</summary>
        InsufficientBasicResources,

        /// <summary>Построенный план не прошёл собственную проверку симуляцией.</summary>
        PlanVerificationFailed
    }

    public sealed class PlanError
    {
        private static readonly ResourceAmount[] NoAmounts = Array.Empty<ResourceAmount>();
        private static readonly ResourceId[] NoPath = Array.Empty<ResourceId>();

        public PlanError(
            PlanErrorCode code,
            string message,
            IReadOnlyList<ResourceAmount> missingResources = null,
            IReadOnlyList<ResourceId> cyclePath = null)
        {
            Code = code;
            Message = message;
            MissingResources = missingResources ?? NoAmounts;
            CyclePath = cyclePath ?? NoPath;
        }

        public PlanErrorCode Code { get; }

        public string Message { get; }

        /// <summary>Заполняется для <see cref="PlanErrorCode.InsufficientBasicResources"/>.</summary>
        public IReadOnlyList<ResourceAmount> MissingResources { get; }

        /// <summary>Заполняется для <see cref="PlanErrorCode.CyclicDependency"/>.</summary>
        public IReadOnlyList<ResourceId> CyclePath { get; }

        public override string ToString() => $"[{Code}] {Message}";
    }

    /// <summary>
    /// Явный результат планирования: либо план, либо причина отказа.
    /// </summary>
    public sealed class PlanResult
    {
        private PlanResult(ProductionPlan plan, PlanError error)
        {
            Plan = plan;
            Error = error;
        }

        public bool Success => Plan != null;

        public ProductionPlan Plan { get; }

        public PlanError Error { get; }

        public static PlanResult Ok(ProductionPlan plan) => new PlanResult(plan, null);

        public static PlanResult Fail(PlanError error) => new PlanResult(null, error);
    }
}
