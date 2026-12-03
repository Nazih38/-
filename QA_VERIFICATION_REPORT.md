# QA Verification Report — Phase 4 (Random Events, Dynamic Pricing, Milestones & Audio)

**Project:** Sunset Bay Hotel (Unity 6 / URP, event-driven `System.Action` architecture)
**Phase:** 4 — Random daily events, dynamic room pricing, onboarding milestones, audio cues + mute
**Date:** 28 November 2026
**Status:** ✅ **307 / 307 checks passing — 0 failed. 0 compiler errors, 0 warnings. 0 missing EN/AR keys.**
**Save schema:** `version = 4` (v1, v2 and v3 saves load cleanly with Phase 4 defaults)
**Commit state:** **Not committed.** Awaiting your review of this report.

---

## 1. How it was verified

There is still no Unity Editor in this environment, so the suite drives the **real** scripts through
the existing headless harness (`.qa/`): a shim `UnityEngine` / `TMPro` / `UI` runtime that boots
`SceneBootstrap.Build()`, steps coroutines at a fixed 0.05 s tick, and clicks real `Button.onClick`
handlers. Nothing in `Assets/_Project/Scripts/` is stubbed or bypassed.

```
cd .qa && dotnet build Qa.csproj   →  Build succeeded.  0 Warning(s), 0 Error(s)
           dotnet run --project Qa.csproj
           →  RESULT: 307 passed, 0 failed (307 checks)
```

The run is the same continuous 4-day simulation as Phases 2–3 (three night audits, two mid-run
save/loads, the full Phase 2 and Phase 3 scenario blocks, v1/v2/v3 migrations), followed by the new
Phase 4 blocks: every random event and every choice, the five pricing steps, the six milestones, the
full audio cue set + mute, and a **v4** save round-trip.

The long simulation runs with `EventManager.AutoTriggerEnabled = false` so the earlier checks stay
reproducible; the midnight roll itself is then proven explicitly with a 100% chance and a forced day.
This is a test seam (a public property), not a stubbed system.

---

## 2. Test count

| | Phase 1 | Phase 2 | Phase 3 | Phase 4 |
|---|---|---|---|---|
| Checks | 88 | 155 | 226 | **307** (+81) |
| Localization keys | 57 | 104 | 141 | **196** (+55) |

Per section:

| Section | Checks | Result |
|---|---|---|
| 0. Bootstrap (scene, managers, wiring) | 10 | ✅ |
| 1. Guest flow & check-in validation | 9 | ✅ |
| 2. Room state machine + maintenance | 5 | ✅ |
| 3. Economy & night audit (Day 1→2) | 13 | ✅ |
| 4. Check-out at 11:00 | 3 | ✅ |
| 5. / 5b. / 5c. Save-load (day, mid-repair, audit window) | 22 | ✅ |
| 6. Localization (AR / EN) | 11 | ✅ |
| 7. Continue 3-day run (Day 2→4) | 15 | ✅ |
| 8. / 8i. / 8j. Phase 2 gameplay + save + v1 migration | 67 | ✅ |
| 9–13. Phase 3 (upgrades, staff, floor 2, UI, v3 save) | 71 | ✅ |
| **14. Phase 4 · random daily events** | **23** | ✅ |
| **15. Phase 4 · dynamic pricing** | **15** | ✅ |
| **16. Phase 4 · milestones and one-time rewards** | **13** | ✅ |
| **17. Phase 4 · audio cues and mute** | **11** | ✅ |
| **18. Phase 4 · v4 save + v1/v2/v3 migration** | **19** | ✅ |

Every Phase 1–3 check still passes: **no behavioural regression** from the new systems.

---

## 3. Feature coverage

