using SilentBlade.Combat.Prototype;
using SilentBlade.Enemies;
using UnityEngine;

namespace SilentBlade.Player
{
    /// <summary>
    /// "Game feel" for hits: a short hit-stop (freeze frame), camera shake and knockback on the enemy.
    /// Purely reactive: it listens to PlayerController / PlayerCombatant events and never changes combat rules.
    /// </summary>
    public sealed class CombatFeel : MonoBehaviour
    {
        // A distinctive time scale, so ending a hit-stop never un-pauses the pause menu (which uses 0).
        private const float HitStopTimeScale = 0.02f;

        [System.Serializable]
        public struct Impact
        {
            [Min(0f)] public float hitStopSeconds;
            [Min(0f)] public float shakeAmplitude;
            [Min(0f)] public float shakeSeconds;
            [Min(0f)] public float knockback;
        }

        public Impact light = new Impact { hitStopSeconds = 0.045f, shakeAmplitude = 0.03f, shakeSeconds = 0.08f, knockback = 0.25f };
        public Impact heavy = new Impact { hitStopSeconds = 0.09f, shakeAmplitude = 0.12f, shakeSeconds = 0.18f, knockback = 0.55f };
        public Impact darkStrike = new Impact { hitStopSeconds = 0.16f, shakeAmplitude = 0.25f, shakeSeconds = 0.32f, knockback = 1.0f };
        public Impact blockedByEnemy = new Impact { hitStopSeconds = 0.03f, shakeAmplitude = 0.02f, shakeSeconds = 0.06f, knockback = 0.08f };
        public Impact heroHurt = new Impact { hitStopSeconds = 0.06f, shakeAmplitude = 0.1f, shakeSeconds = 0.15f };
        public Impact heroBlocked = new Impact { hitStopSeconds = 0.03f, shakeAmplitude = 0.03f, shakeSeconds = 0.06f };
        [Min(0.01f)] public float knockbackSeconds = 0.12f;

        private PlayerController _player;
        private EnemyMotor2D _enemyMotor;
        private Rigidbody2D _enemyBody;
        private Transform _camera;
        private Vector3 _cameraBase;
        private float _shakeRemaining;
        private float _shakeDuration;
        private float _shakeAmplitude;
        private float _hitStopRemaining;
        private float _knockbackRemaining;
        private float _knockbackVelocity;

        public bool InHitStop => _hitStopRemaining > 0f;
        public float LastHitStopSeconds { get; private set; }
        public float LastShakeAmplitude { get; private set; }
        public float LastKnockback { get; private set; }

        public void Bind(PlayerController player, EnemyCombatant enemy, Camera camera)
        {
            Unbind();
            _player = player;
            if (enemy != null)
            {
                _enemyMotor = enemy.GetComponent<EnemyMotor2D>();
                _enemyBody = enemy.GetComponent<Rigidbody2D>();
            }

            if (camera != null)
            {
                _camera = camera.transform;
                _cameraBase = _camera.position;
            }

            if (_player == null) return;
            _player.AttackLanded += HandleAttackLanded;
            _player.Combatant.Damaged += HandleHeroDamaged;
        }

        private void OnDestroy()
        {
            Unbind();
            EndHitStop();
        }

        private void Unbind()
        {
            if (_player == null) return;
            _player.AttackLanded -= HandleAttackLanded;
            _player.Combatant.Damaged -= HandleHeroDamaged;
        }

        private void HandleAttackLanded(PlayerAttackKind kind, HitResult result)
        {
            Impact impact = result.WasBlocked ? blockedByEnemy
                : kind == PlayerAttackKind.DarkStrike ? darkStrike
                : kind == PlayerAttackKind.Heavy ? heavy
                : light;
            Play(impact, _player != null ? _player.Combatant.FacingDirection : 1);
        }

        private void HandleHeroDamaged(HitResult result)
        {
            if (!result.WasApplied && !result.WasBlocked) return;
            Play(result.WasBlocked ? heroBlocked : heroHurt, 0);
        }

        /// <param name="knockbackDirection">Direction to push the enemy (0 = no push).</param>
        private void Play(Impact impact, int knockbackDirection)
        {
            LastHitStopSeconds = impact.hitStopSeconds;
            LastShakeAmplitude = impact.shakeAmplitude;
            LastKnockback = knockbackDirection != 0 ? impact.knockback : 0f;

            if (impact.shakeAmplitude > 0f && impact.shakeSeconds > 0f && impact.shakeAmplitude >= _shakeAmplitude * (_shakeRemaining / Mathf.Max(0.001f, _shakeDuration)))
            {
                _shakeAmplitude = impact.shakeAmplitude;
                _shakeDuration = impact.shakeSeconds;
                _shakeRemaining = impact.shakeSeconds;
            }

            if (LastKnockback > 0f && _enemyBody != null)
            {
                _knockbackVelocity = knockbackDirection * LastKnockback / knockbackSeconds;
                _knockbackRemaining = knockbackSeconds;
            }

            if (impact.hitStopSeconds > 0f && Application.isPlaying) StartHitStop(impact.hitStopSeconds);
        }

        private void StartHitStop(float seconds)
        {
            // Never freeze over the pause menu.
            if (Time.timeScale == 0f) return;
            _hitStopRemaining = Mathf.Max(_hitStopRemaining, seconds);
            Time.timeScale = HitStopTimeScale;
        }

        private void EndHitStop()
        {
            _hitStopRemaining = 0f;
            if (Mathf.Approximately(Time.timeScale, HitStopTimeScale)) Time.timeScale = 1f;
        }

        private void Update()
        {
            if (_hitStopRemaining <= 0f) return;
            _hitStopRemaining -= Time.unscaledDeltaTime;
            if (_hitStopRemaining <= 0f) EndHitStop();
        }

        private void FixedUpdate()
        {
            if (_knockbackRemaining <= 0f || _enemyBody == null) return;
            float step = Mathf.Min(Time.fixedDeltaTime, _knockbackRemaining);
            _knockbackRemaining -= step;
            Vector2 position = _enemyBody.position;
            float x = position.x + _knockbackVelocity * step;
            if (_enemyMotor != null) x = _enemyMotor.ClampX(x);
            _enemyBody.position = new Vector2(x, position.y);
        }

        private void LateUpdate()
        {
            if (_camera == null) return;
            if (_shakeRemaining <= 0f)
            {
                _shakeAmplitude = 0f;
                return;
            }

            if (Time.timeScale != 0f) _shakeRemaining -= Time.unscaledDeltaTime;
            float strength = _shakeAmplitude * Mathf.Clamp01(_shakeRemaining / Mathf.Max(0.001f, _shakeDuration));
            Vector2 offset = _shakeRemaining > 0f ? Random.insideUnitCircle * strength : Vector2.zero;
            _camera.position = _cameraBase + (Vector3)offset;
        }
    }
}
