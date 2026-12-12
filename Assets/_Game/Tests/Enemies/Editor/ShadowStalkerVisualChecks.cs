using System;
using System.Collections;
using SilentBlade.Combat.Prototype;
using System.Linq;
using SilentBlade.Enemies;
using SilentBlade.Player;
using SilentBlade.Tests.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;


namespace SilentBlade.Tests.Enemies
{
    public static class ShadowStalkerVisualChecks
    {
        private const string Scene = "Assets/_Game/Tests/Enemies/Scenes/Scene_ShadowStalkerTest.unity";
        private const string Key = "SilentBlade.ShadowStalkerVisualChecks";
        private static int _passed;

        [MenuItem("Silent Blade/Tests/Run Shadow Stalker Visual Checks (Play Mode)")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before starting.");
            if (Application.isBatchMode) EditorSceneManager.OpenScene(Scene);
            else if (SceneManager.GetActiveScene().path != Scene || SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Open the saved Scene_ShadowStalkerTest first.");
            // Prefab links are available in Edit Mode before Unity starts the scene.
            var hero = Object.FindAnyObjectByType<PlayerController>();
            var stalker = Object.FindAnyObjectByType<EnemyController>();
            if (hero == null || stalker == null ||
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(hero) != "Assets/_Game/Prefabs/Player/Player.prefab" ||
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(stalker) != "Assets/_Game/Prefabs/Enemies/ShadowStalker.prefab")
                throw new InvalidOperationException("Expected the real Player and Shadow Stalker prefab instances.");
            SessionState.SetInt(Key, 1);
            Attach();
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Attach()
        {
            if (SessionState.GetInt(Key, -1) < 0) return;
            EditorApplication.playModeStateChanged -= OnMode;
            EditorApplication.playModeStateChanged += OnMode;
        }

        private static void OnMode(PlayModeStateChange mode)
        {
            if (mode == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.playModeStateChanged -= OnMode;
                int code = SessionState.GetInt(Key, 1);
                SessionState.EraseInt(Key);
                if (Application.isBatchMode) EditorApplication.Exit(code);
            }
            else if (mode == PlayModeStateChange.EnteredPlayMode)
            {
                var stalker = Object.FindAnyObjectByType<EnemyController>();
                if (stalker != null) stalker.StartCoroutine(Observe(Sequence()));
                else
                {
                    Debug.LogError("Missing scene Stalker.");
                    EditorApplication.ExitPlaymode();
                }
            }
        }

        private static IEnumerator Observe(IEnumerator sequence)
        {
            _passed = 0;
            while (true)
            {
                bool more;
                try { more = sequence.MoveNext(); }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    break;
                }
                if (!more)
                {
                    Debug.Log($"[Stalker Visual] {_passed}/{_passed} checks passed.");
                    SessionState.SetInt(Key, 0);
                    break;
                }
                yield return sequence.Current;
            }
            EditorApplication.ExitPlaymode();
        }

        private static void Check(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("[Stalker Visual] FAIL: " + name);
            _passed++;
            Debug.Log("[Stalker Visual] PASS: " + name);
        }

        private static bool Imported(Sprite sprite, string name)
        {
            string path = "Assets/_Game/Art/Characters/Enemies/ShadowStalker/" + name + ".png";
            if (sprite == null || AssetDatabase.GetAssetPath(sprite) != path) return false;
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return false;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            return importer.textureType == TextureImporterType.Sprite &&
                importer.spriteImportMode == SpriteImportMode.Single && !importer.mipmapEnabled &&
                importer.filterMode == FilterMode.Bilinear && importer.alphaIsTransparency &&
                importer.textureCompression == TextureImporterCompression.Uncompressed &&
                settings.spriteAlignment == (int)SpriteAlignment.Custom && !settings.spriteGenerateFallbackPhysicsShape &&
                sprite.GetPhysicsShapeCount() == 0 && Mathf.Approximately(sprite.pixelsPerUnit, 300f) &&
                Vector2.Distance(sprite.pivot, Vector2.Scale(settings.spritePivot, sprite.rect.size)) < 0.01f;
        }

        private static bool Attached(Transform item, Transform hand, EnemyVisualProfile.Part part, float scale) =>
            item != null && item.parent == hand && item.localPosition == (Vector3)part.offset &&
            item.localScale == Vector3.one * scale && item.GetComponent<SpriteRenderer>().sprite == part.sprite;

        private static float FloorY(Transform shin, Vector3 sole) =>
            Mathf.Min(shin.TransformPoint(sole.x, sole.z, 0).y, shin.TransformPoint(sole.y, sole.z, 0).y);

        private static IEnumerator Sequence()
        {
            yield return null;
            var ai = Object.FindAnyObjectByType<EnemyController>();
            var player = Object.FindAnyObjectByType<PlayerController>();
            var sandbox = Object.FindAnyObjectByType<PlayerSandbox>();
            var view = ai.GetComponent<EnemyAppearance>();
            var anim = ai.GetComponent<EnemyAnimator>();
            var motor = ai.GetComponent<EnemyMotor2D>();
            var hp = ai.GetComponent<EnemyCombatant>();
            var box = ai.GetComponent<BoxCollider2D>();
            var rb = ai.GetComponent<Rigidbody2D>();
            var runner = ai.GetComponent<EnemyAttackRunner>();
            var profile = view.Profile;
            var body = ai.transform.Find("Visual/Placeholder Body").GetComponent<SpriteRenderer>();
            var crest = ai.transform.Find("Visual/Placeholder Crest").GetComponent<SpriteRenderer>();
            var input = player.GetComponent<PlayerInputBridge>();
            var tick = new WaitForFixedUpdate();
            GameObject guard = null;
            EnemyVisualProfile temporary = null;
            bool Both() => Attached(view.Primary, view.HandFront, profile.primaryEquipment, profile.primaryScale)
                && Attached(view.Secondary, view.HandBack, profile.secondaryEquipment, profile.secondaryScale);
            input.enabled = false;
            try
            {
                sandbox.ResetScenario();
                Vector2 start = rb.position;
                var rootRotation = ai.transform.rotation;
                var rootScale = ai.transform.localScale;
                Check(profile != null && profile.IsValid() && profile == AssetDatabase.LoadAssetAtPath<EnemyVisualProfile>(
                    "Assets/_Game/Data/EnemyVisuals/ShadowStalkerVisual.asset"), "Stalker profile assigned");
                var sprites = new[] { profile.head.sprite, profile.body.sprite, profile.armFront.sprite,
                    profile.armBack.sprite, profile.shinFront.sprite, profile.shinBack.sprite,
                    profile.primaryEquipment.sprite, profile.secondaryEquipment.sprite };
                string[] names = { "Head", "Body", "ArmFront", "ArmBack", "ShinFront", "ShinBack", "DaggerFront", "DaggerBack" };
                Check(sprites.All(s => s != null) && sprites.Distinct().Count() == 8, "Eight distinct sprites");
                for (int i = 0; i < sprites.Length; i++)
                    Check(Imported(sprites[i], names[i]), "Importer and pivot " + names[i]);

                Check(view.IsBuilt && view.Rig.parent == ai.transform.Find("Visual") &&
                    view.Rig.GetComponentsInChildren<SpriteRenderer>().Length == 8, "Runtime rig and eight renderers");
                Check(!body.enabled && !crest.enabled, "Both placeholders hidden after successful build");
                Check(Attached(view.Primary, view.HandFront, profile.primaryEquipment, profile.primaryScale)
                    && view.HandFront.parent == view.ArmFront, "Front attachment");
                Check(Attached(view.Secondary, view.HandBack, profile.secondaryEquipment, profile.secondaryScale)
                    && view.HandBack.parent == view.ArmBack, "Back attachment");
                // Compare raw poses with the same root, without the scene floor offset from Present.
                anim.ApplyPose(default);
                var front = view.Primary.position;
                var back = view.Secondary.position;
                anim.ApplyPose(new EnemyAnimator.Pose { ArmFront = 25f });
                Check(Both() && view.Primary.position != front && view.Secondary.position == back, "Front motion independent");
                anim.ApplyPose(new EnemyAnimator.Pose { ArmBack = -23f });
                Check(Both() && view.Primary.position == front && view.Secondary.position != back, "Back motion independent");
                anim.ResetVisual();
                motor.Face(1);
                float mirrorOrigin = ai.transform.position.x; // Render transform can interpolate behind Rigidbody2D.
                float x = view.Primary.position.x - mirrorOrigin;
                float otherX = view.Secondary.position.x - mirrorOrigin;
                motor.Face(-1);
                Check(x > 0 && otherX > 0 && Both() && Mathf.Abs(view.Primary.position.x - mirrorOrigin + x) < 0.001f &&
                    Mathf.Abs(view.Secondary.position.x - mirrorOrigin + otherX) < 0.001f, "Both items mirrored by motor");
                motor.Face(1);
                Check(Both() && ai.transform.rotation == rootRotation && ai.transform.localScale == rootScale &&
                    Mathf.Abs(view.Primary.position.x - mirrorOrigin - x) < 0.001f, "Facing restored without flipping root");

                string[] layers = { "SecondaryEquipment", "ArmBack", "ShinBack", "ShinFront",
                    "Body", "Head", "PrimaryEquipment", "ArmFront" };
                var renderers = view.Rig.GetComponentsInChildren<SpriteRenderer>();
                Check(renderers.OrderBy(r => r.sortingOrder).Select(r => r.name).SequenceEqual(layers)
                    && renderers.Select(r => r.sortingOrder).Distinct().Count() == 8
                    && renderers.All(r => r.sortingLayerID == profile.sortingLayerId)
                    && view.Rig.GetComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder == profile.groupOrder,
                    "Sorting group, hands and equipment order");
                var rig = view.Rig;
                int nodes = rig.GetComponentsInChildren<Transform>(true).Length;
                for (int i = 0; i < 10; i++) view.Build();
                Check(view.Rig == rig && Both() && rig.GetComponentsInChildren<Transform>(true).Length == nodes &&
                    rig.parent.Cast<Transform>().Count(child => child.name == "EnemyRig") == 1, "Repeated builds reuse nodes");

                temporary = Object.Instantiate(profile);
                temporary.secondaryEquipment.sprite = null;
                Check(view.SetProfile(temporary) && view.Secondary == null && view.Primary != null &&
                    rig.GetComponentsInChildren<SpriteRenderer>().Length == 7, "Optional secondary removed cleanly");
                temporary.primaryEquipment.sprite = null;
                Check(!view.Build() && !view.IsBuilt && !rig.gameObject.activeSelf && body.enabled && crest.enabled,
                    "Invalid primary restores both placeholders");
                Check(view.SetProfile(profile) && Both() && !body.enabled && !crest.enabled, "Rebuild after invalid profile");
                anim.ResetVisual();
                anim.Step(0);
                Check(!profile.twoHanded && !profile.UsesSharedGrip && Mathf.Abs(anim.Current.ArmBack) < 0.001f,
                    "No shared grip constraint");
                float ground = GameObject.Find("Ground").GetComponent<SpriteRenderer>().bounds.max.y;
                float low = Mathf.Min(FloorY(view.ShinFront, profile.frontSole), FloorY(view.ShinBack, profile.backSole));
                Check(Mathf.Abs(ground - low) < 0.01f && Mathf.Abs(view.Rig.position.y - ground) < 0.001f &&
                    rb.position == start && motor.SpawnPosition == start, "Soles meet ground without moving physics root");
                anim.ApplyPose(new EnemyAnimator.Pose { Primary = 37f, Secondary = -30f, ArmFront = 22f });
                anim.ResetVisual();
                Check(Both() && Mathf.Abs(Mathf.DeltaAngle(view.Primary.localEulerAngles.z, profile.primaryEquipment.restAngle)) < 0.01f &&
                    Mathf.Abs(Mathf.DeltaAngle(view.Secondary.localEulerAngles.z, profile.secondaryEquipment.restAngle)) < 0.01f,
                    "Reset restores both independent local rotations");
                Check(hp.CurrentHealth == 115 && hp.MaxHealth == 115 && ai.State == EnemyState.Patrol &&
                    box.size == new Vector2(0.9f, 1.7f) && box.offset == new Vector2(0f, 0.85f) &&
                    rb.bodyType == RigidbodyType2D.Kinematic && rb.gravityScale == 0 && rb.position == start &&
                    rb.constraints == (RigidbodyConstraints2D.FreezePositionY | RigidbodyConstraints2D.FreezeRotation),
                    "HP, state, collider and physics preserved");

                hp.ReceiveHit(new HitInfo(115, player.Combatant));
                anim.Step(1f);
                Check(Both() && ai.State == EnemyState.Dead && Mathf.Abs(anim.Current.RootAngle + 90f) < 0.01f &&
                    view.Secondary.TransformPoint(Vector3.up * 0.42f).y >= ground - 0.01f &&
                    view.Primary.TransformPoint(Vector3.up * 0.42f).y >= ground - 0.01f, "Death keeps equipment above ground");
                anim.enabled = false;
                anim.enabled = true;
                Check(Both() && hp.CurrentHealth == 0 && ai.State == EnemyState.Dead &&
                    Mathf.Abs(anim.Current.RootAngle + 90f) < 0.01f && rb.position == start, "Dead pose survives animator re-enable");
                sandbox.ResetScenario();
                view.enabled = false;
                bool fallback = body.enabled && crest.enabled && !view.IsBuilt;
                view.enabled = true;
                anim.Step(0f);
                Check(fallback && Both() && view.IsBuilt && !body.enabled && !crest.enabled &&
                    hp.CurrentHealth == 115 && anim.Current.RootAngle == 0f, "Appearance lifecycle and living reset");

                player.SetHeldMove(1);
                for (int i = 0; i < 80 && ai.State == EnemyState.Patrol; i++) yield return tick;
                player.SetHeldMove(0);
                for (int i = 0; i < 50 && ai.State == EnemyState.Chase; i++) yield return tick;
                Check(ai.State == EnemyState.Attack && runner.AttackCount == 2 && Both(), "Real Player triggers two-element attack");
                bool second = false, attached = true;
                for (int i = 0; i < 60 && runner.CompletedSequenceCount == 0; i++)
                {
                    yield return tick;
                    second |= runner.CurrentAttackIndex == 1;
                    attached &= Both();
                }
                Check(second && attached && runner.CompletedSequenceCount == 1 && ai.RetreatCount == 1 &&
                    runner.SuccessfulHitCount == 2 && player.Combatant.CurrentHealth == 76, "Attachments survive hits and retreat");

                guard = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/_Game/Prefabs/Enemies/PossessedGuard.prefab"), Vector3.right * 20f, Quaternion.identity);
                var original = guard.GetComponent<EnemyAppearance>();
                var originalAnimator = guard.GetComponent<EnemyAnimator>();
                originalAnimator.Step(0f);
                Vector3 axis = original.Primary.TransformVector(Vector3.up).normalized;
                Check(original.IsBuilt && original.Profile.UsesSharedGrip && original.Secondary == null &&
                    original.Primary.localScale == Vector3.one &&
                    Vector3.Cross(axis, original.HandBack.position - original.Primary.position).magnitude < 0.001f,
                    "Guard retains shared grip and original scale");
                guard.GetComponent<EnemyCombatant>().ReceiveHit(new HitInfo(100, player.Combatant));
                originalAnimator.Step(1f);
                originalAnimator.enabled = false;
                originalAnimator.enabled = true;
                Check(Mathf.Abs(originalAnimator.Current.RootAngle + 90f) < 0.01f, "Guard death pose remains stable");
            }
            finally
            {
                if (guard != null) Object.Destroy(guard);
                if (temporary != null) Object.Destroy(temporary);
                view.enabled = true;
                view.SetProfile(profile);
                anim.enabled = true;
                input.enabled = true;
                sandbox.ResetScenario();
            }
            yield return null;
            Check(guard == null && temporary == null && input.enabled && view.Profile == profile &&
                Object.FindObjectsByType<EnemyAppearance>().Length == 1, "Temporary objects cleaned up");
        }
    }
}
