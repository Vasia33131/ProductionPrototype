using System.Collections.Generic;
using Production.Core;
using UnityEngine;

namespace Production.Data
{
    /// <summary>
    /// Точка входа в данные: список ресурсов и рецептов, из которых собирается каталог.
    /// Расширение системы сводится к добавлению ассетов в эти списки.
    /// </summary>
    [CreateAssetMenu(menuName = "Production/Database", fileName = "ProductionDatabase", order = 2)]
    public sealed class ProductionDatabase : ScriptableObject
    {
        [SerializeField] private List<ResourceDefinitionAsset> _resources = new List<ResourceDefinitionAsset>();
        [SerializeField] private List<RecipeAsset> _recipes = new List<RecipeAsset>();

        public IReadOnlyList<ResourceDefinitionAsset> Resources => _resources;

        public IReadOnlyList<RecipeAsset> Recipes => _recipes;

        /// <summary>
        /// Преобразует данные Unity в модель ядра. Дальше по цепочке ScriptableObject не используется:
        /// планировщик и исполнитель работают только с типами <c>Production.Core</c>.
        /// </summary>
        public CatalogBuildResult BuildCatalog()
        {
            var resources = new List<ResourceDefinition>(_resources.Count);
            foreach (var asset in _resources)
            {
                resources.Add(asset == null ? null : asset.ToDefinition());
            }

            var recipes = new List<RecipeDefinition>(_recipes.Count);
            foreach (var asset in _recipes)
            {
                recipes.Add(asset == null ? null : asset.ToDefinition());
            }

            return ProductionCatalog.Build(resources, recipes);
        }

#if UNITY_EDITOR
        internal void Configure(List<ResourceDefinitionAsset> resources, List<RecipeAsset> recipes)
        {
            _resources = resources;
            _recipes = recipes;
        }
#endif
    }
}
