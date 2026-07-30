using System.Collections.Generic;
using System.Text;
using Production.Core;
using Production.Data;
using Production.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Production.Editor
{
    /// <summary>
    /// Сквозная проверка поставляемых данных и сцены.
    /// Юнит-тесты работают на синтетических каталогах, поэтому ошибка в демо-данных
    /// или потерянная ссылка в сцене ими не ловится — этим занимается данный инструмент.
    /// </summary>
    public static class ProjectVerifier
    {
        [MenuItem("Production/Проверить проект")]
        public static void Verify()
        {
            var problems = new List<string>();
            var report = new StringBuilder("Проверка проекта:").AppendLine();

            var database = AssetDatabase.LoadAssetAtPath<ProductionDatabase>(DemoDataGenerator.DatabasePath);
            if (database == null)
            {
                problems.Add($"Не найден ассет базы данных по пути {DemoDataGenerator.DatabasePath}.");
                Finish(report, problems);
                return;
            }

            var build = database.BuildCatalog();
            foreach (var warning in build.Warnings)
            {
                report.AppendLine($"  предупреждение: {warning.Message}");
            }

            if (!build.IsValid)
            {
                foreach (var error in build.Errors)
                {
                    problems.Add("данные: " + error.Message);
                }

                Finish(report, problems);
                return;
            }

            var catalog = build.Catalog;
            report.AppendLine($"  ресурсов: {catalog.Resources.Count}, рецептов: {catalog.Recipes.Count}");

            VerifyProductionChain(catalog, report, problems);
            VerifyScene(problems, report);
            Finish(report, problems);
        }

        /// <summary>
        /// Планирует и тут же исполняет каждый производимый ресурс, сверяя обещанную дельту с фактом.
        /// </summary>
        private static void VerifyProductionChain(ProductionCatalog catalog, StringBuilder report, List<string> problems)
        {
            foreach (var definition in catalog.Resources)
            {
                if (definition.Kind != ResourceKind.Craftable)
                {
                    continue;
                }

                var inventory = new Inventory(catalog);
                var planner = new ProductionPlanner(catalog);

                // Сначала выясняем потребность в базовых ресурсах, затем выдаём ровно её.
                var probe = planner.CreatePlan(inventory.CreateSnapshot(), definition.Id, 1);
                if (!probe.Success && probe.Error.Code == PlanErrorCode.InsufficientBasicResources)
                {
                    foreach (var missing in probe.Error.MissingResources)
                    {
                        inventory.AddBasic(missing.Resource, missing.Amount);
                    }
                }
                else if (!probe.Success)
                {
                    problems.Add($"{definition.DisplayName}: {probe.Error.Message}");
                    continue;
                }

                var result = planner.CreatePlan(inventory.CreateSnapshot(), definition.Id, 1);
                if (!result.Success)
                {
                    problems.Add($"{definition.DisplayName}: {result.Error.Message}");
                    continue;
                }

                var plan = result.Plan;
                var before = inventory.CreateSnapshot();
                var executor = new PlanExecutor(catalog, inventory);

                var start = executor.TryStart(plan);
                if (!start.Success)
                {
                    problems.Add($"{definition.DisplayName}: не удалось запустить план — {start.Message}");
                    continue;
                }

                var guard = 0;
                while (executor.State == ExecutionState.Running && guard++ < 1000000)
                {
                    executor.Tick(0.1f);
                }

                if (executor.State != ExecutionState.Completed)
                {
                    problems.Add($"{definition.DisplayName}: выполнение завершилось состоянием {executor.State}.");
                    continue;
                }

                foreach (var resource in catalog.Resources)
                {
                    var expected = before.Get(resource.Id)
                                   - AmountOf(plan.Consumed, resource.Id)
                                   + AmountOf(plan.Produced, resource.Id);

                    if (expected != inventory.Get(resource.Id))
                    {
                        problems.Add($"{definition.DisplayName}: прогноз по «{resource.DisplayName}» " +
                                     $"{expected}, фактически {inventory.Get(resource.Id)}.");
                    }
                }

                report.AppendLine($"  {definition.DisplayName}: операций {plan.TotalOperations}, " +
                                  $"время {plan.TotalDurationSeconds:0.##} с — прогноз совпал с фактом");
            }
        }

        private static void VerifyScene(List<string> problems, StringBuilder report)
        {
            var scene = EditorSceneManager.OpenScene(SceneSetupTool.ScenePath, OpenSceneMode.Single);

            var app = Object.FindObjectOfType<ProductionApp>();
            if (app == null)
            {
                problems.Add("В сцене нет компонента ProductionApp.");
                return;
            }

            var serialized = new SerializedObject(app);
            var property = serialized.GetIterator();
            var assigned = 0;

            while (property.NextVisible(true))
            {
                if (property.propertyType != SerializedPropertyType.ObjectReference)
                {
                    continue;
                }

                if (property.objectReferenceValue == null)
                {
                    problems.Add($"ProductionApp: не назначено поле «{property.displayName}».");
                }
                else
                {
                    assigned++;
                }
            }

            CheckAssigned<InventoryPanelView>(problems);
            CheckAssigned<RequestPanelView>(problems);
            CheckAssigned<PlanResultPanelView>(problems);
            CheckAssigned<ExecutionPanelView>(problems);
            CheckAssigned<ErrorPanelView>(problems);

            report.AppendLine($"  сцена «{scene.name}»: ссылок ProductionApp назначено {assigned}");
        }

        private static void CheckAssigned<T>(List<string> problems) where T : MonoBehaviour
        {
            var view = Object.FindObjectOfType<T>();
            if (view == null)
            {
                problems.Add($"В сцене нет компонента {typeof(T).Name}.");
                return;
            }

            var serialized = new SerializedObject(view);
            var property = serialized.GetIterator();

            while (property.NextVisible(true))
            {
                if (property.propertyType == SerializedPropertyType.ObjectReference &&
                    property.name.StartsWith("_") &&
                    property.objectReferenceValue == null)
                {
                    problems.Add($"{typeof(T).Name}: не назначено поле «{property.displayName}».");
                }
            }
        }

        private static int AmountOf(IReadOnlyList<ResourceAmount> list, ResourceId resource)
        {
            foreach (var item in list)
            {
                if (item.Resource == resource)
                {
                    return item.Amount;
                }
            }

            return 0;
        }

        private static void Finish(StringBuilder report, List<string> problems)
        {
            if (problems.Count == 0)
            {
                report.AppendLine("ИТОГ: проверка пройдена.");
                Debug.Log(report.ToString());
                return;
            }

            report.AppendLine("ИТОГ: обнаружены проблемы:");
            foreach (var problem in problems)
            {
                report.AppendLine("  • " + problem);
            }

            Debug.LogError(report.ToString());

            if (Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }
        }
    }
}
