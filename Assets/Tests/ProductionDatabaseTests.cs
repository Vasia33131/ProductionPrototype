using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Production.Core;
using Production.Data;
using UnityEngine;

namespace Production.Tests
{
    /// <summary>
    /// Проверяет, что расширение системы действительно data-driven:
    /// новый ресурс и рецепт подхватываются планировщиком без изменения кода.
    /// </summary>
    [TestFixture]
    public sealed class ProductionDatabaseTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _created)
            {
                if (asset != null)
                {
                    Object.DestroyImmediate(asset);
                }
            }

            _created.Clear();
        }

        private ResourceDefinitionAsset Resource(string id, string displayName, ResourceKind kind)
        {
            var asset = ScriptableObject.CreateInstance<ResourceDefinitionAsset>();
            asset.Configure(id, displayName, kind);
            _created.Add(asset);
            return asset;
        }

        private RecipeAsset Recipe(
            string recipeId,
            ResourceDefinitionAsset output,
            int outputAmount,
            float duration,
            params (ResourceDefinitionAsset resource, int amount)[] inputs)
        {
            var asset = ScriptableObject.CreateInstance<RecipeAsset>();
            var list = inputs
                .Select(i => new RecipeAsset.Input { Resource = i.resource, Amount = i.amount })
                .ToList();

            asset.Configure(recipeId, output, outputAmount, duration, list);
            _created.Add(asset);
            return asset;
        }

        private ProductionDatabase Database(
            List<ResourceDefinitionAsset> resources,
            List<RecipeAsset> recipes)
        {
            var database = ScriptableObject.CreateInstance<ProductionDatabase>();
            database.Configure(resources, recipes);
            _created.Add(database);
            return database;
        }

        [Test]
        public void Database_ConvertsAssetsIntoValidCatalog()
        {
            var wood = Resource("wood", "Дерево", ResourceKind.Basic);
            var plank = Resource("plank", "Доски", ResourceKind.Craftable);
            var recipe = Recipe("plank_from_wood", plank, 2, 0.5f, (wood, 1));

            var result = Database(
                new List<ResourceDefinitionAsset> { wood, plank },
                new List<RecipeAsset> { recipe }).BuildCatalog();

            Assert.IsTrue(result.IsValid, string.Join("; ", result.Errors));
            Assert.AreEqual(2, result.Catalog.Resources.Count);
            Assert.AreEqual("Дерево", result.Catalog.DisplayNameOf(new ResourceId("wood")));

            Assert.IsTrue(result.Catalog.TryGetRecipeFor(new ResourceId("plank"), out var converted));
            Assert.AreEqual(2, converted.OutputAmount);
            Assert.AreEqual(0.5f, converted.DurationSeconds, 0.0001f);
        }

        [Test]
        public void AddingResourceAndRecipe_ExtendsPlanningWithoutCodeChanges()
        {
            var wood = Resource("wood", "Дерево", ResourceKind.Basic);
            var plank = Resource("plank", "Доски", ResourceKind.Craftable);
            var plankRecipe = Recipe("plank_from_wood", plank, 2, 0.5f, (wood, 1));

            var resources = new List<ResourceDefinitionAsset> { wood, plank };
            var recipes = new List<RecipeAsset> { plankRecipe };

            var before = Database(resources, recipes).BuildCatalog();
            var plannerBefore = new ProductionPlanner(before.Catalog);
            Assert.AreEqual(PlanErrorCode.UnknownResource,
                plannerBefore.CreatePlan(TestData.Snapshot(("wood", 100)), new ResourceId("shelf"), 1).Error.Code);

            // Расширение системы: только новые данные, ни строчки в алгоритме.
            var shelf = Resource("shelf", "Полка", ResourceKind.Craftable);
            var shelfRecipe = Recipe("shelf_from_planks", shelf, 1, 1f, (plank, 3));

            var after = Database(
                new List<ResourceDefinitionAsset> { wood, plank, shelf },
                new List<RecipeAsset> { plankRecipe, shelfRecipe }).BuildCatalog();

            Assert.IsTrue(after.IsValid, string.Join("; ", after.Errors));

            var plannerAfter = new ProductionPlanner(after.Catalog);
            var result = plannerAfter.CreatePlan(TestData.Snapshot(("wood", 100)), new ResourceId("shelf"), 1);

            Assert.IsTrue(result.Success, "Ожидался план для нового ресурса: " + result.Error);
            CollectionAssert.AreEqual(
                new[] { "plank_from_wood", "shelf_from_planks" },
                result.Plan.Steps.Select(s => s.Recipe.RecipeId).ToArray());
            Assert.AreEqual(2, result.Plan.Steps[0].Runs, "3 доски требуют двух запусков рецепта на 2 доски");
        }

        [Test]
        public void MissingReferenceInRecipe_IsReportedAsCatalogError()
        {
            var wood = Resource("wood", "Дерево", ResourceKind.Basic);
            var plank = Resource("plank", "Доски", ResourceKind.Craftable);

            var broken = ScriptableObject.CreateInstance<RecipeAsset>();
            broken.Configure("broken", plank, 1, 1f, new List<RecipeAsset.Input>
            {
                new RecipeAsset.Input { Resource = null, Amount = 1 }
            });
            _created.Add(broken);

            var result = Database(
                new List<ResourceDefinitionAsset> { wood, plank },
                new List<RecipeAsset> { broken }).BuildCatalog();

            Assert.IsFalse(result.IsValid, "рецепт с незаполненной ссылкой должен отклоняться");
        }

        [Test]
        public void EmptyResourceId_IsReportedAsCatalogError()
        {
            var broken = Resource(string.Empty, "Без идентификатора", ResourceKind.Basic);

            var result = Database(
                new List<ResourceDefinitionAsset> { broken },
                new List<RecipeAsset>()).BuildCatalog();

            Assert.IsFalse(result.IsValid);
            Assert.IsTrue(result.Errors.Any(e => e.Code == CatalogErrorCode.EmptyResourceId));
        }
    }
}
