# Engineering Decisions & AI Log (`DECISIONS.md`)

> Each team member documents what they asked AI tools to help build, what AI got wrong or missed, and what they manually changed/verified.

---

## Kadyrov Rassul (`Sound + UI + languages`)

### 1. Decoupled Event Bus & Data Contracts (`chore/unity-project-setup`)
- **Asked:** Set up Unity 6 project architecture so UI/Audio work without direct script references to Player or Enemy AI.
- **What AI/initial plan risked:** Putting direct `FindObjectOfType<AudioManager>()` or tight UI references inside combat scripts causes merge conflicts across branches.
- **Fix / Decision:** Introduced a lightweight `CombatEvents` static C# event bus (`Scripts/Core/CombatEvents.cs`) and shared `OpponentData` / `UpgradeConfig` `ScriptableObject` definitions (`Scripts/Data/`) so all three team members can develop in parallel on separate folders.

---

## Sailaubekov Yelnur (`Player + controls`)
*(To be filled with Player, Controls, Camera, and Build decisions.)*

---

## Zhuzbai Damir (`Enemies + AI`)
*(To be filled with Enemy FSM, Boss phases, and Arena decisions.)*
