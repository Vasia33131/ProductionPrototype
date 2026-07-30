using System;
using System.Collections.Generic;

namespace Production.Core
{
    /// <summary>
    /// Неизменяемый набор ресурсов и рецептов. Создаётся только через <see cref="Build"/>,
    /// поэтому некорректные данные не могут попасть в планировщик.
    /// </summary>
    public sealed class ProductionCatalog
    {
        private readonly Dictionary<ResourceId, ResourceDefinition> _resources;
        private readonly Dictionary<ResourceId, RecipeDefinition> _recipeByOutput;
        private readonly ResourceDefinition[] _orderedResources;
        private readonly RecipeDefinition[] _orderedRecipes;

        private ProductionCatalog(
            Dictionary<ResourceId, ResourceDefinition> resources,
            Dictionary<ResourceId, RecipeDefinition> recipeByOutput,
            ResourceDefinition[] orderedResources,
            RecipeDefinition[] orderedRecipes)
        {
            _resources = resources;
            _recipeByOutput = recipeByOutput;
            _orderedResources = orderedResources;
            _orderedRecipes = orderedRecipes;
        }

        /// <summary>Ресурсы в порядке объявления — UI полагается на него, чтобы список не «прыгал».</summary>
        public IReadOnlyList<ResourceDefinition> Resources => _orderedResources;

        public IReadOnlyList<RecipeDefinition> Recipes => _orderedRecipes;

        public bool TryGetResource(ResourceId id, out ResourceDefinition definition) =>
            _resources.TryGetValue(id, out definition);

        public bool TryGetRecipeFor(ResourceId output, out RecipeDefinition recipe) =>
            _recipeByOutput.TryGetValue(output, out recipe);

        public bool Contains(ResourceId id) => _resources.ContainsKey(id);

        public string DisplayNameOf(ResourceId id) =>
            _resources.TryGetValue(id, out var definition) ? definition.DisplayName : id.Value;

        /// <summary>
        /// Собирает каталог, разделяя фатальные ошибки и предупреждения.
        /// Отсутствие рецепта у производимого ресурса — предупреждение, а не ошибка:
        /// каталог остаётся работоспособным, а проблема всплывёт при попытке спланировать такой ресурс.
        /// </summary>
        public static CatalogBuildResult Build(
            IEnumerable<ResourceDefinition> resources,
            IEnumerable<RecipeDefinition> recipes)
        {
            var errors = new List<CatalogError>();
            var warnings = new List<CatalogError>();

            var resourceMap = new Dictionary<ResourceId, ResourceDefinition>();
            var orderedResources = new List<ResourceDefinition>();

            foreach (var resource in resources ?? Array.Empty<ResourceDefinition>())
            {
                if (resource == null)
                {
                    errors.Add(new CatalogError(CatalogErrorCode.EmptyResourceId, "В списке ресурсов есть пустая запись."));
                    continue;
                }

                if (resource.Id.IsEmpty)
                {
                    errors.Add(new CatalogError(CatalogErrorCode.EmptyResourceId,
                        $"У ресурса «{resource.DisplayName}» не задан идентификатор."));
                    continue;
                }

                if (resourceMap.ContainsKey(resource.Id))
                {
                    errors.Add(new CatalogError(CatalogErrorCode.DuplicateResourceId,
                        $"Идентификатор ресурса «{resource.Id}» встречается больше одного раза."));
                    continue;
                }

                resourceMap.Add(resource.Id, resource);
                orderedResources.Add(resource);
            }

            var recipeByOutput = new Dictionary<ResourceId, RecipeDefinition>();
            var recipeIds = new HashSet<string>(StringComparer.Ordinal);
            var orderedRecipes = new List<RecipeDefinition>();

            foreach (var recipe in recipes ?? Array.Empty<RecipeDefinition>())
            {
                if (recipe == null)
                {
                    errors.Add(new CatalogError(CatalogErrorCode.EmptyRecipeId, "В списке рецептов есть пустая запись."));
                    continue;
                }

                if (!ValidateRecipe(recipe, resourceMap, recipeIds, recipeByOutput, errors))
                {
                    continue;
                }

                recipeIds.Add(recipe.RecipeId);
                recipeByOutput.Add(recipe.Output, recipe);
                orderedRecipes.Add(recipe);
            }

            foreach (var resource in orderedResources)
            {
                if (resource.Kind == ResourceKind.Craftable && !recipeByOutput.ContainsKey(resource.Id))
                {
                    warnings.Add(new CatalogError(CatalogErrorCode.CraftableWithoutRecipe,
                        $"Ресурс «{resource.DisplayName}» помечен как производимый, но рецепта для него нет."));
                }
            }

            if (errors.Count > 0)
            {
                return CatalogBuildResult.Failed(errors, warnings);
            }

            var catalog = new ProductionCatalog(
                resourceMap,
                recipeByOutput,
                orderedResources.ToArray(),
                orderedRecipes.ToArray());

            warnings.AddRange(CatalogValidator.FindCycleWarnings(catalog));

            return CatalogBuildResult.Succeeded(catalog, warnings);
        }

