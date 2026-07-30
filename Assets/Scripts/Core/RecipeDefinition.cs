using System;
using System.Collections.Generic;

namespace Production.Core
{
    /// <summary>
    /// Рецепт: что производится, в каком количестве, из чего и за какое время.
    /// Порядок входов сохраняется — от него зависит детерминированность плана.
    /// </summary>
    public sealed class RecipeDefinition
    {
        private readonly ResourceAmount[] _inputs;

        public RecipeDefinition(
            string recipeId,
            ResourceId output,
            int outputAmount,
            IEnumerable<ResourceAmount> inputs,
            float durationSeconds)
        {
            RecipeId = string.IsNullOrWhiteSpace(recipeId) ? string.Empty : recipeId.Trim();
            Output = output;
            OutputAmount = outputAmount;
            DurationSeconds = durationSeconds;
            _inputs = inputs == null ? Array.Empty<ResourceAmount>() : new List<ResourceAmount>(inputs).ToArray();
        }

        public string RecipeId { get; }

        public ResourceId Output { get; }

        public int OutputAmount { get; }

        public float DurationSeconds { get; }

        public IReadOnlyList<ResourceAmount> Inputs => _inputs;

        public override string ToString() => $"{RecipeId}: {Output} x{OutputAmount}";
    }
}
