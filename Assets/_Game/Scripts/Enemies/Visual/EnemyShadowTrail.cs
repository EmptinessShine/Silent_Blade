using UnityEngine;

namespace SilentBlade.Enemies
{
    internal sealed class EnemyShadowTrail
    {
        private readonly SpriteRenderer[] _echoes = new SpriteRenderer[2];

        internal void Draw(EnemyAppearance appearance, Transform parent, float worldOffset, float progress)
        {
            var profile = appearance.Profile;
            var body = appearance.Body;
            for (int i = 0; i < _echoes.Length; i++)
            {
                var sprite = _echoes[i];
                if (!sprite)
                {
                    var echo = new GameObject("ShadowEcho" + (i + 1), typeof(SpriteRenderer));
                    echo.transform.SetParent(parent, false);
                    sprite = echo.GetComponent<SpriteRenderer>();
                    _echoes[i] = sprite;
                }
                sprite.sprite = profile.body.sprite;
                sprite.sortingLayerID = profile.sortingLayerId;
                sprite.sortingOrder = profile.groupOrder - 1;
                sprite.flipX = body.TransformVector(Vector3.right).x < 0;
                var offset = Vector3.right * (worldOffset * (.25f + .23f * i));
                sprite.transform.SetPositionAndRotation(body.position - offset, body.rotation);
                sprite.color = new Color(.84f, .49f, 1f, (.43f - .13f * i) * Mathf.Sin(Mathf.PI * progress));
                sprite.enabled = true;
            }
        }

        internal void Hide()
        {
            foreach (var echo in _echoes) if (echo) echo.enabled = false;
        }
    }
}