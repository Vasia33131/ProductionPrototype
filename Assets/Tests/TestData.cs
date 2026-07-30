using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Production.Core;

namespace Production.Tests
{
    /// <summary>
    /// Каталоги для тестов собираются в памяти, без ScriptableObject и сцены:
    /// проверяется именно логика планирования, а не загрузка данных Unity.
    /// </summary>
    internal static class TestData
    {
        public const string Wood = "wood";
        public const string Ore = "ore";
        public const string Plank = "plank";
        public const string Charcoal = "charcoal";
        public const string Ingot = "ingot";
        public const string Nails = "nails";
        public const string Box = "box";

        public static ResourceId Id(string value) => new ResourceId(value);

        public static ResourceDefinition Basic(string id) =>
            new ResourceDefinition(Id(id), id, ResourceKind.Basic);

        public static ResourceDefinition Craftable(string id) =>
            new ResourceDefinition(Id(id), id, ResourceKind.Craftable);

        public static RecipeDefinition Recipe(
            string recipeId,
            string output,
            int outputAmount,
            float duration,
            params (string resource, int amount)[] inputs)
        {
            var list = inputs.Select(i => new ResourceAmount(Id(i.resource), i.amount));
            return new RecipeDefinition(recipeId, Id(output), outputAmount, list, duration);
        }

        public static ProductionCatalog Build(
            IEnumerable<ResourceDefinition> resources,
            IEnumerable<RecipeDefinition> recipes)
        {
            var result = ProductionCatalog.Build(resources, recipes);
            Assert.IsTrue(result.IsValid,
                "Тестовый каталог должен быть корректным: " + string.Join("; ", result.Errors));
            return result.Catalog;
        }

        /// <summary>2 доски из 1 бревна — одна операция, без промежуточных уровней.</summary>
        public static ProductionCatalog SimpleCatalog() => Build(
            new[] { Basic(Wood), Craftable(Plank) },
            new[] { Recipe("plank_from_wood", Plank, 2, 1f, (Wood, 1)) });

        /// <summary>
        /// Четыре уровня зависимостей, переиспользование дерева в двух ветках
        /// и два рецепта с количеством результата больше единицы.
        /// </summary>
        public static ProductionCatalog ChainCatalog() => Build(
            new[]
            {
                Basic(Wood),
                Basic(Ore),
                Craftable(Plank),
                Craftable(Charcoal),
                Craftable(Ingot),
                Craftable(Nails),
                Craftable(Box)
            },
            new[]
            {
                Recipe("plank_from_wood", Plank, 2, 1f, (Wood, 1)),
                Recipe("charcoal_from_wood", Charcoal, 1, 2f, (Wood, 2)),
                Recipe("ingot_from_ore", Ingot, 1, 3f, (Ore, 2), (Charcoal, 1)),
                Recipe("nails_from_ingot", Nails, 4, 1.5f, (Ingot, 1)),
                Recipe("box_from_parts", Box, 1, 5f, (Plank, 4), (Nails, 6))
            });

        /// <summary>Ресурс объявлен производимым, но рецепта для него нет.</summary>
        public static ProductionCatalog MissingRecipeCatalog() => Build(
            new[] { Basic(Wood), Craftable("gizmo"), Craftable("widget") },
            new[] { Recipe("widget_from_gizmo", "widget", 1, 1f, ("gizmo", 1)) });

        /// <summary>Два рецепта ссылаются друг на друга.</summary>
        public static ProductionCatalog CyclicCatalog() => Build(
            new[] { Basic(Wood), Craftable("alpha"), Craftable("beta") },
            new[]
            {
                Recipe("alpha_from_beta", "alpha", 1, 1f, ("beta", 1)),
                Recipe("beta_from_alpha", "beta", 1, 1f, ("alpha", 1))
            });

        public static InventorySnapshot Snapshot(params (string resource, int amount)[] items) =>
            SnapshotWithVersion(0, items);

        public static InventorySnapshot SnapshotWithVersion(int version, params (string resource, int amount)[] items)
        {
            var map = new Dictionary<ResourceId, int>();
            foreach (var item in items)
            {
                map[Id(item.resource)] = item.amount;
            }

            return new InventorySnapshot(map, version);
        }

        /// <summary>
        /// Инвентарь для тестов исполнителя. Промежуточные предметы кладутся напрямую,
        /// минуя правило «вручную добавляются только базовые ресурсы».
        /// </summary>
        public static Inventory InventoryWith(
            ProductionCatalog catalog,
            params (string resource, int amount)[] items)
        {
            var inventory = new Inventory(catalog);
            foreach (var item in items)
            {
                inventory.Produce(Id(item.resource), item.amount);
            }

            return inventory;
        }

        public static string Describe(ProductionPlan plan) =>
            string.Join(", ", plan.Steps.Select(s => $"{s.Recipe.RecipeId} x{s.Runs}"));

        public static int AmountOf(IReadOnlyList<ResourceAmount> list, string resource)
        {
            var id = Id(resource);
            foreach (var item in list)
            {
                if (item.Resource == id)
                {
                    return item.Amount;
                }
            }

            return 0;
        }
    }
}