| Feature | Evidence from the run |
|---|---|
| **Tourist wave** | Arrival interval `13.5 s → 9.0 s` (×1.5 demand), guest budget `$100.00 → $120.00` (×1.2), resolved with a single acknowledgement; temporary modifiers reset to ×1 on the next day and when the event is cleared. |
| **Power outage** | Paying the emergency generator costs exactly **$120.00** and leaves every guest's satisfaction untouched (`80 → 80`); waiting it out costs every in-house guest **10 satisfaction** (`80 → 70`). Both choices come from the catalog, and an invalid choice is rejected. |
| **Mystery quality inspector** | Spawns a VIP inspector as a real waiting guest. Checked into an **inspected room with one upgrade**: **+$250.00** excellence grant and a **5★ review** (`review.inspectorGrant`). Checked into a plain room: **$0.00** and a neutral 3★ verdict. |
| **Noise complaint** | Targets the occupied floor (`floor 2`). "Address it now" is free (`70 → 70`); ignoring it expires on the in-game deadline and costs neighbouring rooms **12 satisfaction** (`70 → 58`). Resolution is impossible after the deadline, and one event at a time is enforced. |
| **Event roll** | A day with a 100% chance rolls **exactly one** event (`QualityInspector`), records `lastEventDay`, and a second event cannot start while one is pending. No event before the first configured day. |
| **HUD event banner** | Banner appears with the localized title and description (`Power outage — The block lost power…`), shows both choice buttons, and clicking "Emergency generator · $120.00" pays, resolves and hides the banner (`$120.00` charged). |
| **Five pricing steps** | `-20% / -10% / 0% / +10% / +20%` (0.8 – 1.2). Steps outside the range are refused. |
| **Effective rate** | `(base + upgrades) × multiplier`, rounded to cents: room 201 at `$164.00` → **$196.80** at +20%, → **$132.00** at −20%. |
| **Pricing trade-offs** | +20% rejects a guest on a tight budget (`CannotAfford`) and then accepts the same guest at the rack rate; premium costs **5 satisfaction** and slows arrivals to **×0.85**; −20% gives **+4 satisfaction** and lifts arrivals to **×1.2**. |
| **Pricing UI** | The management screen shows `Rate 0% · average $166.75`, its five buttons switch the stance, the active step greys out, and the HUD/management labels follow the language. |
| **Six milestones** | First check-in **+$50**, first inspection **+$50**, first upgrade **+$100**, first hire **+$100**, 4.0★ **+$200**, floor 2 **+$300**. Every reward was measured to the cent; the "first check-in" was completed by a **real** `TryCheckIn`, and a second check-in paid **no** second reward. A sub-4.0 rating cannot claim twice. |
| **Milestone UI** | The management screen lists `Milestones 6/6` with ✓/○ marks, titles and rewards; all six titles are translated (`أول تسجيل وصول`, `فتح الطابق الثاني`). |
| **Audio cues** | All five cues are dispatched: a recorded transaction plays the **cash register** chime, a guest arrival rings the **reception bell**, a completed repair plays **task complete**, the 03:00 audit plays the **audit chime**, and events/milestones play the **notification** tone. |
| **Mute** | Muting silences the `AudioSource` (`playCount` unchanged) while the event wiring keeps counting dispatches; the management button toggles it and the label flips to "Unmute audio". |
| **Save v4** | Writes `version: 4`, `priceMultiplier = 1.10`, `audioMuted = true`, all **six** milestones and the pending `TouristWave` with `lastEventDay` intact. Reload restores the +10% stance on every room, 6/6 milestones, mute, and the wave's ×1.5 arrivals / ×1.2 budgets. |
| **v1 / v2 / v3 backward compatibility** | A hand-written **v3** JSON (no Phase 4 fields) parses with `priceMultiplier = 1.0`, `audioMuted = false`, `activeEvent = null`, `lastEventDay = 0`, an **empty** milestone list; loading it yields **$3,000.00**, step 2, 0 milestones, sound on, no event, and the room's rack rate (`$89.00`, multiplier 1). A **v1** save still parses into the v4 schema and applies a neutral price. |
| **Localization** | **196 keys, 0 missing in English, 0 missing in Arabic**, 184 entries actually translated (the 12 identical ones are format-only keys such as `00:00`, `-20%`, `0%`, `✓`, `○`). New keys cover every event title/description/choice, toast, pricing step, milestone title/description, and the mute labels. |
| **Architecture** | `GameManager` remains the only composition root. `PricingManager`, `EventManager`, `MilestoneManager` and `AudioManager` receive collaborators through `Initialize(...)`; all cross-system links are `System.Action` events (`EventTriggered`, `OutcomeReported`, `MilestoneCompleted`, `PriceChanged`, `MuteChanged`, `GuestCheckedIn`, `RoomInspected`, `RoomUpgraded`, `StaffHired`, `StarRatingChanged`, `FloorTwoUnlocked`). Money stays `decimal`; event/milestone cash uses a dedicated `TransactionCategory.Bonus` so the audit P&L never counts grants as operating costs. |

