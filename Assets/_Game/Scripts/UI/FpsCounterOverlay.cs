using SilentBlade.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SilentBlade.UI
{
    /// <summary>
    /// Displays smoothed FPS when enabled in SettingsModalView (SaveData.showFpsCounter).
    /// </summary>
    public class FpsCounterOverlay : MonoBehaviour
    {
        [SerializeField] private TMP_Text fpsLabel;
        [SerializeField] private GameObject rootContainer;
        [SerializeField] private Image backgroundImage;

        private float _accumTime;
        private int _frameCount;

        public void Configure(TMP_Text label, GameObject container = null)
        {
            fpsLabel = label;
            rootContainer = container != null ? container : gameObject;
            backgroundImage = GetComponent<Image>();
        }

        private void OnEnable()
        {
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.OnSaveChanged += RefreshVisibility;
            }
            RefreshVisibility();
        }

        private void OnDisable()
        {
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.OnSaveChanged -= RefreshVisibility;
            }
        }

        private void Start()
        {
            RefreshVisibility();
        }

        public void RefreshVisibility()
        {
            bool visible = SaveManager.Instance != null && SaveManager.Instance.Data.showFpsCounter;
            if (backgroundImage == null) backgroundImage = GetComponent<Image>();
            if (backgroundImage != null) backgroundImage.enabled = visible;
            if (fpsLabel != null) fpsLabel.gameObject.SetActive(visible);
            if (rootContainer != null && rootContainer != gameObject)
            {
                rootContainer.SetActive(visible);
            }
        }

        private void Update()
        {
            if (SaveManager.Instance == null || !SaveManager.Instance.Data.showFpsCounter) return;
            if (fpsLabel == null) return;

            _accumTime += Time.unscaledDeltaTime;
            _frameCount++;
            if (_accumTime < 0.25f) return;

            int fps = Mathf.RoundToInt(_frameCount / Mathf.Max(0.0001f, _accumTime));
            _accumTime = 0f;
            _frameCount = 0;

            fpsLabel.text = $"{fps} FPS";
            fpsLabel.color = fps >= 50
                ? new Color(0.38f, 0.85f, 0.48f, 1f)
                : fps >= 30
                    ? new Color(0.90f, 0.72f, 0.36f, 1f)
                    : new Color(0.85f, 0.25f, 0.25f, 1f);
        }
    }
}
