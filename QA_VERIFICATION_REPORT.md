# QA Verification Report — Phase 3 (Progression, Room Upgrades, Staff AI & Floor 2)

**Project:** Sunset Bay Hotel (Unity 6 / URP, event-driven `System.Action` architecture)
**Phase:** 3 — Room upgrade shop, staff hiring + automation + payroll, floor 2 expansion, daily utilities
**Date:** 28 November 2026
**Status:** ✅ **226 / 226 checks passing — 0 failed. 0 compiler errors, 0 warnings. 0 missing EN/AR keys.**
**Commit state:** **Not committed.** Awaiting your review of this report.

---

## 1. How it was verified

There is still no Unity Editor in this environment, so the suite drives the **real** scripts through
the existing headless harness (`.qa/`): a shim `UnityEngine` / `TMPro` / `UI` runtime that boots
`SceneBootstrap.Build()`, steps coroutines at a fixed 0.05 s tick, and clicks real
`Button.onClick` handlers. Nothing in `Assets/_Project/Scripts/` is stubbed or bypassed.

```
cd .qa && dotnet build Qa.csproj   →  Build succeeded.  0 Warning(s), 0 Error(s)
           dotnet run --project Qa.csproj
           →  RESULT: 226 passed, 0 failed (226 checks)
```

The run is the same continuous 4-day simulation as Phase 2 (three night audits, a mid-day save/load,
a mid-repair save/load, the full Phase 2 scenario block, a v1 migration), followed by the new
Phase 3 blocks: upgrade shop, staff and automation, a real 03:00 audit with wages and utilities, the
floor 2 unlock, the management UI driven through its buttons, a **v3** save/load, and a **v2 → v3**
migration.

---

## 2. Test count

| | Phase 1 | Phase 2 | Phase 3 |
|---|---|---|---|
| Checks | 88 | 155 | **226** (+71) |
| Localization keys | 57 | 104 | **141** (+37) |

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
| **9. Phase 3 · room upgrades** | **9** | ✅ |
| **10. Phase 3 · staff, payroll and automation** | **24** | ✅ |
| **11. Phase 3 · floor 2 expansion** | **11** | ✅ |
| **12. Phase 3 · management UI** | **10** | ✅ |
| **13. Phase 3 · v3 save/load + v2 migration** | **17** | ✅ |

Every Phase 1 and Phase 2 check still passes: **no behavioural regression** from the new systems.

---

## 3. Feature coverage