        private static bool ValidateRecipe(
            RecipeDefinition recipe,
            Dictionary<ResourceId, ResourceDefinition> resourceMap,
            HashSet<string> recipeIds,
            Dictionary<ResourceId, RecipeDefinition> recipeByOutput,
            List<CatalogError> errors)
        {
            var valid = true;

            if (string.IsNullOrEmpty(recipe.RecipeId))
            {
                errors.Add(new CatalogError(CatalogErrorCode.EmptyRecipeId,
                    $"У рецепта на «{recipe.Output}» не задан идентификатор."));
                valid = false;
            }
            else if (recipeIds.Contains(recipe.RecipeId))
            {
                errors.Add(new CatalogError(CatalogErrorCode.DuplicateRecipeId,
                    $"Идентификатор рецепта «{recipe.RecipeId}» встречается больше одного раза."));
                valid = false;
            }

            if (!resourceMap.TryGetValue(recipe.Output, out var output))
            {
                errors.Add(new CatalogError(CatalogErrorCode.UnknownRecipeOutput,
                    $"Рецепт «{recipe.RecipeId}» производит неизвестный ресурс «{recipe.Output}»."));
                return false;
            }

            if (output.Kind == ResourceKind.Basic)
            {
                errors.Add(new CatalogError(CatalogErrorCode.RecipeForBasicResource,
                    $"Рецепт «{recipe.RecipeId}» производит базовый ресурс «{output.DisplayName}». " +
                    "Базовые ресурсы не создаются рецептами."));
                valid = false;
            }

            if (recipeByOutput.ContainsKey(recipe.Output))
            {
                errors.Add(new CatalogError(CatalogErrorCode.DuplicateRecipeForOutput,
                    $"Для ресурса «{output.DisplayName}» задано больше одного рецепта. " +
                    "Альтернативные рецепты не поддерживаются."));
                valid = false;
            }

            if (recipe.OutputAmount <= 0)
            {
                errors.Add(new CatalogError(CatalogErrorCode.NonPositiveOutputAmount,
                    $"Рецепт «{recipe.RecipeId}» имеет количество результата {recipe.OutputAmount}."));
                valid = false;
            }

            if (recipe.DurationSeconds < 0f)
            {
                errors.Add(new CatalogError(CatalogErrorCode.NegativeDuration,
                    $"Рецепт «{recipe.RecipeId}» имеет отрицательную длительность."));
                valid = false;
            }

            if (recipe.Inputs.Count == 0)
            {
                errors.Add(new CatalogError(CatalogErrorCode.RecipeWithoutInputs,
                    $"Рецепт «{recipe.RecipeId}» не имеет входных ресурсов."));
                valid = false;
            }

            var seenInputs = new HashSet<ResourceId>();
            foreach (var input in recipe.Inputs)
            {
                if (!resourceMap.ContainsKey(input.Resource))
                {
                    errors.Add(new CatalogError(CatalogErrorCode.UnknownRecipeInput,
                        $"Рецепт «{recipe.RecipeId}» требует неизвестный ресурс «{input.Resource}»."));
                    valid = false;
                    continue;
                }

                if (input.Amount <= 0)
                {
                    errors.Add(new CatalogError(CatalogErrorCode.NonPositiveInputAmount,
                        $"Рецепт «{recipe.RecipeId}» требует «{input.Resource}» в количестве {input.Amount}."));
                    valid = false;
                }

                if (!seenInputs.Add(input.Resource))
                {
                    errors.Add(new CatalogError(CatalogErrorCode.DuplicateRecipeInput,
                        $"Рецепт «{recipe.RecipeId}» перечисляет «{input.Resource}» во входах несколько раз."));
                    valid = false;
                }

                if (input.Resource == recipe.Output)
                {
                    errors.Add(new CatalogError(CatalogErrorCode.RecipeConsumesOwnOutput,
                        $"Рецепт «{recipe.RecipeId}» потребляет собственный результат «{recipe.Output}»."));
                    valid = false;
                }
            }

            return valid;
        }
    }
}
