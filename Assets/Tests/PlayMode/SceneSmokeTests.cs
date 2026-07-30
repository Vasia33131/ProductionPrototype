using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Production.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Production.Tests.PlayMode
{
    /// <summary>
    /// Проверка живучести сцены: приложение стартует, строки инвентаря создаются по данным,
    /// а нажатие кнопки доходит до инвентаря и возвращается в интерфейс.
    ///
    /// Полноценное тестирование UI по заданию не требуется — это защита от нерабочей сборки.
    /// </summary>
    public sealed class SceneSmokeTests
    {
        private const int ExpectedResourceCount = 9;

        private static IEnumerator LoadScene()
        {
            SceneManager.LoadScene("SampleScene", LoadSceneMode.Single);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Scene_StartsAndBuildsInventoryRowsFromData()
        {
            yield return LoadScene();

            Assert.IsNotNull(Object.FindObjectOfType<ProductionApp>(), "В сцене нет ProductionApp.");

            var rows = Object.FindObjectsOfType<ResourceRowView>();
            Assert.AreEqual(ExpectedResourceCount, rows.Length,
                "строки инвентаря должны создаваться по каталогу, а не лежать в сцене");
        }

        [UnityTest]
        public IEnumerator AddButton_OnBasicResource_UpdatesDisplayedAmount()
        {
            yield return LoadScene();

            var row = Object.FindObjectsOfType<ResourceRowView>()
                .FirstOrDefault(r => r.Resource.Value == "wood");

            Assert.IsNotNull(row, "не найдена строка базового ресурса «wood»");

            var amountText = row.transform.Find("Amount").GetComponent<TMP_Text>();
            var addButton = row.transform.Find("ButtonAdd").GetComponent<Button>();

            Assert.AreEqual("0", amountText.text);

            addButton.onClick.Invoke();
            yield return null;

            Assert.AreEqual("1", amountText.text,
                "UI не хранит состояние сам, а отображает изменившийся инвентарь");
        }

        [UnityTest]
        public IEnumerator CraftableResource_HasNoManualButtons()
        {
            yield return LoadScene();

            var row = Object.FindObjectsOfType<ResourceRowView>()
                .FirstOrDefault(r => r.Resource.Value == "workbench");

            Assert.IsNotNull(row, "не найдена строка производимого ресурса «workbench»");

            Assert.IsFalse(row.transform.Find("ButtonAdd").gameObject.activeSelf,
                "производимый ресурс нельзя добавлять вручную");
            Assert.IsFalse(row.transform.Find("ButtonRemove").gameObject.activeSelf);
        }

        /// <summary>
        /// Остальные тесты дёргают onClick напрямую и потому не замечают, что до кнопки
        /// физически нельзя дотянуться указателем. Здесь клик проверяется так же, как его
        /// обрабатывает движок: лучом через EventSystem.
        /// </summary>
        [UnityTest]
        public IEnumerator EveryButton_IsReachableByPointer()
        {
            yield return LoadScene();

            var eventSystem = EventSystem.current;
            Assert.IsNotNull(eventSystem, "без EventSystem интерфейс не примет ни одного клика");

            var hits = new List<RaycastResult>();
            var corners = new Vector3[4];
            var tested = 0;

            foreach (var button in Object.FindObjectsOfType<Button>())
            {
                if (!button.gameObject.activeInHierarchy || !button.interactable)
                {
                    continue;
                }

                var rect = (RectTransform)button.transform;
                rect.GetWorldCorners(corners);
                var point = RectTransformUtility.WorldToScreenPoint(null, (corners[0] + corners[2]) * 0.5f);

                if (point.x < 0f || point.y < 0f || point.x > Screen.width || point.y > Screen.height)
                {
                    continue;
                }

                hits.Clear();
                eventSystem.RaycastAll(new PointerEventData(eventSystem) { position = point }, hits);

                Assert.IsNotEmpty(hits, $"клик по «{Path(rect)}» не попадает ни во что");

                var top = hits[0].gameObject.transform;
                Assert.IsTrue(top == rect || top.IsChildOf(rect),
                    $"клик по «{Path(rect)}» перехватывает «{Path(top)}»");

                tested++;
            }

            Assert.Greater(tested, 0, "ни одна кнопка не попала под проверку — тест бесполезен");
        }

        private static string Path(Transform target)
        {
            var path = target.name;

            for (var parent = target.parent; parent != null; parent = parent.parent)
            {
                path = parent.name + "/" + path;
            }

            return path;
        }
    }
}
