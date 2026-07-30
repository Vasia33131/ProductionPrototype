using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Production.UI
{
    /// <summary>Единая точка показа ошибок: недостающих ресурсов, проблем в данных и отказов запуска.</summary>
    public sealed class ErrorPanelView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _errorText;
        [SerializeField] private Button _closeButton;

        private void Awake()
        {
            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveAllListeners();
                _closeButton.onClick.AddListener(Hide);
            }
        }

        public void Show(string message)
        {
            if (_errorText != null)
            {
                _errorText.text = message;
            }

            gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);

#if UNITY_EDITOR
        internal void AssignParts(TMP_Text errorText, Button closeButton)
        {
            _errorText = errorText;
            _closeButton = closeButton;
        }
#endif
    }
}
