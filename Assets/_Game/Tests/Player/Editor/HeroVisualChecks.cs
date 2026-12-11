using System;
using SilentBlade.Player;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SilentBlade.Tests.Player
{
    /// <summary>
    /// Edit-mode checks for the hero's look. Menu: Silent Blade → Tests → Run Hero Visual Checks.
    /// Batch: -executeMethod SilentBlade.Tests.Player.HeroVisualChecks.RunBatch
    /// </summary>
    public static class HeroVisualChecks
    {
        private const string ConfigPath = "Assets/_Game/Data/Player/PlayerConfig.asset";
        private const string PrefabPath = "Assets/_Game/Prefabs/Player/Player.prefab";
        private const float Frame = 1f / 60f;

        [MenuItem("Silent Blade/Tests/Run Hero Visual Checks")]
        public static void Run()
        {
            int passed = 0;

            Check("Wardrobe has 4 armor and 4 weapon tiers with every sprite set", ref passed, () =>
            {
                HeroWardrobe w = Resources.Load<HeroWardrobe>(HeroWardrobe.ResourcesPath);
                Require(w != null, "Resources/" + HeroWardrobe.ResourcesPath + " missing.");
                Require(w.armorTiers.Length == 4 && w.weaponTiers.Length == 4, "Expected 4 + 4 tiers.");
                foreach (HeroWardrobe.ArmorTier a in w.armorTiers)
                {
                    Require(a.body != null && a.head != null && a.armFront != null && a.armBack != null, $"Armor '{a.id}' lacks a sprite.");
                    Require(a.shinFront != null && a.shinBack != null && a.shield != null, $"Armor '{a.id}' lacks shins or shield.");
                    Require(a.hip.y > 0.5f && a.hip.y < 1.2f, $"Armor '{a.id}' hip height looks wrong.");
                }
                foreach (HeroWardrobe.WeaponTier t in w.weaponTiers)
                    Require(t.sprite != null, $"Weapon '{t.id}' lacks a sprite.");
            });

            Check("Player prefab carries HeroAppearance and HeroAnimator", ref passed, () =>
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                Require(prefab != null, "Player prefab missing.");
                Require(prefab.GetComponent<HeroAppearance>() != null, "HeroAppearance missing on prefab.");
                Require(prefab.GetComponent<HeroAnimator>() != null, "HeroAnimator missing on prefab.");
            });

            WithHero("Forge levels pick armor, shield and sword, extra levels clamp", ref passed, (hero, _) =>
            {
                HeroWardrobe w = hero.Wardrobe;
                hero.Apply(2, 1, 0);
                Require(Sprite(hero.Body) == w.armorTiers[2].body && Sprite(hero.Head) == w.armorTiers[2].head, "Armor 2 not worn.");
                Require(Sprite(hero.Shield) == w.armorTiers[2].shield, "Armor 2 shield not held.");
                Require(Sprite(hero.Weapon) == w.weaponTiers[1].sprite, "Weapon 1 not held.");
                Require((Vector2)hero.ArmFront.localPosition == w.armorTiers[2].shoulderFront, "Joints must follow the armor layout.");
                hero.Apply(9, 9, 9);
                Require(Sprite(hero.Body) == w.armorTiers[3].body && Sprite(hero.Weapon) == w.weaponTiers[3].sprite, "Levels must clamp to the last tier.");
            });

            WithHero("Placeholder rectangles are hidden once the rig is built", ref passed, (hero, _) =>
            {
                foreach (SpriteRenderer r in hero.GetComponentsInChildren<SpriteRenderer>(true))
                    if (r.name.StartsWith("Placeholder", StringComparison.Ordinal)) Require(!r.enabled, r.name + " still visible.");
            });

            WithHero("Light attack windup raises the sword, swing brings it down", ref passed, (hero, player) =>
            {
                HeroAnimator anim = hero.GetComponent<HeroAnimator>();
                player.RequestLightAttack();
                player.Tick(1f / 50f);
                Require(player.AttackStage == PlayerAttackStage.Windup, "Attack should be winding up.");
                for (int i = 0; i < 20; i++) anim.Step(Frame);
                Require(anim.Current.ArmFront > 150f, $"Arm should be raised, got {anim.Current.ArmFront:0}.");
                for (int i = 0; i < 200 && player.AttackStage != PlayerAttackStage.Active; i++) player.Tick(1f / 50f);
                Require(player.AttackStage == PlayerAttackStage.Active, "Attack should reach the active stage.");
                for (int i = 0; i < 10; i++) anim.Step(Frame);
                Require(anim.Current.ArmFront < 90f, $"Swing should bring the arm down, got {anim.Current.ArmFront:0}.");
            });

            WithHero("Death tips the hero over", ref passed, (hero, player) =>
            {
                HeroAnimator anim = hero.GetComponent<HeroAnimator>();
                player.Combatant.ReceiveHit(new SilentBlade.Combat.Prototype.HitInfo(100000, null));
                Require(player.State == PlayerState.Dead, "Hero should be dead.");
                for (int i = 0; i < 120; i++) anim.Step(Frame);
                Require(anim.Current.RootAngle > 70f, "Dead hero should lie down.");
            });

            Debug.Log($"[Hero Visual Checks] {passed} checks passed.");
        }

        public static void RunBatch()
        {
            try
            {
                Run();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        private static void WithHero(string name, ref int passed, Action<HeroAppearance, PlayerController> verify)
        {
            Check(name, ref passed, () =>
            {
                var go = new GameObject("Hero Check");
                try
                {
                    var body = go.AddComponent<Rigidbody2D>();
                    body.bodyType = RigidbodyType2D.Kinematic;
                    var visual = new GameObject("Visual").transform;
                    visual.SetParent(go.transform, false);
                    var placeholder = new GameObject("Placeholder Body").AddComponent<SpriteRenderer>();
                    placeholder.transform.SetParent(visual, false);
                    go.AddComponent<PlayerMotor2D>();
                    var combatant = go.AddComponent<PlayerCombatant>();
                    combatant.SetConfig(AssetDatabase.LoadAssetAtPath<PlayerConfig>(ConfigPath));
                    var player = go.AddComponent<PlayerController>();
                    player.SetBroadcastEvents(false);
                    player.ResetPlayer();
                    var hero = go.AddComponent<HeroAppearance>();
                    hero.SetFollowSaveData(false);
                    hero.Build();
                    hero.Apply(0, 0, 0);
                    go.AddComponent<HeroAnimator>().Initialize();
                    verify(hero, player);
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            });
        }

        private static void Check(string name, ref int passed, Action verify)
        {
            try
            {
                verify();
                passed++;
                Debug.Log($"[Hero Visual Checks] PASS: {name}");
            }
            catch (Exception e)
            {
                throw new InvalidOperationException($"[Hero Visual Checks] FAIL: {name}", e);
            }
        }

        private static Sprite Sprite(Transform part) => part.GetComponent<SpriteRenderer>().sprite;

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
