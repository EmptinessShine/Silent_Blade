using TMPro;
using UnityEngine;

namespace SilentBlade.Localization
{
    /// <summary>
    /// Attaches to any TMP_Text to automatically bind and refresh localized UI text.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public class LocalizedText : MonoBehaviour
    {
        [SerializeField] private string key;

        private TMP_Text _label;

        private void Awake()
        {
            _label = GetComponent<TMP_Text>();
        }

        private void OnEnable()
        {
            if (LocalizationManager.Instance != null)
            {
                LocalizationManager.Instance.OnLanguageChanged += HandleLanguageChanged;
            }
            Refresh();
        }

        private void OnDisable()
        {
            if (LocalizationManager.Instance != null)
            {
                LocalizationManager.Instance.OnLanguageChanged -= HandleLanguageChanged;
            }
        }

        public void SetKey(string newKey)
        {
            key = newKey;
            Refresh();
        }

        public void Refresh()
        {
            if (_label == null) _label = GetComponent<TMP_Text>();
            if (_label == null || string.IsNullOrEmpty(key)) return;
            if (LocalizationManager.Instance != null)
            {
                _label.text = LocalizationManager.Instance.Get(key);
            }
        }

        private void HandleLanguageChanged(LanguageCode _)
        {
            Refresh();
        }
    }
}
