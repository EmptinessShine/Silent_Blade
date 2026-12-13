using System;
using System.IO;
using System.Collections;
using SilentBlade.Core;
using SilentBlade.Save;
using SilentBlade.UI;
using SilentBlade.Localization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using Object = UnityEngine.Object;

namespace SilentBlade.Tests.UI
{
    // Run in an isolated project copy named SilentBladeLayoutAudit. Save tests write only to that profile.
    public static class MobileMenuChecks
    {
        const string Product = "SilentBladeLayoutAudit";
        const string Key = "SilentBlade.MenuAudit";
        static int checks;
        static Transform safe;
        static Camera camera;
        static Canvas canvas;
        static RenderTexture target;

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run this check in batch mode.");
            if (PlayerSettings.productName != Product) throw new InvalidOperationException("Use the isolated layout audit project.");
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Scene_MainMenu.unity");
            SessionState.SetBool(Key, true);
            Attach();
            EditorApplication.delayCall += EditorApplication.EnterPlaymode;
        }

        [InitializeOnLoadMethod]
        static void Attach()
        {
            if (!SessionState.GetBool(Key, false)) return;
            EditorApplication.playModeStateChanged -= Start;
            EditorApplication.playModeStateChanged += Start;
        }

        static void Start(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            SessionState.EraseBool(Key);
            if (Application.productName != Product || !Application.persistentDataPath.EndsWith(Product) || !SaveManager.Instance)
            {
                Debug.LogError("UI QA isolation failed " + Application.persistentDataPath);
                EditorApplication.Exit(1);
                return;
            }
            SaveManager.Instance.StartCoroutine(Test());
        }

        static IEnumerator Test()
        {
            yield return null;
            yield return null;
            var sequence = Steps();
            while (true)
            {
                try
                {
                    if (!sequence.MoveNext()) break;
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    EditorApplication.Exit(1);
                    yield break;
                }
                yield return sequence.Current;
            }
            Debug.Log($"UI QA PASS {checks} assertions");
            EditorApplication.Exit(0);
        }

