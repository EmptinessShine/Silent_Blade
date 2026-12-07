# Engineering Decisions & AI Log (`DECISIONS.md`)

> Each team member documents what they asked AI tools to help build, what AI got wrong or missed, and what they manually changed/verified.

---

## Kadyrov Rassul (`Sound + UI + languages`)

### 1. Decoupled Event Bus & Data Contracts (`chore/unity-project-setup`)
- **Asked:** Set up Unity 6 project architecture so UI/Audio work without direct script references to Player or Enemy AI.
- **What AI/initial plan risked:** Putting direct `FindObjectOfType<AudioManager>()` or tight UI references inside combat scripts causes merge conflicts across branches.
- **Fix / Decision:** Introduced a lightweight `CombatEvents` static C# event bus (`Scripts/Core/CombatEvents.cs`) and shared `OpponentData` / `UpgradeConfig` `ScriptableObject` definitions (`Scripts/Data/`) so all three team members can develop in parallel on separate folders.

### 2. Kazakh Glyphs & `JsonUtility` Dictionary Limitation (`feat/localization-kz-ru-en`)
- **Asked:** Implement instant `kz / ru / en` switching for all UI text using `JsonUtility` and TextMeshPro.
- **What AI got wrong / failed on first try:**
  1. Unity `JsonUtility` silently ignores `Dictionary<string, string>`, returning an empty object on deserialization.
  2. Default TMP `LiberationSans SDF` lacks Kazakh Cyrillic letters (`Ә Ғ Қ Ң Ө Ұ Ү Һ І`), rendering tofu boxes `□`.
  3. Initial `github.com/.../raw/main/...` font URL returned an HTML 404 page instead of a `.ttf` binary.
- **Fix / Decision:** Switched `ui_strings.json` to an array wrapper (`entries[]`) mapped into a runtime `Dictionary` in `LocalizationManager.Awake()`; fetched verified `NotoSans-Regular.ttf` / `NotoSans-Bold.ttf` (`SIL OFL 1.1`) from `raw.githubusercontent.com` and generated a Dynamic `NotoSans-Regular SDF` asset in `SilentBladeUISceneBuilder`.

### 3. Corrupt-File-Safe Saves & Variant 2 UI Layout (`feat/save-and-audio-system`, `feat/ui-navigation-and-modals`)
- **Asked:** Persist gold, shards, upgrades, volume, and language locally; implement Variant 2 (Bottom Dock) Main Menu and AdMob test hooks.
- **What AI got wrong / adjusted:**
  1. Standard `File.WriteAllText` directly over the save file can corrupt data on mid-write crash; missing/corrupted JSON threw exceptions if not sanitized.
  2. Initial layout draft placed a `[KZ|RU|EN]` bar on the Main Menu, cluttering the top bar.
- **Fix / Decision:** Added `.tmp` atomic swap + `.bak` backup recovery and field clamping (`Sanitize`) in `SaveManager`; kept Main Menu clean (only currencies + Quick Mute on top bar, 4-button Bottom Dock) and placed the `ҚАЗ / РУС / ENG` selector strictly inside the shared `Modal_Settings` prefab; isolated AdMob rewards (`×2 Gold`, `Second Wind +40% HP`, `Shard Chest`) so bonuses execute only inside `onRewardEarned` using official test unit ID `ca-app-pub-3940256099942544/5224354917`.

---

## Sailaubekov Yelnur (`Player + controls`)
*(To be filled with Player, Controls, Camera, and Build decisions.)*

---

## Zhuzbai Damir (`Enemies + AI`)
*(To be filled with Enemy FSM, Boss phases, and Arena decisions.)*
