using System;
using UnityEngine;

namespace SilentBlade.Enemies
{
    [CreateAssetMenu(menuName = "Silent Blade/Enemy Visual Profile")]
    public sealed class EnemyVisualProfile : ScriptableObject
    {
        public enum AnimationStyle { Default = 0, DualDaggers = 1, HeavyAxe = 2, SwordShield = 3, MagicStaff = 4, Greatsword = 5, Inquisitor = 6, CursedKing = 7 }

        [Serializable]
        public struct Part
        {
            public Sprite sprite;
            [Tooltip("Pivot relative to the parent joint, in Unity units.")]
            public Vector2 offset;
            public float restAngle;
            public int order;

            public Part(int sortingOrder)
            {
                sprite = null;
                offset = Vector2.zero;
                restAngle = 0f;
                order = sortingOrder;
            }

            internal bool Valid(bool optional = false) =>
                (optional || sprite != null) && Finite(offset) && float.IsFinite(restAngle) &&
                order >= short.MinValue && order <= short.MaxValue;
        }

        public string visualId;
        public EnemyVfxSettings vfx;
        public EnemyLocomotionSettings locomotion;
        [Tooltip("Unity sorting layer ID (0 = Default)")] public int sortingLayerId;
        [Range(short.MinValue, short.MaxValue)] public int groupOrder = 1;

        [Header("Body relative to feet, other joints relative to body")]
        public Part body = new Part(3);
        public Part head = new Part(4);
        public Part armFront = new Part(7);
        public Part armBack = new Part(5);
        public Part shinFront = new Part(2);
        public Part shinBack = new Part(1);

        [Header("Hands relative to shoulders, equipment relative to hands")]
        public Vector2 handFront;
        public Vector2 handBack;
        public Part primaryEquipment = new Part(6);
        [Min(0.01f)] public float primaryScale = 1f;
        [Min(0.01f)] public float secondaryScale = 1f;

        [Header("Optional parts (cape on body, crest and glow on head)")]
        public Part secondaryEquipment = new Part(8);
        public Part cape = new Part(0);
        public Part crest = new Part(9);
        public Part eyeGlow = new Part(10);

        [Header("Visual motion and tint")]
        public AnimationStyle animationStyle;
        [Min(0f)] public float poseSmoothing = 14f;
        [Min(0f)] public float walkCycleSpeed = 11f;
        [Min(0f)] public float breathingAmplitude = 0.006f;
        [Min(0f)] public float flashSeconds = 0.18f;
        public Color damageTint = new Color(1f, 0.45f, 0.42f);

        [Header("Procedural stance")]
        [Tooltip("Constrain the second hand to the primary sprite's local Y axis.")]
        public bool twoHanded;
        [Tooltip("Fixed second grip along equipment Y. Zero allows the hand to slide.")]
        [Min(0f)] public float gripSpacing;
        public bool UsesSharedGrip => twoHanded && secondaryEquipment.sprite == null;
        [Min(0f)] public float strideDegrees = 16f;
        [Min(0f)] public float thrustReach = 0.09f;
        [Min(0.01f)] public float fallSeconds = 0.56f;
        [Min(0f)] public float fallenHeight = 0.38f;
        [Tooltip("Maximum visual correction to the Ground sprite. Zero leaves the rig at its origin.")]
        [Min(0f)] public float groundSnapLimit;
        [Tooltip("Heel X, toe X and sole Y relative to the knee. Leave zero for rigs without foot markers.")]
        public Vector3 frontSole, backSole;

        private static bool Finite(Vector2 v) => float.IsFinite(v.x) && float.IsFinite(v.y);
        private static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        private static bool NonNegative(float value) => float.IsFinite(value) && value >= 0f;

        public bool IsValid() =>
            !string.IsNullOrWhiteSpace(visualId) && SortingLayer.IsValid(sortingLayerId) &&
            groupOrder >= short.MinValue && groupOrder <= short.MaxValue &&
            body.Valid() && head.Valid() && armFront.Valid() && armBack.Valid() &&
            shinFront.Valid() && shinBack.Valid() && primaryEquipment.Valid() &&
            float.IsFinite(primaryScale) && primaryScale > 0f &&
            float.IsFinite(secondaryScale) && secondaryScale > 0f &&
            secondaryEquipment.Valid(true) && cape.Valid(true) && crest.Valid(true) && eyeGlow.Valid(true) &&
            Finite(handFront) && Finite(handBack) && NonNegative(poseSmoothing) &&
            NonNegative(walkCycleSpeed) && NonNegative(breathingAmplitude) && NonNegative(flashSeconds) &&
            NonNegative(damageTint.r) && NonNegative(damageTint.g) && NonNegative(damageTint.b) &&
            NonNegative(damageTint.a) && damageTint.a <= 1f &&
            NonNegative(gripSpacing) && NonNegative(strideDegrees) && NonNegative(thrustReach) &&
            NonNegative(fallSeconds) && fallSeconds > 0f && NonNegative(fallenHeight) &&
            NonNegative(groundSnapLimit) && Finite(frontSole) && Finite(backSole);
    }
}
