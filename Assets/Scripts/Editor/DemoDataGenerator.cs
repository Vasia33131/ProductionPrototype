using System.Collections.Generic;
using System.IO;
using Production.Core;
using Production.Data;
using UnityEditor;
using UnityEngine;

namespace Production.Editor
{
    /// <summary>
    /// Создаёт демонстрационный набор ресурсов и рецептов.
    /// Инструмент нужен только для первичного наполнения проекта: в рантайме он не участвует,
    /// а добавить новый ресурс или рецепт можно обычным «Create → Production → ...».
    /// </summary>
    public static class DemoDataGenerator
    {
        public const string DataRoot = "Assets/Data";
        public const string ResourcesFolder = DataRoot + "/ResourceDefinitions";
        public const string RecipesFolder = DataRoot + "/Recipes";
        public const string DatabasePath = DataRoot + "/ProductionDatabase.asset";

        [MenuItem("Production/Сгенерировать демо-данные")]
        public static ProductionDatabase Generate()
        {
            EnsureFolder(DataRoot);
            EnsureFolder(ResourcesFolder);
            EnsureFolder(RecipesFolder);

            var resources = new List<ResourceDefinitionAsset>();

            var wood = CreateResource(resources, "wood", "Дерево", ResourceKind.Basic);
            var ore = CreateResource(resources, "iron_ore", "Железная руда", ResourceKind.Basic);
            var stone = CreateResource(resources, "stone", "Камень", ResourceKind.Basic);

            var plank = CreateResource(resources, "plank", "Доски", ResourceKind.Craftable);
            var charcoal = CreateResource(resources, "charcoal", "Древесный уголь", ResourceKind.Craftable);
            var ingot = CreateResource(resources, "iron_ingot", "Железный слиток", ResourceKind.Craftable);
            var nail = CreateResource(resources, "nail", "Гвозди", ResourceKind.Craftable);
            var brick = CreateResource(resources, "stone_brick", "Каменный блок", ResourceKind.Craftable);
            var workbench = CreateResource(resources, "workbench", "Верстак", ResourceKind.Craftable);

            var recipes = new List<RecipeAsset>
            {
                // Одно бревно даёт две доски — рецепт с количеством результата больше единицы.
                CreateRecipe("plank_from_wood", plank, 2, 0.5f, (wood, 1)),
                CreateRecipe("charcoal_from_wood", charcoal, 1, 0.75f, (wood, 2)),
                CreateRecipe("ingot_from_ore", ingot, 1, 1f, (ore, 2), (charcoal, 1)),
                CreateRecipe("nails_from_ingot", nail, 4, 0.5f, (ingot, 1)),
                CreateRecipe("brick_from_stone", brick, 1, 0.5f, (stone, 2)),
                CreateRecipe("workbench_from_parts", workbench, 1, 1.5f, (plank, 6), (nail, 12), (brick, 2))
            };

            var database = AssetDatabase.LoadAssetAtPath<ProductionDatabase>(DatabasePath);
            if (database == null)
            {
                database = ScriptableObject.CreateInstance<ProductionDatabase>();
                AssetDatabase.CreateAsset(database, DatabasePath);
            }

            database.Configure(resources, recipes);
            EditorUtility.SetDirty(database);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var build = database.BuildCatalog();
            if (!build.IsValid)
            {
                foreach (var error in build.Errors)
                {
                    Debug.LogError($"Демо-данные некорректны: {error.Message}");
                }
            }
            else
            {
                Debug.Log($"Демо-данные готовы: ресурсов {build.Catalog.Resources.Count}, " +
                          $"рецептов {build.Catalog.Recipes.Count}.");
            }

            return database;
        }

        private static ResourceDefinitionAsset CreateResource(
            ICollection<ResourceDefinitionAsset> collected,
            string id,
            string displayName,
            ResourceKind kind)
        {
            var path = $"{ResourcesFolder}/{id}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<ResourceDefinitionAsset>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<ResourceDefinitionAsset>();
                AssetDatabase.CreateAsset(asset, path);
            }

            asset.Configure(id, displayName, kind);
            EditorUtility.SetDirty(asset);
            collected.Add(asset);
            return asset;
        }

        private static RecipeAsset CreateRecipe(
            string recipeId,
            ResourceDefinitionAsset output,
            int outputAmount,
            float duration,
            params (ResourceDefinitionAsset resource, int amount)[] inputs)
        {
            var path = $"{RecipesFolder}/{recipeId}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<RecipeAsset>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<RecipeAsset>();
                AssetDatabase.CreateAsset(asset, path);
            }

            var list = new List<RecipeAsset.Input>();
            foreach (var input in inputs)
            {
                list.Add(new RecipeAsset.Input { Resource = input.resource, Amount = input.amount });
            }

            asset.Configure(recipeId, output, outputAmount, duration, list);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }
    }
}
