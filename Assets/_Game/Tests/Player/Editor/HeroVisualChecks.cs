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

            Check("Wardrobe has 4 armors with shields, 4 swords, and drawn frames for every animation", ref passed, () =>
            {
                HeroWardrobe w = Resources.Load<HeroWardrobe>(HeroWardrobe.ResourcesPath);
                Require(w != null, "Resources/" + HeroWardrobe.ResourcesPath + " missing.");
                Require(w.armorTiers.Length == 4 && w.weaponTiers.Length == 4, "Expected 4 + 4 tiers.");
                foreach (HeroWardrobe.ArmorTier a in w.armorTiers)
                    Require(a.shield != null, $"Armor '{a.id}' lacks its shield.");
                foreach (HeroWardrobe.WeaponTier t in w.weaponTiers)
                    Require(t.sprite != null, $"Weapon '{t.id}' lacks a sprite.");
                for (int level = 0; level < 4; level++)
                {
                    HeroWardrobe.FrameSet set = w.GetFrames(level);
                    Require(set != null && set.HasFrames, $"Armor level {level} has no frames to borrow.");
                    foreach (HeroAnimator.Anim anim in Enum.GetValues(typeof(HeroAnimator.Anim)))
                    {
                        HeroWardrobe.Clip clip = HeroAnimator.ClipOf(set, anim);
                        Require(clip.Length > 0, $"{anim} has no frames.");
                        foreach (Sprite f in clip.frames) Require(f != null, $"{anim} has an empty frame.");
                        Require(clip.fists.Length == clip.Length, $"{anim} needs a fists overlay per frame so the hands grip the sword and shield.");
                    }
                }
            });

            Check("Player prefab carries HeroAppearance and HeroAnimator", ref passed, () =>
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                Require(prefab != null, "Player prefab missing.");
                Require(prefab.GetComponent<HeroAppearance>() != null, "HeroAppearance missing on prefab.");
                Require(prefab.GetComponent<HeroAnimator>() != null, "HeroAnimator missing on prefab.");
            });

            WithHero("Forge levels pick shield and sword, extra levels clamp", ref passed, (hero, _) =>
            {
                HeroWardrobe w = hero.Wardrobe;
                hero.Apply(2, 1, 0);
                Require(hero.ShieldRenderer.sprite == w.armorTiers[2].shield, "Armor 2 shield not held.");
                Require(hero.WeaponRenderer.sprite == w.weaponTiers[1].sprite, "Weapon 1 not held.");
                Require(hero.Frames == w.GetFrames(2), "Armor 2 frames not worn.");
                hero.Apply(9, 9, 9);
                Require(hero.ShieldRenderer.sprite == w.armorTiers[3].shield && hero.WeaponRenderer.sprite == w.weaponTiers[3].sprite,
                    "Levels must clamp to the last tier.");
            });

            WithHero("Placeholder rectangles are hidden and the idle frame shows", ref passed, (hero, _) =>
            {
                foreach (SpriteRenderer r in hero.GetComponentsInChildren<SpriteRenderer>(true))
                    if (r.name.StartsWith("Placeholder", StringComparison.Ordinal)) Require(!r.enabled, r.name + " still visible.");
                Require(hero.BodyRenderer.sprite == hero.Frames.idle.frames[0], "Idle frame 0 should show after dressing.");
            });

            WithHero("Light attack plays the raise during windup and the slash when active", ref passed, (hero, player) =>
            {
                HeroAnimator anim = hero.GetComponent<HeroAnimator>();
                int count = hero.Frames.light.Length;
                player.RequestLightAttack();
                player.Tick(1f / 50f);
                Require(player.AttackStage == PlayerAttackStage.Windup, "Attack should be winding up.");
                for (int i = 0; i < 10; i++) anim.Step(Frame);
                Require(anim.Current == HeroAnimator.Anim.Light, "Light strike animation should play.");
                Require(anim.CurrentFrame < count / 2, $"Windup should show a raise frame, got {anim.CurrentFrame}.");
                for (int i = 0; i < 200 && player.AttackStage != PlayerAttackStage.Active; i++) player.Tick(1f / 50f);
                Require(player.AttackStage == PlayerAttackStage.Active, "Attack should reach the active stage.");
                anim.Step(Frame);
                Require(anim.CurrentFrame >= count / 2 && anim.CurrentFrame < count - 1, $"Active should show a slash frame, got {anim.CurrentFrame}.");
            });

            WithHero("Death plays through and holds the last frame", ref passed, (hero, player) =>
            {
                HeroAnimator anim = hero.GetComponent<HeroAnimator>();
                player.Combatant.ReceiveHit(new SilentBlade.Combat.Prototype.HitInfo(100000, null));
                Require(player.State == PlayerState.Dead, "Hero should be dead.");
                for (int i = 0; i < 300; i++) anim.Step(Frame);
                Require(anim.Current == HeroAnimator.Anim.Death, "Death animation should play.");
                Require(hero.BodyRenderer.sprite == hero.Frames.death.frames[hero.Frames.death.Length - 1], "Dead hero should hold the last frame.");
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


        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
