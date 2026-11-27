# Sunset Bay Hotel — First-Person Hotel Manager (Unity MVP)

لعبة إدارة فندق بمنظور الشخص الأول، مبنية بـ Unity و C#، بمعمارية مفكوكة الارتباط
(Event-Driven) وقابلة للتوسّع. تتحكّم باستقبال الفندق، تسجيل الضيوف، الغرف، التنظيف،
الصيانة، والتدقيق الليلي — مع دعم كامل للعربية والإنجليزية.

A first-person hotel management MVP: check guests in at the front desk, manage rooms,
cleaning and maintenance, and run the nightly audit. Managers never reference each other
directly — they communicate through C# events wired by a single composition root.

---

## Features

| System | What it does |
| --- | --- |
| Clock & schedule | Coroutine-driven clock, day/hour/minute, game speed (1× / 4× / 12×), 03:00 night audit, 11:00 checkout |
| Economy | `decimal` balance, prepaid stays, transaction log, formatted as `$1,250.00` |
| Rooms | 4 data-driven rooms, status (Vacant / Occupied / Needs cleaning / Under maintenance), tinted status lights |
| Guests | Wander-in AI with arrival → queue → stay → leave lifecycle, satisfaction and budget |
| Housekeeping | Timed cleaning jobs and paid maintenance call-outs, one ticker for all tasks |
| Front desk | Guest/room browser, validation with localised failure reasons, keyboard shortcut `F` |
| Night audit | Modal report (occupancy, room nights, revenue) that pauses the simulation |
| Localisation | English + Arabic tables, RTL flag, no player-facing string literals in UI code |
| Persistence | Atomic JSON save at `Application.persistentDataPath/hotel_save.json`, autosave on quit |

## Tech stack

- **Engine:** Unity (URP-ready, tested against Unity 2022.3 LTS and newer; Built-in pipeline also works)
- **Language:** C# 9, `com.unity.textmeshpro` for all UI text, legacy Input Manager for the FPS controller
- **Architecture:** event-driven managers, `ISaveable` persistence contract, pure data DTOs
- **No external packages, no third-party SDKs, no database**

## Requirements

- Unity **2022.3 LTS or newer** (Unity 6 supported)
- TextMeshPro **Essential Resources** (the generator refuses to run without them)
- Active Input Handling set to **Both** if the project uses the new Input System
  (`Edit → Project Settings → Player → Active Input Handling`)

## Getting started

1. **Open the project** in Unity Hub (`Add project from disk` → this folder) and let it import.
2. **Import TMP Essentials** if prompted: `Window → TextMeshPro → Import TMP Essential Resources`.
3. **Generate the playable scene:** `Tools → Hotel MVP → Generate Playable Scene`.
   This builds and saves `Assets/_Project/Scenes/HotelMVP.unity` and registers it in Build Settings.
4. **Press Play.**

### Alternative: build the scene at runtime

Create an empty scene (`File → New Scene → Empty`), add an empty GameObject, attach
`SceneBootstrap` from `Assets/_Project/Scripts/Core/`, then press Play. The component builds
the whole hotel in `Awake` when the scene has no `GameManager` yet.

### Controls

| Key | Action |
| --- | --- |
| `W A S D` + mouse | Walk / look (`Shift` to sprint, `Space` to jump) |
| `F` | Open / close the front desk |
| `E` | Request maintenance while looking at a room door |
| `1` / `2` / `3` | Normal / fast / ultra game speed |
| `Esc` | Close the front desk |

## Project structure

```
Assets/_Project/
├── Scripts/
│   ├── Core/          GameManager, TimeManager, EconomyManager, SaveLoadManager,
│   │                  LocalizationManager, CurrencyFormatter, SceneBootstrap, GreyboxTint
│   ├── Hotel/         RoomData, RoomController, RoomStatus, HotelManager, NightAuditReport
│   ├── Interaction/   IInteractable, PlayerInteraction, FirstPersonController
│   ├── AI/            GuestData, GuestAI, GuestSpawner
│   ├── Housekeeping/  CleaningTask, MaintenanceTask, HousekeepingManager
│   └── UI/            HUDManager, FrontDeskUI, NightAuditUI
└── Editor/            HotelSceneGenerator (Tools ▸ Hotel MVP menu)
```

`GameManager` is the only class that knows every manager: it initialises them in dependency
order and connects them exclusively through events (`TimeManager.NightAuditTriggered`,
`HotelManager.RevenueGenerated`, `RoomController.StatusChanged`, …). UI scripts read state and
raise intents; they never mutate domain objects directly.

## Data and persistence (no database)

This project intentionally has **no database and no server**. All state is serialisable and
persisted to a single JSON file on the local machine:

```
Windows : %USERPROFILE%\AppData\LocalLow\<Company>\<Product>\hotel_save.json
macOS   : ~/Library/Application Support/<Company>/<Product>/hotel_save.json
Linux   : ~/.config/unity3d/<Company>/<Product>/hotel_save.json
```

- Writes are **atomic** (temp file + replace), so a crash cannot corrupt a save.
- Money is stored as integer **cents** to avoid floating-point drift.
- `SaveLoadManager` only handles files; each manager serialises its own slice of
  `HotelSaveData` through the `ISaveable` interface.
- **Reset progress:** delete `hotel_save.json`, or call `SaveLoadManager.DeleteSave()`.
- The generated MVP scene ships with `Load Save On Start` disabled so every Play starts a
  fresh game; enable it on the `GameManager` component to resume saves.

## Localisation

Every player-facing string is addressed through a key in `LocalizationKeys.cs` and resolved by
`LocalizationManager` (English fallback + Arabic table, plus optional inspector overrides).
Adding a language means adding a table — no UI script changes. Money is always rendered by
`CurrencyFormatter.Format`, never by ad-hoc string concatenation.

## Known limitations (MVP scope)

- Cleaning/repair **progress** is not persisted: a room saved mid-job restarts that job after loading
  (a restored repair is re-queued and is not charged a second call-out fee).
- Guests walk in straight lines unless a NavMesh is baked and a `NavMeshAgent` is present
  (the agent is optional; the fallback transform movement is used in the generated scene).
- Status tinting targets URP's `_BaseColor` (the helper also writes `_Color` for Built-in).

---

## ملاحظات المستودع الأصلي

النص التالي كان محتوى `README.md` قبل إضافة هذا التوثيق، وأُبقي هنا للرجوع إليه:

> \# -
> هذا نظام اكتروني بستخدم بياثوث بستخدم برتوكول grpc
