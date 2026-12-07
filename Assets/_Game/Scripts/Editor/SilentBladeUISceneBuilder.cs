using System.Collections.Generic;
using System.IO;
using SilentBlade.Ads;
using SilentBlade.Audio;
using SilentBlade.Core;
using SilentBlade.Data;
using SilentBlade.Localization;
using SilentBlade.Save;
using SilentBlade.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace SilentBlade.Editor
{
    /// <summary>
    /// Generates TMP NotoSans SDF font, OpponentData/UpgradeConfig ScriptableObjects,
    /// Modal_Settings prefab, Scene_MainMenu, and Scene_Duel for Silent Blade (Variant 2).
    /// </summary>
    public static class SilentBladeUISceneBuilder
    {
        private static readonly Color BgObsidian = new Color(0.071f, 0.067f, 0.086f, 0.94f);
        private static readonly Color BgPanel = new Color(0.095f, 0.086f, 0.118f, 0.96f);
        private static readonly Color BgDark = new Color(0.055f, 0.051f, 0.067f, 1f);
        private static readonly Color BorderBronze = new Color(0.549f, 0.427f, 0.275f, 0.9f);
        private static readonly Color BorderMuted = new Color(0.227f, 0.208f, 0.251f, 1f);
        private static readonly Color AccentCrimson = new Color(0.722f, 0.161f, 0.184f, 1f);
        private static readonly Color AccentEmber = new Color(0.851f, 0.420f, 0.153f, 1f);
        private static readonly Color AccentGold = new Color(0.898f, 0.722f, 0.361f, 1f);
        private static readonly Color TextParchment = new Color(0.918f, 0.890f, 0.824f, 1f);
        private static readonly Color TextMuted = new Color(0.722f, 0.686f, 0.620f, 1f);

        private static TMP_FontAsset _font;
        private static Sprite _whiteSprite;

        public static void BuildAllBatch()
        {
            BuildAll();
        }

        [MenuItem("Silent Blade/Build UI Scenes & Data Assets")]
        public static void BuildAll()
        {
            EnsureDirectories();
            _whiteSprite = EnsureWhiteSprite();
            _font = EnsureNotoFontAsset();

            List<OpponentData> opponents = CreateOpponentAssets();
            UpgradeConfig upgradeConfig = CreateUpgradeConfigAsset();

            GameObject settingsPrefab = BuildSettingsModalPrefab();
            BuildMainMenuScene(opponents, upgradeConfig, settingsPrefab);
            BuildDuelScene(settingsPrefab);
            RegisterBuildScenes();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SilentBladeUISceneBuilder] Successfully built TMP font, Data Assets, Prefab, and both scenes.");
        }

        private static void EnsureDirectories()
        {
            string[] folders =
            {
                "Assets/_Game/Art",
                "Assets/_Game/Art/Fonts",
                "Assets/_Game/Data/Opponents",
                "Assets/_Game/Data/Forge",
                "Assets/_Game/Prefabs/UI",
                "Assets/_Game/Scenes"
            };
            foreach (string folder in folders)
            {
                if (!Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                }
            }
            AssetDatabase.Refresh();
        }

        private static Sprite EnsureWhiteSprite()
        {
            const string spritePath = "Assets/_Game/Art/UI_White.png";
            if (!File.Exists(spritePath))
            {
                Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                Color[] pixels = new Color[16];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
                tex.SetPixels(pixels);
                tex.Apply();
                File.WriteAllBytes(spritePath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(spritePath, ImportAssetOptions.ForceUpdate);
            }

            TextureImporter importer = AssetImporter.GetAtPath(spritePath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        }

        private static TMP_FontAsset EnsureNotoFontAsset()
        {
            const string sdfPath = "Assets/_Game/Art/Fonts/NotoSans-Regular SDF.asset";
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(sdfPath);
            if (existing != null) return existing;

            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Game/Art/Fonts/NotoSans-Regular.ttf");
            if (sourceFont == null)
            {
                Debug.LogWarning("[SilentBladeUISceneBuilder] NotoSans-Regular.ttf not found; using default TMP font.");
                return TMP_Settings.defaultFontAsset;
            }

            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                sourceFont, 64, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
            fontAsset.name = "NotoSans-Regular SDF";

            AssetDatabase.CreateAsset(fontAsset, sdfPath);
            if (fontAsset.material != null)
            {
                fontAsset.material.name = "NotoSans-Regular SDF Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, sdfPath);
            }
            if (fontAsset.atlasTexture != null)
            {
                fontAsset.atlasTexture.name = "NotoSans-Regular SDF Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, sdfPath);
            }
            AssetDatabase.SaveAssets();
            return fontAsset;
        }

        private static List<OpponentData> CreateOpponentAssets()
        {
            var specs = new (int id, int act, bool boss, string nameKey, string arenaKey, string descKey, int hp, int gold, int shards, int dmg, float block)[]
            {
                (0, 1, false, "enemy.1.name", "arena.1.name", "enemy.1.desc", 100, 100, 3, 10, 0.15f),
                (1, 1, false, "enemy.2.name", "arena.1.name", "enemy.2.desc", 115, 120, 4, 12, 0.15f),
                (2, 1, false, "enemy.3.name", "arena.2.name", "enemy.3.desc", 140, 140, 5, 15, 0.20f),
                (3, 1, true,  "enemy.4.name", "arena.2.name", "enemy.4.desc", 180, 220, 8, 18, 0.30f),
                (4, 2, false, "enemy.5.name", "arena.3.name", "enemy.5.desc", 165, 170, 6, 16, 0.45f),
                (5, 2, false, "enemy.6.name", "arena.3.name", "enemy.6.desc", 160, 190, 7, 17, 0.15f),
                (6, 2, false, "enemy.7.name", "arena.4.name", "enemy.7.desc", 195, 210, 8, 19, 0.25f),
                (7, 2, true,  "enemy.8.name", "arena.4.name", "enemy.8.desc", 240, 350, 15, 22, 0.35f)
            };

            var list = new List<OpponentData>();
            foreach (var s in specs)
            {
                string path = $"Assets/_Game/Data/Opponents/Opponent_{s.id + 1:00}.asset";
                OpponentData data = AssetDatabase.LoadAssetAtPath<OpponentData>(path);
                if (data == null)
                {
                    data = ScriptableObject.CreateInstance<OpponentData>();
                    AssetDatabase.CreateAsset(data, path);
                }

                data.id = s.id;
                data.actIndex = s.act;
                data.isBoss = s.boss;
                data.nameKey = s.nameKey;
                data.arenaKey = s.arenaKey;
                data.descriptionKey = s.descKey;
                data.maxHp = s.hp;
                data.goldReward = s.gold;
                data.shardReward = s.shards;
                data.baseDamage = s.dmg;
                data.blockChance = s.block;
                EditorUtility.SetDirty(data);
                list.Add(data);
            }
            return list;
        }

        private static UpgradeConfig CreateUpgradeConfigAsset()
        {
            const string path = "Assets/_Game/Data/Forge/UpgradeConfig.asset";
            UpgradeConfig cfg = AssetDatabase.LoadAssetAtPath<UpgradeConfig>(path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<UpgradeConfig>();
                AssetDatabase.CreateAsset(cfg, path);
            }
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static GameObject BuildSettingsModalPrefab()
        {
            const string prefabPath = "Assets/_Game/Prefabs/UI/Modal_Settings.prefab";
            GameObject root = CreatePanel("Modal_Settings", null, new Color(0f, 0f, 0f, 0.78f));
            StretchFull(root.GetComponent<RectTransform>());

            GameObject box = CreatePanel("DialogBox", root.transform, BgPanel);
            RectTransform boxRt = box.GetComponent<RectTransform>();
            SetAnchoredSize(boxRt, 760, 620);
            AddOutline(box, BorderBronze, 2f);

            // Header
            TMP_Text title = CreateText("Title", box.transform, "НАСТРОЙКИ", 34, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left, "ui.settings.title");
            SetRect(title.rectTransform, 0, 1, 0, 1, new Vector2(32, -26), new Vector2(460, -78));

            Button btnCloseX = CreateButton("Btn_CloseX", box.transform, "X", BgDark, TextMuted, 22, out _);
            SetRect(btnCloseX.GetComponent<RectTransform>(), 1, 1, 1, 1, new Vector2(-76, -26), new Vector2(-28, -74));

            // Music Slider Row
            TMP_Text musicLbl = CreateText("MusicLabel", box.transform, "Музыка", 24, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left, "ui.settings.music");
            SetRect(musicLbl.rectTransform, 0, 1, 0, 1, new Vector2(32, -100), new Vector2(450, -134));
            TMP_Text musicVal = CreateText("MusicValue", box.transform, "70%", 22, FontStyles.Normal, TextMuted, TextAlignmentOptions.Right);
            SetRect(musicVal.rectTransform, 1, 1, 1, 1, new Vector2(-130, -100), new Vector2(-32, -134));
            Button btnMusicMute = CreateButton("Btn_MusicMute", box.transform, "M", BgDark, TextParchment, 20, out _);
            SetRect(btnMusicMute.GetComponent<RectTransform>(), 0, 1, 0, 1, new Vector2(32, -142), new Vector2(88, -186));
            Slider sliderMusic = CreateSlider("Slider_Music", box.transform);
            SetRect(sliderMusic.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(104, -148), new Vector2(-32, -180));

            // SFX Slider Row
            TMP_Text sfxLbl = CreateText("SfxLabel", box.transform, "Звуковые эффекты (SFX)", 24, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left, "ui.settings.sfx");
            SetRect(sfxLbl.rectTransform, 0, 1, 0, 1, new Vector2(32, -210), new Vector2(520, -244));
            TMP_Text sfxVal = CreateText("SfxValue", box.transform, "85%", 22, FontStyles.Normal, TextMuted, TextAlignmentOptions.Right);
            SetRect(sfxVal.rectTransform, 1, 1, 1, 1, new Vector2(-130, -210), new Vector2(-32, -244));
            Button btnSfxMute = CreateButton("Btn_SfxMute", box.transform, "S", BgDark, TextParchment, 20, out _);
            SetRect(btnSfxMute.GetComponent<RectTransform>(), 0, 1, 0, 1, new Vector2(32, -252), new Vector2(88, -296));
            Slider sliderSfx = CreateSlider("Slider_Sfx", box.transform);
            SetRect(sliderSfx.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(104, -258), new Vector2(-32, -290));

            // Language Row (KZ / RU / EN)
            TMP_Text langLbl = CreateText("LangLabel", box.transform, "Язык интерфейса", 24, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left, "ui.settings.language");
            SetRect(langLbl.rectTransform, 0, 1, 0, 1, new Vector2(32, -326), new Vector2(520, -360));

            GameObject langRow = new GameObject("LanguageButtons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            langRow.transform.SetParent(box.transform, false);
            SetRect(langRow.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(32, -370), new Vector2(-32, -430));
            HorizontalLayoutGroup hlg = langRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            Button btnKz = CreateButton("Btn_Lang_KZ", langRow.transform, "ҚАЗ", BgDark, TextParchment, 24, out _);
            Button btnRu = CreateButton("Btn_Lang_RU", langRow.transform, "РУС", AccentCrimson, TextParchment, 24, out _);
            Button btnEn = CreateButton("Btn_Lang_EN", langRow.transform, "ENG", BgDark, TextParchment, 24, out _);

            // Privacy Drawer
            GameObject privacyDrawer = CreatePanel("PrivacyDrawer", box.transform, BgDark);
            SetRect(privacyDrawer.GetComponent<RectTransform>(), 0, 0, 1, 0, new Vector2(32, 92), new Vector2(-32, 168));
            TMP_Text privacyText = CreateText("PrivacyText", privacyDrawer.transform, "Silent Blade stores progress locally.", 18, FontStyles.Normal, TextMuted, TextAlignmentOptions.MidlineLeft, "ui.settings.privacy_note");
            StretchFull(privacyText.rectTransform, 14);
            privacyDrawer.SetActive(false);

            // Footer
            Button btnPrivacy = CreateButton("Btn_Privacy", box.transform, "Privacy Policy", BgDark, AccentEmber, 20, out TMP_Text privacyBtnTxt);
            SetLocalizedKey(privacyBtnTxt, "ui.settings.privacy");
            SetRect(btnPrivacy.GetComponent<RectTransform>(), 0, 0, 0, 0, new Vector2(32, 24), new Vector2(270, 76));

            Button btnClose = CreateButton("Btn_Close", box.transform, "Закрыть", BgObsidian, TextParchment, 22, out TMP_Text closeTxt);
            SetLocalizedKey(closeTxt, "ui.common.close");
            AddOutline(btnClose.gameObject, BorderBronze, 1.5f);
            SetRect(btnClose.GetComponent<RectTransform>(), 1, 0, 1, 0, new Vector2(-232, 24), new Vector2(-32, 76));

            SettingsModalView modal = root.AddComponent<SettingsModalView>();
            modal.Configure(sliderMusic, sliderSfx, btnMusicMute, btnSfxMute, musicVal, sfxVal, btnKz, btnRu, btnEn, btnPrivacy, privacyDrawer, btnClose);
            btnCloseX.onClick.AddListener(modal.Close);
            EditorUtility.SetDirty(modal);
            root.SetActive(false);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void BuildMainMenuScene(List<OpponentData> opponents, UpgradeConfig upgradeConfig, GameObject settingsPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCameraAndEventSystem();

            // Persistent GameManagers
            GameObject managers = new GameObject("GameManagers");
            managers.AddComponent<LocalizationManager>();
            managers.AddComponent<SaveManager>();
            AudioManager audioMgr = managers.AddComponent<AudioManager>();
            audioMgr.SetClips(
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/Music/Music_Menu.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/Music/Music_Duel.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/SFX/SFX_Click.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/SFX/SFX_Upgrade.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/SFX/SFX_Hit_Light.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/SFX/SFX_Hit_Heavy.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/SFX/SFX_Block.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/SFX/SFX_DarkStrike.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/SFX/SFX_Victory.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Game/Audio/SFX/SFX_Defeat.wav"));
            EditorUtility.SetDirty(audioMgr);

            managers.AddComponent<AdMobTestRewardedService>();
            GameSessionState session = managers.AddComponent<GameSessionState>();
            session.SetRoster(opponents, upgradeConfig);
            EditorUtility.SetDirty(session);

            // Canvas_Menu
            GameObject canvasGo = CreateLandscapeCanvas("Canvas_Menu");
            GameObject safeArea = CreateSafeAreaPanel(canvasGo.transform);

            // --- PANEL 1: MAIN MENU (Variant 2 Bottom Dock, NO Language Switcher Here) ---
            GameObject panelMain = CreatePanel("Panel_MainMenu", safeArea.transform, new Color(0, 0, 0, 0));
            StretchFull(panelMain.GetComponent<RectTransform>());

            // TopBar (Gold + Shards Left, Quick Mute ONLY Right)
            GameObject goldPill = CreateCurrencyPill("GoldPill", panelMain.transform, "ui.currency.gold", "Золото", AccentGold, out TMP_Text mainGoldVal);
            SetRect(goldPill.GetComponent<RectTransform>(), 0, 1, 0, 1, new Vector2(24, -20), new Vector2(240, -72));

            GameObject shardPill = CreateCurrencyPill("ShardPill", panelMain.transform, "ui.currency.shards", "Осколки", AccentEmber, out TMP_Text mainShardVal);
            SetRect(shardPill.GetComponent<RectTransform>(), 0, 1, 0, 1, new Vector2(256, -20), new Vector2(476, -72));

            Button btnQuickMute = CreateButton("Btn_QuickMute", panelMain.transform, "Звук", BgObsidian, TextParchment, 22, out TMP_Text quickMuteTxt);
            AddOutline(btnQuickMute.gameObject, BorderBronze, 1.5f);
            SetRect(btnQuickMute.GetComponent<RectTransform>(), 1, 1, 1, 1, new Vector2(-200, -20), new Vector2(-24, -72));

            // Center Title Block
            TMP_Text tagline = CreateText("Tagline", panelMain.transform, "2D-ДУЭЛЬ · ТЁМНОЕ ФЭНТЕЗИ", 22, FontStyles.Bold, BorderBronze, TextAlignmentOptions.Center, "ui.menu.tagline");
            SetRect(tagline.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(-460, 180), new Vector2(460, 215));

            TMP_Text gameTitle = CreateText("GameTitle", panelMain.transform, "══ SILENT BLADE ══", 78, FontStyles.Bold, TextParchment, TextAlignmentOptions.Center, "ui.menu.title");
            SetRect(gameTitle.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(-600, 65), new Vector2(600, 175));

            TMP_Text subtitle = CreateText("Subtitle", panelMain.transform, "— ОСКОЛКИ ЧЕРНОГО ОРДЕНА —", 28, FontStyles.Bold, AccentEmber, TextAlignmentOptions.Center, "ui.menu.subtitle");
            SetRect(subtitle.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(-500, 15), new Vector2(500, 60));

            TMP_Text nextOppTxt = CreateText("NextOpponentHint", panelMain.transform, "Следующий враг: 1. Одержимый страж", 24, FontStyles.Normal, TextMuted, TextAlignmentOptions.Center);
            SetRect(nextOppTxt.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(-450, -120), new Vector2(450, -76));

            // Bottom Dock (4 Buttons: Forge | PLAY | Arenas | Options)
            GameObject dock = new GameObject("BottomDock", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            dock.transform.SetParent(panelMain.transform, false);
            SetRect(dock.GetComponent<RectTransform>(), 0.5f, 0, 0.5f, 0, new Vector2(-640, 28), new Vector2(640, 148));
            HorizontalLayoutGroup dockLayout = dock.GetComponent<HorizontalLayoutGroup>();
            dockLayout.spacing = 20;
            dockLayout.childControlWidth = true;
            dockLayout.childControlHeight = true;
            dockLayout.childForceExpandWidth = true;
            dockLayout.childForceExpandHeight = true;

            Button btnForge = CreateButton("Btn_Forge", dock.transform, "Кузница", BgObsidian, TextParchment, 26, out TMP_Text forgeBtnTxt);
            SetLocalizedKey(forgeBtnTxt, "ui.menu.forge");
            AddOutline(btnForge.gameObject, BorderBronze, 2f);

            Button btnPlay = CreateButton("Btn_Play", dock.transform, "ИГРАТЬ", AccentCrimson, TextParchment, 34, out TMP_Text playBtnTxt);
            SetLocalizedKey(playBtnTxt, "ui.menu.play");
            AddOutline(btnPlay.gameObject, AccentGold, 3f);

            Button btnArenas = CreateButton("Btn_Arenas", dock.transform, "Арены", BgObsidian, TextParchment, 26, out TMP_Text arenasBtnTxt);
            SetLocalizedKey(arenasBtnTxt, "ui.menu.arenas");
            AddOutline(btnArenas.gameObject, BorderBronze, 2f);

            Button btnOptions = CreateButton("Btn_Options", dock.transform, "Опции", BgObsidian, TextParchment, 26, out TMP_Text optionsBtnTxt);
            SetLocalizedKey(optionsBtnTxt, "ui.menu.options");
            AddOutline(btnOptions.gameObject, BorderMuted, 2f);

            // --- PANEL 2: ARENA SELECT ---
            GameObject panelArenas = CreatePanel("Panel_ArenaSelect", safeArea.transform, new Color(0.04f, 0.04f, 0.05f, 0.88f));
            StretchFull(panelArenas.GetComponent<RectTransform>());

            Button btnArenasBack = CreateButton("Btn_ArenasBack", panelArenas.transform, "Назад", BgObsidian, TextParchment, 22, out TMP_Text aBackTxt);
            SetLocalizedKey(aBackTxt, "ui.common.back");
            AddOutline(btnArenasBack.gameObject, BorderBronze, 1.5f);
            SetRect(btnArenasBack.GetComponent<RectTransform>(), 0, 1, 0, 1, new Vector2(24, -20), new Vector2(180, -76));

            TMP_Text arenasTitle = CreateText("ArenasTitle", panelArenas.transform, "Карта арен и враги", 34, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left, "ui.arenas.title");
            SetRect(arenasTitle.rectTransform, 0, 1, 0, 1, new Vector2(204, -20), new Vector2(720, -76));

            Button btnAct1 = CreateButton("Btn_Act1", panelArenas.transform, "Акт I", AccentCrimson, TextParchment, 22, out TMP_Text act1Txt);
            SetLocalizedKey(act1Txt, "ui.arenas.act1");
            SetRect(btnAct1.GetComponent<RectTransform>(), 0.5f, 1, 0.5f, 1, new Vector2(-150, -22), new Vector2(-10, -74));

            Button btnAct2 = CreateButton("Btn_Act2", panelArenas.transform, "Акт II", BgDark, TextParchment, 22, out TMP_Text act2Txt);
            SetLocalizedKey(act2Txt, "ui.arenas.act2");
            SetRect(btnAct2.GetComponent<RectTransform>(), 0.5f, 1, 0.5f, 1, new Vector2(10, -22), new Vector2(150, -74));

            GameObject arenaGoldPill = CreateCurrencyPill("ArenaGoldPill", panelArenas.transform, "ui.currency.gold", "Золото", AccentGold, out TMP_Text arenaGoldVal);
            SetRect(arenaGoldPill.GetComponent<RectTransform>(), 1, 1, 1, 1, new Vector2(-240, -20), new Vector2(-24, -72));

            // 4 Opponent Cards Row
            GameObject cardRow = new GameObject("OpponentGrid", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            cardRow.transform.SetParent(panelArenas.transform, false);
            SetRect(cardRow.GetComponent<RectTransform>(), 0, 0, 1, 1, new Vector2(24, 168), new Vector2(-24, -104));
            HorizontalLayoutGroup cardLayout = cardRow.GetComponent<HorizontalLayoutGroup>();
            cardLayout.spacing = 20;
            cardLayout.childControlWidth = true;
            cardLayout.childControlHeight = true;
            cardLayout.childForceExpandWidth = true;
            cardLayout.childForceExpandHeight = true;

            var cardSlots = new ArenaSelectView.OpponentCardSlot[4];
            for (int i = 0; i < 4; i++)
            {
                GameObject card = CreatePanel($"OpponentCard_{i + 1}", cardRow.transform, BgPanel);
                Outline ol = card.AddComponent<Outline>();
                ol.effectColor = BorderBronze;
                ol.effectDistance = new Vector2(2, -2);
                Button cardBtn = card.AddComponent<Button>();

                TMP_Text cStatus = CreateText("Status", card.transform, "Доступен", 20, FontStyles.Bold, AccentGold, TextAlignmentOptions.Right);
                SetRect(cStatus.rectTransform, 0, 1, 1, 1, new Vector2(18, -16), new Vector2(-18, -50));

                TMP_Text cArena = CreateText("Arena", card.transform, "Арена", 20, FontStyles.Normal, AccentEmber, TextAlignmentOptions.Left);
                SetRect(cArena.rectTransform, 0, 0.5f, 1, 0.5f, new Vector2(18, 36), new Vector2(-18, 72));

                TMP_Text cName = CreateText("Name", card.transform, $"Enemy {i + 1}", 28, FontStyles.Bold, TextParchment, TextAlignmentOptions.TopLeft);
                SetRect(cName.rectTransform, 0, 0.5f, 1, 0.5f, new Vector2(18, -70), new Vector2(-18, 30));

                TMP_Text cReward = CreateText("Reward", card.transform, "+100 G", 20, FontStyles.Bold, AccentGold, TextAlignmentOptions.Left);
                SetRect(cReward.rectTransform, 0, 0, 1, 0, new Vector2(18, 16), new Vector2(-18, 52));

                cardSlots[i] = new ArenaSelectView.OpponentCardSlot
                {
                    button = cardBtn,
                    borderImage = card.GetComponent<Image>(),
                    arenaLabel = cArena,
                    nameLabel = cName,
                    statusLabel = cStatus,
                    rewardLabel = cReward
                };
            }

            // Detail Footer
            GameObject arenaFooter = CreatePanel("DetailFooter", panelArenas.transform, BgPanel);
            AddOutline(arenaFooter, BorderBronze, 2f);
            SetRect(arenaFooter.GetComponent<RectTransform>(), 0, 0, 1, 0, new Vector2(24, 24), new Vector2(-24, 146));

            TMP_Text detailName = CreateText("DetailName", arenaFooter.transform, "1. Одержимый страж", 28, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left);
            SetRect(detailName.rectTransform, 0, 1, 0.7f, 1, new Vector2(24, -14), new Vector2(0, -56));

            TMP_Text detailDesc = CreateText("DetailDesc", arenaFooter.transform, "Описание", 20, FontStyles.Normal, TextMuted, TextAlignmentOptions.Left);
            SetRect(detailDesc.rectTransform, 0, 0, 0.7f, 0, new Vector2(24, 16), new Vector2(0, 62));

            TMP_Text detailReward = CreateText("DetailReward", arenaFooter.transform, "Награда: +100 G", 22, FontStyles.Bold, AccentGold, TextAlignmentOptions.Right);
            SetRect(detailReward.rectTransform, 0.65f, 0.5f, 1, 0.5f, new Vector2(0, -20), new Vector2(-260, 20));

            Button btnStartDuel = CreateButton("Btn_StartDuel", arenaFooter.transform, "В БОЙ", AccentCrimson, TextParchment, 26, out TMP_Text startDuelTxt);
            SetLocalizedKey(startDuelTxt, "ui.arenas.fight");
            AddOutline(btnStartDuel.gameObject, AccentGold, 2f);
            SetRect(btnStartDuel.GetComponent<RectTransform>(), 1, 0.5f, 1, 0.5f, new Vector2(-236, -38), new Vector2(-20, 38));

            // --- PANEL 3: FORGE ---
            GameObject panelForge = CreatePanel("Panel_Forge", safeArea.transform, new Color(0.04f, 0.04f, 0.05f, 0.88f));
            StretchFull(panelForge.GetComponent<RectTransform>());

            Button btnForgeBack = CreateButton("Btn_ForgeBack", panelForge.transform, "Назад", BgObsidian, TextParchment, 22, out TMP_Text fBackTxt);
            SetLocalizedKey(fBackTxt, "ui.common.back");
            AddOutline(btnForgeBack.gameObject, BorderBronze, 1.5f);
            SetRect(btnForgeBack.GetComponent<RectTransform>(), 0, 1, 0, 1, new Vector2(24, -20), new Vector2(180, -76));

            TMP_Text forgeTitle = CreateText("ForgeTitle", panelForge.transform, "Кузница", 34, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left, "ui.forge.title");
            SetRect(forgeTitle.rectTransform, 0, 1, 0, 1, new Vector2(204, -20), new Vector2(600, -76));

            GameObject forgeGoldPill = CreateCurrencyPill("ForgeGoldPill", panelForge.transform, "ui.currency.gold", "Золото", AccentGold, out TMP_Text forgeGoldVal);
            SetRect(forgeGoldPill.GetComponent<RectTransform>(), 1, 1, 1, 1, new Vector2(-470, -20), new Vector2(-254, -72));

            GameObject forgeShardPill = CreateCurrencyPill("ForgeShardPill", panelForge.transform, "ui.currency.shards", "Осколки", AccentEmber, out TMP_Text forgeShardVal);
            SetRect(forgeShardPill.GetComponent<RectTransform>(), 1, 1, 1, 1, new Vector2(-240, -20), new Vector2(-24, -72));

            GameObject forgeRow = new GameObject("ForgeGrid", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            forgeRow.transform.SetParent(panelForge.transform, false);
            SetRect(forgeRow.GetComponent<RectTransform>(), 0, 0, 1, 1, new Vector2(24, 154), new Vector2(-24, -104));
            HorizontalLayoutGroup forgeLayout = forgeRow.GetComponent<HorizontalLayoutGroup>();
            forgeLayout.spacing = 24;
            forgeLayout.childControlWidth = true;
            forgeLayout.childControlHeight = true;
            forgeLayout.childForceExpandWidth = true;
            forgeLayout.childForceExpandHeight = true;

            string[] trackIds = { "blade", "armor", "blight" };
            var forgeSlots = new ForgeView.UpgradeCardSlot[3];
            for (int i = 0; i < 3; i++)
            {
                GameObject card = CreatePanel($"ForgeCard_{trackIds[i]}", forgeRow.transform, BgPanel);
                AddOutline(card, BorderBronze, 2f);

                TMP_Text uLvl = CreateText("Level", card.transform, "Уровень 0/3", 22, FontStyles.Bold, TextMuted, TextAlignmentOptions.Right);
                SetRect(uLvl.rectTransform, 0, 1, 1, 1, new Vector2(24, -22), new Vector2(-24, -60));

                TMP_Text uTitle = CreateText("Title", card.transform, trackIds[i], 30, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left);
                SetRect(uTitle.rectTransform, 0, 0.5f, 1, 0.5f, new Vector2(24, 30), new Vector2(-24, 86));

                TMP_Text uDesc = CreateText("Desc", card.transform, "Bonus", 22, FontStyles.Normal, TextMuted, TextAlignmentOptions.TopLeft);
                SetRect(uDesc.rectTransform, 0, 0.5f, 1, 0.5f, new Vector2(24, -60), new Vector2(-24, 24));

                Button uBtn = CreateButton("Btn_Upgrade", card.transform, "Улучшить", AccentCrimson, TextParchment, 24, out TMP_Text uBtnTxt);
                AddOutline(uBtn.gameObject, AccentGold, 1.5f);
                SetRect(uBtn.GetComponent<RectTransform>(), 0, 0, 1, 0, new Vector2(24, 24), new Vector2(-24, 92));

                forgeSlots[i] = new ForgeView.UpgradeCardSlot
                {
                    trackId = trackIds[i],
                    titleLabel = uTitle,
                    descLabel = uDesc,
                    levelLabel = uLvl,
                    buttonLabel = uBtnTxt,
                    upgradeButton = uBtn
                };
            }

            // AdMob Shard Chest Row
            GameObject adBanner = CreatePanel("AdChestBanner", panelForge.transform, BgPanel);
            AddOutline(adBanner, BorderBronze, 2f);
            SetRect(adBanner.GetComponent<RectTransform>(), 0, 0, 1, 0, new Vector2(24, 24), new Vector2(-24, 130));

            TMP_Text chestTitle = CreateText("ChestTitle", adBanner.transform, "Сундук с осколками пепла (AdMob Test)", 24, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left, "ui.forge.chest_title");
            SetRect(chestTitle.rectTransform, 0, 1, 0.72f, 1, new Vector2(24, -14), new Vector2(0, -50));

            TMP_Text chestDesc = CreateText("ChestDesc", adBanner.transform, "Бонус начисляется строго в reward callback", 19, FontStyles.Normal, TextMuted, TextAlignmentOptions.Left, "ui.forge.chest_desc");
            SetRect(chestDesc.rectTransform, 0, 0, 0.72f, 0, new Vector2(24, 14), new Vector2(0, 50));

            Button btnAdChest = CreateButton("Btn_AdShardChest", adBanner.transform, "Получить +5", new Color(0.55f, 0.43f, 0.27f, 0.5f), TextParchment, 22, out TMP_Text adChestTxt);
            AddOutline(btnAdChest.gameObject, AccentGold, 1.5f);
            SetRect(btnAdChest.GetComponent<RectTransform>(), 1, 0.5f, 1, 0.5f, new Vector2(-260, -34), new Vector2(-20, 34));

            // Instantiate Shared Modal_Settings
            GameObject settingsObj = (GameObject)PrefabUtility.InstantiatePrefab(settingsPrefab, safeArea.transform);
            settingsObj.name = "Modal_Settings";
            SettingsModalView settingsModal = settingsObj.GetComponent<SettingsModalView>();

            // Wire Controllers
            UINavigationController nav = canvasGo.AddComponent<UINavigationController>();
            nav.Configure(panelMain, panelArenas, panelForge, settingsModal,
                new[] { mainGoldVal, arenaGoldVal, forgeGoldVal },
                new[] { mainShardVal, forgeShardVal });
            EditorUtility.SetDirty(nav);

            MainMenuView mainView = panelMain.AddComponent<MainMenuView>();
            mainView.Configure(nav, btnForge, btnPlay, btnArenas, btnOptions, btnQuickMute, quickMuteTxt, nextOppTxt);
            EditorUtility.SetDirty(mainView);

            ArenaSelectView arenaView = panelArenas.AddComponent<ArenaSelectView>();
            arenaView.Configure(nav, btnArenasBack, btnAct1, btnAct2, cardSlots, detailName, detailDesc, detailReward, btnStartDuel);
            EditorUtility.SetDirty(arenaView);

            ForgeView forgeView = panelForge.AddComponent<ForgeView>();
            forgeView.Configure(nav, btnForgeBack, forgeSlots, btnAdChest, adChestTxt);
            EditorUtility.SetDirty(forgeView);

            panelArenas.SetActive(false);
            panelForge.SetActive(false);

            EditorSceneManager.SaveScene(scene, "Assets/_Game/Scenes/Scene_MainMenu.unity");
        }

        private static void BuildDuelScene(GameObject settingsPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCameraAndEventSystem();

            GameObject canvasGo = CreateLandscapeCanvas("Canvas_Duel");
            GameObject safeArea = CreateSafeAreaPanel(canvasGo.transform);

            // --- HUD_COMBAT ---
            GameObject hudGo = CreatePanel("HUD_Combat", safeArea.transform, new Color(0, 0, 0, 0));
            StretchFull(hudGo.GetComponent<RectTransform>());

            // Player Bars (Top Left)
            GameObject pBox = CreatePanel("PlayerBars", hudGo.transform, BgObsidian);
            AddOutline(pBox, BorderMuted, 1.5f);
            SetRect(pBox.GetComponent<RectTransform>(), 0, 1, 0, 1, new Vector2(20, -16), new Vector2(720, -156));

            TMP_Text pTitle = CreateText("PlayerName", pBox.transform, "Рыцарь Ордена", 22, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left, "ui.combat.player");
            SetRect(pTitle.rectTransform, 0, 1, 0.6f, 1, new Vector2(18, -10), new Vector2(0, -42));
            TMP_Text pHpTxt = CreateText("PlayerHpText", pBox.transform, "100 / 100", 20, FontStyles.Bold, TextParchment, TextAlignmentOptions.Right);
            SetRect(pHpTxt.rectTransform, 0.55f, 1, 1, 1, new Vector2(0, -10), new Vector2(-18, -42));

            CreateProgressBar("PlayerHpBar", pBox.transform, AccentCrimson, new Color(0.92f, 0.89f, 0.82f, 0.5f), true, out Image pHpFill, out Image pHpTrail);
            SetRect(pHpFill.transform.parent.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(18, -48), new Vector2(-18, -78));

            TMP_Text blightLbl = CreateText("BlightLabel", pBox.transform, "Скверна", 18, FontStyles.Bold, AccentEmber, TextAlignmentOptions.Left, "ui.combat.blight");
            SetRect(blightLbl.rectTransform, 0, 0, 0, 0, new Vector2(18, 12), new Vector2(150, 42));
            CreateProgressBar("BlightBar", pBox.transform, AccentEmber, AccentEmber, true, out Image blightFill, out _);
            SetRect(blightFill.transform.parent.GetComponent<RectTransform>(), 0, 0, 1, 0, new Vector2(160, 18), new Vector2(-84, 36));
            TMP_Text blightPct = CreateText("BlightPct", pBox.transform, "40%", 18, FontStyles.Bold, AccentEmber, TextAlignmentOptions.Right);
            SetRect(blightPct.rectTransform, 1, 0, 1, 0, new Vector2(-78, 12), new Vector2(-18, 42));

            // Center Timer, Round Dots, Pause
            GameObject cBox = CreatePanel("CenterInfo", hudGo.transform, BgObsidian);
            AddOutline(cBox, BorderBronze, 1.5f);
            SetRect(cBox.GetComponent<RectTransform>(), 0.5f, 1, 0.5f, 1, new Vector2(-170, -16), new Vector2(170, -78));

            Image[] pDots = new Image[2];
            Image[] eDots = new Image[2];
            for (int i = 0; i < 2; i++)
            {
                pDots[i] = CreateDot($"PDot_{i}", cBox.transform, new Vector2(-120 + i * 28, 0));
                eDots[i] = CreateDot($"EDot_{i}", cBox.transform, new Vector2(92 + i * 28, 0));
            }
            TMP_Text timerTxt = CreateText("Timer", cBox.transform, "90", 28, FontStyles.Bold, TextParchment, TextAlignmentOptions.Center);
            SetRect(timerTxt.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(-45, -24), new Vector2(45, 24));

            Button btnPause = CreateButton("Btn_Pause", hudGo.transform, "Пауза", BgObsidian, TextParchment, 20, out TMP_Text pauseTxt);
            SetLocalizedKey(pauseTxt, "ui.combat.pause");
            AddOutline(btnPause.gameObject, BorderBronze, 1.5f);
            SetRect(btnPause.GetComponent<RectTransform>(), 0.5f, 1, 0.5f, 1, new Vector2(-95, -90), new Vector2(95, -140));

            // Enemy Bars (Top Right)
            GameObject eBox = CreatePanel("EnemyBars", hudGo.transform, BgObsidian);
            AddOutline(eBox, BorderMuted, 1.5f);
            SetRect(eBox.GetComponent<RectTransform>(), 1, 1, 1, 1, new Vector2(-720, -16), new Vector2(-20, -156));

            TMP_Text eHpTxt = CreateText("EnemyHpText", eBox.transform, "100 / 100", 20, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left);
            SetRect(eHpTxt.rectTransform, 0, 1, 0.4f, 1, new Vector2(18, -10), new Vector2(0, -42));
            TMP_Text eNameTxt = CreateText("EnemyName", eBox.transform, "Одержимый страж", 22, FontStyles.Bold, TextParchment, TextAlignmentOptions.Right);
            SetRect(eNameTxt.rectTransform, 0.35f, 1, 1, 1, new Vector2(0, -10), new Vector2(-18, -42));

            CreateProgressBar("EnemyHpBar", eBox.transform, AccentCrimson, new Color(0.92f, 0.89f, 0.82f, 0.5f), false, out Image eHpFill, out Image eHpTrail);
            SetRect(eHpFill.transform.parent.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(18, -48), new Vector2(-18, -78));

            TMP_Text arenaTxt = CreateText("ArenaName", eBox.transform, "Заброшенный тракт", 18, FontStyles.Normal, TextMuted, TextAlignmentOptions.Left);
            SetRect(arenaTxt.rectTransform, 0, 0, 0.7f, 0, new Vector2(18, 12), new Vector2(0, 42));

            GameObject phase2Badge = CreatePanel("BossPhase2Badge", eBox.transform, AccentCrimson);
            SetRect(phase2Badge.GetComponent<RectTransform>(), 1, 0, 1, 0, new Vector2(-150, 10), new Vector2(-18, 42));
            TMP_Text p2Txt = CreateText("Phase2Text", phase2Badge.transform, "ФАЗА II", 16, FontStyles.Bold, TextParchment, TextAlignmentOptions.Center, "ui.combat.phase2");
            StretchFull(p2Txt.rectTransform);
            phase2Badge.SetActive(false);

            // Touch Controls Bottom Left & Bottom Right
            Button btnLeft = CreateButton("Btn_Left", hudGo.transform, "<", BgObsidian, TextParchment, 36, out _);
            AddOutline(btnLeft.gameObject, BorderBronze, 2f);
            SetRect(btnLeft.GetComponent<RectTransform>(), 0, 0, 0, 0, new Vector2(28, 28), new Vector2(148, 148));

            Button btnRight = CreateButton("Btn_Right", hudGo.transform, ">", BgObsidian, TextParchment, 36, out _);
            AddOutline(btnRight.gameObject, BorderBronze, 2f);
            SetRect(btnRight.GetComponent<RectTransform>(), 0, 0, 0, 0, new Vector2(168, 28), new Vector2(288, 148));

            Button btnBlock = CreateButton("Btn_Block", hudGo.transform, "Блок", BgObsidian, TextParchment, 22, out TMP_Text blockTxt);
            SetLocalizedKey(blockTxt, "ui.combat.block");
            AddOutline(btnBlock.gameObject, BorderBronze, 2f);
            SetRect(btnBlock.GetComponent<RectTransform>(), 1, 0, 1, 0, new Vector2(-620, 28), new Vector2(-476, 148));

            Button btnLight = CreateButton("Btn_Light", hudGo.transform, "Быстрый", BgPanel, TextParchment, 22, out TMP_Text lightTxt);
            SetLocalizedKey(lightTxt, "ui.combat.light");
            AddOutline(btnLight.gameObject, BorderBronze, 2f);
            SetRect(btnLight.GetComponent<RectTransform>(), 1, 0, 1, 0, new Vector2(-460, 28), new Vector2(-316, 148));

            Button btnHeavy = CreateButton("Btn_Heavy", hudGo.transform, "Тяжёлый", new Color(0.32f, 0.10f, 0.12f, 0.95f), TextParchment, 22, out TMP_Text heavyTxt);
            SetLocalizedKey(heavyTxt, "ui.combat.heavy");
            AddOutline(btnHeavy.gameObject, AccentCrimson, 2f);
            SetRect(btnHeavy.GetComponent<RectTransform>(), 1, 0, 1, 0, new Vector2(-300, 28), new Vector2(-156, 148));

            Button btnDark = CreateButton("Btn_DarkStrike", hudGo.transform, "Тёмный удар", AccentEmber, TextParchment, 20, out TMP_Text darkTxt);
            SetLocalizedKey(darkTxt, "ui.combat.dark");
            AddOutline(btnDark.gameObject, AccentGold, 2f);
            SetRect(btnDark.GetComponent<RectTransform>(), 1, 0, 1, 0, new Vector2(-140, 28), new Vector2(-20, 148));

            // --- MODAL PAUSE ---
            GameObject pauseObj = CreatePanel("Modal_Pause", safeArea.transform, new Color(0, 0, 0, 0.78f));
            StretchFull(pauseObj.GetComponent<RectTransform>());
            GameObject pauseBox = CreatePanel("PauseBox", pauseObj.transform, BgPanel);
            SetAnchoredSize(pauseBox.GetComponent<RectTransform>(), 480, 480);
            AddOutline(pauseBox, BorderBronze, 2f);

            TMP_Text pauseTitle = CreateText("Title", pauseBox.transform, "ПАУЗА", 36, FontStyles.Bold, TextParchment, TextAlignmentOptions.Center, "ui.pause.title");
            SetRect(pauseTitle.rectTransform, 0, 1, 1, 1, new Vector2(20, -24), new Vector2(-20, -84));

            Button pResume = CreateButton("Btn_Resume", pauseBox.transform, "Продолжить", AccentCrimson, TextParchment, 24, out TMP_Text pResTxt);
            SetLocalizedKey(pResTxt, "ui.pause.resume");
            AddOutline(pResume.gameObject, AccentGold, 2f);
            SetRect(pResume.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(40, -104), new Vector2(-40, -172));

            Button pRestart = CreateButton("Btn_Restart", pauseBox.transform, "Заново", BgObsidian, TextParchment, 22, out TMP_Text pRstTxt);
            SetLocalizedKey(pRstTxt, "ui.pause.restart");
            AddOutline(pRestart.gameObject, BorderBronze, 1.5f);
            SetRect(pRestart.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(40, -190), new Vector2(-40, -258));

            Button pSettings = CreateButton("Btn_Settings", pauseBox.transform, "Настройки", BgObsidian, TextParchment, 22, out TMP_Text pSetTxt);
            SetLocalizedKey(pSetTxt, "ui.pause.settings");
            AddOutline(pSettings.gameObject, BorderBronze, 1.5f);
            SetRect(pSettings.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(40, -276), new Vector2(-40, -344));

            Button pExit = CreateButton("Btn_Exit", pauseBox.transform, "В меню", BgDark, TextMuted, 22, out TMP_Text pExitTxt);
            SetLocalizedKey(pExitTxt, "ui.pause.exit");
            AddOutline(pExit.gameObject, BorderMuted, 1.5f);
            SetRect(pExit.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(40, -362), new Vector2(-40, -430));

            // --- MODAL SETTINGS (Prefab Instance) ---
            GameObject settingsObj = (GameObject)PrefabUtility.InstantiatePrefab(settingsPrefab, safeArea.transform);
            settingsObj.name = "Modal_Settings";
            SettingsModalView settingsModal = settingsObj.GetComponent<SettingsModalView>();

            // --- MODAL RESULT ---
            GameObject resultObj = CreatePanel("Modal_Result", safeArea.transform, new Color(0, 0, 0, 0.80f));
            StretchFull(resultObj.GetComponent<RectTransform>());
            GameObject resultBox = CreatePanel("ResultBox", resultObj.transform, BgPanel);
            SetAnchoredSize(resultBox.GetComponent<RectTransform>(), 660, 440);
            AddOutline(resultBox, BorderBronze, 2f);

            TMP_Text rTitle = CreateText("Title", resultBox.transform, "ПОБЕДА", 42, FontStyles.Bold, AccentGold, TextAlignmentOptions.Center);
            SetRect(rTitle.rectTransform, 0, 1, 1, 1, new Vector2(24, -24), new Vector2(-24, -92));

            TMP_Text rReward = CreateText("RewardSummary", resultBox.transform, "+100 G", 24, FontStyles.Bold, TextParchment, TextAlignmentOptions.Center);
            SetRect(rReward.rectTransform, 0, 1, 1, 1, new Vector2(24, -104), new Vector2(-24, -160));

            Button rAdBtn = CreateButton("Btn_ResultAd", resultBox.transform, "×2 Золото (AdMob Test)", new Color(0.55f, 0.43f, 0.27f, 0.45f), TextParchment, 22, out TMP_Text rAdTxt);
            AddOutline(rAdBtn.gameObject, AccentGold, 1.5f);
            SetRect(rAdBtn.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(48, -186), new Vector2(-48, -264));

            GameObject rRow = new GameObject("ResultActions", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rRow.transform.SetParent(resultBox.transform, false);
            SetRect(rRow.GetComponent<RectTransform>(), 0, 0, 1, 0, new Vector2(32, 32), new Vector2(-32, 110));
            HorizontalLayoutGroup rLayout = rRow.GetComponent<HorizontalLayoutGroup>();
            rLayout.spacing = 16;
            rLayout.childControlWidth = true;
            rLayout.childControlHeight = true;
            rLayout.childForceExpandWidth = true;
            rLayout.childForceExpandHeight = true;

            Button rArenas = CreateButton("Btn_ResultArenas", rRow.transform, "Арены", BgObsidian, TextParchment, 22, out TMP_Text rArenasTxt);
            SetLocalizedKey(rArenasTxt, "ui.menu.arenas");
            AddOutline(rArenas.gameObject, BorderMuted, 1.5f);

            Button rForge = CreateButton("Btn_ResultForge", rRow.transform, "Кузница", BgObsidian, TextParchment, 22, out TMP_Text rForgeTxt);
            SetLocalizedKey(rForgeTxt, "ui.menu.forge");
            AddOutline(rForge.gameObject, BorderBronze, 1.5f);

            Button rPrimary = CreateButton("Btn_ResultPrimary", rRow.transform, "Следующий", AccentCrimson, TextParchment, 24, out TMP_Text rPrimTxt);
            AddOutline(rPrimary.gameObject, AccentGold, 2f);

            // Wire Duel Controllers
            PauseModalView pauseView = pauseObj.AddComponent<PauseModalView>();
            pauseView.Configure(pResume, pRestart, pSettings, pExit, settingsModal);
            EditorUtility.SetDirty(pauseView);
            pauseObj.SetActive(false);

            CombatHUDController hud = hudGo.AddComponent<CombatHUDController>();
            hud.Configure(
                pHpFill, pHpTrail, pHpTxt, blightFill, blightPct,
                timerTxt, pDots, eDots, btnPause,
                eNameTxt, arenaTxt, eHpFill, eHpTrail, eHpTxt, phase2Badge,
                btnLeft, btnRight, btnBlock, btnLight, btnHeavy, btnDark,
                pauseView);
            EditorUtility.SetDirty(hud);

            ResultModalView resultView = resultObj.AddComponent<ResultModalView>();
            resultView.Configure(rTitle, rReward, rAdBtn, rAdTxt, rPrimary, rPrimTxt, rForge, rArenas, hud);
            EditorUtility.SetDirty(resultView);
            resultObj.SetActive(false);

            EditorSceneManager.SaveScene(scene, "Assets/_Game/Scenes/Scene_Duel.unity");
        }

        private static void RegisterBuildScenes()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/_Game/Scenes/Scene_MainMenu.unity", true),
                new EditorBuildSettingsScene("Assets/_Game/Scenes/Scene_Duel.unity", true)
            };
        }

        private static void CreateCameraAndEventSystem()
        {
            GameObject camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            Camera cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BgDark;
            cam.orthographic = true;

            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        private static GameObject CreateLandscapeCanvas(string name)
        {
            GameObject canvasGo = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            return canvasGo;
        }

        private static GameObject CreateSafeAreaPanel(Transform parent)
        {
            GameObject go = new GameObject("SafeAreaPanel", typeof(RectTransform), typeof(SafeAreaFitter));
            go.transform.SetParent(parent, false);
            StretchFull(go.GetComponent<RectTransform>());
            return go;
        }

        private static GameObject CreatePanel(string name, Transform parent, Color bg)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            if (parent != null) go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = _whiteSprite;
            img.color = bg;
            return go;
        }

        private static GameObject CreateCurrencyPill(string name, Transform parent, string key, string defaultLabel, Color accent, out TMP_Text valueText)
        {
            GameObject pill = CreatePanel(name, parent, BgObsidian);
            AddOutline(pill, BorderBronze, 1.5f);

            TMP_Text lbl = CreateText("Label", pill.transform, defaultLabel, 20, FontStyles.Normal, accent, TextAlignmentOptions.Left, key);
            SetRect(lbl.rectTransform, 0, 0, 0.6f, 1, new Vector2(16, 0), new Vector2(0, 0));

            valueText = CreateText("Value", pill.transform, "150", 22, FontStyles.Bold, TextParchment, TextAlignmentOptions.Right);
            SetRect(valueText.rectTransform, 0.5f, 0, 1, 1, new Vector2(0, 0), new Vector2(-16, 0));
            return pill;
        }

        private static Button CreateButton(string name, Transform parent, string text, Color bg, Color textColor, float fontSize, out TMP_Text tmpText)
        {
            GameObject go = CreatePanel(name, parent, bg);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();

            tmpText = CreateText("Label", go.transform, text, fontSize, FontStyles.Bold, textColor, TextAlignmentOptions.Center);
            tmpText.enableAutoSizing = true;
            tmpText.fontSizeMin = 14;
            tmpText.fontSizeMax = fontSize;
            StretchFull(tmpText.rectTransform, 10);
            return btn;
        }

        private static TMP_Text CreateText(string name, Transform parent, string text, float size, FontStyles style, Color color, TextAlignmentOptions align, string locKey = null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (_font != null) tmp.font = _font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;

            if (!string.IsNullOrEmpty(locKey))
            {
                SetLocalizedKey(tmp, locKey);
            }
            return tmp;
        }

        private static void SetLocalizedKey(TMP_Text tmp, string key)
        {
            if (tmp == null || string.IsNullOrEmpty(key)) return;
            LocalizedText loc = tmp.gameObject.GetComponent<LocalizedText>();
            if (loc == null) loc = tmp.gameObject.AddComponent<LocalizedText>();
            SerializedObject so = new SerializedObject(loc);
            so.FindProperty("key").stringValue = key;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(loc);
        }

        private static Slider CreateSlider(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Slider));
            go.transform.SetParent(parent, false);
            Slider slider = go.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;

            GameObject bg = CreatePanel("Background", go.transform, BgDark);
            StretchFull(bg.GetComponent<RectTransform>());

            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(go.transform, false);
            StretchFull(fillArea.GetComponent<RectTransform>());
            GameObject fill = CreatePanel("Fill", fillArea.transform, AccentEmber);
            StretchFull(fill.GetComponent<RectTransform>());

            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(go.transform, false);
            StretchFull(handleArea.GetComponent<RectTransform>());
            GameObject handle = CreatePanel("Handle", handleArea.transform, AccentGold);
            SetAnchoredSize(handle.GetComponent<RectTransform>(), 24, 36);

            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handle.GetComponent<RectTransform>();
            slider.targetGraphic = handle.GetComponent<Image>();
            return slider;
        }

        private static void CreateProgressBar(string name, Transform parent, Color fillColor, Color trailColor, bool leftToRight, out Image fillImg, out Image trailImg)
        {
            GameObject barBg = CreatePanel(name, parent, BgDark);
            AddOutline(barBg, BorderMuted, 1f);

            GameObject trailGo = CreatePanel("Trail", barBg.transform, trailColor);
            StretchFull(trailGo.GetComponent<RectTransform>());
            trailImg = trailGo.GetComponent<Image>();
            trailImg.type = Image.Type.Filled;
            trailImg.fillMethod = Image.FillMethod.Horizontal;
            trailImg.fillOrigin = leftToRight ? (int)Image.OriginHorizontal.Left : (int)Image.OriginHorizontal.Right;

            GameObject fillGo = CreatePanel("Fill", barBg.transform, fillColor);
            StretchFull(fillGo.GetComponent<RectTransform>());
            fillImg = fillGo.GetComponent<Image>();
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = leftToRight ? (int)Image.OriginHorizontal.Left : (int)Image.OriginHorizontal.Right;
        }

        private static Image CreateDot(string name, Transform parent, Vector2 offset)
        {
            GameObject dot = CreatePanel(name, parent, BgDark);
            AddOutline(dot, BorderBronze, 1.5f);
            RectTransform rt = dot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(18, 18);
            rt.anchoredPosition = offset;
            return dot.GetComponent<Image>();
        }

        private static void AddOutline(GameObject go, Color color, float size)
        {
            Outline ol = go.GetComponent<Outline>();
            if (ol == null) ol = go.AddComponent<Outline>();
            ol.effectColor = color;
            ol.effectDistance = new Vector2(size, -size);
        }

        private static void StretchFull(RectTransform rt, float padding = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padding, padding);
            rt.offsetMax = new Vector2(-padding, -padding);
        }

        private static void SetAnchoredSize(RectTransform rt, float w, float h)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = Vector2.zero;
        }

        private static void SetRect(RectTransform rt, float minX, float minY, float maxX, float maxY, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }
    }
}
