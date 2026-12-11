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
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public sealed class PlayerInputBridge : MonoBehaviour
    {
        [Tooltip("Duel HUD. If empty, the first one in the scene is used.")]
        [SerializeField] private CombatHUDController hud;
        [SerializeField] private bool enableKeyboard = true;

        private PlayerController _player;

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
            if (hud == null) hud = FindFirstObjectByType<CombatHUDController>();
        }

        private void OnEnable()
        {
            if (hud == null) return;
            // Tell the HUD a real hero is fighting, so its built-in demo sandbox stays off.
            hud.SetExternalCombatBound(true);
            hud.OnMoveLeft += HandleTapLeft;
            hud.OnMoveRight += HandleTapRight;
            hud.OnLightAttack += _player.RequestLightAttack;
            hud.OnHeavyAttack += _player.RequestHeavyAttack;
            hud.OnBlock += _player.TapBlock;
            hud.OnDarkStrike += _player.RequestDarkStrike;
        }

        private void OnDisable()
        {
            if (hud == null) return;
            hud.OnMoveLeft -= HandleTapLeft;
            hud.OnMoveRight -= HandleTapRight;
            hud.OnLightAttack -= _player.RequestLightAttack;
            hud.OnHeavyAttack -= _player.RequestHeavyAttack;
            hud.OnBlock -= _player.TapBlock;
            hud.OnDarkStrike -= _player.RequestDarkStrike;
        }

        private void Update()
        {
            Keyboard keyboard = enableKeyboard ? Keyboard.current : null;
            if (keyboard == null) return;

            bool left = keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed;
            bool right = keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed;
            _player.SetHeldMove((right ? 1 : 0) - (left ? 1 : 0));
            _player.SetHeldBlock(keyboard.lKey.isPressed || keyboard.leftShiftKey.isPressed);

            if (keyboard.jKey.wasPressedThisFrame) _player.RequestLightAttack();
            if (keyboard.kKey.wasPressedThisFrame) _player.RequestHeavyAttack();
            if (keyboard.spaceKey.wasPressedThisFrame) _player.RequestDarkStrike();
        }

        private void HandleTapLeft() => _player.TapMove(-1);
        private void HandleTapRight() => _player.TapMove(1);
    }
}