| Feature | Evidence from the run |
|---|---|
| **Room upgrades (4 items, per room)** | Smart TV $250.00 charged exactly; rate `$89.00 → $104.00` (+15). All four bought on room 101: **$250 + $400 + $350 + $300 = $1,300.00**, rate `$89.00 → $174.00` (+85), comfort bonuses sum to **14 points**. Duplicate purchase returns `AlreadyOwned`, costs **$0.00** and leaves the room unchanged. Upgrades are per room (102 had none until bought separately). |
| **Upgrade → money & reviews** | An upgraded room sells at the upgraded rate (cash delta exactly $174.00 for one night) and the comfort bonus reaches the guest at check-in (80 → 100 with inspection), so it flows into the review score and the rolling star rating. |
| **Staff hiring / firing / limits** | Empty roster at start; Housekeeper $60.00/day, Receptionist $75.00/day, Maintenance Tech $70.00/day; payroll sums to **$205.00/day**; hiring the same role twice is refused; roster caps at 3. Firing is free and immediate ($205.00 → $135.00 after the tech leaves) and firing an absent role returns false. |
| **Housekeeper automation** | Cleaning duration **25.0 s → 12.5 s** (−50%). After a check-out the housekeeper finishes the turnover **and inspects the room automatically** (`102=Vacant · inspected True`), granting the +8 bonus with no player action. |
| **Receptionist automation** | Guest patience multiplier **×2** (decay −50%). `ProcessFrontDeskQueue()` (driven hourly by `GameManager`) auto-checked **2 waiting guests** into matching rooms in one pass, strictly through `HotelManager.TryCheckIn` so blacklist/capacity/budget rules still apply. |
| **Maintenance Tech automation** | Repair duration **45.0 s → 22.5 s**; call-out **$150.00 → $100.00**, charged exactly $100.00 in the live test; after firing, the price reverts to $150.00 and full duration. |
| **Daily payroll in the audit** | The 03:00 audit books the **Payroll** line equal to the roster (`$135.00 vs $135.00`), paid through `EconomyManager.ChargeUpTo` (mandatory cost — the hotel cannot silently keep wages). |
| **Daily utilities** | `Utilities = $40.00 base + $10.00 × occupied rooms`; live audit with 2 occupied rooms booked **$60.00**, exactly as the formula. |
| **Net daily profit** | `Net = room revenue + extras − maintenance − commissions − payroll − utilities`, verified live (`$782.00 + $0.00 − $100.00 − $13.50 − $135.00 − $60.00 = $473.50`) and as pure math on an 8-room report (`$205.00`), with `TotalCosts = $445.00`. |
| **Floor 2 expansion** | Refused at **3.4★** (`NotEnoughStars`, still 4 sellable); accepted at **3.6★** (requirement `3.5`); charges exactly **$2,000.00**; sellable rooms go **4 → 8**; rooms **301 (Double $149), 302 (Double $149), 303 (Suite $249), 304 (Suite $349)** are enabled and Vacant; second unlock is refused and free. |
| **8-room KPIs** | With 8 sellable rooms: `ADR = $600 ÷ 4 room nights = $150.00`, `RevPAR = $600 ÷ 8 = $75.00`, `Occupancy = 4/8 = 50%` — the audit, housekeeping and save layers all see the expansion rooms (no hard-coded 4 anywhere). |
| **Management UI** | Panel opens from the HUD **Manage** button with a localized title; shows the selected room's live rate (`Room 101 · $174.00/night · 4/4 upgrades`); the upgrade button buys **Premium bed $400.00** for the selected room and then greys itself out with an "installed" status line; the staff button fires a hired employee and hires again when the role is vacant; the floor button reports the unlocked state; the whole screen switches to Arabic (`إدارة الفندق`, `تلفاز ذكي · $250.00`). |
| **Save v3** | File writes `version: 3`; stores per-room upgrade lists, the roster and the floor 2 flag. Reload restores upgrades **with the rate ($174.00)**, the roster (and its effects: `HousekeeperHired`, patience ×2), floor 2 with 8 sellable rooms, and a non-zero payroll/utility audit window (`$35.00 · $20.00`). |
| **v1 / v2 backward compatibility** | A hand-written **v2** JSON (no Phase 3 fields) parses; `staff` defaults to an empty list, `payrollSinceAudit`/`utilitiesSinceAudit` to `0.0`, `floorTwoUnlocked` to `false`; loading it yields balance $2,500.00, day 3, **0 staff, 4 sellable rooms, 0 new errors**, and a v2 room entry without an `upgrades` field loads with **no upgrades** and the rack rate. The **v1** migration checks from Phase 2 still pass. |
| **Localization** | **141 keys, 0 missing in English, 0 missing in Arabic**, 138 entries actually translated. All new labels, upgrade names, staff roles, toasts and audit lines are keys (`Manage*`, `Upgrade*`, `Staff*`, `NoticeStaff*`, `NoticePayroll`, `NoticeRoomUpgraded`, `NoticeFloorTwo`, `audit.payroll`, `audit.utilities`). |
| **Architecture** | `GameManager` is still the only composition root; new links are events (`StaffHired/StaffFired`, `RoomUpgraded`, `FloorTwoUnlocked`, `TransactionRecorded` for utilities/payroll). `UpgradeManager` and `StaffManager` receive their collaborators through `Initialize(...)` like `HousekeepingManager`. Money stays `decimal` at runtime. |

### Live audit output from the simulation