        static IEnumerator Steps()
        {
            var save = SaveManager.Instance;
            var nav = Object.FindAnyObjectByType<UINavigationController>();
            safe = nav.transform.Find("SafeAreaPanel");
            canvas = nav.GetComponent<Canvas>();
            nav.GetComponent<CanvasScaler>().enabled = false;
            safe.GetComponent<SafeAreaFitter>().enabled = false;
            camera = Camera.main;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 5;
            save.ResetToDefaults();
            save.SetShowFpsCounter(true);
            save.SetAudioSettings(.43f, .61f, false, false);
            save.SetLanguage(LanguageCode.En);
            save.AddGold(3000);
            for (int id = 0; id < 7; id++)
            {
                Check(!GameSessionState.Instance.SelectOpponent(id + 1), "skip blocked");
                save.MarkOpponentDefeated(id + 1, 8);
                Check(save.Data.unlockedOpponentIndex == id, "out of order");
                save.MarkOpponentDefeated(id, 8);
                Check(GameSessionState.Instance.SelectOpponent(id + 1), "next unlocked");
            }
            Click("Btn_Forge");
            for (int tier = 1; tier <= 3; tier++)
            {
                foreach (string track in new[] {"blade", "armor", "blight"})
                {
                    var button = Find("ForgeCard_" + track).Find("Btn_Upgrade").GetComponent<Button>();
                    Check(button.interactable, "buy " + track);
                    button.onClick.Invoke();
                    Check(save.GetUpgradeLevel(track) == tier, "upgrade " + track);
                }
            }
            yield return new WaitForSecondsRealtime(1f);
            Click("Btn_ForgeBack");
            Click("Btn_Options");
            Click("Btn_QuickMute");
            Check(save.Data.sfxMuted && save.Data.musicMuted, "mute");
            Click("Btn_QuickMute");
            Check(!save.Data.sfxMuted && !save.Data.musicMuted, "unmute");
            Click("Btn_Reset");
            Click("Btn_CancelReset");
            Check(save.Data.bladeLevel == 3 && save.Data.unlockedOpponentIndex == 7, "cancel");
            Click("Btn_Close");

            foreach (var screen in new[] {
                (2778, 1284, 141, 141, 63), (1920, 1080, 0, 0, 0), (2400, 1080, 96, 0, 48),
                (2520, 1080, 90, 90, 54), (1280, 720, 0, 0, 0), (2048, 1536, 0, 0, 40) })
            {
                var (w, h, left, right, bottom) = screen;
                SetScreen(w, h, left, right, bottom);
                foreach (LanguageCode lang in new[] {LanguageCode.Ru, LanguageCode.Kz, LanguageCode.En})
                {
                    save.SetLanguage(lang);
                    Canvas.ForceUpdateCanvases();
                    Rect actual = Box(safe);
                    Check(Mathf.Abs(actual.width - (w-left-right)) < 1 && Mathf.Abs(actual.height - (h-bottom)) < 1,
                        $"safe area {w} x {h}: {actual}");
                    Check(Find("BottomDock").childCount == 3, "three buttons");
                    Check(Mathf.Abs(Box(Find("Btn_Play")).center.x - Box(safe).center.x) < 1, "play centred");
                    Separate(Find("Btn_Options"), Find("FpsCounterOverlay"));
                    Separate(Find("NextOpponentPill"), Find("BottomDock"));
                    Separate(Find("Btn_Play"), Find("Btn_Arenas"));
                    Separate(Find("Btn_Play"), Find("Btn_Forge"));
                    bool capture = w == 2778 && lang == LanguageCode.Ru;
                    if (capture) Capture("Main");
                    Check(Box(Find("Btn_Options")).center.x > actual.center.x &&
                        Box(Find("Btn_Options")).center.y > actual.center.y, "options at top right");
                    Check(!GameObject.Find("Btn_QuickMute"), "mute hidden outside settings");
                    Click("Btn_Options");
                    Canvas.ForceUpdateCanvases();
                    Separate(Find("Btn_QuickMute"), Find("Btn_CloseX"));
                    Separate(Find("Btn_Reset"), Find("Btn_Privacy"));
                    Separate(Find("Btn_Reset"), Find("Btn_Close"));
                    Check(Box(safe).Contains(Box(Find("DialogBox")).min) && Box(safe).Contains(Box(Find("DialogBox")).max), "safe settings");
                    if (capture) Capture("Options");
                    Click("Btn_Reset");
                    Canvas.ForceUpdateCanvases();
                    Separate(Find("Warning"), Find("Btn_ConfirmReset"));
                    Check(!Find("Warning").GetComponent<TMP_Text>().isTextTruncated, "reset warning fits");
                    if (capture) Capture("Reset");
                    Click("Btn_CancelReset");
                    Click("Btn_Close");
                    Click("Btn_Forge");
                    Canvas.ForceUpdateCanvases();
                    Separate(Find("KnightStatsPill"), Find("FpsCounterOverlay"));
                    for (int tier = 0; tier <= 3; tier++)
                    {
                        save.SetEquippedLevel("armor", tier);
                        save.SetEquippedLevel("blade", tier);
                        Canvas.ForceUpdateCanvases();
                        foreach (string name in new[] {"blade", "armor", "blight"})
                        {
                            Transform t = Find("ForgeCard_"+name);
                            Check(Box(t.Find("TrackIcon")).xMax < Box(t.Find("TierPips")).xMin, "icon precedes bar");
                            Separate(t.Find("TrackIcon"), t.Find("Level"));
                            Separate(t.Find("Desc"), t.Find("StatDelta"));
                            Separate(t.Find("StatDelta"), t.Find("Btn_Upgrade"));
                            if (name == "blight") continue;
                            Check(t.Find("TrackIcon").GetComponent<Image>().sprite != null &&
                                t.Find("EquipPreview") == null, "single equipped icon");
                            Separate(t.Find("TrackIcon"), t.Find("EquipPicker"));
                            Separate(t.Find("TierPips"), t.Find("EquipPicker"));
                            Separate(t.Find("EquipPicker"), t.Find("Title"));
                            var label = t.Find("EquipPicker/EquippedLabel").GetComponent<TMP_Text>();
                            Check(!label.isTextTruncated, "gear label: "+label.text);
                        }
                    }
                    if (capture || (w == 2520 && lang == LanguageCode.Kz)) Capture("Forge" + w);
                    Click("Btn_ForgeBack");
                    Click("Btn_Arenas");
                    Canvas.ForceUpdateCanvases();
                    Separate(Find("FpsCounterOverlay"), Find("OpponentGrid"));
                    Check(Find("Btn_Act2").GetComponent<Button>().interactable, "second act available");
                    CheckPortraits(2);
                    if (capture) Capture("PortraitsAct2");
                    Click("Btn_Act1");
                    CheckPortraits(1);
                    if (capture) Capture("PortraitsAct1");
                    Click("OpponentCard_1");
                    Check(Find("Btn_StartDuel").GetComponent<Button>().interactable, "cleared level replayable");
                    Click("Btn_ArenasBack");
                    Debug.Log($"UI QA {w}x{h} {lang} PASS");
                }
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
            }
            save.SetLanguage(LanguageCode.Ru);
            save.SetAudioSettings(.43f, .61f, true, true);
            Click("Btn_Options");
            Click("Btn_Reset");
            Click("Btn_ConfirmReset");
            save.Load();
            var d = save.Data;
            Check(d.gold == 150 && d.shards == 5 && d.bladeLevel + d.armorLevel + d.blightLevel == 0 &&
                d.equippedArmorLevel == -1 && d.equippedBladeLevel == -1 && d.unlockedOpponentIndex == 0, "fresh profile");
            Check(d.language == "ru" && d.sfxMuted && d.musicMuted && d.showFpsCounter && Mathf.Approximately(d.musicVolume, .43f) &&
                Mathf.Approximately(d.sfxVolume, .61f), "preferences retained");
            Check(File.ReadAllText(save.SaveFilePath) == File.ReadAllText(save.BackupFilePath), "fresh backup");
            Check(GameSessionState.Instance.SelectedOpponent.id == 0, "first selected");
            SetScreen(2778, 1284, 141, 141, 63);
            Capture("FreshMenu");
            Click("Btn_Arenas");
            CheckPortraits(1);
            Capture("Locked");
            Check(!Find("Btn_Act2").GetComponent<Button>().interactable, "Act II locked");
            Check(!Find("OpponentCard_2").GetComponent<Button>().interactable, "next locked");
            Click("Btn_ArenasBack");
            Click("Btn_Forge");
            Capture("FreshForge");
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            Find("ForgeCard_blade").Find("Btn_Upgrade").GetComponent<Button>().onClick.Invoke();
            Check(save.Data.bladeLevel == 1 && save.Data.gold == 50, "repurchase");
            Click("Btn_ForgeBack");
            save.MarkOpponentDefeated(0, 8);
            Click("Btn_Play");
            yield return null;
            yield return null;
            Check(SceneManager.GetActiveScene().name == "Scene_Duel" &&
                GameSessionState.Instance.SelectedOpponent.id == 1, "continue on opponent two");
            Click("Btn_Pause");
            Check(Time.timeScale == 0, "paused");
            Click("Btn_Settings");
            Click("Btn_Reset");
            Click("Btn_ConfirmReset");
            yield return null;
            yield return null;
            Check(SceneManager.GetActiveScene().name == "Scene_MainMenu" &&
                Time.timeScale == 1 && save.Data.bladeLevel == 0 &&
                save.Data.unlockedOpponentIndex == 0, "pause reset returns to fresh menu");
            Click("Btn_Arenas");
            Check(!Find("OpponentCard_2").GetComponent<Button>().interactable, "relocked after duel");
        }

