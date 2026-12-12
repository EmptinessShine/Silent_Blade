using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SilentBlade.Enemies
{
    [DisallowMultipleComponent]
    public sealed class EnemyAppearance : MonoBehaviour
    {
        [SerializeField] private EnemyVisualProfile profile;
        private readonly List<SpriteRenderer> _renderers = new List<SpriteRenderer>(11);
        private readonly List<SpriteRenderer> _hidden = new List<SpriteRenderer>(2);

        public EnemyVisualProfile Profile => profile;
        public Transform Rig { get; private set; }
        public Transform Body { get; private set; }
        public Transform Head { get; private set; }
        public Transform ArmFront { get; private set; }
        public Transform ArmBack { get; private set; }
        public Transform ShinFront { get; private set; }
        public Transform ShinBack { get; private set; }
        public Transform HandFront { get; private set; }
        public Transform HandBack { get; private set; }
        public Transform Primary { get; private set; }
        public Transform Secondary { get; private set; }
        public Transform Cape { get; private set; }
        public Transform Crest { get; private set; }
        public Transform EyeGlow { get; private set; }
        public bool IsBuilt => profile != null && Rig != null && Rig.gameObject.activeSelf;

        private void OnEnable() => Build();
        private void OnDisable() => ShowPlaceholder();

        public bool SetProfile(EnemyVisualProfile value)
        {
            profile = value;
            return Build();
        }

        public bool Build()
        {
            Transform visual = transform.Find("Visual");
            if (!isActiveAndEnabled || visual == null || profile == null || !profile.IsValid())
            {
                ShowPlaceholder();
                return false;
            }

            // Reuse the same nodes on re-enable, profile changes and script reloads.
            Rig = Node(visual, "EnemyRig");
            Rig.gameObject.SetActive(false);
            if (!Rig.TryGetComponent(out SortingGroup group)) group = Rig.gameObject.AddComponent<SortingGroup>();
            group.sortingLayerID = profile.sortingLayerId;
            group.sortingOrder = profile.groupOrder;

            _renderers.Clear();
            Body = Part(Rig, "Body", profile.body);
            Head = Part(Body, "Head", profile.head);
            ArmFront = Part(Body, "ArmFront", profile.armFront);
            ArmBack = Part(Body, "ArmBack", profile.armBack);
            ShinFront = Part(Body, "ShinFront", profile.shinFront);
            ShinBack = Part(Body, "ShinBack", profile.shinBack);
            HandFront = Node(ArmFront, "HandFront");
            HandBack = Node(ArmBack, "HandBack");
            Primary = Part(HandFront, "PrimaryEquipment", profile.primaryEquipment);
            Secondary = Part(HandBack, "SecondaryEquipment", profile.secondaryEquipment);
            Cape = Part(Body, "Cape", profile.cape);
            Crest = Part(Head, "Crest", profile.crest);
            EyeGlow = Part(Head, "EyeGlow", profile.eyeGlow);
            RestoreDefaultPose();
            Rig.gameObject.SetActive(true);

            foreach (Transform child in visual)
            {
                if (!child.name.StartsWith("Placeholder", System.StringComparison.Ordinal)) continue;
                if (!child.TryGetComponent(out SpriteRenderer renderer) || !renderer.enabled) continue;
                _hidden.Add(renderer);
                renderer.enabled = false;
            }
            return true;
        }

        private void ShowPlaceholder()
        {
            if (Rig != null) Rig.gameObject.SetActive(false);
            foreach (var renderer in _hidden)
                if (renderer != null) renderer.enabled = true;
            _hidden.Clear();
        }

        private static Transform Node(Transform parent, string nodeName)
        {
            Transform node = parent.Find(nodeName);
            if (node != null) return node;
            node = new GameObject(nodeName).transform;
            node.SetParent(parent, false);
            return node;
        }

        private Transform Part(Transform parent, string nodeName, EnemyVisualProfile.Part part)
        {
            Transform node = parent.Find(nodeName);
            if (part.sprite == null)
            {
                if (node != null) node.gameObject.SetActive(false);
                return null;
            }
            if (node == null) node = Node(parent, nodeName);
            node.gameObject.SetActive(true);
            if (!node.TryGetComponent(out SpriteRenderer renderer)) renderer = node.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = part.sprite;
            renderer.sortingLayerID = profile.sortingLayerId;
            renderer.sortingOrder = part.order;
            _renderers.Add(renderer);
            return node;
        }

        public void SetTint(Color color)
        {
            foreach (var renderer in _renderers)
                if (renderer != null) renderer.color = color;
        }

        private static void Place(Transform node, Vector2 offset, float angle = 0f)
        {
            if (node == null) return;
            node.SetLocalPositionAndRotation(offset, Quaternion.Euler(0f, 0f, angle));
            node.localScale = Vector3.one;
        }

        private static void Rest(Transform node, EnemyVisualProfile.Part part) =>
            Place(node, part.offset, part.restAngle);

        public void RestoreDefaultPose()
        {
            if (Rig == null || profile == null) return;
            Place(Rig, Vector2.zero);
            Rest(Body, profile.body);
            Rest(Head, profile.head);
            Rest(ArmFront, profile.armFront);
            Rest(ArmBack, profile.armBack);
            Rest(ShinFront, profile.shinFront);
            Rest(ShinBack, profile.shinBack);
            Place(HandFront, profile.handFront);
            Place(HandBack, profile.handBack);
            Rest(Primary, profile.primaryEquipment);
            Rest(Secondary, profile.secondaryEquipment);
            if (Primary != null) Primary.localScale = Vector3.one * profile.primaryScale;
            if (Secondary != null) Secondary.localScale = Vector3.one * profile.secondaryScale;
            Rest(Cape, profile.cape);
            Rest(Crest, profile.crest);
            Rest(EyeGlow, profile.eyeGlow);
            SetTint(Color.white);
        }
    }
}
