using System;
using System.Collections;
using SilentBlade.Enemies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace SilentBlade.Tests.Enemies
{
    public static class EnemyVisualChecks
    {
        private const string ScenePath = "Assets/_Game/Tests/Enemies/Scenes/Scene_EnemyAITest.unity";
        private const string PrefabPath = "Assets/_Game/Prefabs/Enemies/PossessedGuard.prefab";
        private const string Key = "SilentBlade.EnemyVisualChecks";
        private static int _passed;

        [MenuItem("Silent Blade/Tests/Run Enemy Visual Checks (Play Mode)")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode first.");
            if (Application.isBatchMode) EditorSceneManager.OpenScene(ScenePath);
            else if (SceneManager.GetActiveScene().path != ScenePath || SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Open the saved Scene_EnemyAITest first.");

            SessionState.SetBool(Key, true);
            SessionState.SetInt(Key + ".Exit", 1);
            Attach();
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Attach()
        {
            if (!SessionState.GetBool(Key, false)) return;
            EditorApplication.playModeStateChanged -= OnMode;
            EditorApplication.playModeStateChanged += OnMode;
        }

        private static void OnMode(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                _passed = 0;
                var host = Object.FindAnyObjectByType<EnemyController>();
                if (host != null) host.StartCoroutine(RunChecks());
                else
                {
                    Debug.LogError("Missing Guard in the test scene.");
                    EditorApplication.ExitPlaymode();
                }
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.playModeStateChanged -= OnMode;
                int code = SessionState.GetInt(Key + ".Exit", 1);
                SessionState.EraseInt(Key + ".Exit");
                SessionState.EraseBool(Key);
                if (Application.isBatchMode) EditorApplication.Exit(code);
            }
        }

        private static void Check(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("[Enemy Visual] FAIL: " + name);
            _passed++;
            Debug.Log("[Enemy Visual] PASS: " + name);
        }

        private static IEnumerator RunChecks()
        {
            GameObject go = null;
            EnemyVisualProfile profile = null;
            Texture2D texture = null;
            Sprite sprite = null;
            Exception failure = null;
            EnemyController ai = null;
            EnemyCombatant enemy = null;
            float startX = 0f;
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                // Exercise the real profile before testing the missing-profile fallback.
                var guard = Object.FindAnyObjectByType<EnemyAppearance>();
                if (guard == null || !guard.IsBuilt || guard.Primary == null ||
                    guard.Rig.GetComponentsInChildren<SpriteRenderer>().Length != 7 ||
                    guard.transform.Find("Visual/Placeholder Body").GetComponent<SpriteRenderer>().enabled ||
                    guard.transform.Find("Visual/Placeholder Crest").GetComponent<SpriteRenderer>().enabled)
                    throw new InvalidOperationException("The scene Guard did not build its seven-part rig.");

                // Clear only the clone's profile before its first OnEnable.
                var staging = new GameObject("Inactive visual fixture");
                staging.SetActive(false);
                try
                {
                    go = Object.Instantiate(prefab, new Vector3(20f, 0f), Quaternion.identity, staging.transform);
                    go.GetComponent<EnemyAppearance>().SetProfile(null);
                    go.transform.SetParent(null, true);
                }
                finally { Object.Destroy(staging); }
                ai = go.GetComponent<EnemyController>();
                enemy = go.GetComponent<EnemyCombatant>();
                var motor = go.GetComponent<EnemyMotor2D>();
                var body = go.GetComponent<Rigidbody2D>();
                var collider = go.GetComponent<BoxCollider2D>();
                var position = go.transform.position;
                var rotation = go.transform.rotation;
                var scale = go.transform.localScale;
                var size = collider.size;
                var center = collider.offset;
                int health = enemy.CurrentHealth;
                var visual = go.transform.Find("Visual");
                var mirror = visual.localScale;
                var placeholder = visual.Find("Placeholder Body").GetComponent<SpriteRenderer>();
                var crest = visual.Find("Placeholder Crest").GetComponent<SpriteRenderer>();
                var view = go.GetComponent<EnemyAppearance>();
                var anim = go.GetComponent<EnemyAnimator>();
                var pose = new EnemyAnimator.Pose { RootOffset = Vector2.up, BodyAngle = 35f, ArmFront = 45f };
                anim.ApplyPose(pose);
                anim.ResetVisual();
                Check(view.Profile == null && !view.Build() && placeholder.enabled && crest.enabled &&
                      visual.Find("EnemyRig") == null, "Missing profile preserves both placeholders");

                texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                texture.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
                texture.Apply();
                sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one * 0.5f, 2f);
                profile = ScriptableObject.CreateInstance<EnemyVisualProfile>();
                profile.visualId = "temporary";
                profile.body.sprite = profile.head.sprite = profile.shinFront.sprite = profile.shinBack.sprite = sprite;
                profile.armFront.sprite = profile.armBack.sprite = sprite;
                profile.body.offset = new Vector2(0.01f, 0.87f);
                profile.head.offset = new Vector2(0.05f, 0.43f);
                profile.armFront.offset = new Vector2(0.18f, 0.35f);
                profile.armBack.offset = new Vector2(-0.21f, 0.37f);
                profile.shinFront.offset = new Vector2(0.23f, -0.42f);
                profile.shinBack.offset = new Vector2(-0.24f, -0.44f);
                profile.handFront = new Vector2(0.12f, -0.47f);
                profile.handBack = new Vector2(-0.08f, -0.39f);
                profile.primaryEquipment.offset = new Vector2(0.11f, 0.02f);
                profile.armFront.restAngle = 17f;
                profile.groupOrder = 4;
                profile.head.order = 12;
                Check(!view.SetProfile(profile) && placeholder.enabled && crest.enabled && !view.IsBuilt,
                    "Missing primary sprite preserves fallback");

                profile.primaryEquipment.sprite = sprite;
                bool minimal = view.Build() && view.Rig.GetComponentsInChildren<SpriteRenderer>().Length == 7;
                profile.secondaryEquipment.sprite = profile.crest.sprite = profile.cape.sprite = profile.eyeGlow.sprite = sprite;
                Check(minimal && view.Build() && view.IsBuilt && view.Rig.parent == visual &&
                      view.Rig.GetComponentsInChildren<SpriteRenderer>().Length == 11,
                    "Mandatory and optional parts build");
                var rig = view.Rig;
                int children = visual.childCount;
                Check(view.Build() && view.Rig == rig && children == visual.childCount &&
                      visual.GetComponentsInChildren<SortingGroup>(true).Length == 1 &&
                      rig.GetComponentsInChildren<SpriteRenderer>(true).Length == 11, "Build is idempotent");
                Check(view.Body.parent == rig && view.Head.parent == view.Body &&
                      view.ShinFront.parent == view.Body && view.ShinBack.parent == view.Body &&
                      view.HandFront.parent == view.ArmFront && view.HandBack.parent == view.ArmBack &&
                      view.Primary.parent == view.HandFront && view.Secondary.parent == view.HandBack &&
                      view.Cape.parent == view.Body && view.Crest.parent == view.Head && view.EyeGlow.parent == view.Head,
                    "Joint hierarchy");
                Check(view.Body.localPosition == (Vector3)profile.body.offset &&
                      view.Head.localPosition == (Vector3)profile.head.offset &&
                      view.ArmFront.localPosition == (Vector3)profile.armFront.offset &&
                      view.ArmBack.localPosition == (Vector3)profile.armBack.offset &&
                      view.ShinFront.localPosition == (Vector3)profile.shinFront.offset &&
                      view.ShinBack.localPosition == (Vector3)profile.shinBack.offset &&
                      view.HandFront.localPosition == (Vector3)profile.handFront &&
                      view.HandBack.localPosition == (Vector3)profile.handBack &&
                      view.Primary.localPosition == (Vector3)profile.primaryEquipment.offset, "Joint and hand offsets");
                var group = rig.GetComponent<SortingGroup>();
                Check(group.sortingLayerID == profile.sortingLayerId && group.sortingOrder == 4 &&
                      view.Head.GetComponent<SpriteRenderer>().sortingOrder == 12 &&
                      view.Body.GetComponent<SpriteRenderer>().sortingOrder == profile.body.order, "Sorting group and parts");
                bool hidden = !placeholder.enabled && !crest.enabled;
                profile.head.sprite = null;
                bool restored = !view.Build() && !rig.gameObject.activeSelf && placeholder.enabled && crest.enabled;
                profile.head.sprite = sprite;
                Check(hidden && restored && view.Build() && !placeholder.enabled && !crest.enabled && view.Rig == rig,
                    "Only a valid rig hides placeholders");
                anim.ApplyPose(pose);
                view.SetTint(Color.red);
                var head = view.Head.GetComponent<SpriteRenderer>();
                bool changed = rig.localPosition == Vector3.up && head.color == Color.red &&
                               Mathf.Abs(Mathf.DeltaAngle(view.ArmFront.localEulerAngles.z, 62f)) < 0.01f;
                anim.ResetVisual();
                Check(changed && rig.localPosition == Vector3.zero && view.Body.localRotation == Quaternion.identity &&
                      Mathf.Abs(Mathf.DeltaAngle(view.ArmFront.localEulerAngles.z, 17f)) < 0.01f &&
                      head.color == Color.white, "Rest angles, root and tint restored");
                Check(health > 0 && health == enemy.CurrentHealth && go.transform.position == position &&
                      go.transform.rotation == rotation && go.transform.localScale == scale && visual.localScale == mirror &&
                      body.position == (Vector2)position && collider.size == size && collider.offset == center &&
                      rig.GetComponentInChildren<Rigidbody2D>() == null && rig.GetComponentInChildren<Collider2D>() == null &&
                      anim.FacingDirection == motor.FacingDirection && anim.State == ai.State && anim.AttackStage == ai.AttackStage,
                    "Health, physics, facing and root unchanged");
                anim.enabled = false;
                view.enabled = false;
                startX = enemy.Position.x;
            }
            catch (Exception ex) { failure = ex; }

            if (failure == null)
            {
                for (int i = 0; i < 5; i++) yield return new WaitForFixedUpdate();
                try
                {
                    Check(ai.isActiveAndEnabled && ai.State == EnemyState.Patrol && enemy.IsAlive &&
                          enemy.Position.x > startX, "Guard patrols with both visuals disabled");
                }
                catch (Exception ex) { failure = ex; }
            }

            if (go != null) Object.Destroy(go);
            if (profile != null) Object.Destroy(profile);
            if (sprite != null) Object.Destroy(sprite);
            if (texture != null) Object.Destroy(texture);
            yield return null;
            try
            {
                Check(go == null && profile == null && sprite == null && texture == null, "Temporary objects released");
                if (failure == null)
                {
                    Debug.Log($"[Enemy Visual] {_passed}/12 checks passed.");
                    SessionState.SetInt(Key + ".Exit", 0);
                }
            }
            catch (Exception ex) { Debug.LogException(ex); }
            if (failure != null) Debug.LogException(failure);
            EditorApplication.ExitPlaymode();
        }
    }
}
