using UnityEngine;
using UnityEngine.EventSystems;

namespace SilentBlade.Player
{
    /// <summary>
    /// Reports whether a UI button is being held down (finger or mouse).
    /// Added at runtime to the HUD's movement / block buttons by PlayerInputBridge.
    /// </summary>
    public sealed class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private int _pointers;

        public bool IsHeld => _pointers > 0 && isActiveAndEnabled;

        public void OnPointerDown(PointerEventData eventData) => _pointers++;
        public void OnPointerUp(PointerEventData eventData) => Release();
        public void OnPointerExit(PointerEventData eventData) => Release();

        private void OnDisable() => _pointers = 0;

        private void Release() => _pointers = Mathf.Max(0, _pointers - 1);

        /// <summary>For checks: simulate a press or a release.</summary>
        public void SetHeldForTests(bool held) => _pointers = held ? 1 : 0;
    }
}
