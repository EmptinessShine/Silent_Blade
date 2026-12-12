using System;
using System.Collections;
using System.Reflection;
using SilentBlade.Combat.Prototype;
using SilentBlade.Core;
using SilentBlade.Data;
using SilentBlade.Enemies;
using SilentBlade.Localization;
using SilentBlade.Player;
using SilentBlade.Save;
using SilentBlade.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Stage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;

namespace SilentBlade.Tests.Enemies
{
    public static class EnemyProductionChecks
    {
        private const string Key = "SilentBlade.EnemyProductionChecks";
        private const string Menu = "Assets/_Game/Scenes/Scene_MainMenu.unity";
        private const string AuditProduct = "SilentBladeStage727Audit";
        private static readonly string[] Names = { "PossessedGuard", "ShadowStalker", "PlagueExecutioner",
            "LordMalkar", "BoneShieldbearer", "AshWitch", "FallenRoyalGuard", "Valdrin" };

        private static int _selection, _movement, _lifecycle, _balance, _failures;

        [MenuItem("Silent Blade/Tests/Run Enemy Production Checks (Isolated Copy)")]
        public static void Run()
        {
            if (PlayerSettings.productName != AuditProduct)
                throw new InvalidOperationException("Run in a separate project copy with product name " + AuditProduct);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode first.");
            EditorSceneManager.OpenScene(Menu);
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
                if (Application.productName != AuditProduct || !GameSessionState.Instance)
                {
                    Debug.LogError("[Enemy Production] Missing isolated menu session.");
                    EditorApplication.ExitPlaymode();
                    return;
                }
                GameSessionState.Instance.StartCoroutine(Observe(Sequence()));
            }
        }

        private static IEnumerator Observe(IEnumerator checks)
        {
            _selection = _movement = _lifecycle = _balance = _failures = 0;
            while (true)
            {
                bool next;
                try { next = checks.MoveNext(); }
                catch (Exception e)
                {
                    _failures++;
                    Debug.LogException(e);
                    break;
                }
                if (!next) break;
                yield return checks.Current;
            }
            Debug.Log($"[Enemy Production] selection={_selection} movement={_movement} lifecycle={_lifecycle} balance={_balance} failed={_failures}");
            SessionState.SetInt(Key, _failures == 0 ? 0 : 1);
            EditorApplication.ExitPlaymode();
        }

        private static void Check(ref int passed, bool condition, string description)
        {
            if (condition)
            {
                passed++;
                Debug.Log("[Enemy Production] PASS " + description);
            }
            else
            {
                _failures++;
                Debug.LogError("[Enemy Production] FAIL " + description);
            }
        }

