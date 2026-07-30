using System.IO;
using Production.Data;
using Production.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Production.Editor
{
    /// <summary>
    /// Одноразовая настройка сцены: собирает префаб строки инвентаря из готовой разметки,
    /// убирает захардкоженные строки под конкретные ресурсы и связывает панели со скриптами.
    ///
    /// Инструмент существует, чтобы результат был воспроизводим, а не собран руками «как-то так».
    /// </summary>
    public static class SceneSetupTool
    {
        public const string ScenePath = "Assets/Scenes/SampleScene.unity";
        public const string PrefabFolder = "Assets/Prefabs";
        public const string PrefabPath = PrefabFolder + "/ResourceRow.prefab";

        private static readonly string[] HardcodedRows = { "ResourceItemIron", "ResourceItemWood", "ResourceItemStone" };

        [MenuItem("Production/Настроить сцену")]
        public static void Setup()
        {
            var database = DemoDataGenerator.Generate();

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var rowPrefab = CreateRowPrefab(scene);
            if (rowPrefab == null)
            {
                Debug.LogError("Настройка сцены прервана: не удалось создать префаб строки инвентаря.");
                return;
            }

            RemoveHardcodedRows(scene);
            UnblockTransparentPanels(scene);

            if (!WireScene(scene, database, rowPrefab))
            {
                Debug.LogError("Настройка сцены прервана: не найдены обязательные объекты.");
                return;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("Сцена настроена.");
        }

        private static ResourceRowView CreateRowPrefab(Scene scene)
        {
            if (!Directory.Exists(PrefabFolder))
            {
                Directory.CreateDirectory(PrefabFolder);
                AssetDatabase.Refresh();
            }

            var source = Find(scene, "ResourceItemIron");
            if (source == null)
            {
                // Сцена уже настроена: переиспользуем ранее созданный префаб.
                var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                return existing == null ? null : existing.GetComponent<ResourceRowView>();
            }

            var temp = Object.Instantiate(source);
            temp.name = "ResourceRow";

            var nameText = RenameAndGet<TMP_Text>(temp, "ResourceNameIron", "Name");
            var amountText = RenameAndGet<TMP_Text>(temp, "ResourceAmountIron", "Amount");
            var addButton = RenameAndGet<Button>(temp, "ButtonAddIron", "ButtonAdd");
            var removeButton = RenameAndGet<Button>(temp, "ButtonRemoveIron", "ButtonRemove");

            if (nameText == null || amountText == null || addButton == null || removeButton == null)
            {
                Debug.LogError("В строке инвентаря не найдены все части (название, количество, кнопки).");
                Object.DestroyImmediate(temp);
                return null;
            }

            nameText.text = "Ресурс";
            amountText.text = "0";

            var view = GetOrAdd<ResourceRowView>(temp);
            view.AssignParts(nameText, amountText, addButton, removeButton);

            var prefab = PrefabUtility.SaveAsPrefabAsset(temp, PrefabPath);
            Object.DestroyImmediate(temp);

            return prefab == null ? null : prefab.GetComponent<ResourceRowView>();
        }

        private static void RemoveHardcodedRows(Scene scene)
        {
            foreach (var name in HardcodedRows)
            {
                var row = Find(scene, name);
                if (row != null)
                {
                    Object.DestroyImmediate(row);
                }
            }
        }

        /// <summary>
        /// Панели-контейнеры растянуты на весь экран и полностью прозрачны, но их фоновые Image
        /// принимают raycast. Лежа стопкой, верхняя панель перехватывает клики, адресованные всем,
        /// кто под ней, и кнопки перестают нажиматься.
        ///
        /// Непрозрачные фоны не трогаем: панель ошибок — намеренный модальный перехватчик ввода.
        /// </summary>
        private static void UnblockTransparentPanels(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var canvas = root.GetComponentInChildren<Canvas>(true);
                if (canvas == null)
                {
                    continue;
                }

                for (var i = 0; i < canvas.transform.childCount; i++)
                {
                    var panel = canvas.transform.GetChild(i);
                    var image = panel.GetComponent<Image>();

                    if (image == null || !image.raycastTarget || image.color.a > 0f)
                    {
                        continue;
                    }

                    image.raycastTarget = false;
                    EditorUtility.SetDirty(image);
                    Debug.Log($"Прозрачный фон «{panel.name}» больше не перехватывает клики.");
                }
            }
        }

        private static bool WireScene(Scene scene, ProductionDatabase database, ResourceRowView rowPrefab)
        {
            var inventoryPanel = Require<InventoryPanelView>(scene, "InventoryPanel");
            var requestPanel = Require<RequestPanelView>(scene, "RequestPanel");
            var planResultPanel = Require<PlanResultPanelView>(scene, "PlanResultPanel");
            var executionPanel = Require<ExecutionPanelView>(scene, "ExecutionPanel");
            var errorPanel = Require<ErrorPanelView>(scene, "ErrorPanel");
            var appHost = Find(scene, "GameManager");

            if (inventoryPanel == null || requestPanel == null || planResultPanel == null ||
                executionPanel == null || errorPanel == null || appHost == null)
            {
                return false;
            }

            var content = Find(scene, "InventoryContent");
            if (content == null)
            {
                return false;
            }

            inventoryPanel.AssignParts(content.transform, rowPrefab);

            requestPanel.AssignParts(
                Component<TMP_Dropdown>(scene, "TargetResourceDropdown"),
                Component<TMP_InputField>(scene, "TargetAmountInput"),
                Component<Button>(scene, "ButtonBuildPlan"));

            planResultPanel.AssignParts(
                Component<TMP_Text>(scene, "PlanDetailsText"),
                Component<Button>(scene, "ButtonExecutePlan"));

            executionPanel.AssignParts(
                Component<TMP_Text>(scene, "CurrentOperationText"),
                Component<Slider>(scene, "ProgressSlider"),
                Component<TMP_Text>(scene, "ProgressText"),
                Component<Button>(scene, "ButtonPause"),
                Component<Button>(scene, "ButtonResume"),
                Component<Button>(scene, "ButtonCancel"));

            errorPanel.AssignParts(
                Component<TMP_Text>(scene, "ErrorText"),
                Component<Button>(scene, "ButtonCloseError"));

            // Панель ошибок должна быть активна на старте, иначе её Awake не выполнится
            // и кнопка закрытия останется несвязанной.
            errorPanel.gameObject.SetActive(true);

            var app = GetOrAdd<ProductionApp>(appHost);
            app.AssignParts(database, inventoryPanel, requestPanel, planResultPanel, executionPanel, errorPanel);

            EditorUtility.SetDirty(inventoryPanel);
            EditorUtility.SetDirty(requestPanel);
            EditorUtility.SetDirty(planResultPanel);
            EditorUtility.SetDirty(executionPanel);
            EditorUtility.SetDirty(errorPanel);
            EditorUtility.SetDirty(app);

            return true;
        }

        private static T Require<T>(Scene scene, string objectName) where T : Component
        {
            var go = Find(scene, objectName);
            if (go == null)
            {
                Debug.LogError($"В сцене не найден объект «{objectName}».");
                return null;
            }

            return GetOrAdd<T>(go);
        }

        private static T Component<T>(Scene scene, string objectName) where T : Component
        {
            var go = Find(scene, objectName);
            if (go == null)
            {
                Debug.LogError($"В сцене не найден объект «{objectName}».");
                return null;
            }

            var component = go.GetComponent<T>();
            if (component == null)
            {
                Debug.LogError($"На объекте «{objectName}» нет компонента {typeof(T).Name}.");
            }

            return component;
        }

        private static T RenameAndGet<T>(GameObject root, string currentName, string newName) where T : Component
        {
            var target = FindRecursive(root.transform, currentName);
            if (target == null)
            {
                Debug.LogError($"В строке инвентаря не найден дочерний объект «{currentName}».");
                return null;
            }

            target.gameObject.name = newName;
            return target.GetComponent<T>();
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var component = go.GetComponent<T>();
            return component != null ? component : go.AddComponent<T>();
        }

        private static GameObject Find(Scene scene, string objectName)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var found = FindRecursive(root.transform, objectName);
                if (found != null)
                {
                    return found.gameObject;
                }
            }

            return null;
        }

        private static Transform FindRecursive(Transform current, string objectName)
        {
            if (current.name == objectName)
            {
                return current;
            }

            for (var i = 0; i < current.childCount; i++)
            {
                var found = FindRecursive(current.GetChild(i), objectName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
