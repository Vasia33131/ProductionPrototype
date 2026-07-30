using System;
using System.Collections.Generic;
using Production.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Production.UI
{
    /// <summary>
    /// Выбор целевого ресурса и количества. Список целей заполняется из каталога,
    /// поэтому новый производимый ресурс появляется в нём автоматически.
    /// </summary>
    public sealed class RequestPanelView : MonoBehaviour
    {
        [SerializeField] private TMP_Dropdown _targetDropdown;
        [SerializeField] private TMP_InputField _amountInput;
        [SerializeField] private Button _buildButton;

        private readonly List<ResourceId> _targets = new List<ResourceId>();

        public event Action<ResourceId, int> BuildRequested;

        public void Build(ProductionCatalog catalog)
        {
            _targets.Clear();
            var labels = new List<string>();

            foreach (var definition in catalog.Resources)
            {
                if (definition.Kind != ResourceKind.Craftable)
                {
                    continue;
                }

                _targets.Add(definition.Id);
                labels.Add(definition.DisplayName);
            }

            if (_targetDropdown != null)
            {
                _targetDropdown.ClearOptions();
                _targetDropdown.AddOptions(labels);
                _targetDropdown.value = 0;
                _targetDropdown.RefreshShownValue();
            }

            if (_amountInput != null)
            {
                _amountInput.contentType = TMP_InputField.ContentType.IntegerNumber;
                if (string.IsNullOrWhiteSpace(_amountInput.text))
                {
                    _amountInput.text = "1";
                }
            }

            if (_buildButton != null)
            {
                _buildButton.onClick.RemoveAllListeners();
                _buildButton.onClick.AddListener(RaiseBuildRequested);
            }

            SetInteractable(_targets.Count > 0);
        }

        public void SetInteractable(bool interactable)
        {
            if (_targetDropdown != null)
            {
                _targetDropdown.interactable = interactable;
            }

            if (_amountInput != null)
            {
                _amountInput.interactable = interactable;
            }

            if (_buildButton != null)
            {
                _buildButton.interactable = interactable;
            }
        }

        private void RaiseBuildRequested()
        {
            if (_targets.Count == 0 || _targetDropdown == null)
            {
                return;
            }

            var index = Mathf.Clamp(_targetDropdown.value, 0, _targets.Count - 1);

            // Разбор строки — задача UI. Дальше в систему уходит уже готовое число,
            // а некорректный ввод обрабатывает планировщик своей проверкой количества.
            var amount = 0;
            if (_amountInput != null && !int.TryParse(_amountInput.text, out amount))
            {
                amount = 0;
            }

            BuildRequested?.Invoke(_targets[index], amount);
        }

#if UNITY_EDITOR
        internal void AssignParts(TMP_Dropdown dropdown, TMP_InputField amountInput, Button buildButton)
        {
            _targetDropdown = dropdown;
            _amountInput = amountInput;
            _buildButton = buildButton;
        }
#endif
    }
}