### Sample evidence lines

```
PASS  The wave speeds arrivals up by 50%                 [13.5s -> 9.0s]
PASS  The emergency generator costs exactly $120.00      [$120.00]
PASS  Waiting out the outage costs every guest 10 satisfaction [80 -> 70]
PASS  A good inspection pays the $250.00 excellence grant [$250.00]
PASS  An ignored complaint expires and costs 12 satisfaction  [70 -> 58]
PASS  The +20% step raises the nightly rate by a fifth    [$196.80]
PASS  A +20% rate costs 5 satisfaction for value for money [80 -> 80 (comfort +5)]
PASS  A discount buys 4 satisfaction points               [80 -> 89 (comfort +5)]
PASS  The first check-in pays exactly $50.00              [$139.00 = $89 room + $50]
PASS  Unlocking floor 2 pays exactly $300.00              [$300.00]
PASS  Muting silences playback but keeps the event wiring alive [plays 1]
PASS  A pending tourist wave survives save/load           [TouristWave]
PASS  A v3 save loads with no errors and a clean Phase 4 state [$3,000.00 · step 2 · 0 milestones]
```

---

## 4. Bugs caught and fixed

**Real defects found while implementing/verifying:**

1. **Hotel-wide satisfaction effects missed directly checked-in guests.** The event penalty
   originally iterated the hotel's guest ledger, which is only filled by the *spawner*. A guest
   checked in through `TryCheckIn` (front desk, receptionist automation, tests) was never reached, so
   "wait out the outage" did nothing. `HotelManager.ApplySatisfactionToAllInHouse` now reads the rooms
   (the source of truth) and applies the penalty to every occupied room — verified `80 → 70`.
2. **Floor 2 rooms would have opened at the old price.** `RoomController` caches its price multiplier,
   and expansion rooms are built before the player chooses a stance. `HotelManager.UnlockFloorTwo()`
   now reapplies the current multiplier after enabling the wing (and the v4 reload test asserts all
   eight rooms carry 1.10).
3. **Grants polluted the operating P&L.** Milestone and event money first looked like ordinary
   income. A dedicated `TransactionCategory.Bonus` keeps rewards/inspector grants/generator costs out
   of utilities, payroll and net operating profit, and lets the harness reconcile the ledger exactly.
4. **A milestone reward could hide a purchase price in assertions.** Because the first upgrade reward
   (+$100) lands in the same instant as a $250 upgrade, net-balance test assertions reported "$150".
   The harness now reconciles the purchase transaction itself (the cash really is −$250) while the
   milestone bonus is tracked separately. Gameplay was correct; the measurement was not.

**Test defects caught and fixed (not game bugs):**

5. **Inspection state leaked between scenarios.** An earlier phase had already inspected room 201, so
   re-inspecting it correctly returned `false`. The scenario now clears the flag first.
6. **Live reviews completed the 4.0★ milestone before the manual probe.** The test now removes only
   the star record (which a real star event legitimately completed) before proving the $200 payout.
7. **Upgrade comfort offsets the pricing mood in assertions.** A room with a Premium bed is `+5`
   comfortable, so a premium price reads `80 → 80` (and a discount `80 → 89`). The checks now include
   the room's comfort/inspection bonus explicitly.
8. **Arabic completeness threshold ignored format-only keys.** Ten keys (`HH:MM`, `-20%`, `0%`, `✓`,
   `○`, …) are intentionally identical in both languages; the assertion now accounts for them.

No Phase 1–3 behaviour regressed: all 226 previously passing checks still pass.

