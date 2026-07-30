using System;
using Production.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Production.UI
{
    /// <summary>
    /// Строка инвентаря. Создаётся из префаба по данным каталога,
    /// поэтому новый ресурс не требует правки сцены.
    /// </summary>
    public sealed class ResourceRowView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _nameText;
        [SerializeField] private TMP_Text _amountText;
        [SerializeField] private Button _addButton;
        [SerializeField] private Button _removeButton;

        private ResourceId _resource;
        private Action<ResourceId> _onAdd;
        private Action<ResourceId> _onRemove;

        public ResourceId Resource => _resource;

        public void Bind(ResourceDefinition definition, Action<ResourceId> onAdd, Action<ResourceId> onRemove)
        {
            _resource = definition.Id;
            _onAdd = onAdd;
            _onRemove = onRemove;

            if (_nameText != null)
            {
                _nameText.text = definition.DisplayName;
            }

            // Производимые ресурсы вручную не меняются: кнопки для них просто скрыты.
            var manual = definition.Kind == ResourceKind.Basic;
            if (_addButton != null)
            {
                _addButton.gameObject.SetActive(manual);
                _addButton.onClick.RemoveAllListeners();
                _addButton.onClick.AddListener(() => _onAdd?.Invoke(_resource));
            }

            if (_removeButton != null)
            {
                _removeButton.gameObject.SetActive(manual);
                _removeButton.onClick.RemoveAllListeners();
                _removeButton.onClick.AddListener(() => _onRemove?.Invoke(_resource));
            }
        }

        public void SetAmount(int amount)
        {
            if (_amountText != null)
            {
                _amountText.text = amount.ToString();
            }
        }

        public void SetInteractable(bool interactable)
        {
            if (_addButton != null)
            {
                _addButton.interactable = interactable;
            }

            if (_removeButton != null)
            {
                _removeButton.interactable = interactable;
            }
        }

#if UNITY_EDITOR
        internal void AssignParts(TMP_Text nameText, TMP_Text amountText, Button addButton, Button removeButton)
        {
            _nameText = nameText;
            _amountText = amountText;
            _addButton = addButton;
            _removeButton = removeButton;
        }
#endif
    }
}
