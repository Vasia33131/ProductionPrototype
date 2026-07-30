using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Production.UI
{
    /// <summary>Показывает результат расчёта и позволяет запустить план.</summary>
    public sealed class PlanResultPanelView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _detailsText;
        [SerializeField] private Button _executeButton;

        public event Action ExecuteRequested;

        private void Awake()
        {
            if (_executeButton != null)
            {
                _executeButton.onClick.RemoveAllListeners();
                _executeButton.onClick.AddListener(() => ExecuteRequested?.Invoke());
            }
        }

        public void ShowText(string text)
        {
            if (_detailsText != null)
            {
                _detailsText.text = text;
            }
        }

        public void SetExecuteInteractable(bool interactable)
        {
            if (_executeButton != null)
            {
                _executeButton.interactable = interactable;
            }
        }

#if UNITY_EDITOR
        internal void AssignParts(TMP_Text detailsText, Button executeButton)
        {
            _detailsText = detailsText;
            _executeButton = executeButton;
        }
#endif
    }
}
