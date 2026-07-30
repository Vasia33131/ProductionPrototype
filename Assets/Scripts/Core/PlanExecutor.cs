using System;

namespace Production.Core
{
    public enum ExecutionState
    {
        Idle,
        Running,
        Paused,
        Completed,
        Failed
    }

    public enum ExecutionStartStatus
    {
        Started,

        /// <summary>План не передан.</summary>
        NoPlan,

        /// <summary>Уже выполняется другой план.</summary>
        AlreadyRunning,

        /// <summary>Инвентарь изменился после расчёта — нужен пересчёт.</summary>
        PlanOutdated,

        /// <summary>План не применим к текущему состоянию инвентаря.</summary>
        PlanNotApplicable
    }

    public readonly struct ExecutionStartResult
    {
        public ExecutionStartResult(ExecutionStartStatus status, string message)
        {
            Status = status;
            Message = message;
        }

        public ExecutionStartStatus Status { get; }

        public string Message { get; }

        public bool Success => Status == ExecutionStartStatus.Started;
    }

    /// <summary>
    /// Проигрывает готовый план: операции по порядку, с учётом длительности рецептов.
    ///
    /// Планирование и исполнение разделены — исполнитель ничего не рассчитывает, а только применяет
    /// уже построенный план к инвентарю. Время подаётся снаружи через <see cref="Tick"/>,
    /// поэтому класс не зависит от Unity и проверяется обычными тестами.
    /// </summary>
    public sealed class PlanExecutor
    {
        private readonly ProductionCatalog _catalog;
        private readonly Inventory _inventory;

        private int _stepIndex;
        private int _runIndex;
        private float _elapsed;
        private bool _inputsConsumed;

        public PlanExecutor(ProductionCatalog catalog, Inventory inventory)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        }

        public ExecutionState State { get; private set; } = ExecutionState.Idle;

        public ProductionPlan CurrentPlan { get; private set; }

        public string LastError { get; private set; } = string.Empty;

        public bool IsActive => State == ExecutionState.Running || State == ExecutionState.Paused;

        public PlanStep CurrentStep =>
            CurrentPlan != null && _stepIndex < CurrentPlan.Steps.Count ? CurrentPlan.Steps[_stepIndex] : null;

        /// <summary>Номер текущей операции по всему плану, с единицы.</summary>
        public int CurrentOperationNumber { get; private set; }

        public int TotalOperations => CurrentPlan?.TotalOperations ?? 0;

        /// <summary>Прогресс текущей операции, 0..1.</summary>
        public float OperationProgress
        {
            get
            {
                var step = CurrentStep;
                if (step == null || !IsActive)
                {
                    return 0f;
                }

                var duration = step.Recipe.DurationSeconds;
                return duration <= 0f ? 1f : Math.Min(1f, _elapsed / duration);
            }
        }

        public event Action StateChanged;

        public event Action Progressed;

        public ExecutionStartResult TryStart(ProductionPlan plan)
        {
            if (IsActive)
            {
                return new ExecutionStartResult(ExecutionStartStatus.AlreadyRunning,
                    "Уже выполняется другой план.");
            }

            if (plan == null)
            {
                return new ExecutionStartResult(ExecutionStartStatus.NoPlan, "План не построен.");
            }

            if (!plan.IsUpToDateFor(_inventory))
            {
                return new ExecutionStartResult(ExecutionStartStatus.PlanOutdated,
                    "Инвентарь изменился после расчёта. Постройте план заново.");
            }

            // Проверка применимости к фактическому состоянию, а не только совпадения версии.
            var simulation = PlanSimulator.Simulate(_catalog, _inventory.CreateSnapshot(), plan.Steps);
            if (!simulation.Feasible)
            {
                return new ExecutionStartResult(ExecutionStartStatus.PlanNotApplicable,
                    $"План неприменим: не хватает «{_catalog.DisplayNameOf(simulation.Shortage.Resource)}» " +
                    $"x{simulation.Shortage.Amount}.");
            }

            CurrentPlan = plan;
            _stepIndex = 0;
            _runIndex = 0;
            _elapsed = 0f;
            _inputsConsumed = false;
            CurrentOperationNumber = plan.TotalOperations > 0 ? 1 : 0;
            LastError = string.Empty;

            _inventory.SetLocked(true);
            SetState(plan.TotalOperations > 0 ? ExecutionState.Running : ExecutionState.Completed);

            if (State == ExecutionState.Completed)
            {
                _inventory.SetLocked(false);
            }

            return new ExecutionStartResult(ExecutionStartStatus.Started, string.Empty);
        }