---

## 5. What was changed

**New files**

- `Events/EventType.cs` — `EventType`, `HotelEventState`, `EventChoice`, `EventResolutionResult`,
  `HotelEventDefinition`, `EventCatalog` (four events + choice labels).
- `Events/HotelEventData.cs` — serializable event payload (type, state, day, deadline, floor,
  inspector guest id).
- `Events/EventManager.cs` — one roll per day (40% from day 2), the four events and their effects,
  noise deadline, inspector verdict at checkout, `OutcomeReported`, v4 persistence, temporary-modifier
  reset.
- `Hotel/PricingManager.cs` — `PricingCatalog` (`-20%…+20%`, satisfaction/arrival trade-offs) and
  `PricingManager` (`SetStep`, `StepBy`, `PriceChanged`, persistence).
- `Progression/MilestoneData.cs` — `MilestoneId`, `MilestoneDefinition`, `MilestoneCatalog` (six
  rewards), serializable `MilestoneData`.
- `Progression/MilestoneManager.cs` — one-time completion + payout, gameplay hooks, persistence.
- `Audio/SoundCue.cs` — the five gameplay cues.
- `Audio/AudioManager.cs` — one `AudioSource`, clip array, dispatch counters, mute + persistence.

**Modified (13 files)**

`GameManager` (four new managers initialised and wired, day-change roll, hourly event tick, milestone
hooks, event outcome toasts, audio cues, v4 save/load order), `HotelManager` (price multiplier,
guest-budget multiplier, effective budget, satisfaction-to-house/floor, bonus reviews, multiplier
reapply on floor 2, neutral reset on load), `RoomController` (price multiplier + rounded effective
rate), `HotelSaveData` (v4: price stance, mute, pending event, last event day, milestones),
`EconomyManager` (`Bonus` category), `GuestData` (`isInspector`), `GuestSpawner` (event/price demand
multipliers, `SpawnInspector`), `StaffManager` (effective guest budget), `HUDManager` (event banner +
choice buttons), `ManagementUI` (pricing row, milestone ladder, mute toggle; taller 940×920 window),
`SceneBootstrap` (new managers, banner, pricing/milestone/mute widgets), `LocalizationKeys` +
`LocalizationManager` (+55 keys × 2 languages), `.qa/Program.cs` (+81 checks),
`.qa/Runtime/UnityEngineTypes.cs` (`AudioClip`, `AudioSource` shim).

**Architecture preserved:** no manager reaches for another manager directly; the composition root
wires every link as a `System.Action`. Money is `decimal` at runtime and integer cents in JSON.
Clips are unassigned in the generated scene, so `AudioManager` is a silent no-op until a designer
drops clips into the inspector — the mute toggle still persists.

---

## 6. Limitations (honest scope)

- **No Unity Editor / device here.** Nothing was rendered. The new event banner and the enlarged
  management panel (940 × 920 with the pricing row and six-line milestone ladder) were laid out
  numerically and **not looked at**; please eyeball them on first Play.
- **Arabic TMP shaping** is not exercised: the harness validates strings and translations, not glyph
  shaping/RTL layout in TextMeshPro.
- **Audio clips are unassigned by design.** The suite proves cue dispatch, mute behaviour and save
  persistence through a shim `AudioSource`; it cannot prove audible playback, mixing or real clip
  length.
- **RNG distributions** (40% event chance, event selection) are exercised deterministically
  (forced trigger + 100% chance), not statistically.
- **Web prototype not touched.** `web_prototype/` still mirrors Phase 3; Phase 4 exists in the Unity
  project only, as requested.

---

## 7. Recommendation

Phase 4 is functionally complete and verified to the extent this environment allows: **307/307 checks,
0 compiler errors, 0 warnings, 196 EN/AR keys with 0 missing, v1/v2/v3 saves still load, v4
round-trips.**

Nothing is committed yet. On your approval I will commit the 8 new scripts, the 13 modified assets and
the extended `.qa/` harness (suggested message: *"Phase 4: random events, dynamic pricing, milestones
and audio"*) and push to `origin/main`.