        // Landscape projection with the production CanvasScaler settings and explicit screen insets.
        static void SetScreen(int w, int h, int left, int right, int bottom)
        {
            target = RenderTexture.GetTemporary(w, h, 24);
            camera.targetTexture = target;
            camera.aspect = (float)w / h;
            var scaler = canvas.GetComponent<CanvasScaler>();
            float relativeWidth = w / scaler.referenceResolution.x;
            float relativeHeight = h / scaler.referenceResolution.y;
            canvas.scaleFactor = Mathf.Pow(relativeWidth, 1 - scaler.matchWidthOrHeight) *
                Mathf.Pow(relativeHeight, scaler.matchWidthOrHeight);
            var area = (RectTransform)safe;
            area.anchorMin = new Vector2((float)left / w, (float)bottom / h);
            area.anchorMax = new Vector2(1f - (float)right / w, 1f);
            area.offsetMin = area.offsetMax = Vector2.zero;
            Canvas.ForceUpdateCanvases();
        }

        static void CheckPortraits(int act)
        {
            Canvas.ForceUpdateCanvases();
            for (int i = 0; i < 4; i++)
            {
                var card = Find($"OpponentCard_{i + 1}");
                var image = card.Find("Portrait").GetComponent<Image>();
                int id = (act - 1) * 4 + i;
                var opponent = GameSessionState.Instance.GetOpponentById(id);
                Check(image.isActiveAndEnabled && image.sprite && image.sprite == opponent.portrait &&
                    image.sprite.name == $"Opponent_{id + 1:00}", $"portrait for opponent {id}");
                Check(image.preserveAspect && !image.raycastTarget && Box(image.transform).height > 0,
                    "portrait visible without blocking input");
                foreach (string label in new[] { "BossCrown", "Status", "Arena", "Name", "CardDivider", "Reward" })
                    Separate(image.transform, card.Find(label));
                var title = card.Find("Name").GetComponent<TMP_Text>();
                Check(!title.isTextOverflowing && !title.isTextTruncated, "opponent name fits");
            }
        }

        static Transform Find(string name)
        {
            var go = GameObject.Find(name);
            if (!go) throw new InvalidOperationException("Missing " + name);
            return go.transform;
        }

        static void Click(string name)
        {
            var b = Find(name).GetComponent<Button>();
            Check(b.isActiveAndEnabled && b.interactable, name);
            b.onClick.Invoke();
        }
        static Rect Box(Transform t)
        {
            var corners = new Vector3[4];
            ((RectTransform)t).GetWorldCorners(corners);
            var min = Vector2.positiveInfinity;
            var max = Vector2.negativeInfinity;
            foreach (var corner in corners)
            {
                Vector2 pos = camera.WorldToScreenPoint(corner);
                min = Vector2.Min(min, pos);
                max = Vector2.Max(max, pos);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
        static void Separate(Transform a, Transform b) =>
            Check(!Box(a).Overlaps(Box(b)), $"{a.name} overlaps {b.name}: {Box(a)} / {Box(b)}");
        static void Check(bool value, string message)
        {
            if (!value) throw new InvalidOperationException("UI QA FAIL " + message);
            checks++;
        }
        static void Capture(string name)
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SILENT_BLADE_CAPTURE"))) return;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            var tex = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(Environment.GetEnvironmentVariable("SILENT_BLADE_CAPTURE"), name + ".jpg"), tex.EncodeToJPG(96));
            Object.Destroy(tex);
            RenderTexture.active = null;
        }
    }
}
