using System.Text;
using Production.Core;
using Production.Data;
using UnityEngine;

namespace Production.UI
{
    /// <summary>
    /// Композиционный корень: собирает каталог из данных, создаёт инвентарь, планировщик и исполнитель,
    /// связывает их с панелями сцены и подаёт время исполнителю.
    ///
    /// Вся логика живёт в <c>Production.Core</c>; здесь только сборка, ввод и отображение.
    /// </summary>
    public sealed class ProductionApp : MonoBehaviour
    {
        [SerializeField] private ProductionDatabase _database;

        [Header("Панели")]
        [SerializeField] private InventoryPanelView _inventoryPanel;
        [SerializeField] private RequestPanelView _requestPanel;
        [SerializeField] private PlanResultPanelView _planResultPanel;
        [SerializeField] private ExecutionPanelView _executionPanel;
        [SerializeField] private ErrorPanelView _errorPanel;

        [Header("Настройки")]
        [Tooltip("На сколько единиц меняется базовый ресурс за одно нажатие.")]
        [SerializeField, Min(1)] private int _manualStep = 1;

        private ProductionCatalog _catalog;
        private Inventory _inventory;
        private ProductionPlanner _planner;
        private PlanExecutor _executor;
        private ProductionPlan _currentPlan;

        private void Awake()
        {
            if (!TryBuildCatalog())
            {
                return;
            }

            _inventory = new Inventory(_catalog);
            _planner = new ProductionPlanner(_catalog);
            _executor = new PlanExecutor(_catalog, _inventory);

            _inventory.Changed += OnInventoryChanged;
            _executor.StateChanged += OnExecutionStateChanged;

            if (_inventoryPanel != null)
            {
                _inventoryPanel.Build(_catalog);
                _inventoryPanel.AddRequested += OnAddRequested;
                _inventoryPanel.RemoveRequested += OnRemoveRequested;
            }

            if (_requestPanel != null)
            {
                _requestPanel.Build(_catalog);
                _requestPanel.BuildRequested += OnBuildPlanRequested;
            }

            if (_planResultPanel != null)
            {
                _planResultPanel.ExecuteRequested += OnExecuteRequested;
            }

            if (_executionPanel != null)
            {
                _executionPanel.PauseRequested += () => _executor.Pause();
                _executionPanel.ResumeRequested += () => _executor.Resume();
                _executionPanel.CancelRequested += () => _executor.Cancel();
            }

            if (_errorPanel != null)
            {
                _errorPanel.Hide();
            }

            ClearPlan("План ещё не построен.");
            RefreshAll();
        }

        private void OnDestroy()
        {
            if (_inventory != null)
            {
                _inventory.Changed -= OnInventoryChanged;
            }

            if (_executor != null)
            {
                _executor.StateChanged -= OnExecutionStateChanged;
            }

            if (_inventoryPanel != null)
            {
                _inventoryPanel.AddRequested -= OnAddRequested;
                _inventoryPanel.RemoveRequested -= OnRemoveRequested;
            }

            if (_requestPanel != null)
            {
                _requestPanel.BuildRequested -= OnBuildPlanRequested;
            }

            if (_planResultPanel != null)
            {
                _planResultPanel.ExecuteRequested -= OnExecuteRequested;
            }
        }

        private void Update()
        {
            if (_executor == null)
            {
                return;
            }

            _executor.Tick(Time.deltaTime);

            if (_executionPanel != null)
            {
                _executionPanel.Render(_executor, _catalog);
            }
        }

        private bool TryBuildCatalog()
        {
            if (_database == null)
            {
                ShowFatal("Не назначена база данных производства (ProductionDatabase).");
                return false;
            }

            var result = _database.BuildCatalog();
            if (!result.IsValid)
            {
                var builder = new StringBuilder("Данные производства некорректны:");
                foreach (var error in result.Errors)
                {
                    builder.AppendLine().Append("  • ").Append(error.Message);
                }

                ShowFatal(builder.ToString());
                return false;
            }

            foreach (var warning in result.Warnings)
            {
                Debug.LogWarning($"Каталог производства: {warning.Message}", this);
            }

            _catalog = result.Catalog;
            return true;
        }

        private void ShowFatal(string message)
        {
            Debug.LogError(message, this);

            if (_errorPanel != null)
            {
                _errorPanel.Show(message);
            }

            if (_requestPanel != null)
            {
                _requestPanel.SetInteractable(false);
            }

            if (_planResultPanel != null)
            {
                _planResultPanel.ShowText("Планирование недоступно: данные не загружены.");
                _planResultPanel.SetExecuteInteractable(false);
            }

            enabled = false;
        }

