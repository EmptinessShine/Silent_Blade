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
    /// Generates crisp 2048px TMP SDF fonts, OpponentData/UpgradeConfig ScriptableObjects,
    /// Modal_Settings prefab, Scene_MainMenu, and Scene_Duel for Silent Blade.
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
        private static TMP_FontAsset _cinzelFont;
        private static Sprite _whiteSprite;

        private static Sprite _bgMainMenu;
        private static Sprite _bgSubMenu;
        private static Sprite _btnStandardSprite;
        private static Sprite _btnPrimarySprite;
        private static Sprite _pillSprite;
        private static Sprite _cardFrameSprite;
        private static Sprite _cardSelectedSprite;
        private static Sprite _cardBossSprite;
        private static Sprite _headerBarSprite;
        private static Sprite _footerBarSprite;
        private static Sprite _dividerSprite;
        private static Sprite _vignetteSprite;
        private static Sprite _emberSprite;
        private static Sprite _ashSprite;
        private static Sprite _fireGlowSprite;

        private static Sprite _iconBlade;
        private static Sprite _iconArmor;
        private static Sprite _iconBlight;
        private static Sprite _iconGold;
        private static Sprite _iconShard;
        private static Sprite _iconBoss;
        private static Sprite _iconChest;

        public static void BuildAllBatch()
        {
            BuildAll();
        }

        [MenuItem("Silent Blade/Build UI Scenes & Data Assets")]
        public static void BuildAll()
        {
            EnsureDirectories();
            _whiteSprite = EnsureWhiteSprite();
            LoadMenuArtSprites();
            _font = EnsureNotoFontAsset();
            _cinzelFont = EnsureCinzelFontAsset();

            List<OpponentData> opponents = CreateOpponentAssets();
            UpgradeConfig upgradeConfig = CreateUpgradeConfigAsset();

            GameObject settingsPrefab = BuildSettingsModalPrefab();
            BuildMainMenuScene(opponents, upgradeConfig, settingsPrefab);
            BuildDuelScene(settingsPrefab);
            RegisterBuildScenes();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SilentBladeUISceneBuilder] Successfully built crisp TMP fonts, Data Assets, Prefab, and both scenes.");
        }

        private static void EnsureDirectories()
        {
            string[] folders =
            {
                "Assets/_Game/Art",
                "Assets/_Game/Art/Fonts",
                "Assets/_Game/Art/UI",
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

        private static void LoadMenuArtSprites()
        {
            _bgMainMenu = ImportSprite("Assets/_Game/Art/UI/BG_MainMenu.jpg", null, false);
            _bgSubMenu = ImportSprite("Assets/_Game/Art/UI/BG_SubMenu.jpg", null, false);

            _btnStandardSprite = ImportSprite("Assets/_Game/Art/UI/UI_Btn_Standard.png", new Vector4(68, 48, 68, 48));
            _btnPrimarySprite = ImportSprite("Assets/_Game/Art/UI/UI_Btn_Primary.png", new Vector4(80, 56, 80, 56));
            _pillSprite = ImportSprite("Assets/_Game/Art/UI/UI_Pill_Currency.png", new Vector4(48, 36, 48, 36));
            _cardFrameSprite = ImportSprite("Assets/_Game/Art/UI/UI_Card_Frame.png", new Vector4(48, 48, 48, 48));
            _cardSelectedSprite = ImportSprite("Assets/_Game/Art/UI/UI_Card_Selected.png", new Vector4(48, 48, 48, 48));
            _cardBossSprite = ImportSprite("Assets/_Game/Art/UI/UI_Card_Boss.png", new Vector4(48, 48, 48, 48));
            _headerBarSprite = ImportSprite("Assets/_Game/Art/UI/UI_Header_Bar.png", new Vector4(48, 24, 48, 24));
            _footerBarSprite = ImportSprite("Assets/_Game/Art/UI/UI_Footer_Bar.png", new Vector4(48, 32, 48, 32));

            _dividerSprite = ImportSprite("Assets/_Game/Art/UI/UI_Logo_Divider.png");
            _vignetteSprite = ImportSprite("Assets/_Game/Art/UI/UI_Vignette_Overlay.png");
            _emberSprite = ImportSprite("Assets/_Game/Art/UI/UI_Ember_Glow.png");
            _ashSprite = ImportSprite("Assets/_Game/Art/UI/UI_Ash_Flake.png");
            _fireGlowSprite = ImportSprite("Assets/_Game/Art/UI/UI_Fire_Glow.png");

            _iconBlade = ImportSprite("Assets/_Game/Art/UI/Icon_Blade.png");
            _iconArmor = ImportSprite("Assets/_Game/Art/UI/Icon_Armor.png");
            _iconBlight = ImportSprite("Assets/_Game/Art/UI/Icon_Blight.png");
            _iconGold = ImportSprite("Assets/_Game/Art/UI/Icon_Gold.png");
            _iconShard = ImportSprite("Assets/_Game/Art/UI/Icon_Shard.png");
            _iconBoss = ImportSprite("Assets/_Game/Art/UI/Icon_Boss.png");
            _iconChest = ImportSprite("Assets/_Game/Art/UI/Icon_Chest.png");
        }

        private static Sprite ImportSprite(string assetPath, Vector4? border = null, bool uncompressed = true)
        {
            if (!File.Exists(assetPath)) return null;
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                bool dirty = false;
                if (importer.textureType != TextureImporterType.Sprite)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    dirty = true;
                }
                if (importer.spriteImportMode != SpriteImportMode.Single)
                {
                    importer.spriteImportMode = SpriteImportMode.Single;
                    dirty = true;
                }
                if (importer.npotScale != TextureImporterNPOTScale.None)
                {
                    importer.npotScale = TextureImporterNPOTScale.None;
                    dirty = true;
                }
                if (importer.mipmapEnabled)
                {
                    importer.mipmapEnabled = false;
                    dirty = true;
                }
                if (importer.filterMode != FilterMode.Bilinear)
                {
                    importer.filterMode = FilterMode.Bilinear;
                    dirty = true;
                }
                if (importer.anisoLevel < 4)
                {
                    importer.anisoLevel = 4;
                    dirty = true;
                }
                if (importer.maxTextureSize < 4096)
                {
                    importer.maxTextureSize = 4096;
                    dirty = true;
                }
                TextureImporterCompression targetComp = uncompressed
                    ? TextureImporterCompression.Uncompressed
                    : TextureImporterCompression.CompressedHQ;
                if (importer.textureCompression != targetComp)
                {
                    importer.textureCompression = targetComp;
                    dirty = true;
                }
                if (border.HasValue && importer.spriteBorder != border.Value)
                {
                    importer.spriteBorder = border.Value;
                    dirty = true;
                }
                if (dirty) importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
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
            }
            return ImportSprite(spritePath);
        }

        private static TMP_FontAsset EnsureNotoFontAsset()
        {
            const string sdfPath = "Assets/_Game/Art/Fonts/NotoSans-Regular SDF.asset";
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(sdfPath);
            if (existing != null && existing.atlasWidth >= 2048) return existing;
            if (existing != null) AssetDatabase.DeleteAsset(sdfPath);

            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Game/Art/Fonts/NotoSans-Regular.ttf");
            if (sourceFont == null)
            {
                Debug.LogWarning("[SilentBladeUISceneBuilder] NotoSans-Regular.ttf not found; using default TMP font.");
                return TMP_Settings.defaultFontAsset;
            }

            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                sourceFont, 90, 9, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic);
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

        private static TMP_FontAsset EnsureCinzelFontAsset()
        {
            const string sdfPath = "Assets/_Game/Art/Fonts/Cinzel-Bold SDF.asset";
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(sdfPath);
            if (existing != null && existing.atlasWidth >= 2048) return existing;
            if (existing != null) AssetDatabase.DeleteAsset(sdfPath);

            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Game/Art/Fonts/Cinzel-Bold.ttf");
            if (sourceFont == null) return _font;

            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                sourceFont, 96, 9, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic);
            fontAsset.name = "Cinzel-Bold SDF";

            AssetDatabase.CreateAsset(fontAsset, sdfPath);
            if (fontAsset.material != null)
            {
                fontAsset.material.name = "Cinzel-Bold SDF Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, sdfPath);
            }
            if (fontAsset.atlasTexture != null)
            {
                fontAsset.atlasTexture.name = "Cinzel-Bold SDF Atlas";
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
                data.portrait = AssetDatabase.LoadAssetAtPath<Sprite>(
                    $"Assets/_Game/Art/EnemyPortraits/Opponent_{s.id + 1:00}.png");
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

            GameObject box = CreatePanel("DialogBox", root.transform, _cardFrameSprite != null ? Color.white : BgPanel);
            Image boxImg = box.GetComponent<Image>();
            if (_cardFrameSprite != null)
            {
                boxImg.sprite = _cardFrameSprite;
                boxImg.type = Image.Type.Sliced;
                boxImg.pixelsPerUnitMultiplier = 2f;
            }
            else
            {
                AddOutline(box, BorderBronze, 2f);
            }
            SetAnchoredSize(box.GetComponent<RectTransform>(), 780, 690);

            TMP_Text title = CreateText("Title", box.transform, "НАСТРОЙКИ", 34, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left, "ui.settings.title");
            SetRect(title.rectTransform, 0, 1, 0, 1, new Vector2(36, -80), new Vector2(412, -26));

            Button btnCloseX = CreateStyledButton("Btn_CloseX", box.transform, "X", _pillSprite, BgDark, TextMuted, 22, out _);
            SetRect(btnCloseX.GetComponent<RectTransform>(), 1, 1, 1, 1, new Vector2(-84, -76), new Vector2(-32, -26));

            Button mute = CreateStyledButton("Btn_QuickMute", box.transform, "Звук включён", _pillSprite, BgDark, TextParchment, 21, out TMP_Text muteLabel);
            SetRect(mute.GetComponent<RectTransform>(), 1, 1, 1, 1, new Vector2(-342, -80), new Vector2(-108, -22));

            // Music Slider Row
            TMP_Text musicLbl = CreateText("MusicLabel", box.transform, "Музыка", 24, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left, "ui.settings.music");
            SetRect(musicLbl.rectTransform, 0, 1, 0, 1, new Vector2(36, -134), new Vector2(450, -98));
            TMP_Text musicVal = CreateText("MusicValue", box.transform, "70%", 22, FontStyles.Normal, TextMuted, TextAlignmentOptions.Right);
            SetRect(musicVal.rectTransform, 1, 1, 1, 1, new Vector2(-130, -134), new Vector2(-36, -98));
            Button btnMusicMute = CreateStyledButton("Btn_MusicMute", box.transform, "M", _pillSprite, BgDark, TextParchment, 20, out _);
            SetRect(btnMusicMute.GetComponent<RectTransform>(), 0, 1, 0, 1, new Vector2(36, -188), new Vector2(96, -142));
            Slider sliderMusic = CreateSlider("Slider_Music", box.transform);
            SetRect(sliderMusic.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(114, -182), new Vector2(-36, -148));

            // SFX Slider Row
            TMP_Text sfxLbl = CreateText("SfxLabel", box.transform, "Звуковые эффекты (SFX)", 24, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left, "ui.settings.sfx");
            SetRect(sfxLbl.rectTransform, 0, 1, 0, 1, new Vector2(36, -242), new Vector2(520, -206));
            TMP_Text sfxVal = CreateText("SfxValue", box.transform, "85%", 22, FontStyles.Normal, TextMuted, TextAlignmentOptions.Right);
            SetRect(sfxVal.rectTransform, 1, 1, 1, 1, new Vector2(-130, -242), new Vector2(-36, -206));
            Button btnSfxMute = CreateStyledButton("Btn_SfxMute", box.transform, "S", _pillSprite, BgDark, TextParchment, 20, out _);
            SetRect(btnSfxMute.GetComponent<RectTransform>(), 0, 1, 0, 1, new Vector2(36, -296), new Vector2(96, -250));
            Slider sliderSfx = CreateSlider("Slider_Sfx", box.transform);
            SetRect(sliderSfx.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(114, -290), new Vector2(-36, -256));

            // Language Row (KZ / RU / EN)
            TMP_Text langLbl = CreateText("LangLabel", box.transform, "Язык интерфейса", 24, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left, "ui.settings.language");
            SetRect(langLbl.rectTransform, 0, 1, 0, 1, new Vector2(36, -356), new Vector2(520, -320));

            GameObject langRow = new GameObject("LanguageButtons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            langRow.transform.SetParent(box.transform, false);
            SetRect(langRow.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(36, -424), new Vector2(-36, -366));
            HorizontalLayoutGroup hlg = langRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            Button btnKz = CreateStyledButton("Btn_Lang_KZ", langRow.transform, "ҚАЗ", _pillSprite, BgDark, TextParchment, 24, out _);
            Button btnRu = CreateStyledButton("Btn_Lang_RU", langRow.transform, "РУС", _pillSprite, AccentCrimson, TextParchment, 24, out _);
            Button btnEn = CreateStyledButton("Btn_Lang_EN", langRow.transform, "ENG", _pillSprite, BgDark, TextParchment, 24, out _);

            // FPS Counter Toggle Row
            TMP_Text fpsLbl = CreateText("FpsLabel", box.transform, "Счётчик FPS", 24, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left, "ui.settings.fps_counter");
            SetRect(fpsLbl.rectTransform, 0, 1, 0.65f, 1, new Vector2(36, -496), new Vector2(0, -446));

            Button btnFpsToggle = CreateStyledButton("Btn_FpsToggle", box.transform, "ВЫКЛ", _pillSprite, BgDark, TextParchment, 22, out TMP_Text fpsValTxt);
            SetRect(btnFpsToggle.GetComponent<RectTransform>(), 1, 1, 1, 1, new Vector2(-216, -498), new Vector2(-36, -444));

            // Privacy Drawer
            GameObject privacyDrawer = CreatePanel("PrivacyDrawer", box.transform, BgDark);
            SetRect(privacyDrawer.GetComponent<RectTransform>(), 0, 0, 1, 0, new Vector2(36, 94), new Vector2(-36, 174));
            TMP_Text privacyText = CreateText("PrivacyText", privacyDrawer.transform, "Прогресс и настройки хранятся локально.", 18, FontStyles.Normal, TextMuted, TextAlignmentOptions.MidlineLeft, "ui.settings.privacy_note");
            StretchFull(privacyText.rectTransform, 14);
            privacyDrawer.SetActive(false);

            // Footer
            Button btnPrivacy = CreateStyledButton("Btn_Privacy", box.transform, "Privacy Policy", _pillSprite, BgDark, AccentEmber, 20, out TMP_Text privacyBtnTxt);
            SetLocalizedKey(privacyBtnTxt, "ui.settings.privacy");
            SetRect(btnPrivacy.GetComponent<RectTransform>(), 0, 0, 0, 0, new Vector2(36, 26), new Vector2(276, 78));

            Button btnClose = CreateStyledButton("Btn_Close", box.transform, "Закрыть", _btnStandardSprite, BgObsidian, TextParchment, 22, out TMP_Text closeTxt);
            SetLocalizedKey(closeTxt, "ui.common.close");
            SetRect(btnClose.GetComponent<RectTransform>(), 1, 0, 1, 0, new Vector2(-236, 26), new Vector2(-36, 78));

            Button reset = CreateStyledButton("Btn_Reset", box.transform, "Сбросить прогресс", _pillSprite, BgDark, TextParchment, 20, out TMP_Text resetLabel);
            SetLocalizedKey(resetLabel, "ui.settings.reset");
            SetRect(reset.GetComponent<RectTransform>(), 0, 0, 0, 0, new Vector2(288, 26), new Vector2(532, 78));

            GameObject dialog = CreatePanel("ResetConfirmation", root.transform, new Color(0.01f, 0.01f, 0.015f, 0.92f));
            StretchFull(dialog.GetComponent<RectTransform>());
            GameObject prompt = CreatePanel("Prompt", dialog.transform, BgPanel);
            SetAnchoredSize(prompt.GetComponent<RectTransform>(), 740, 358);
            AddOutline(prompt, BorderBronze, 2);
            TMP_Text heading = CreateText("Heading", prompt.transform, "Начать заново?", 32, FontStyles.Bold, AccentGold, TextAlignmentOptions.Center, "ui.settings.reset_title");
            SetRect(heading.rectTransform, 0, 1, 1, 1, new Vector2(30, -80), new Vector2(-30, -24));
            TMP_Text message = CreateText("Warning", prompt.transform, "", 23, FontStyles.Normal, TextParchment, TextAlignmentOptions.Center);
            SetRect(message.rectTransform, 0, 0, 1, 1, new Vector2(38, 116), new Vector2(-38, -88));
            message.enableAutoSizing = true;
            message.fontSizeMin = 18;
            message.fontSizeMax = 23;
            Button cancel = CreateStyledButton("Btn_CancelReset", prompt.transform, "Отмена", _btnStandardSprite, BgObsidian, TextParchment, 23, out TMP_Text cancelLabel);
            SetLocalizedKey(cancelLabel, "ui.settings.cancel");
            SetRect(cancel.GetComponent<RectTransform>(), 0, 0, 0.5f, 0, new Vector2(32, 30), new Vector2(-10, 100));
            Button confirm = CreateStyledButton("Btn_ConfirmReset", prompt.transform, "Начать заново", _btnPrimarySprite, AccentCrimson, TextParchment, 23, out TMP_Text confirmLabel);
            SetLocalizedKey(confirmLabel, "ui.settings.confirm");
            SetRect(confirm.GetComponent<RectTransform>(), 0.5f, 0, 1, 0, new Vector2(10, 30), new Vector2(-32, 100));
            dialog.SetActive(false);

            SettingsModalView modal = root.AddComponent<SettingsModalView>();
            modal.ConfigureProgress(mute, muteLabel, reset, dialog, confirm, cancel, message);
            modal.Configure(sliderMusic, sliderSfx, btnMusicMute, btnSfxMute, musicVal, sfxVal, btnKz, btnRu, btnEn, btnPrivacy, privacyDrawer, btnClose, btnCloseX, btnFpsToggle, fpsValTxt);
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
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            AudioManager audioMgr = managers.AddComponent<AudioManager>();
            audioMgr.SetClips(
                LoadAudioClipByStem("Assets/_Game/Audio/Music", "Music_Menu"),
                LoadAudioClipByStem("Assets/_Game/Audio/Music", "Music_Duel"),
                LoadAudioClipByStem("Assets/_Game/Audio/SFX", "SFX_Click"),
                LoadAudioClipByStem("Assets/_Game/Audio/SFX", "SFX_Upgrade"),
                LoadAudioClipByStem("Assets/_Game/Audio/SFX", "SFX_Hit_Light"),
                LoadAudioClipByStem("Assets/_Game/Audio/SFX", "SFX_Hit_Heavy"),
                LoadAudioClipByStem("Assets/_Game/Audio/SFX", "SFX_Block"),
                LoadAudioClipByStem("Assets/_Game/Audio/SFX", "SFX_DarkStrike"),
                LoadAudioClipByStem("Assets/_Game/Audio/SFX", "SFX_Victory"),
                LoadAudioClipByStem("Assets/_Game/Audio/SFX", "SFX_Defeat"));
            EditorUtility.SetDirty(audioMgr);

            managers.AddComponent<AdMobTestRewardedService>();
            GameSessionState session = managers.AddComponent<GameSessionState>();
            session.SetRoster(opponents, upgradeConfig);
            EditorUtility.SetDirty(session);

            // Canvas_Menu
            GameObject canvasGo = CreateLandscapeCanvas("Canvas_Menu");

            // Full-bleed Key Art Backdrop (Option 3: Shattered Golden Eclipse) + Breathing Animation
            RectTransform bgRt = null;
            if (_bgMainMenu != null)
            {
                GameObject bgGo = CreateBackdropImage("BG_MainMenu", canvasGo.transform, _bgMainMenu, Color.white);
                bgGo.GetComponent<Image>().raycastTarget = false;
                bgRt = bgGo.GetComponent<RectTransform>();
            }

            Image fireGlowImg = null;
            if (_fireGlowSprite != null)
            {
                GameObject fireGo = CreatePanel("FireGlowOverlay", canvasGo.transform, new Color(1f, 0.55f, 0.22f, 0.48f));
                fireGlowImg = fireGo.GetComponent<Image>();
                fireGlowImg.sprite = _fireGlowSprite;
                fireGlowImg.raycastTarget = false;
                SetRect(fireGo.GetComponent<RectTransform>(), 0f, 0f, 1f, 0.55f, Vector2.zero, Vector2.zero);
            }

            if (_vignetteSprite != null)
            {
                GameObject vigGo = CreatePanel("VignetteOverlay", canvasGo.transform, Color.white);
                Image vigImg = vigGo.GetComponent<Image>();
                vigImg.sprite = _vignetteSprite;
                vigImg.raycastTarget = false;
                StretchFull(vigGo.GetComponent<RectTransform>());
            }

            if (_emberSprite != null)
            {
                GameObject emberGo = new GameObject("MenuEmberField", typeof(RectTransform), typeof(MenuEmberField));
                emberGo.transform.SetParent(canvasGo.transform, false);
                StretchFull(emberGo.GetComponent<RectTransform>());
                MenuEmberField emberField = emberGo.GetComponent<MenuEmberField>();
                emberField.Configure(_emberSprite, _ashSprite, fireGlowImg, bgRt, 34, 22);
                EditorUtility.SetDirty(emberField);
            }

            GameObject safeArea = CreateSafeAreaPanel(canvasGo.transform);

            // --- PANEL 1: MAIN MENU (Variant 2 Bottom Dock, NO Language Bar, NO Tagline Clutter) ---
            GameObject panelMain = CreatePanel("Panel_MainMenu", safeArea.transform, new Color(0, 0, 0, 0));
            panelMain.GetComponent<Image>().raycastTarget = false;
            StretchFull(panelMain.GetComponent<RectTransform>());

            GameObject goldPill = CreateCurrencyPill("GoldPill", panelMain.transform, "ui.currency.gold", "Золото", AccentGold, _iconGold, out TMP_Text mainGoldVal);
            SetRect(goldPill.GetComponent<RectTransform>(), 0, 1, 0, 1, new Vector2(24, -90), new Vector2(304, -20));

            GameObject shardPill = CreateCurrencyPill("ShardPill", panelMain.transform, "ui.currency.shards", "Осколки", AccentEmber, _iconShard, out TMP_Text mainShardVal);
            SetRect(shardPill.GetComponent<RectTransform>(), 0, 1, 0, 1, new Vector2(320, -90), new Vector2(604, -20));

            Button btnOptions = CreateStyledButton("Btn_Options", panelMain.transform, "Опции", _pillSprite, BgObsidian, TextParchment, 25, out TMP_Text optionsBtnTxt);
            SetLocalizedKey(optionsBtnTxt, "ui.menu.options");
            SetRect(btnOptions.GetComponent<RectTransform>(), 1, 1, 1, 1, new Vector2(-244, -90), new Vector2(-24, -20));

            // Center Title Block (Clean: Title + Divider + Subtitle ONLY)
            TMP_Text gameTitle = CreateText("GameTitle", panelMain.transform, "SILENT BLADE", 96, FontStyles.Bold, TextParchment, TextAlignmentOptions.Center, "ui.menu.title");
            if (_cinzelFont != null) gameTitle.font = _cinzelFont;
            gameTitle.characterSpacing = 14f;
            gameTitle.enableVertexGradient = true;
            gameTitle.colorGradient = new VertexGradient(
                new Color(0.97f, 0.91f, 0.75f, 1f),
                new Color(0.97f, 0.91f, 0.75f, 1f),
                new Color(0.76f, 0.58f, 0.34f, 1f),
                new Color(0.76f, 0.58f, 0.34f, 1f));
            Shadow titleShadow = gameTitle.gameObject.AddComponent<Shadow>();
            titleShadow.effectColor = new Color(0f, 0f, 0f, 0.88f);
            titleShadow.effectDistance = new Vector2(0f, -4f);
            SetRect(gameTitle.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(-640, 162), new Vector2(640, 278));

            if (_dividerSprite != null)
            {
                GameObject divGo = CreatePanel("LogoDivider", panelMain.transform, Color.white);
                Image divImg = divGo.GetComponent<Image>();
                divImg.sprite = _dividerSprite;
                divImg.preserveAspect = true;
                divImg.raycastTarget = false;
                SetRect(divGo.GetComponent<RectTransform>(), 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(-460, 118), new Vector2(460, 162));
            }

            TMP_Text subtitle = CreateText("Subtitle", panelMain.transform, "— ОСКОЛКИ ЧЕРНОГО ОРДЕНА —", 26, FontStyles.Bold, AccentEmber, TextAlignmentOptions.Center, "ui.menu.subtitle");
            SetRect(subtitle.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(-500, 72), new Vector2(500, 114));

            GameObject nextPill = CreatePanel("NextOpponentPill", panelMain.transform, _pillSprite != null ? Color.white : new Color(0.07f, 0.06f, 0.09f, 0.85f));
            Image nextPillImg = nextPill.GetComponent<Image>();
            if (_pillSprite != null)
            {
                nextPillImg.sprite = _pillSprite;
                nextPillImg.type = Image.Type.Sliced;
                nextPillImg.pixelsPerUnitMultiplier = 2f;
            }
            nextPillImg.raycastTarget = false;
            SetRect(nextPill.GetComponent<RectTransform>(), 0.5f, 0, 0.5f, 0, new Vector2(-330, 192), new Vector2(330, 242));
            TMP_Text nextOppTxt = CreateText("NextOpponentHint", nextPill.transform, "Следующий враг: 1. Одержимый страж", 22, FontStyles.Bold, TextMuted, TextAlignmentOptions.Center);
            StretchFull(nextOppTxt.rectTransform, 14);

            // Equal side weights keep Play centred in the safe area.
            GameObject dock = new GameObject("BottomDock", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            dock.transform.SetParent(panelMain.transform, false);
            SetRect(dock.GetComponent<RectTransform>(), 0.16f, 0, 0.84f, 0, new Vector2(0, 26), new Vector2(0, 170));
            HorizontalLayoutGroup dockLayout = dock.GetComponent<HorizontalLayoutGroup>();
            dockLayout.spacing = 24;
            dockLayout.childControlWidth = true;
            dockLayout.childControlHeight = true;
            dockLayout.childForceExpandWidth = true;
            dockLayout.childForceExpandHeight = true;
            dockLayout.childAlignment = TextAnchor.LowerCenter;

            Button btnForge = CreateStyledButton("Btn_Forge", dock.transform, "Кузница", _btnStandardSprite, BgObsidian, TextParchment, 28, out TMP_Text forgeBtnTxt);
            SetLocalizedKey(forgeBtnTxt, "ui.menu.forge");
            btnForge.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            Button btnPlay = CreateStyledButton("Btn_Play", dock.transform, "ИГРАТЬ", _btnPrimarySprite, AccentCrimson, TextParchment, 38, out TMP_Text playBtnTxt);
            SetLocalizedKey(playBtnTxt, "ui.menu.play");
            LayoutElement playLe = btnPlay.gameObject.AddComponent<LayoutElement>();
            playLe.flexibleWidth = 1.55f;
            playLe.minHeight = 144f;

            Button btnArenas = CreateStyledButton("Btn_Arenas", dock.transform, "Арены", _btnStandardSprite, BgObsidian, TextParchment, 28, out TMP_Text arenasBtnTxt);
            SetLocalizedKey(arenasBtnTxt, "ui.menu.arenas");
            btnArenas.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            // --- PANEL 2: ARENA SELECT (Redesigned with Ornate Frames & Header/Footer Bars) ---
            GameObject panelArenas = CreatePanel("Panel_ArenaSelect", safeArea.transform, new Color(0.04f, 0.04f, 0.05f, 0.95f));
            StretchFull(panelArenas.GetComponent<RectTransform>());
            if (_bgSubMenu != null)
            {
                GameObject subBg = CreateBackdropImage("BG_Arenas", panelArenas.transform, _bgSubMenu, new Color(0.28f, 0.26f, 0.32f, 1f));
                subBg.GetComponent<Image>().raycastTarget = false;
            }

            GameObject arenaHeader = CreatePanel("ArenaHeaderBar", panelArenas.transform, _headerBarSprite != null ? Color.white : BgObsidian);
            if (_headerBarSprite != null)
            {
                Image img = arenaHeader.GetComponent<Image>();
                img.sprite = _headerBarSprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2f;
            }
            SetRect(arenaHeader.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(20, -96), new Vector2(-20, -16));

            Button btnArenasBack = CreateStyledButton("Btn_ArenasBack", arenaHeader.transform, "Назад", _btnStandardSprite, BgObsidian, TextParchment, 22, out TMP_Text aBackTxt);
            SetLocalizedKey(aBackTxt, "ui.common.back");
            SetRect(btnArenasBack.GetComponent<RectTransform>(), 0, 0.5f, 0, 0.5f, new Vector2(16, -28), new Vector2(176, 28));

            TMP_Text arenasTitle = CreateText("ArenasTitle", arenaHeader.transform, "Карта арен и враги", 32, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left, "ui.arenas.title");
            SetRect(arenasTitle.rectTransform, 0, 0, 0.48f, 1, new Vector2(198, 0), new Vector2(0, 0));

            Button btnAct1 = CreateStyledButton("Btn_Act1", arenaHeader.transform, "Акт I", _pillSprite, AccentCrimson, TextParchment, 22, out TMP_Text act1Txt);
            SetLocalizedKey(act1Txt, "ui.arenas.act1");
            SetRect(btnAct1.GetComponent<RectTransform>(), 0.55f, 0.5f, 0.55f, 0.5f, new Vector2(-145, -26), new Vector2(-8, 26));

            Button btnAct2 = CreateStyledButton("Btn_Act2", arenaHeader.transform, "Акт II", _pillSprite, BgDark, TextParchment, 22, out TMP_Text act2Txt);
            SetLocalizedKey(act2Txt, "ui.arenas.act2");
            SetRect(btnAct2.GetComponent<RectTransform>(), 0.55f, 0.5f, 0.55f, 0.5f, new Vector2(8, -26), new Vector2(145, 26));

            GameObject arenaGoldPill = CreateCurrencyPill("ArenaGoldPill", arenaHeader.transform, "ui.currency.gold", "Золото", AccentGold, _iconGold, out TMP_Text arenaGoldVal);
            SetRect(arenaGoldPill.GetComponent<RectTransform>(), 1, 0.5f, 1, 0.5f, new Vector2(-264, -27), new Vector2(-16, 27));

            // 4 Opponent Cards Row
            GameObject cardRow = new GameObject("OpponentGrid", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            cardRow.transform.SetParent(panelArenas.transform, false);
            SetRect(cardRow.GetComponent<RectTransform>(), 0, 0, 1, 1, new Vector2(24, 186), new Vector2(-24, -172));
            HorizontalLayoutGroup cardLayout = cardRow.GetComponent<HorizontalLayoutGroup>();
            cardLayout.spacing = 22;
            cardLayout.childControlWidth = true;
            cardLayout.childControlHeight = true;
            cardLayout.childForceExpandWidth = true;
            cardLayout.childForceExpandHeight = true;

            var cardSlots = new ArenaSelectView.OpponentCardSlot[4];
            for (int i = 0; i < 4; i++)
            {
                GameObject card = CreatePanel($"OpponentCard_{i + 1}", cardRow.transform, _cardFrameSprite != null ? Color.white : BgPanel);
                Image cardImg = card.GetComponent<Image>();
                if (_cardFrameSprite != null)
                {
                    cardImg.sprite = _cardFrameSprite;
                    cardImg.type = Image.Type.Sliced;
                    cardImg.pixelsPerUnitMultiplier = 2f;
                }
                else
                {
                    AddOutline(card, BorderBronze, 2f);
                }

                Button cardBtn = card.AddComponent<Button>();
                cardBtn.targetGraphic = cardImg;
                card.AddComponent<UIButtonJuice>();

                var portrait = CreatePanel("Portrait", card.transform, Color.white).GetComponent<Image>();
                portrait.sprite = opponents[i].portrait;
                portrait.enabled = portrait.sprite != null;
                portrait.preserveAspect = true;
                portrait.raycastTarget = false;
                SetRect(portrait.rectTransform, 0, 0, 1, 1, new Vector2(12, 198), new Vector2(-12, -64));

                GameObject bossBadge = null;
                if (_iconBoss != null)
                {
                    bossBadge = CreatePanel("BossCrown", card.transform, Color.white);
                    Image bImg = bossBadge.GetComponent<Image>();
                    bImg.sprite = _iconBoss;
                    bImg.preserveAspect = true;
                    bImg.raycastTarget = false;
                    SetRect(bossBadge.GetComponent<RectTransform>(), 0, 1, 0, 1, new Vector2(20, -60), new Vector2(62, -18));
                    bossBadge.SetActive(false);
                }

                TMP_Text cStatus = CreateText("Status", card.transform, "Доступен", 20, FontStyles.Bold, AccentGold, TextAlignmentOptions.Right);
                SetRect(cStatus.rectTransform, 0, 1, 1, 1, new Vector2(72, -56), new Vector2(-24, -22));

                TMP_Text cArena = CreateText("Arena", card.transform, "Арена", 20, FontStyles.Bold, AccentEmber, TextAlignmentOptions.Left);
                SetRect(cArena.rectTransform, 0, 0, 1, 0, new Vector2(24, 160), new Vector2(-24, 194));

                TMP_Text cName = CreateText("Name", card.transform, $"Enemy {i + 1}", 28, FontStyles.Bold, TextParchment, TextAlignmentOptions.TopLeft);
                cName.enableAutoSizing = true;
                cName.fontSizeMin = 18;
                cName.fontSizeMax = 28;
                SetRect(cName.rectTransform, 0, 0, 1, 0, new Vector2(24, 88), new Vector2(-24, 158));

                if (_dividerSprite != null)
                {
                    GameObject cDiv = CreatePanel("CardDivider", card.transform, new Color(1f, 1f, 1f, 0.55f));
                    cDiv.GetComponent<Image>().sprite = _dividerSprite;
                    cDiv.GetComponent<Image>().raycastTarget = false;
                    SetRect(cDiv.GetComponent<RectTransform>(), 0, 0, 1, 0, new Vector2(24, 72), new Vector2(-24, 84));
                }

                TMP_Text cReward = CreateText("Reward", card.transform, "+100 G", 21, FontStyles.Bold, AccentGold, TextAlignmentOptions.Left);
                SetRect(cReward.rectTransform, 0, 0, 1, 0, new Vector2(24, 24), new Vector2(-24, 62));

                cardSlots[i] = new ArenaSelectView.OpponentCardSlot
                {
                    button = cardBtn,
                    borderImage = cardImg,
                    portrait = portrait,
                    bossIcon = bossBadge,
                    arenaLabel = cArena,
                    nameLabel = cName,
                    statusLabel = cStatus,
                    rewardLabel = cReward
                };
            }

            // Detail Footer
            GameObject arenaFooter = CreatePanel("DetailFooter", panelArenas.transform, _footerBarSprite != null ? Color.white : BgPanel);
            if (_footerBarSprite != null)
            {
                Image img = arenaFooter.GetComponent<Image>();
                img.sprite = _footerBarSprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2f;
            }
            else
            {
                AddOutline(arenaFooter, BorderBronze, 2f);
            }
            SetRect(arenaFooter.GetComponent<RectTransform>(), 0, 0, 1, 0, new Vector2(24, 24), new Vector2(-24, 162));

            TMP_Text detailName = CreateText("DetailName", arenaFooter.transform, "1. Одержимый страж", 28, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left);
            SetRect(detailName.rectTransform, 0, 1, 0.65f, 1, new Vector2(28, -64), new Vector2(0, -18));

            TMP_Text detailDesc = CreateText("DetailDesc", arenaFooter.transform, "Описание", 21, FontStyles.Normal, TextMuted, TextAlignmentOptions.Left);
            SetRect(detailDesc.rectTransform, 0, 0, 0.65f, 0, new Vector2(28, 20), new Vector2(0, 68));

            TMP_Text detailReward = CreateText("DetailReward", arenaFooter.transform, "Награда: +100 G", 22, FontStyles.Bold, AccentGold, TextAlignmentOptions.Right);
            SetRect(detailReward.rectTransform, 0.62f, 0.5f, 1, 0.5f, new Vector2(0, -24), new Vector2(-280, 24));

            Button btnStartDuel = CreateStyledButton("Btn_StartDuel", arenaFooter.transform, "В БОЙ", _btnPrimarySprite, AccentCrimson, TextParchment, 28, out TMP_Text startDuelTxt);
            SetLocalizedKey(startDuelTxt, "ui.arenas.fight");
            SetRect(btnStartDuel.GetComponent<RectTransform>(), 1, 0.5f, 1, 0.5f, new Vector2(-254, -44), new Vector2(-24, 44));

            // --- PANEL 3: FORGE (Interactive Cards, Tier Pips, Live Stats, Anvil Sparks) ---
            GameObject panelForge = CreatePanel("Panel_Forge", safeArea.transform, new Color(0.04f, 0.04f, 0.05f, 0.95f));
            StretchFull(panelForge.GetComponent<RectTransform>());
            if (_bgSubMenu != null)
            {
                GameObject subBg = CreateBackdropImage("BG_Forge", panelForge.transform, _bgSubMenu, new Color(0.28f, 0.26f, 0.32f, 1f));
                subBg.GetComponent<Image>().raycastTarget = false;
            }

            GameObject forgeHeader = CreatePanel("ForgeHeaderBar", panelForge.transform, _headerBarSprite != null ? Color.white : BgObsidian);
            if (_headerBarSprite != null)
            {
                Image img = forgeHeader.GetComponent<Image>();
                img.sprite = _headerBarSprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2f;
            }
            SetRect(forgeHeader.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(20, -96), new Vector2(-20, -16));

            Button btnForgeBack = CreateStyledButton("Btn_ForgeBack", forgeHeader.transform, "Назад", _btnStandardSprite, BgObsidian, TextParchment, 22, out TMP_Text fBackTxt);
            SetLocalizedKey(fBackTxt, "ui.common.back");
            SetRect(btnForgeBack.GetComponent<RectTransform>(), 0, 0.5f, 0, 0.5f, new Vector2(16, -28), new Vector2(176, 28));

            TMP_Text forgeTitle = CreateText("ForgeTitle", forgeHeader.transform, "Кузница", 32, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left, "ui.forge.title");
            SetRect(forgeTitle.rectTransform, 0, 0, 0.45f, 1, new Vector2(198, 0), new Vector2(0, 0));

            GameObject forgeGoldPill = CreateCurrencyPill("ForgeGoldPill", forgeHeader.transform, "ui.currency.gold", "Золото", AccentGold, _iconGold, out TMP_Text forgeGoldVal);
            SetRect(forgeGoldPill.GetComponent<RectTransform>(), 1, 0.5f, 1, 0.5f, new Vector2(-520, -27), new Vector2(-276, 27));

            GameObject forgeShardPill = CreateCurrencyPill("ForgeShardPill", forgeHeader.transform, "ui.currency.shards", "Осколки", AccentEmber, _iconShard, out TMP_Text forgeShardVal);
            SetRect(forgeShardPill.GetComponent<RectTransform>(), 1, 0.5f, 1, 0.5f, new Vector2(-260, -27), new Vector2(-16, 27));

            // Knight Stats Summary Bar + Toast Feedback
            GameObject summaryBar = CreatePanel("KnightStatsPill", panelForge.transform, _pillSprite != null ? Color.white : BgObsidian);
            if (_pillSprite != null)
            {
                Image img = summaryBar.GetComponent<Image>();
                img.sprite = _pillSprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2f;
            }
            SetRect(summaryBar.GetComponent<RectTransform>(), 0, 1, 0.62f, 1, new Vector2(24, -156), new Vector2(0, -108));
            TMP_Text statsSummary = CreateText("KnightStatsSummary", summaryBar.transform, "Сводка рыцаря: 100% ATK · 100 HP · +0% Скверна", 21, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left);
            StretchFull(statsSummary.rectTransform, 18);

            TMP_Text forgeToast = CreateText("ForgeFeedbackToast", panelForge.transform, "Закалено!", 24, FontStyles.Bold, AccentGold, TextAlignmentOptions.Right);
            SetRect(forgeToast.rectTransform, 0.62f, 1, 1, 1, new Vector2(12, -156), new Vector2(-206, -108));
            forgeToast.gameObject.SetActive(false);

            // 3 Interactive Forge Cards
            GameObject forgeRow = new GameObject("ForgeGrid", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            forgeRow.transform.SetParent(panelForge.transform, false);
            SetRect(forgeRow.GetComponent<RectTransform>(), 0, 0, 1, 1, new Vector2(24, 174), new Vector2(-24, -172));
            HorizontalLayoutGroup forgeLayout = forgeRow.GetComponent<HorizontalLayoutGroup>();
            forgeLayout.spacing = 24;
            forgeLayout.childControlWidth = true;
            forgeLayout.childControlHeight = true;
            forgeLayout.childForceExpandWidth = true;
            forgeLayout.childForceExpandHeight = true;

            string[] trackIds = { "blade", "armor", "blight" };
            Sprite[] trackIcons = { _iconBlade, _iconArmor, _iconBlight };
            var forgeSlots = new ForgeView.UpgradeCardSlot[3];
            for (int i = 0; i < 3; i++)
            {
                GameObject card = CreatePanel($"ForgeCard_{trackIds[i]}", forgeRow.transform, _cardFrameSprite != null ? Color.white : BgPanel);
                Image cardBg = card.GetComponent<Image>();
                if (_cardFrameSprite != null)
                {
                    cardBg.sprite = _cardFrameSprite;
                    cardBg.type = Image.Type.Sliced;
                    cardBg.pixelsPerUnitMultiplier = 2f;
                }
                else
                {
                    AddOutline(card, BorderBronze, 2f);
                }

                Button selectBtn = card.AddComponent<Button>();
                selectBtn.targetGraphic = cardBg;
                selectBtn.transition = Selectable.Transition.None;

                if (trackIcons[i] != null)
                {
                    GameObject iconGo = CreatePanel("TrackIcon", card.transform, Color.white);
                    Image iconImg = iconGo.GetComponent<Image>();
                    iconImg.sprite = trackIcons[i];
                    iconImg.preserveAspect = true;
                    iconImg.raycastTarget = false;
                    SetRect(iconGo.GetComponent<RectTransform>(), 0, 1, 0, 1, new Vector2(26, -106), new Vector2(106, -26));
                }

                TMP_Text uLvl = CreateText("Level", card.transform, "Уровень 0/3", 22, FontStyles.Bold, AccentGold, TextAlignmentOptions.Right);
                SetRect(uLvl.rectTransform, 0, 1, 1, 1, new Vector2(144, -64), new Vector2(-26, -26));

                // 3 Tier Pips
                GameObject pipsRow = new GameObject("TierPips", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                pipsRow.transform.SetParent(card.transform, false);
                SetRect(pipsRow.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(144, -96), new Vector2(-26, -78));
                HorizontalLayoutGroup pipsHlg = pipsRow.GetComponent<HorizontalLayoutGroup>();
                pipsHlg.spacing = 10;
                pipsHlg.childControlWidth = true;
                pipsHlg.childControlHeight = true;
                pipsHlg.childForceExpandWidth = true;
                pipsHlg.childForceExpandHeight = true;
                Image[] pips = new Image[3];
                for (int p = 0; p < 3; p++)
                {
                    GameObject pip = CreatePanel($"Pip_{p}", pipsRow.transform, BgDark);
                    AddOutline(pip, BorderBronze, 1f);
                    pips[p] = pip.GetComponent<Image>();
                }

                TMP_Text uTitle = CreateText("Title", card.transform, trackIds[i], 30, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left);
                SetRect(uTitle.rectTransform, 0, 1, 1, 1, new Vector2(26, -236), new Vector2(-26, -190));

                TMP_Text uDesc = CreateText("Desc", card.transform, "Bonus", 21, FontStyles.Normal, TextMuted, TextAlignmentOptions.TopLeft);
                SetRect(uDesc.rectTransform, 0, 1, 1, 1, new Vector2(26, -300), new Vector2(-26, -238));

                TMP_Text uDelta = CreateText("StatDelta", card.transform, "+0% -> +5%", 21, FontStyles.Bold, AccentEmber, TextAlignmentOptions.Left);
                SetRect(uDelta.rectTransform, 0, 0, 1, 0, new Vector2(26, 114), new Vector2(-26, 152));

                Button uBtn = CreateStyledButton("Btn_Upgrade", card.transform, "Закалить", _btnPrimarySprite, AccentCrimson, TextParchment, 24, out TMP_Text uBtnTxt);
                SetRect(uBtn.GetComponent<RectTransform>(), 0, 0, 1, 0, new Vector2(26, 26), new Vector2(-26, 102));

                forgeSlots[i] = new ForgeView.UpgradeCardSlot
                {
                    trackId = trackIds[i],
                    cardRoot = card.GetComponent<RectTransform>(),
                    cardBackground = cardBg,
                    selectButton = selectBtn,
                    tierPips = pips,
                    titleLabel = uTitle,
                    descLabel = uDesc,
                    statDeltaLabel = uDelta,
                    levelLabel = uLvl,
                    buttonLabel = uBtnTxt,
                    upgradeButton = uBtn
                };
            }

            // Order's Cache (Rewarded Ad Banner)
            GameObject adBanner = CreatePanel("AdChestBanner", panelForge.transform, _footerBarSprite != null ? Color.white : BgPanel);
            if (_footerBarSprite != null)
            {
                Image img = adBanner.GetComponent<Image>();
                img.sprite = _footerBarSprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2f;
            }
            else
            {
                AddOutline(adBanner, BorderBronze, 2f);
            }
            SetRect(adBanner.GetComponent<RectTransform>(), 0, 0, 1, 0, new Vector2(24, 24), new Vector2(-24, 150));

            if (_iconChest != null)
            {
                GameObject chestIcon = CreatePanel("ChestIcon", adBanner.transform, Color.white);
                chestIcon.GetComponent<Image>().sprite = _iconChest;
                chestIcon.GetComponent<Image>().preserveAspect = true;
                chestIcon.GetComponent<Image>().raycastTarget = false;
                SetRect(chestIcon.GetComponent<RectTransform>(), 0, 0.5f, 0, 0.5f, new Vector2(24, -40), new Vector2(104, 40));
            }

            TMP_Text chestTitle = CreateText("ChestTitle", adBanner.transform, "Тайник Ордена", 26, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left, "ui.forge.chest_title");
            SetRect(chestTitle.rectTransform, 0, 1, 0.72f, 1, new Vector2(124, -56), new Vector2(0, -16));

            TMP_Text chestDesc = CreateText("ChestDesc", adBanner.transform, "Посмотри короткий ролик, чтобы открыть тайник ордена (+5 осколков)", 20, FontStyles.Normal, TextMuted, TextAlignmentOptions.Left, "ui.forge.chest_desc");
            SetRect(chestDesc.rectTransform, 0, 0, 0.72f, 0, new Vector2(124, 18), new Vector2(0, 62));

            Button btnAdChest = CreateStyledButton("Btn_AdShardChest", adBanner.transform, "Открыть (+5)", _btnStandardSprite, BgObsidian, TextParchment, 22, out TMP_Text adChestTxt);
            SetRect(btnAdChest.GetComponent<RectTransform>(), 1, 0.5f, 1, 0.5f, new Vector2(-264, -40), new Vector2(-24, 40));

            // Shared Modal_Settings + FPS Overlay
            GameObject settingsObj = (GameObject)PrefabUtility.InstantiatePrefab(settingsPrefab, safeArea.transform);
            settingsObj.name = "Modal_Settings";
            SettingsModalView settingsModal = settingsObj.GetComponent<SettingsModalView>();

            CreateFpsOverlay(safeArea.transform, 1f, 1f, new Vector2(-190, -148), new Vector2(-24, -102));

            // Wire Controllers
            UINavigationController nav = canvasGo.AddComponent<UINavigationController>();
            nav.Configure(panelMain, panelArenas, panelForge, settingsModal,
                new[] { mainGoldVal, arenaGoldVal, forgeGoldVal },
                new[] { mainShardVal, forgeShardVal });
            EditorUtility.SetDirty(nav);

            MainMenuView mainView = panelMain.AddComponent<MainMenuView>();
            mainView.Configure(nav, btnForge, btnPlay, btnArenas, btnOptions, nextOppTxt);
            EditorUtility.SetDirty(mainView);

            ArenaSelectView arenaView = panelArenas.AddComponent<ArenaSelectView>();
            arenaView.Configure(nav, btnArenasBack, btnAct1, btnAct2, cardSlots, detailName, detailDesc, detailReward, btnStartDuel, _cardFrameSprite, _cardSelectedSprite, _cardBossSprite);
            EditorUtility.SetDirty(arenaView);

            ForgeView forgeView = panelForge.AddComponent<ForgeView>();
            forgeView.Configure(nav, btnForgeBack, forgeSlots, btnAdChest, adChestTxt, statsSummary, forgeToast, _cardFrameSprite, _cardSelectedSprite, _emberSprite);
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
            hudGo.GetComponent<Image>().raycastTarget = false;
            StretchFull(hudGo.GetComponent<RectTransform>());

            // Player Bars (Top Left)
            GameObject pBox = CreatePanel("PlayerBars", hudGo.transform, BgObsidian);
            AddOutline(pBox, BorderMuted, 1.5f);
            SetRect(pBox.GetComponent<RectTransform>(), 0f, 1f, 0.39f, 1f, new Vector2(20, -156), new Vector2(-8, -16));

            TMP_Text pTitle = CreateText("PlayerName", pBox.transform, "Рыцарь Ордена", 22, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left, "ui.combat.player");
            SetRect(pTitle.rectTransform, 0, 1, 0.6f, 1, new Vector2(18, -42), new Vector2(0, -10));
            TMP_Text pHpTxt = CreateText("PlayerHpText", pBox.transform, "100 / 100", 20, FontStyles.Bold, TextParchment, TextAlignmentOptions.Right);
            SetRect(pHpTxt.rectTransform, 0.55f, 1, 1, 1, new Vector2(0, -42), new Vector2(-18, -10));

            CreateProgressBar("PlayerHpBar", pBox.transform, AccentCrimson, new Color(0.92f, 0.89f, 0.82f, 0.5f), true, out Image pHpFill, out Image pHpTrail);
            SetRect(pHpFill.transform.parent.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(18, -78), new Vector2(-18, -48));

            TMP_Text blightLbl = CreateText("BlightLabel", pBox.transform, "Скверна", 18, FontStyles.Bold, AccentEmber, TextAlignmentOptions.Left, "ui.combat.blight");
            SetRect(blightLbl.rectTransform, 0, 0, 0, 0, new Vector2(18, 12), new Vector2(150, 42));
            CreateProgressBar("BlightBar", pBox.transform, AccentEmber, new Color(0, 0, 0, 0), true, out Image blightFill, out _);
            SetRect(blightFill.transform.parent.GetComponent<RectTransform>(), 0, 0, 1, 0, new Vector2(160, 18), new Vector2(-84, 36));
            TMP_Text blightPct = CreateText("BlightPct", pBox.transform, "40%", 18, FontStyles.Bold, AccentEmber, TextAlignmentOptions.Right);
            SetRect(blightPct.rectTransform, 1, 0, 1, 0, new Vector2(-78, 12), new Vector2(-18, 42));

            // Center Timer, Round Dots, Pause
            GameObject cBox = CreatePanel("CenterInfo", hudGo.transform, BgObsidian);
            AddOutline(cBox, BorderBronze, 1.5f);
            SetRect(cBox.GetComponent<RectTransform>(), 0.40f, 1f, 0.60f, 1f, new Vector2(0, -78), new Vector2(0, -16));

            Image[] pDots = new Image[2];
            Image[] eDots = new Image[2];
            for (int i = 0; i < 2; i++)
            {
                pDots[i] = CreateDot($"PDot_{i}", cBox.transform, new Vector2(-120 + i * 28, 0));
                eDots[i] = CreateDot($"EDot_{i}", cBox.transform, new Vector2(92 + i * 28, 0));
            }
            TMP_Text timerTxt = CreateText("Timer", cBox.transform, "90", 28, FontStyles.Bold, TextParchment, TextAlignmentOptions.Center);
            SetRect(timerTxt.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(-45, -24), new Vector2(45, 24));

            Button btnPause = CreateStyledButton("Btn_Pause", hudGo.transform, "Пауза", _pillSprite, BgObsidian, TextParchment, 23, out TMP_Text pauseTxt);
            SetLocalizedKey(pauseTxt, "ui.combat.pause");
            SetRect(btnPause.GetComponent<RectTransform>(), 0.43f, 1f, 0.57f, 1f, new Vector2(0, -152), new Vector2(0, -88));

            // Enemy Bars (Top Right)
            GameObject eBox = CreatePanel("EnemyBars", hudGo.transform, BgObsidian);
            AddOutline(eBox, BorderMuted, 1.5f);
            SetRect(eBox.GetComponent<RectTransform>(), 0.61f, 1f, 1f, 1f, new Vector2(8, -156), new Vector2(-20, -16));

            TMP_Text eHpTxt = CreateText("EnemyHpText", eBox.transform, "100 / 100", 20, FontStyles.Bold, TextParchment, TextAlignmentOptions.Left);
            SetRect(eHpTxt.rectTransform, 0, 1, 0.4f, 1, new Vector2(18, -42), new Vector2(0, -10));
            TMP_Text eNameTxt = CreateText("EnemyName", eBox.transform, "Одержимый страж", 22, FontStyles.Bold, TextParchment, TextAlignmentOptions.Right);
            SetRect(eNameTxt.rectTransform, 0.35f, 1, 1, 1, new Vector2(0, -42), new Vector2(-18, -10));

            CreateProgressBar("EnemyHpBar", eBox.transform, AccentCrimson, new Color(0.92f, 0.89f, 0.82f, 0.5f), false, out Image eHpFill, out Image eHpTrail);
            SetRect(eHpFill.transform.parent.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(18, -78), new Vector2(-18, -48));

            TMP_Text arenaTxt = CreateText("ArenaName", eBox.transform, "Заброшенный тракт", 18, FontStyles.Normal, TextMuted, TextAlignmentOptions.Left);
            SetRect(arenaTxt.rectTransform, 0, 0, 0.7f, 0, new Vector2(18, 12), new Vector2(0, 42));

            GameObject phase2Badge = CreatePanel("BossPhase2Badge", eBox.transform, AccentCrimson);
            SetRect(phase2Badge.GetComponent<RectTransform>(), 1, 0, 1, 0, new Vector2(-150, 10), new Vector2(-18, 42));
            TMP_Text p2Txt = CreateText("Phase2Text", phase2Badge.transform, "ФАЗА II", 16, FontStyles.Bold, TextParchment, TextAlignmentOptions.Center, "ui.combat.phase2");
            StretchFull(p2Txt.rectTransform);
            phase2Badge.SetActive(false);

            // Touch Controls Bottom Left & Bottom Right (Enlarged for mobile thumb comfort)
            Button btnLeft = CreateStyledButton("Btn_Left", hudGo.transform, "<", _btnStandardSprite, BgObsidian, TextParchment, 44, out _);
            SetRect(btnLeft.GetComponent<RectTransform>(), 0, 0, 0, 0, new Vector2(28, 28), new Vector2(182, 182));

            Button btnRight = CreateStyledButton("Btn_Right", hudGo.transform, ">", _btnStandardSprite, BgObsidian, TextParchment, 44, out _);
            SetRect(btnRight.GetComponent<RectTransform>(), 0, 0, 0, 0, new Vector2(202, 28), new Vector2(356, 182));

            Button btnBlock = CreateStyledButton("Btn_Block", hudGo.transform, "Блок", _btnStandardSprite, BgObsidian, TextParchment, 25, out TMP_Text blockTxt);
            SetLocalizedKey(blockTxt, "ui.combat.block");
            SetRect(btnBlock.GetComponent<RectTransform>(), 1, 0, 1, 0, new Vector2(-726, 28), new Vector2(-558, 182));

            Button btnLight = CreateStyledButton("Btn_Light", hudGo.transform, "Быстрый", _btnStandardSprite, BgPanel, TextParchment, 25, out TMP_Text lightTxt);
            SetLocalizedKey(lightTxt, "ui.combat.light");
            SetRect(btnLight.GetComponent<RectTransform>(), 1, 0, 1, 0, new Vector2(-542, 28), new Vector2(-374, 182));

            Button btnHeavy = CreateStyledButton("Btn_Heavy", hudGo.transform, "Тяжёлый", _btnPrimarySprite, new Color(0.32f, 0.10f, 0.12f, 0.95f), TextParchment, 25, out TMP_Text heavyTxt);
            SetLocalizedKey(heavyTxt, "ui.combat.heavy");
            SetRect(btnHeavy.GetComponent<RectTransform>(), 1, 0, 1, 0, new Vector2(-358, 28), new Vector2(-190, 182));

            Button btnDark = CreateStyledButton("Btn_DarkStrike", hudGo.transform, "Тёмный удар", _btnPrimarySprite, AccentEmber, TextParchment, 23, out TMP_Text darkTxt);
            SetLocalizedKey(darkTxt, "ui.combat.dark");
            SetRect(btnDark.GetComponent<RectTransform>(), 1, 0, 1, 0, new Vector2(-174, 28), new Vector2(-18, 182));

            // --- MODAL PAUSE ---
            GameObject pauseObj = CreatePanel("Modal_Pause", safeArea.transform, new Color(0, 0, 0, 0.78f));
            StretchFull(pauseObj.GetComponent<RectTransform>());
            GameObject pauseBox = CreatePanel("PauseBox", pauseObj.transform, _cardFrameSprite != null ? Color.white : BgPanel);
            if (_cardFrameSprite != null)
            {
                Image img = pauseBox.GetComponent<Image>();
                img.sprite = _cardFrameSprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2f;
            }
            else
            {
                AddOutline(pauseBox, BorderBronze, 2f);
            }
            SetAnchoredSize(pauseBox.GetComponent<RectTransform>(), 480, 480);

            TMP_Text pauseTitle = CreateText("Title", pauseBox.transform, "ПАУЗА", 36, FontStyles.Bold, TextParchment, TextAlignmentOptions.Center, "ui.pause.title");
            SetRect(pauseTitle.rectTransform, 0, 1, 1, 1, new Vector2(20, -84), new Vector2(-20, -24));

            Button pResume = CreateStyledButton("Btn_Resume", pauseBox.transform, "Продолжить", _btnPrimarySprite, AccentCrimson, TextParchment, 24, out TMP_Text pResTxt);
            SetLocalizedKey(pResTxt, "ui.pause.resume");
            SetRect(pResume.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(40, -172), new Vector2(-40, -104));

            Button pRestart = CreateStyledButton("Btn_Restart", pauseBox.transform, "Заново", _btnStandardSprite, BgObsidian, TextParchment, 22, out TMP_Text pRstTxt);
            SetLocalizedKey(pRstTxt, "ui.pause.restart");
            SetRect(pRestart.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(40, -258), new Vector2(-40, -190));

            Button pSettings = CreateStyledButton("Btn_Settings", pauseBox.transform, "Настройки", _btnStandardSprite, BgObsidian, TextParchment, 22, out TMP_Text pSetTxt);
            SetLocalizedKey(pSetTxt, "ui.pause.settings");
            SetRect(pSettings.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(40, -344), new Vector2(-40, -276));

            Button pExit = CreateStyledButton("Btn_Exit", pauseBox.transform, "В меню", _btnStandardSprite, BgDark, TextMuted, 22, out TMP_Text pExitTxt);
            SetLocalizedKey(pExitTxt, "ui.pause.exit");
            SetRect(pExit.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(40, -430), new Vector2(-40, -362));

            // --- MODAL SETTINGS (Prefab Instance) ---
            GameObject settingsObj = (GameObject)PrefabUtility.InstantiatePrefab(settingsPrefab, safeArea.transform);
            settingsObj.name = "Modal_Settings";
            SettingsModalView settingsModal = settingsObj.GetComponent<SettingsModalView>();

            // --- MODAL RESULT ---
            GameObject resultObj = CreatePanel("Modal_Result", safeArea.transform, new Color(0, 0, 0, 0.80f));
            StretchFull(resultObj.GetComponent<RectTransform>());
            GameObject resultBox = CreatePanel("ResultBox", resultObj.transform, _cardFrameSprite != null ? Color.white : BgPanel);
            if (_cardFrameSprite != null)
            {
                Image img = resultBox.GetComponent<Image>();
                img.sprite = _cardFrameSprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2f;
            }
            else
            {
                AddOutline(resultBox, BorderBronze, 2f);
            }
            SetAnchoredSize(resultBox.GetComponent<RectTransform>(), 660, 440);

            TMP_Text rTitle = CreateText("Title", resultBox.transform, "ПОБЕДА", 42, FontStyles.Bold, AccentGold, TextAlignmentOptions.Center);
            SetRect(rTitle.rectTransform, 0, 1, 1, 1, new Vector2(24, -92), new Vector2(-24, -24));

            TMP_Text rReward = CreateText("RewardSummary", resultBox.transform, "+100 G", 24, FontStyles.Bold, TextParchment, TextAlignmentOptions.Center);
            SetRect(rReward.rectTransform, 0, 1, 1, 1, new Vector2(24, -160), new Vector2(-24, -104));

            Button rAdBtn = CreateStyledButton("Btn_ResultAd", resultBox.transform, "Удвоить награду (×2 Золото)", _btnStandardSprite, new Color(0.55f, 0.43f, 0.27f, 0.45f), TextParchment, 22, out TMP_Text rAdTxt);
            SetRect(rAdBtn.GetComponent<RectTransform>(), 0, 1, 1, 1, new Vector2(48, -264), new Vector2(-48, -186));

            GameObject rRow = new GameObject("ResultActions", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rRow.transform.SetParent(resultBox.transform, false);
            SetRect(rRow.GetComponent<RectTransform>(), 0, 0, 1, 0, new Vector2(32, 32), new Vector2(-32, 110));
            HorizontalLayoutGroup rLayout = rRow.GetComponent<HorizontalLayoutGroup>();
            rLayout.spacing = 16;
            rLayout.childControlWidth = true;
            rLayout.childControlHeight = true;
            rLayout.childForceExpandWidth = true;
            rLayout.childForceExpandHeight = true;

            Button rArenas = CreateStyledButton("Btn_ResultArenas", rRow.transform, "Арены", _btnStandardSprite, BgObsidian, TextParchment, 22, out TMP_Text rArenasTxt);
            SetLocalizedKey(rArenasTxt, "ui.menu.arenas");

            Button rForge = CreateStyledButton("Btn_ResultForge", rRow.transform, "Кузница", _btnStandardSprite, BgObsidian, TextParchment, 22, out TMP_Text rForgeTxt);
            SetLocalizedKey(rForgeTxt, "ui.menu.forge");

            Button rPrimary = CreateStyledButton("Btn_ResultPrimary", rRow.transform, "Следующий", _btnPrimarySprite, AccentCrimson, TextParchment, 24, out TMP_Text rPrimTxt);

            // FPS Counter Overlay in Duel Scene (bottom center between touch controls)
            CreateFpsOverlay(safeArea.transform, 0.5f, 0f, new Vector2(-80, 28), new Vector2(80, 72));

            // Wire Duel Controllers
            PauseModalView pauseView = pauseObj.AddComponent<PauseModalView>();
            pauseView.Configure(pResume, pRestart, pSettings, pExit, settingsModal);
            EditorUtility.SetDirty(pauseView);
            pauseObj.SetActive(false);

            CombatHUDController hud = hudGo.AddComponent<CombatHUDController>();
            ResultModalView resultView = resultObj.AddComponent<ResultModalView>();

            hud.Configure(
                pHpFill, pHpTrail, pHpTxt, blightFill, blightPct,
                timerTxt, pDots, eDots, btnPause,
                eNameTxt, arenaTxt, eHpFill, eHpTrail, eHpTxt, phase2Badge,
                btnLeft, btnRight, btnBlock, btnLight, btnHeavy, btnDark,
                pauseView, resultView);
            EditorUtility.SetDirty(hud);

            resultView.Configure(rTitle, rReward, rAdBtn, rAdTxt, rPrimary, rPrimTxt, rForge, rArenas, hud);
            EditorUtility.SetDirty(resultView);
            resultObj.SetActive(false);

            EditorSceneManager.SaveScene(scene, "Assets/_Game/Scenes/Scene_Duel.unity");
        }

        private static AudioClip LoadAudioClipByStem(string folder, string stem)
        {
            foreach (string ext in new[] { ".ogg", ".wav", ".mp3" })
            {
                string path = $"{folder}/{stem}{ext}";
                if (File.Exists(path))
                {
                    return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                }
            }
            return null;
        }

        private static void CreateFpsOverlay(Transform parent, float anchorX, float anchorY, Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject fpsPill = CreatePanel("FpsCounterOverlay", parent, _pillSprite != null ? Color.white : BgObsidian);
            Image img = fpsPill.GetComponent<Image>();
            if (_pillSprite != null)
            {
                img.sprite = _pillSprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2f;
            }
            else
            {
                AddOutline(fpsPill, BorderBronze, 1f);
            }
            img.raycastTarget = false;
            SetRect(fpsPill.GetComponent<RectTransform>(), anchorX, anchorY, anchorX, anchorY, offsetMin, offsetMax);

            TMP_Text fpsText = CreateText("FpsText", fpsPill.transform, "60 FPS", 18, FontStyles.Bold, AccentGold, TextAlignmentOptions.Center);
            fpsText.raycastTarget = false;
            StretchFull(fpsText.rectTransform, 6);

            FpsCounterOverlay overlay = fpsPill.AddComponent<FpsCounterOverlay>();
            overlay.Configure(fpsText, fpsPill);
            EditorUtility.SetDirty(overlay);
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

        private static GameObject CreateCurrencyPill(string name, Transform parent, string key, string defaultLabel, Color accent, Sprite iconSprite, out TMP_Text valueText)
        {
            GameObject pill = CreatePanel(name, parent, _pillSprite != null ? Color.white : BgObsidian);
            Image img = pill.GetComponent<Image>();
            if (_pillSprite != null)
            {
                img.sprite = _pillSprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2f;
            }
            else
            {
                AddOutline(pill, BorderBronze, 1.5f);
            }

            float labelLeft = 18f;
            if (iconSprite != null)
            {
                GameObject iconGo = CreatePanel("Icon", pill.transform, Color.white);
                Image iconImg = iconGo.GetComponent<Image>();
                iconImg.sprite = iconSprite;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                SetRect(iconGo.GetComponent<RectTransform>(), 0, 0.5f, 0, 0.5f, new Vector2(16, -15), new Vector2(46, 15));
                labelLeft = 54f;
            }

            TMP_Text lbl = CreateText("Label", pill.transform, defaultLabel, 19, FontStyles.Normal, accent, TextAlignmentOptions.Left, key);
            SetRect(lbl.rectTransform, 0, 0, 0.65f, 1, new Vector2(labelLeft, 0), new Vector2(0, 0));

            valueText = CreateText("Value", pill.transform, "150", 22, FontStyles.Bold, TextParchment, TextAlignmentOptions.Right);
            SetRect(valueText.rectTransform, 0.58f, 0, 1, 1, new Vector2(0, 0), new Vector2(-18, 0));
            return pill;
        }

        private static GameObject CreateBackdropImage(string name, Transform parent, Sprite sprite, Color tint)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
            go.transform.SetParent(parent, false);
            StretchFull(go.GetComponent<RectTransform>());
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = tint;
            AspectRatioFitter fitter = go.GetComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = 16f / 9f;
            return go;
        }

        private static Button CreateStyledButton(string name, Transform parent, string text, Sprite sprite, Color fallbackBg, Color textColor, float fontSize, out TMP_Text tmpText)
        {
            Color bg = sprite != null ? Color.white : fallbackBg;
            Button btn = CreateButton(name, parent, text, bg, textColor, fontSize, out tmpText);
            Image img = btn.GetComponent<Image>();
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2f;
            }
            else
            {
                AddOutline(btn.gameObject, BorderBronze, 1.5f);
            }
            btn.gameObject.AddComponent<UIButtonJuice>();
            return btn;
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
            float left = offsetMin.x;
            float right = offsetMax.x;
            float bottom = offsetMin.y;
            float top = offsetMax.y;
            if (Mathf.Approximately(minX, maxX) && left > right) (left, right) = (right, left);
            if (Mathf.Approximately(minY, maxY) && bottom > top) (bottom, top) = (top, bottom);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(right, top);
        }
    }
}
