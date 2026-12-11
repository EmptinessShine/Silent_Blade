using SilentBlade.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SilentBlade.Player
{
    /// <summary>
    /// Feeds the PlayerController from the keyboard (editor / desktop testing)
    /// and from the on-screen buttons of CombatHUDController (Android).
    ///
    /// Keyboard: A/D or arrows = move, J = light, K = heavy, L or Left Shift = block (hold),
    /// Space = Dark Strike.
    /// Touch: hold "&lt;" / "&gt;" to walk and "Block" to guard; tap the attack buttons.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public sealed class PlayerInputBridge : MonoBehaviour
    {
        // Names given by SilentBladeUISceneBuilder to the duel HUD buttons.
        private const string LeftButtonName = "Btn_Left";
        private const string RightButtonName = "Btn_Right";
        private const string BlockButtonName = "Btn_Block";

        [Tooltip("Duel HUD. If empty, the first one in the scene is used.")]
        [SerializeField] private CombatHUDController hud;
        [SerializeField] private bool enableKeyboard = true;

        private PlayerController _player;
        private HoldButton _holdLeft;
        private HoldButton _holdRight;
        private HoldButton _holdBlock;

        public bool HasHoldControls => _holdLeft != null && _holdRight != null && _holdBlock != null;

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
            if (hud == null) hud = FindAnyObjectByType<CombatHUDController>();
            if (hud == null) return;
            _holdLeft = AttachHold(LeftButtonName);
            _holdRight = AttachHold(RightButtonName);
            _holdBlock = AttachHold(BlockButtonName);
        }

        private void OnEnable()
        {
            if (hud == null) return;
            // Tell the HUD a real hero is fighting, so its built-in demo sandbox stays off.
            hud.SetExternalCombatBound(true);
            // Held buttons replace the tap versions; taps stay as a fallback if a button is missing.
            if (_holdLeft == null) hud.OnMoveLeft += HandleTapLeft;
            if (_holdRight == null) hud.OnMoveRight += HandleTapRight;
            if (_holdBlock == null) hud.OnBlock += _player.TapBlock;
            hud.OnLightAttack += _player.RequestLightAttack;
            hud.OnHeavyAttack += _player.RequestHeavyAttack;
            hud.OnDarkStrike += _player.RequestDarkStrike;
        }

        private void OnDisable()
        {
            if (hud != null)
            {
                hud.OnMoveLeft -= HandleTapLeft;
                hud.OnMoveRight -= HandleTapRight;
                hud.OnBlock -= _player.TapBlock;
                hud.OnLightAttack -= _player.RequestLightAttack;
                hud.OnHeavyAttack -= _player.RequestHeavyAttack;
                hud.OnDarkStrike -= _player.RequestDarkStrike;
            }

            _player.SetHeldMove(0);
            _player.SetHeldBlock(false);
        }

        private void Update()
        {
            Keyboard keyboard = enableKeyboard ? Keyboard.current : null;
            bool left = Held(_holdLeft) || (keyboard != null && (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed));
            bool right = Held(_holdRight) || (keyboard != null && (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed));
            bool block = Held(_holdBlock) || (keyboard != null && (keyboard.lKey.isPressed || keyboard.leftShiftKey.isPressed));
            _player.SetHeldMove((right ? 1 : 0) - (left ? 1 : 0));
            _player.SetHeldBlock(block);

            if (keyboard == null) return;
            if (keyboard.jKey.wasPressedThisFrame) _player.RequestLightAttack();
            if (keyboard.kKey.wasPressedThisFrame) _player.RequestHeavyAttack();
            if (keyboard.spaceKey.wasPressedThisFrame) _player.RequestDarkStrike();
        }

        private HoldButton AttachHold(string buttonName)
        {
            Transform button = hud.transform.Find(buttonName);
            if (button == null) return null;
            return button.TryGetComponent(out HoldButton hold) ? hold : button.gameObject.AddComponent<HoldButton>();
        }

        private static bool Held(HoldButton button) => button != null && button.IsHeld;

        private void HandleTapLeft() => _player.TapMove(-1);
        private void HandleTapRight() => _player.TapMove(1);
    }
}
