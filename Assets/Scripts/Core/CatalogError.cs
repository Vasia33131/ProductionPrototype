namespace Production.Core
{
    public enum CatalogErrorCode
    {
        EmptyResourceId,
        DuplicateResourceId,
        EmptyRecipeId,
        DuplicateRecipeId,
        UnknownRecipeOutput,
        RecipeForBasicResource,
        DuplicateRecipeForOutput,
        NonPositiveOutputAmount,
        NegativeDuration,
        RecipeWithoutInputs,
        UnknownRecipeInput,
        NonPositiveInputAmount,
        DuplicateRecipeInput,
        RecipeConsumesOwnOutput,

        /// <summary>Предупреждение: ресурс объявлен производимым, но рецепта для него нет.</summary>
        CraftableWithoutRecipe,

        /// <summary>Предупреждение: рецепты образуют цикл, такой ресурс невозможно произвести.</summary>
        CyclicDependency
    }

    public readonly struct CatalogError
    {
        public CatalogError(CatalogErrorCode code, string message)
        {
            Code = code;
            Message = message;
        }

        public CatalogErrorCode Code { get; }

        public string Message { get; }

        public override string ToString() => $"[{Code}] {Message}";
    }
}