        private void OnAddRequested(ResourceId resource) =>
            ApplyInventoryCommand(_inventory.AddBasic(resource, _manualStep));

        private void OnRemoveRequested(ResourceId resource) =>
            ApplyInventoryCommand(_inventory.RemoveBasic(resource, _manualStep));

        private void ApplyInventoryCommand(InventoryOperationResult result)
        {
            if (!result.Success)
            {
                ShowError(result.Message);
            }
        }

        private void OnBuildPlanRequested(ResourceId target, int amount)
        {
            if (_executor.IsActive)
            {
                ShowError("Идёт выполнение плана. Дождитесь завершения или прервите его.");
                return;
            }

            // Планировщик получает снимок: фактический инвентарь при расчёте не меняется.
            var result = _planner.CreatePlan(_inventory.CreateSnapshot(), target, amount);

            if (!result.Success)
            {
                _currentPlan = null;
                var text = PlanTextFormatter.DescribeError(result.Error, _catalog);
                if (_planResultPanel != null)
                {
                    _planResultPanel.ShowText(text);
                    _planResultPanel.SetExecuteInteractable(false);
                }

                ShowError(text);
                return;
            }

            _currentPlan = result.Plan;

            if (_planResultPanel != null)
            {
                _planResultPanel.ShowText(PlanTextFormatter.DescribePlan(_currentPlan, _catalog));
                _planResultPanel.SetExecuteInteractable(true);
            }

            if (_errorPanel != null)
            {
                _errorPanel.Hide();
            }
        }

        private void OnExecuteRequested()
        {
            if (_currentPlan == null)
            {
                ShowError("План не построен.");
                return;
            }

            var start = _executor.TryStart(_currentPlan);
            if (!start.Success)
            {
                ShowError(start.Message);

                if (start.Status == ExecutionStartStatus.PlanOutdated ||
                    start.Status == ExecutionStartStatus.PlanNotApplicable)
                {
                    ClearPlan(start.Message + " Постройте план заново.");
                }

                return;
            }

            RefreshAll();
        }

        private void OnInventoryChanged()
        {
            // Любое изменение инвентаря делает ранее построенный план неактуальным.
            if (_currentPlan != null && !_currentPlan.IsUpToDateFor(_inventory))
            {
                ClearPlan("Инвентарь изменился — план устарел. Постройте его заново.");
            }

            RefreshAll();
        }

        private void OnExecutionStateChanged()
        {
            if (_executor.State == ExecutionState.Completed || _executor.State == ExecutionState.Failed)
            {
                ClearPlan(_executor.State == ExecutionState.Completed
                    ? "План выполнен. Постройте следующий план."
                    : "Выполнение прервано. Постройте план заново.");
            }

            RefreshAll();
        }

        private void ClearPlan(string message)
        {
            _currentPlan = null;

            if (_planResultPanel != null)
            {
                _planResultPanel.ShowText(message);
                _planResultPanel.SetExecuteInteractable(false);
            }
        }

        private void ShowError(string message)
        {
            if (_errorPanel != null)
            {
                _errorPanel.Show(message);
            }
            else
            {
                Debug.LogWarning(message, this);
            }
        }

        private void RefreshAll()
        {
            var busy = _executor != null && _executor.IsActive;

            if (_inventoryPanel != null)
            {
                _inventoryPanel.Refresh(_inventory);
            }

            if (_requestPanel != null)
            {
                _requestPanel.SetInteractable(!busy);
            }

            if (_planResultPanel != null)
            {
                _planResultPanel.SetExecuteInteractable(!busy && _currentPlan != null);
            }

            if (_executionPanel != null)
            {
                _executionPanel.Render(_executor, _catalog);
            }
        }

#if UNITY_EDITOR
        internal void AssignParts(
            ProductionDatabase database,
            InventoryPanelView inventoryPanel,
            RequestPanelView requestPanel,
            PlanResultPanelView planResultPanel,
            ExecutionPanelView executionPanel,
            ErrorPanelView errorPanel)
        {
            _database = database;
            _inventoryPanel = inventoryPanel;
            _requestPanel = requestPanel;
            _planResultPanel = planResultPanel;
            _executionPanel = executionPanel;
            _errorPanel = errorPanel;
        }
#endif
    }
}