```
D2 03:00 occupied 4/4  roomNights 7  revenue $1,269.00  extras  $0.00  commission $38.70  maintenance $150.00  payroll   $0.00  utilities $80.00  net $1,000.30  ADR $181.29  RevPAR $317.25
D3 03:00 occupied 4/4  roomNights 5  revenue   $537.00  extras $99.00  commission $27.00  maintenance $150.00  payroll   $0.00  utilities $80.00  net   $379.00  ADR $107.40  RevPAR $134.25
D4 03:00 occupied 4/4  roomNights 2  revenue   $298.00  extras $65.00  commission  $0.00  maintenance   $0.00  payroll   $0.00  utilities $80.00  net   $283.00  ADR $149.00  RevPAR  $74.50
D4 03:00 occupied 2/4  roomNights 5  revenue   $782.00  extras  $0.00  commission $13.50  maintenance $100.00  payroll $135.00  utilities $60.00  net   $473.50  ADR $156.40  RevPAR $195.50
```

The last line is the Phase 3 audit: a technician-priced repair ($100.00), two staff on payroll
($135.00) and utilities for two occupied rooms ($60.00).

The ledger is reconciled **independently** of the game's own numbers (the harness recomputes revenue,
commission, folio settlements, tips, maintenance, utilities, payroll and capital spends from the
rules) and still matched to the cent at Day 4 — **$4,162.67 both sides** — and again after the Phase 2
scenarios (**$5,300.67 both sides**).

---

## 4. Bugs caught and fixed

**Real defects found while implementing/verifying:**

1. **Locked expansion rooms counted as sellable capacity.** `VacantRoomCount` included the four
   floor-2 rooms, so `CanAcceptGuests` stayed true while every sellable room was full — the spawner
   would have kept sending guests that no room could take (each leaving −30 satisfaction). Fixed:
   vacant/occupied counts only consider enabled rooms; `TotalRoomCount` now means *sellable* rooms and
   the new `BuiltRoomCount` reports all 8.
2. **Locked rooms were interactable.** Pressing `E` on an expansion door queued a $150 repair on a
   room that could not be sold (the suite caught it as `301=Vacant, tasks=0`). `RoomController.CanInteract`
   now requires `isEnabled`.
3. **Audit P&L ordering.** Utilities and payroll must be booked *before* `RunNightAudit()`, otherwise
   the report for the day they were charged shows zeros. `GameManager` now charges utilities
   (`ChargeUpTo`), pays the roster, records both lines, then runs the audit — verified in the live
   report above.
4. **Mandatory costs needed a partial-payment path.** `TrySpend` is all-or-nothing, so a hotel that
   could not cover its wage bill would have kept the money and silently reported a cost. Added
   `EconomyManager.ChargeUpTo(...)`, which charges what the hotel actually has and returns it, used by
   payroll and utilities.
