# Silent Blade — Shards of the Black Order

2D dark-fantasy mobile fighting game for Android (Landscape, 30+ FPS) built by **Blade Studio** (`CSS4008 · ENG-1`).

## Tech Stack & Requirements
- **Engine:** Unity `6000.6.7f1` (URP + uGUI / TextMeshPro + Input System)
- **Target Platform:** Android (`com.bladestudio.silentblade`), Landscape orientation, target `30+ FPS`
- **Reference UI Resolution:** `1920 × 1080` (`CanvasScaler` Match `0.5`) + `SafeAreaFitter`

## Team & Ownership
| Member | GitHub | Owned System | Primary Folders |
|---|---|---|---|
| **Sailaubekov Yelnur** (Captain / Lead) | `Yelnurstt` | Player + Controls, hitboxes, camera, game feel, Android signed build | `Scripts/Player/`, `Prefabs/Player/` |
| **Zhuzbai Damir** | `darius587` | Enemies + AI FSM (`Patrol -> Chase -> Attack -> Block`), 2-phase bosses, arenas | `Scripts/Enemies/`, `Data/Opponents/` |
| **Kadyrov Rassul** | `EmptinessShine` | Sound + UI + Languages (`kz` / `ru` / `en`), resilient saves, AdMob test hook | `Scripts/UI/`, `Scripts/Audio/`, `Scripts/Localization/`, `Scripts/Save/`, `Scripts/Ads/` |

## Architecture & Decoupling
- `CombatEvents` (`Assets/_Game/Scripts/Core/CombatEvents.cs`): static C# event bus separating gameplay (`Player` / `Enemy AI`) from `CombatHUDController` and `AudioManager`.
- `OpponentData` & `UpgradeConfig` (`ScriptableObject` in `Assets/_Game/Data/`): all opponent stats, AI FSM parameters, and Forge upgrade curves are data-driven.
- `SaveManager`: local JSON persistence in `Application.persistentDataPath` with `.bak` backup and corruption fallback.
- `AdMobTestRewardedService` uses Google Mobile Ads for Unity 11.7.0. Only the SDK reward callback grants a bonus. The service preloads the next ad after dismissal and retries failed loads with a delay of 2–60 seconds, including when gameplay is paused.

