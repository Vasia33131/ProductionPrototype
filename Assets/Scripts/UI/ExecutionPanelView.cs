using System;
using Production.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Production.UI
{
    /// <summary>Текущая операция, её прогресс и управление выполнением.</summary>
    public sealed class ExecutionPanelView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _currentOperationText;
        [SerializeField] private Slider _progressSlider;
        [SerializeField] private TMP_Text _progressText;
        [SerializeField] private Button _pauseButton;
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Button _cancelButton;

        public event Action PauseRequested;

        public event Action ResumeRequested;

        public event Action CancelRequested;

        private void Awake()
        {
            Wire(_pauseButton, () => PauseRequested?.Invoke());
            Wire(_resumeButton, () => ResumeRequested?.Invoke());
            Wire(_cancelButton, () => CancelRequested?.Invoke());

            if (_progressSlider != null)
            {
                _progressSlider.minValue = 0f;
                _progressSlider.maxValue = 1f;
                _progressSlider.interactable = false;
            }
        }

        private static void Wire(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button == null)
            {
                return;
            }

            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(action);
        }

        public void Render(PlanExecutor executor, ProductionCatalog catalog)
        {
            var active = executor.IsActive;

            if (_pauseButton != null)
            {
                _pauseButton.interactable = executor.State == ExecutionState.Running;
            }

            if (_resumeButton != null)
            {
                _resumeButton.interactable = executor.State == ExecutionState.Paused;
            }

            if (_cancelButton != null)
            {
                _cancelButton.interactable = active;
            }

            if (_progressSlider != null)
            {
                _progressSlider.value = executor.OperationProgress;
            }

            if (_progressText != null)
            {
                _progressText.text = active
                    ? $"{executor.CurrentOperationNumber}/{executor.TotalOperations} — " +
                      $"{Mathf.RoundToInt(executor.OperationProgress * 100f)}%"
                    : string.Empty;
            }

            if (_currentOperationText != null)
            {
                _currentOperationText.text = DescribeState(executor, catalog);
            }
        }

        private static string DescribeState(PlanExecutor executor, ProductionCatalog catalog)
        {
            switch (executor.State)
            {
                case ExecutionState.Idle:
                    return string.Empty;
                case ExecutionState.Completed:
                    return "Готово.";
                case ExecutionState.Failed:
                    return string.IsNullOrEmpty(executor.LastError) ? "Прервано." : executor.LastError;
                default:
                    var step = executor.CurrentStep;
                    if (step == null)
                    {
                        return string.Empty;
                    }

                    var prefix = executor.State == ExecutionState.Paused ? "Пауза: " : string.Empty;
                    return prefix + PlanTextFormatter.DescribeOperation(step, catalog);
            }
        }

#if UNITY_EDITOR
        internal void AssignParts(
            TMP_Text currentOperationText,
            Slider progressSlider,
            TMP_Text progressText,
            Button pauseButton,
            Button resumeButton,
            Button cancelButton)
        {
            _currentOperationText = currentOperationText;
            _progressSlider = progressSlider;
            _progressText = progressText;
            _pauseButton = pauseButton;
            _resumeButton = resumeButton;
            _cancelButton = cancelButton;
        }
#endif
    }
}