        private static IEnumerator Sequence()
        {
            Debug.Log("[Enemy Production] isolated save " + Application.persistentDataPath);
            yield return null;
            var session = GameSessionState.Instance;
            var tick = new WaitForFixedUpdate();
            SaveManager.Instance.Data.unlockedOpponentIndex = 0;
            ButtonOf(Object.FindAnyObjectByType<MainMenuView>(), "btnPlay").onClick.Invoke();
            yield return null;
            yield return null;
            Check(ref _selection, Object.FindAnyObjectByType<DuelBootstrap>() is { Enemy: not null }, "Main menu Play starts a production duel");

            yield return SceneManager.LoadSceneAsync("Scene_MainMenu");
            yield return null;
            SaveManager.Instance.Data.unlockedOpponentIndex = 7;
            ButtonOf(Object.FindAnyObjectByType<MainMenuView>(), "btnArenas").onClick.Invoke();
            var arena = Object.FindAnyObjectByType<ArenaSelectView>();
            ButtonOf(arena, "btnTabAct1").onClick.Invoke();
            var slots = (ArenaSelectView.OpponentCardSlot[])Field(arena, "cardSlots");
            slots[1].button.onClick.Invoke();
            ButtonOf(arena, "btnStartDuel").onClick.Invoke();
            yield return null;
            yield return null;
            var route = Object.FindAnyObjectByType<DuelBootstrap>();
            Check(ref _selection, route && route.Enemy.OpponentData.id == 1, "arena card starts Shadow Stalker");

            ConfigureFastFeel(route.Feel);
            Time.timeScale = 10f;
            route.Player.Combatant.ReceiveHit(new HitInfo(int.MaxValue));
            route.Rounds.StartNextRound();
            route.Player.Combatant.ReceiveHit(new HitInfo(int.MaxValue));
            yield return new WaitForSeconds(1.1f);
            ButtonOf(Object.FindAnyObjectByType<ResultModalView>(), "btnPrimary").onClick.Invoke();
            yield return null;
            yield return null;
            route = Object.FindAnyObjectByType<DuelBootstrap>();
            Check(ref _selection, route && route.Enemy.OpponentData.id == 1 && route.Enemy.CurrentHealth == route.Enemy.MaxHealth,
                "Retry reloads the same selected opponent");

            ConfigureFastFeel(route.Feel);
            int gold = SaveManager.Instance.Data.gold;
            int reward = route.Enemy.OpponentData.goldReward;
            Time.timeScale = 10f;
            route.Enemy.ReceiveHit(new HitInfo(int.MaxValue));
            route.Rounds.StartNextRound();
            route.Enemy.ReceiveHit(new HitInfo(int.MaxValue));
            yield return new WaitForSeconds(1.1f);
            Check(ref _selection, SaveManager.Instance.Data.gold == gold + reward, "one confirmed victory grants the selected reward once");
            ButtonOf(Object.FindAnyObjectByType<ResultModalView>(), "btnPrimary").onClick.Invoke();
            yield return null;
            yield return null;
            route = Object.FindAnyObjectByType<DuelBootstrap>();
            Check(ref _selection, route && route.Enemy.OpponentData.id == 2, "Next selects the next opponent");

            for (int id = 0; id < Names.Length; id++)
            {
                session.SelectOpponent(id);
                yield return SceneManager.LoadSceneAsync("Scene_Duel");
                yield return null;
                var duel = Object.FindAnyObjectByType<DuelBootstrap>();
                var hero = duel.Player;
                var enemy = duel.Enemy;
                var ai = enemy.GetComponent<EnemyController>();
                var motor = enemy.GetComponent<EnemyMotor2D>();
                var runner = enemy.GetComponent<EnemyAttackRunner>();
                var appearance = enemy.GetComponent<EnemyAppearance>();
                var animator = enemy.GetComponent<EnemyAnimator>();
                var hud = Object.FindAnyObjectByType<CombatHUDController>();
                var boss = enemy.GetComponent<BossPhaseController>();
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Enemies/{Names[id]}.prefab");
                var selected = session.SelectedOpponent;
                Check(ref _selection, enemy.OpponentData == selected && selected.id == id &&
                    enemy.CurrentHealth == selected.maxHp && enemy.MaxHealth == selected.maxHp &&
                    ai.Behavior == prefab.GetComponent<EnemyController>().Behavior,
                    $"{Names[id]} correct identity, health and behavior");
                bool placeholder = false;
                foreach (var renderer in enemy.GetComponentsInChildren<SpriteRenderer>(true))
                    if (renderer.name.StartsWith("Placeholder", StringComparison.Ordinal) && renderer.enabled) placeholder = true;
                Check(ref _selection, appearance.IsBuilt && !placeholder && animator && enemy.GetComponent<EnemyVfxController>() &&
                    appearance.Profile == prefab.GetComponent<EnemyAppearance>().Profile && appearance.Primary &&
                    appearance.Primary.GetComponent<SpriteRenderer>().sprite && (bool)boss == selected.isBoss,
                    $"{Names[id]} matching appearance, weapon, VFX, rig and boss");
                var hpLabel = (TMP_Text)Field(hud, "enemyHpLabel");
                var nameLabel = (TMP_Text)Field(hud, "enemyNameLabel");
                Check(ref _selection, Object.FindObjectsByType<PlayerController>().Length == 1 &&
                    Object.FindObjectsByType<EnemyCombatant>().Length == 1 &&
                    ReferenceEquals(hero.Target, enemy) && ReferenceEquals(Field(ai, "_target"), hero.Combatant) &&
                    hpLabel.text == $"{selected.maxHp} / {selected.maxHp}" &&
                    nameLabel.text == LocalizationManager.Instance.Get(selected.nameKey),
                    $"{Names[id]} exactly one duel pair, both targets and initialized HUD");

                MeasureWarmVisuals(Names[id], animator, enemy.GetComponent<EnemyVfxController>());
                hero.GetComponent<PlayerInputBridge>().enabled = false;
                hero.SetUpgradeLevels(0, 0, 0);
                ConfigureFastFeel(duel.Feel);
                ai.SetTacticalRandomSource(() => 0.99f);
                float stepSpeed = 12f;
                Time.timeScale = stepSpeed;
                Place(hero, -5.2f);
                Place(enemy, 4f);
                yield return tick;
                Check(ref _movement, ai.State == EnemyState.Patrol, $"{Names[id]} patrol at distance");
                ai.enabled = false;
                Place(hero, -1.1f);
                Place(enemy, 0f);
                hero.SetHeldMove(1);
                for (int i = 0; i < 30; i++) yield return tick;
                hero.SetHeldMove(0);
                Check(ref _movement, hero.Combatant.Position.x < enemy.Position.x &&
                    hero.GetComponent<BoxCollider2D>().bounds.max.x <= enemy.GetComponent<BoxCollider2D>().bounds.min.x + .005f,
                    $"{Names[id]} hero cannot pass or overlap while holding forward");

                Place(hero, -1f);
                Place(enemy, 0f);
                var heroMotor = hero.GetComponent<PlayerMotor2D>();
                heroMotor.Move(1, 100f, Time.fixedDeltaTime);
                motor.StepTowards(-4f, 100f, Time.fixedDeltaTime);
                yield return tick;
                Check(ref _movement, hero.GetComponent<BoxCollider2D>().bounds.max.x <= enemy.GetComponent<BoxCollider2D>().bounds.min.x + .005f,
                    $"{Names[id]} simultaneous high-speed inward movement stays separated");
                Place(hero, 1.1f);
                Place(enemy, 0f);
                motor.StepTowards(4f, 150f, Time.fixedDeltaTime);
                yield return tick;
                Check(ref _movement, enemy.GetComponent<BoxCollider2D>().bounds.max.x <= hero.GetComponent<BoxCollider2D>().bounds.min.x + .005f,
                    $"{Names[id]} enemy cannot move through a stationary hero after sides swap");
                Place(hero, -5.2f);
                Place(enemy, 5.2f);
                bool queued = motor.RequestKnockback(1, 4f, .04f);
                for (int i = 0; i < 4; i++) yield return tick;
                Check(ref _movement, queued && enemy.GetComponent<BoxCollider2D>().bounds.max.x <= 5.805f,
                    $"{Names[id]} knockback remains inside wall");
                motor.RequestKnockback(-1, 4f, .12f);
                duel.Rounds.AdvanceTimer(1000f);
                duel.Rounds.StartNextRound();
                float resetX = enemy.Position.x;
                yield return tick;
                Check(ref _movement, Mathf.Abs(resetX - enemy.Position.x) < .005f && Mathf.Abs(resetX - motor.SpawnPosition.x) < .005f,
                    $"{Names[id]} reset discards pending motion");

                if (id == 0)
                {
                    Place(enemy, 0f);
                    float contact = hero.GetComponent<BoxCollider2D>().bounds.extents.x +
                        enemy.GetComponent<BoxCollider2D>().bounds.extents.x;
                    Place(hero, -contact);
                    ai.enabled = true;
                    for (int i = 0; i < 3; i++) yield return tick;
                    Check(ref _movement, ai.State == EnemyState.Retreat && enemy.Position.x > .01f,
                        "Guard retreats at real collider contact with production spacing");
                    ai.enabled = false;
                    ai.ResetEnemy();
                }

                if (boss)
                {
                    int transitions = 0;
                    Action<int> count = phase => { if (phase == 2) transitions++; };
                    CombatEvents.OnBossPhaseChanged += count;
                    enemy.ReceiveHit(new HitInfo(enemy.MaxHealth / 2));
                    Check(ref _lifecycle, boss.Phase == BossPhase.One && transitions == 0, $"{Names[id]} exact half HP remains phase one");
                    enemy.ReceiveHit(new HitInfo(1));
                    enemy.ReceiveHit(new HitInfo(1));
                    Check(ref _lifecycle, boss.Phase == BossPhase.Two && transitions == 1, $"{Names[id]} below half emits phase two once");
                    CombatEvents.OnBossPhaseChanged -= count;
                }

                Place(hero, id is 3 or 5 or 7 ? -2.2f : -1.1f);
                Place(enemy, 0f);
                motor.Face(-1);
                bool started = id is 3 or 7
                    ? (bool)typeof(EnemyAttackRunner).GetMethod("TryStartSpecial", BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(runner, new object[] { boss.Profile.SpecialAttack, boss.Profile.SpecialCooldown })
                    : runner.TryStart(ai.Behavior.BasicAttack, ai.Behavior.FollowUpAttacks);
                if (id == 3 || id == 5)
                    runner.Advance(runner.CurrentAttackDefinition.WindupSeconds + .001f, hero.Combatant);
                if (id == 7)
                    runner.Advance(boss.Profile.SpecialAttack.Reposition.preparationSeconds + .001f, hero.Combatant);
                EnemyProjectile previous = runner.LatestProjectile;
                Check(ref _lifecycle, started && (id is 3 or 5 ? previous && previous.IsAlive :
                    id == 7 ? runner.Stage == Stage.Reposition : runner.Stage == Stage.Windup),
                    $"{Names[id]} pending action prepared for timeout");
                int heroHP = hero.Combatant.CurrentHealth;
                duel.Rounds.AdvanceTimer(1000f);
                runner.Advance(2f, hero.Combatant);
                if (previous) previous.Step(2f);
                bool directHitBlocked = !hero.Combatant.ReceiveHit(new HitInfo(1, enemy)).WasApplied &&
                    !enemy.ReceiveHit(new HitInfo(1, hero.Combatant)).WasApplied;
                Check(ref _lifecycle, duel.Rounds.State == DuelRoundManager.Phase.RoundOver && directHitBlocked &&
                    runner.Stage == Stage.None && runner.ActiveProjectileCount == 0 && hero.Combatant.CurrentHealth == heroHP &&
                    (!previous || !previous.IsAlive), $"{Names[id]} timeout cancels pending action and both sides reject damage");
                duel.Rounds.StartNextRound();
                var closedPhase = !boss || boss.Phase == BossPhase.One;
                Check(ref _lifecycle, ai.CombatActive && ai.State == EnemyState.Patrol && enemy.CurrentHealth == enemy.MaxHealth &&
                    runner.Stage == Stage.None && runner.ActiveProjectileCount == 0 && runner.CooldownRemaining == 0f &&
                    runner.SpecialCooldownRemaining == 0f && closedPhase && ai.BlockCooldownRemaining == 0f && ai.RetreatCooldownRemaining == 0f,
                    $"{Names[id]} next round restarts complete enemy state");

                if (id == 0)
                {
                    ai.enabled = true;
                    ai.SetTacticalRandomSource(() => 0f);
                    Place(hero, -1.1f);
                    Place(enemy, 0f);
                    motor.Face(-1);
                    bool readWindup = ai.NotifyIncomingAttack(hero.Combatant, 1);
                    var block = enemy.ReceiveHit(new HitInfo(10, hero.Combatant));
                    for (int i = 0; i < 40 && ai.CounterattackCount == 0; i++) yield return tick;
                    Check(ref _lifecycle, readWindup && block.WasBlocked && ai.CounterattackCount == 1 && runner.Stage == Stage.Windup,
                        "Guard prepares a real counterattack after a block");
                    heroHP = hero.Combatant.CurrentHealth;
                    duel.Rounds.AdvanceTimer(1000f);
                    runner.Advance(2f, hero.Combatant);
                    Check(ref _lifecycle, runner.Stage == Stage.None && hero.Combatant.CurrentHealth == heroHP,
                        "timeout interrupts a pending counterattack");
                }

                // Reload once before lethal contact to keep score independent from the timeout above.
                session.SelectOpponent(id);
                yield return SceneManager.LoadSceneAsync("Scene_Duel");
                yield return null;
                duel = Object.FindAnyObjectByType<DuelBootstrap>();
                enemy = duel.Enemy;
                motor = enemy.GetComponent<EnemyMotor2D>();
                Time.timeScale = stepSpeed;
                motor.RequestKnockback(-1, 2f, .1f);
                enemy.ReceiveHit(new HitInfo(enemy.MaxHealth));
                float deadX = enemy.Position.x;
                for (int i = 0; i < 4; i++) yield return tick;
                Check(ref _movement, !enemy.IsAlive && Mathf.Abs(enemy.Position.x - deadX) < .005f &&
                    !motor.RequestKnockback(-1, 2f, .1f), $"{Names[id]} death discards and rejects knockback");

                for (int policy = 0; policy < 5; policy++)
                {
                    session.SelectOpponent(id);
                    yield return SceneManager.LoadSceneAsync("Scene_Duel");
                    yield return null;
                    duel = Object.FindAnyObjectByType<DuelBootstrap>();
                    hero = duel.Player;
                    enemy = duel.Enemy;
                    ai = enemy.GetComponent<EnemyController>();
                    runner = enemy.GetComponent<EnemyAttackRunner>();
                    var deterministic = new System.Random(72700 + id * 10 + policy);
                    ai.SetTacticalRandomSource(() => (float)deterministic.NextDouble());
                    hero.GetComponent<PlayerInputBridge>().enabled = false;
                    int upgrade = policy == 4 ? 2 : 0;
                    hero.SetUpgradeLevels(upgrade, upgrade, upgrade);
                    ConfigureFastFeel(duel.Feel);
                    Time.timeScale = stepSpeed;
                    int hpHero = hero.Combatant.CurrentHealth, hpEnemy = enemy.CurrentHealth;
                    int ticks = 0;
                    for (; ticks < 1200 && duel.Rounds.State == DuelRoundManager.Phase.Fighting; ticks++)
                    {
                        float dx = enemy.Position.x - hero.Combatant.Position.x;
                        float reach = policy == 0 ? hero.Combatant.Config.lightAttack.range : hero.Combatant.Config.heavyAttack.range;
                        bool danger = runner.Stage is Stage.Windup or Stage.Active or Stage.Prepare or Stage.Reposition;
                        bool block = policy == 2 && danger || policy >= 3 && danger && ticks % 150 < 100;
                        hero.SetHeldBlock(block);
                        hero.SetHeldMove(Mathf.Abs(dx) > reach * .93f && !block ? Math.Sign(dx) : 0);
                        if (!block && Mathf.Abs(dx) <= reach && ticks % 6 == 0)
                        {
                            if (policy >= 3 && hero.DarkStrikeReady) hero.RequestDarkStrike();
                            else if (policy == 0 || policy >= 2 && ticks % 12 == 0) hero.RequestLightAttack();
                            else hero.RequestHeavyAttack();
                        }
                        yield return tick;
                    }
                    string outcome = !hero.Combatant.IsAlive ? "loss" : !enemy.IsAlive ? "win" : "capped";
                    Debug.Log($"[Enemy Balance] {Names[id]} policy={policy} seed={72700 + id * 10 + policy} " +
                        $"outcome={outcome} seconds={ticks * Time.fixedDeltaTime:F2} hero={hero.Combatant.CurrentHealth}/{hpHero} " +
                        $"enemy={enemy.CurrentHealth}/{hpEnemy} heroBlocks={hero.SuccessfulBlocks} enemyBlocks={ai.SuccessfulBlocks} " +
                        $"counters={ai.CounterattackCount} retreats={ai.RetreatCount} hits={runner.SuccessfulHitCount} " +
                        $"sequences={runner.CompletedSequenceCount} projectiles={runner.ReleasedProjectileCount} dash={runner.LandingCount}");
                    Check(ref _balance, ticks > 0 && hpEnemy == enemy.MaxHealth && hero.Combatant.CurrentHealth >= 0 &&
                        enemy.CurrentHealth >= 0, $"{Names[id]} scripted balance policy {policy} completed");
                }
            }
            yield return SceneManager.LoadSceneAsync("Scene_MainMenu");
            Check(ref _selection, !Object.FindAnyObjectByType<DuelBootstrap>() && !Object.FindAnyObjectByType<EnemyCombatant>(),
                "return to menu unloads runtime fighters and arena");
        }

        private static void MeasureWarmVisuals(string name, EnemyAnimator animator, EnemyVfxController vfx)
        {
            for (int i = 0; i < 32; i++) { animator.Step(0f); vfx.Step(0f); }
            long start = GC.GetAllocatedBytesForCurrentThread();
            long time = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = 0; i < 1000; i++) { animator.Step(0f); vfx.Step(0f); }
            double milliseconds = (System.Diagnostics.Stopwatch.GetTimestamp() - time) * 1000d /
                System.Diagnostics.Stopwatch.Frequency;
            long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
            Debug.Log($"[Enemy Warm Visual] {name} 1000 updates ms={milliseconds:F3} bytes={bytes}");
        }

        private static void ConfigureFastFeel(CombatFeel feel)
        {
            feel.light.hitStopSeconds = feel.heavy.hitStopSeconds = feel.darkStrike.hitStopSeconds = 0f;
            feel.blockedByEnemy.hitStopSeconds = feel.heroHurt.hitStopSeconds = feel.heroBlocked.hitStopSeconds = 0f;
        }

        private static object Field(object instance, string name) => instance.GetType().GetField(name,
            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(instance);

        private static Button ButtonOf(Component view, string name) => (Button)Field(view, name);

        private static void Place(Component actor, float x)
        {
            var body = actor.GetComponent<Rigidbody2D>();
            body.position = new Vector2(x, body.position.y);
            actor.transform.position = body.position;
            Physics2D.SyncTransforms();
        }
    }
}