        public bool Pause()
        {
            if (State != ExecutionState.Running)
            {
                return false;
            }

            SetState(ExecutionState.Paused);
            return true;
        }

        public bool Resume()
        {
            if (State != ExecutionState.Paused)
            {
                return false;
            }

            SetState(ExecutionState.Running);
            return true;
        }

        /// <summary>
        /// Прерывает выполнение. Входы уже начатой, но незавершённой операции возвращаются в инвентарь,
        /// чтобы ресурсы не пропадали бесследно.
        /// </summary>
        public void Cancel()
        {
            if (!IsActive)
            {
                return;
            }

            if (_inputsConsumed)
            {
                var step = CurrentStep;
                if (step != null)
                {
                    foreach (var input in step.Recipe.Inputs)
                    {
                        _inventory.Produce(input.Resource, input.Amount);
                    }
                }

                _inputsConsumed = false;
            }

            _inventory.SetLocked(false);
            LastError = "Выполнение прервано пользователем.";
            SetState(ExecutionState.Failed);
        }

        public void Tick(float deltaTime)
        {
            if (State != ExecutionState.Running || deltaTime < 0f)
            {
                return;
            }

            var remaining = deltaTime;
            var progressed = false;

            // Операции с нулевой длительностью завершаются в том же кадре, поэтому цикл;
            // он заведомо конечен, так как каждая итерация закрывает одну операцию плана.
            while (State == ExecutionState.Running)
            {
                var step = CurrentStep;
                if (step == null)
                {
                    Complete();
                    return;
                }

                if (!_inputsConsumed)
                {
                    if (!_inventory.TryConsume(step.Recipe.Inputs))
                    {
                        Fail($"Не хватает ресурсов для операции «{step.Recipe.RecipeId}».");
                        return;
                    }

                    _inputsConsumed = true;
                    _elapsed = 0f;
                    progressed = true;
                }

                var duration = step.Recipe.DurationSeconds;
                if (duration > 0f)
                {
                    _elapsed += remaining;
                    remaining = 0f;

                    if (_elapsed < duration)
                    {
                        progressed = true;
                        break;
                    }

                    // Переработка сверх длительности переносится в следующую операцию.
                    remaining = _elapsed - duration;
                }

                _inventory.Produce(step.Recipe.Output, step.Recipe.OutputAmount);
                _inputsConsumed = false;
                _elapsed = 0f;
                progressed = true;

                if (!AdvanceToNextOperation())
                {
                    Complete();
                    return;
                }

                if (remaining <= 0f && CurrentStep != null && CurrentStep.Recipe.DurationSeconds > 0f)
                {
                    break;
                }
            }

            if (progressed)
            {
                Progressed?.Invoke();
            }
        }

        private bool AdvanceToNextOperation()
        {
            var step = CurrentStep;
            if (step == null)
            {
                return false;
            }

            _runIndex++;
            if (_runIndex >= step.Runs)
            {
                _runIndex = 0;
                _stepIndex++;
            }

            if (CurrentPlan == null || _stepIndex >= CurrentPlan.Steps.Count)
            {
                return false;
            }

            CurrentOperationNumber++;
            return true;
        }

        private void Complete()
        {
            _inputsConsumed = false;
            _elapsed = 0f;
            _inventory.SetLocked(false);
            SetState(ExecutionState.Completed);
            Progressed?.Invoke();
        }

        private void Fail(string message)
        {
            if (_inputsConsumed)
            {
                _inputsConsumed = false;
            }

            _inventory.SetLocked(false);
            LastError = message;
            SetState(ExecutionState.Failed);
        }

        private void SetState(ExecutionState state)
        {
            if (State == state)
            {
                return;
            }

            State = state;
            StateChanged?.Invoke();
        }
    }
}
