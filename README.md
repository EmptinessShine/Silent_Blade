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
- `AdMobTestRewardedService`: uses official Google AdMob Android Rewarded Test Unit ID (`ca-app-pub-3940256099942544/5224354917`), granting bonuses strictly inside the reward callback.

## Project Structure (`Assets/_Game/`)
- `Art/Fonts/` — UI fonts with full Cyrillic + Kazakh glyph coverage
- `Audio/Music/` & `Audio/SFX/` — background loops and combat/UI sound effects
- `Data/Opponents/` & `Data/Forge/` — `ScriptableObject` balance assets
- `Prefabs/UI/` — shared UI prefabs (`Modal_Settings`)
- `Resources/Localization/` — `ui_strings.json` (`kz`, `ru`, `en`)
- `Scenes/` — `Scene_MainMenu.unity`, `Scene_Duel.unity`
- `Scripts/` — `Core`, `Data`, `Localization`, `Save`, `Audio`, `Ads`, `UI`, `Editor`

## Git Workflow
- Work on feature branches (`chore/...`, `feat/...`) and merge into `main` via Pull Requests.
- Never commit `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `*.apk`, `*.aab`, or `*.keystore` / `*.jks`.

## Asset Licenses
| Asset | Type | Source / Author | License |
|---|---|---|---|
| `Assets/TextMesh Pro/Fonts/LiberationSans.ttf` | Font | Unity TMP Essential Resources | SIL OFL 1.1 |
| `Assets/_Game/Art/Fonts/NotoSans-Regular.ttf`, `NotoSans-Bold.ttf` | Font (Latin + Cyrillic + Kazakh) | Google Noto Fonts (`notofonts`) | SIL OFL 1.1 |
| `Assets/_Game/Audio/Music/Music_Menu.wav`, `Music_Duel.wav` | Looping background tracks (22050 Hz PCM WAV) | Procedural PCM synthesis (`Blade Studio`) | CC0 1.0 |
| `Assets/_Game/Audio/SFX/SFX_*.wav` (8 clips) | UI & combat SFX (`Click`, `Upgrade`, `Hit_Light`, `Hit_Heavy`, `Block`, `DarkStrike`, `Victory`, `Defeat`) | Procedural PCM synthesis (`Blade Studio`) | CC0 1.0 |