## Android rewarded ads (test only)
- Open the project with an internet connection so Unity can restore the plugin from OpenUPM and its dependency manager from the Unity registry. Allow Android dependency resolution before building.
- The Google [sample app ID](https://developers.google.com/admob/android/quick-start) is `ca-app-pub-3940256099942544~3347511713`. The [Android test rewarded unit](https://developers.google.com/admob/unity/rewarded) is `ca-app-pub-3940256099942544/5224354917`. Keep both demo IDs for the exam.
- Start from `Scene_MainMenu` so the persistent service initializes. The Editor uses Google's preview. On Android, verify the test ad indicator. Check +5 shards in the Forge, one extra gold payout after victory, and one 40% HP revive after defeat. Closing before earning the reward should grant nothing.
- With no ad loaded, the three offers are disabled. Disconnect before launch and reconnect to check recovery. Test the next offer after dismissal to verify reloading.
- `LocalizationManager` (`Assets/_Game/Resources/Localization/ui_strings.json`): live `ҚАЗ / РУС / ENG` switching inside `Modal_Settings` with `NotoSans` (Latin + Cyrillic + Kazakh) and `Cinzel-Bold` display title typography.
- `AudioManager`: event-driven menu/duel music and combat/UI SFX using curated `CC0 1.0` OpenGameArt clips.
- `MenuEmberField`, `UIButtonJuice`, `FpsCounterOverlay`: animated fire/ash menu ambience, tactile button feedback, and a Settings-toggled FPS counter persisted via `SaveManager`.

## Project Structure (`Assets/_Game/`)
- `Art/Fonts/` & `Art/UI/` — `NotoSans` (Latin + Cyrillic + Kazakh) + `Cinzel-Bold` display typography, `2560×1440` key art backgrounds, crisp 2× 9-slice frames (`pixelsPerUnitMultiplier = 2f`), UI icons, and ember/ash sprites
- `Audio/Music/` & `Audio/SFX/` — background loops and combat/UI sound effects
- `Data/Opponents/` & `Data/Forge/` — `ScriptableObject` balance assets
- `Prefabs/UI/` — shared UI prefabs (`Modal_Settings`)
- `Resources/Localization/` — `ui_strings.json` (`kz`, `ru`, `en`)
- `Resources/Arenas/` — four duel backgrounds selected by `OpponentData.arenaKey`. Direct play in `Scene_Duel` defaults to Forsaken Road. Keep the walking line 30% up from the bottom of each centred sprite. `DuelBootstrap` aligns it to `groundY` and preserves the side colliders.
- `Scenes/` — `Scene_MainMenu.unity`, `Scene_Duel.unity`
- `Scripts/` — `Core`, `Data`, `Localization`, `Save`, `Audio`, `Ads`, `UI`, `Editor`

## Running & Rebuilding UI Scenes
- Open the project in Unity `6000.6.7f1`, open `Assets/_Game/Scenes/Scene_MainMenu.unity`, and press **Play** (recommended Simulator / Game View resolution: `1920×1080` Landscape at `1x` scale).
- If UI scripts, localization strings, or audio assets change, regenerate scenes/prefabs via **`Silent Blade → Build UI Scenes & Data Assets`**.

## Android Release Build
1. **Silent Blade → Android → 1. Apply Release Settings** (IL2CPP, ARM64, min SDK 26, version `1.0.0`, app icon `Art/AppIcon/AppIcon_1024.png`).
2. **Project Settings → Player → Android → Publishing Settings → Keystore Manager**: create or pick the team keystore and type its passwords. The keystore lives outside the repository and is never committed.
3. **Silent Blade → Android → 2. Build Signed APK** for phones and **3. Build Signed AAB** for the store. Output: `Builds/Android/`.

## Privacy
Privacy policy: [`PRIVACY.md`](PRIVACY.md). Progress stays on the device; rewarded ads come from Google AdMob test units, which may collect the advertising ID.

## Git Workflow
- Work on feature branches (`chore/...`, `feat/...`) and merge into `main` via Pull Requests.
- Never commit `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `*.apk`, `*.aab`, or `*.keystore` / `*.jks`.

## Asset Licenses
| Asset | Type | Source / Author | License |
|---|---|---|---|
| `Assets/TextMesh Pro/Fonts/LiberationSans.ttf` | Font | Unity TMP Essential Resources | SIL OFL 1.1 |
| `Assets/_Game/Art/Fonts/NotoSans-Regular.ttf`, `NotoSans-Bold.ttf` | Font (Latin + Cyrillic + Kazakh) | Google Noto Fonts (`notofonts`) | SIL OFL 1.1 |
| `Assets/_Game/Art/Fonts/Cinzel-Bold.ttf` | Display title font (`SILENT BLADE`) | Google Fonts (`NDISCOVER/Cinzel`) | SIL OFL 1.1 |
| `Assets/_Game/Art/UI/BG_MainMenu.jpg`, `BG_SubMenu.jpg` | Main Menu & Hub `2560×1440` 16:9 key art | AI-generated (`Blade Studio`) | CC0 / Project Asset |
| `Assets/_Game/Resources/Arenas/BG_*.png` | Forsaken Road, Plague Bastion, Ashen Crypt, Throne Hall | AI-generated (OpenAI ImageGen) | Project Asset |
| `Assets/_Game/Art/UI/UI_*.png` (13 sprites) | 9-slice ornate buttons, cards, header/footer bars, pills, divider, vignette, fire/ash particles | Procedural Pillow synthesis (`Blade Studio`) | CC0 1.0 |
| `Assets/_Game/Art/UI/Icon_*.png` (7 icons) | 256×256 vector-style UI icons (`Blade`, `Armor`, `Blight`, `Gold`, `Shard`, `Boss`, `Chest`) | Procedural Pillow synthesis (`Blade Studio`) | CC0 1.0 |
| `Assets/_Game/Audio/Music/Music_Menu.ogg` | Menu dark ambient music (`the_ritual_0.ogg`) | ShadowTrait (`OpenGameArt.org`) | CC0 1.0 |
| `Assets/_Game/Audio/Music/Music_Duel.ogg` | Combat battle music (`the_final_battle.ogg`) | OpenGameArt.org | CC0 1.0 |
| `Assets/_Game/Audio/SFX/SFX_Click.wav`, `SFX_Upgrade.wav`, `SFX_DarkStrike.wav` | RPG interface, anvil ring, dark magic SFX | HaelDB — *RPG Sound Pack* (`OpenGameArt.org`) | CC0 1.0 |
| `Assets/_Game/Audio/SFX/SFX_Hit_Light.ogg`, `SFX_Hit_Heavy.ogg`, `SFX_Block.ogg` | Sword swings and steel-on-steel clashes | StarNinjas / MedicineStorm (`OpenGameArt.org`) | CC0 1.0 |
| `Assets/_Game/Audio/SFX/SFX_Victory.wav`, `SFX_Defeat.wav` | Chime & heavy impact gong (`bing1.wav`, `bong1.wav`) | Hazmat Harry — *Metal Impact Sounds* (`OpenGameArt.org`) | CC0 1.0 |
| `Assets/_Game/Art/Characters/Hero/Frames/`, `Weapons/`, `Shields/` | Hero animation frames (armors 0–2; armor 3 reuses armor 2), swords and shields | Hero designed by Yelnur (`Blade Studio`); animation strips generated with Google Gemini, cut by `Tools/HeroArt/cut_frames.py` | Project Asset |
| `Assets/_Game/Art/Characters/Enemies/` | Eight enemies as modular rig sprites | AI-generated by Damir (`Blade Studio`) from the prompts in `Tools/EnemyArt/*.prompt.txt`, cut by `Cut-Enemy.ps1` | Project Asset |
| `Assets/_Game/Art/AppIcon/AppIcon_1024.png` | App icon | Composed from `BG_MainMenu.jpg` and the hero art (`Blade Studio`) | Project Asset |