5. **Test-harness gap.** The shim had no `KeyCode.M`, so the management hotkey did not exist for the
   harness. Added `M = 109` (mirrors Unity's `KeyCode.M`).

**Test defects caught and fixed (not game bugs):**

6. **Vacuous persistence check.** "Payroll and utility window survives save/load" initially compared
   `$0.00` with `$0.00` because the window had just been reset by an audit. It now accrues a real
   window through the same public entry points `GameManager` uses before saving (`$35.00 · $20.00`).
7. **Maintenance assertion raced demand.** After a repair the room can be resold before the assertion
   runs; the check now asserts the room *left* `UnderMaintenance` instead of demanding `Vacant`.
8. **Room-selection helpers kept choosing locked rooms.** The Phase 1/2 scenarios pick "a vacant room";
   now that 8 rooms exist, they must pick a *sellable* one (`isEnabled`). Fixed in the three places that
   select rooms for maintenance scenarios, which is also what exposed defect #2.

No Phase 1/2 behaviour regressed: all 155 previously passing checks still pass.

---

## 5. What was changed

**New files**

- `Hotel/RoomUpgradeType.cs` — `RoomUpgradeType` + `RoomUpgradeDefinition` + `RoomUpgradeCatalog`
  (Smart TV $250/+$15/+2, Premium bed $400/+$30/+5, Luxury AC $350/+$22/+3, Decor $300/+$18/+4).
- `Hotel/UpgradeManager.cs` — capital projects: `TryPurchase(room, type)` (duplicate-safe, affordability
  checked, cash taken before the room changes) and `TryUnlockFloorTwo()` ($2,000.00, 3.5★ gate).
- `Staff/StaffRole.cs` — `StaffRole`, `StaffData` (serializable contract with its wage), `StaffCatalog`.
- `Staff/StaffManager.cs` — hire/fire (max 3, one per role), `ProcessDailyPayroll()`,
  `ProcessFrontDeskQueue()` (receptionist automation), `ApplyEffects()`.
- `UI/ManagementUI.cs` — the management screen (room selector, 4 upgrade buttons, 3 staff buttons,
  floor 2 button, localized status/hint, `M` hotkey).

**Modified (15 files)**

`HotelManager` (upgrade application, floor 2 unlock + star gate, utilities accrual, payroll/utility
recording, audit report with the six-line P&L, `PatienceMultiplier`, sellable-vs-built counts),
`RoomController` (per-room upgrade list, rate/comfort bonuses, `SetEnabled`, save round-trip),
`RoomData` (`isExpansionWing`), `NightAuditReport` (payroll, utilities, `TotalCosts`, new 12-arg ctor),
`HotelSaveData` (v3, per-room upgrades, staff, floor 2 flag, payroll/utility window),
`EconomyManager` (`Utilities` category, `ChargeUpTo`), `HousekeepingManager` (staff flags, effective
durations/costs, auto-inspection), `GuestAI` (patience multiplier), `GameManager` (new managers wired,
utilities + payroll in the audit handler, hourly receptionist, new toasts, save order),
`SceneBootstrap` (8 rooms with the locked floor-2 wing, `StaffManager`/`UpgradeManager`, Manage button,
management panel, extended audit panel), `NightAuditUI` (payroll + utilities lines),
`LocalizationKeys` + `LocalizationManager` (+37 keys × 2 languages), `.qa/Program.cs` (+71 checks),
`.qa/Runtime/UnityCore.cs` (`KeyCode.M`).

**Architecture preserved:** no manager reaches for another manager; every cross-system link is a
`System.Action` subscribed in `GameManager`, and the two new managers take their collaborators through
`Initialize(...)` exactly like `HousekeepingManager`. Money is `decimal` at runtime and integer cents in
JSON.

---

## 6. Limitations (honest scope)

- **No Unity Editor / device here.** The scene compiles and runs through the shim, but nothing was
  rendered. The management panel (900 × 760), the taller audit panel (840 × 760, 8 left rows) and the
  new floor-2 wing geometry (doors at z ≈ 9.6 behind a widened corridor opening) were laid out
  numerically and **not looked at**. Please eyeball those on first Play.
- **Arabic TMP shaping** is not exercised: the harness validates strings (and the Arabic labels are
  present), not glyph shaping/RTL layout in TextMeshPro.
- **Floor 2 room numbering.** The expansion rooms are numbered 301–304 as specified, while their
  `RoomData.floor` is 2 so the "high floor" preference behaves sensibly; the visible label is the room
  number the spec asked for.
- **RNG.** VIP/OTA mix, extra charges and lost items are exercised through both direct calls and the
  live hourly loop, but the distribution is not statistically validated.
- **Web prototype not touched.** `web_prototype/` still mirrors Phase 2; the Phase 3 systems exist in
  the Unity project only.

---

## 7. Recommendation

Phase 3 is functionally complete and verified to the extent this environment allows: **226/226 checks,
0 compiler errors, 0 warnings, 0 missing EN/AR keys, v1 and v2 saves still load, v3 round-trips.**

Nothing is committed yet. On your approval I will commit the 5 new scripts, the 15 modified assets and
the extended `.qa/` harness (suggested message: *"Phase 3: room upgrades, staff and payroll, floor 2
expansion and daily utilities"*) and push to `origin/main`.
