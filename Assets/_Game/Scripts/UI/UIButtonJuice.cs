using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SilentBlade.UI
{
    /// <summary>
    /// Adds subtle scale juice on hover and press using unscaledDeltaTime.
    /// </summary>
    [DisallowMultipleComponent]
    public class UIButtonJuice : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private float hoverScale = 1.04f;
        [SerializeField] private float pressScale = 0.95f;
        [SerializeField] private float lerpSpeed = 16f;

        private Button _button;
        private Vector3 _baseScale = Vector3.one;
        private bool _hovered;
        private bool _pressed;

        private void Awake()
        {
            _button = GetComponent<Button>();
            _baseScale = transform.localScale;
        }

        private void OnDisable()
        {
            _hovered = false;
            _pressed = false;
            transform.localScale = _baseScale;
        }

        private void Update()
        {
            bool interactable = _button == null || _button.interactable;
            float factor = 1f;
            if (interactable)
            {
                if (_pressed) factor = pressScale;
                else if (_hovered) factor = hoverScale;
            }

            Vector3 target = _baseScale * factor;
            transform.localScale = Vector3.Lerp(transform.localScale, target, Time.unscaledDeltaTime * lerpSpeed);
        }

        public void OnPointerEnter(PointerEventData _) => _hovered = true;
        public void OnPointerExit(PointerEventData _)
        {
            _hovered = false;
            _pressed = false;
        }

        public void OnPointerDown(PointerEventData _) => _pressed = true;
        public void OnPointerUp(PointerEventData _) => _pressed = false;
    }
}
