# QA Verification Report — Phase 2 (Realistic PMS Gameplay)

**Project:** Sunset Bay Hotel (Unity 6 / URP, event-driven `System.Action` architecture)
**Phase:** 2 — Guest profiles & VIPs, folios, audit KPIs, lost & found, booking channels, reviews, inspection
**Date:** 27 November 2026
**Status:** ✅ **155 / 155 checks passing — 0 failed. 0 compiler errors, 0 warnings.**
**Commit state:** **Not committed.** Awaiting your review of this report.

---

## 1. How it was verified

There is no Unity Editor in this environment, so the suite drives the **real** scripts through the
existing headless harness (`.qa/`): a shim `UnityEngine`/`TMPro`/`UI` runtime that boots
`SceneBootstrap.Build()`, steps coroutines at a fixed 0.05 s tick, and clicks real `Button.onClick`
handlers. Nothing in `Assets/_Project/Scripts/` is stubbed or bypassed — the same classes Unity
would compile are the ones under test.

```
cd .qa && dotnet build Qa.csproj   →  Build succeeded. (0 errors, 0 warnings)
           dotnet run --project Qa.csproj
           →  RESULT: 155 passed, 0 failed (155 checks)
```

The run is a **4-day continuous simulation** (Day 1 08:00 → Day 4 04:00) including three night
audits, a mid-day save/load, a mid-repair save/load, and a full Phase 2 scenario block, followed by
a second save/load and a legacy-save migration test.

---

## 2. Test count

| | Phase 1 | Phase 2 | Δ |
|---|---|---|---|
| Checks | 88 | **155** | **+67** |

Per section:

| Section | Checks | Result |
|---|---|---|
| 0. Bootstrap (scene, managers, wiring) | 10 | ✅ |
| 1. Guest flow & check-in validation | 9 | ✅ |
| 2. Room state machine + maintenance | 5 | ✅ |
| 3. Economy & night audit (Day 1→2) | 13 | ✅ |
| 4. Check-out at 11:00 | 3 | ✅ |
| 5. Save / load at Day 2 | 12 | ✅ |
| 5b. Save / load mid-repair | 6 | ✅ |
| 5c. Audit window survives save/load | 4 | ✅ |
| 6. Localization (AR / EN) | 11 | ✅ |
| 7. Continue 3-day run (Day 2→4) | 15 | ✅ |
| **8. Phase 2 gameplay** | **53** | ✅ |
| **8i. Phase 2 save / load** | **9** | ✅ |
| **8j. Backward-compatible v1 save** | **5** | ✅ |

---

## 3. Feature coverage

| Feature | Evidence from the run |
|---|---|
| **VIP profiles & preference match** | VIP + `SuiteOnly` → suite 202: `preferenceMatched = true`, satisfaction 80 → 94 (+14). VIP forced into single 101: `preferenceMatched = false`, 80 → 62 (−18). Preference rules verified for all four values against all four rooms. |
| **Blacklist** | `BlacklistGuest()` succeeds, appears in `HotelManager.Blacklist`, and a *new* guest with the same name is refused with `CheckInFailureReason.GuestBlacklisted`. Double-blacklist is a no-op. Survives save/load. |
| **Folios & extra charges** | Minibar $25.00 + Laundry $18.00 posted to the folio; cash **unchanged** before check-out; check-out settles exactly +$43.00 and closes the folio. Folio charges survive save/load. |
| **Audit KPIs (ADR / RevPAR / Extras / Commission / Net)** | `ADR = room revenue ÷ room nights`, `RevPAR = room revenue ÷ sellable rooms`, `Occupancy = occupied ÷ sellable` (out-of-order excluded), `Net = room + extras − maintenance − commission`. Verified both as pure math (`2 occupied, 4 sellable, 3 room nights, $300 rev, $40 extras, $30 comm, $150 maint → ADR $100.00, RevPAR $75.00, 50%, net $160.00`) and live for three audits (below). Divide-by-zero returns 0. |
| **Lost & found** | Item registered by housekeeping is listed at the desk; returning it pays **+$30.00**, adds a **5★** review, and lifts the rating (3.44 → 3.60). Second return → `AlreadyReturned`, unknown id → `NotFound`. Open-item count drops by exactly one. |
| **Booking channels & OTA commission** | OTA check-in (2 nights × $135.00 = $270.00) credits exactly **$243.00** cash and books **$27.00** commission separately; walk-in commission is $0.00. |
| **Guest reviews & star rating** | Every check-out produces a 1–5★ review with a **localization key** comment that renders differently in EN and AR (e.g. `أعادوا لي غرضي المفقود. خدمة رائعة.`). Rolling rating stayed inside 1.0–5.0 throughout. |
| **Reputation → arrivals** | `EffectiveSpawnInterval` matches `base × lerp(1.35, 0.75, (stars−1)/4)` exactly: at 3.6★ it is 17.28 s against an 18.0 s base — better reputation, faster arrivals. |
| **Room inspection** | A clean vacant room can be inspected (dirty/occupied refused); the next check-in gains **+8 satisfaction**; the flag is **consumed** by the arrival and survives save/load when unused. |
| **Localization** | **0 missing keys in English and 0 missing in Arabic** across the full `LocKeys` table (now **104 keys**, **+47 new**), including all toasts, failure reasons, KPI labels, review comments, channels, preferences, extras and lost-item names. |
| **Backward-compatible saves** | A hand-written **v1** JSON (no Phase 2 fields) parses; new collections default to empty lists (never `null`), new scalars default cleanly (3.0★, $0.00); loading it applies balance **$1,234.56**, day 2, and **0 logged errors**. `HotelSaveData.version` is now `2`. |

### Live audit output from the simulation

```
D2 03:00  occupied 4/4  roomNights 7  revenue $1,269.00  extras  $0.00  commission $38.70  maintenance $150.00  net $1,080.30  ADR $181.29  RevPAR $317.25
D3 03:00  occupied 4/4  roomNights 5  revenue   $537.00  extras $99.00  commission $27.00  maintenance $150.00  net   $459.00  ADR $107.40  RevPAR $134.25
D4 03:00  occupied 4/4  roomNights 2  revenue   $298.00  extras $65.00  commission  $0.00  maintenance   $0.00  net   $363.00  ADR $149.00  RevPAR  $74.50
```

The ledger was reconciled **independently** after every phase: cash equals prepaid room revenue
(gross − OTA commission) + settled folio extras + tips − maintenance, and it matched to the cent at
the end of the run ($5,540.67 both sides).

---

## 4. Bugs caught and fixed

**Real defects found while implementing/verifying:**

1. **Audit occupancy showed the wrong denominator.** The upgraded `OccupancyRatio` divides by
   *sellable* rooms, but `NightAuditUI` still printed `report.totalRooms`. With a room out of order
   the panel would have shown e.g. "2/4 (100%)". Fixed to print `report.SellableRooms`;
   `SellableRooms` also falls back to `totalRooms` so older payloads can't divide by zero.
2. **HUD top-bar collision.** The new star-rating label would have overlapped the housekeeping
   counter/speed readout at 1920-wide reference resolution (1410–1720 px vs 1660–1896 px). Re-measured
   the bar and re-flowed the three right-hand slots before running.
3. **Inspection could be re-consumed.** `RoomController.AssignGuest` clears the inspection flag, so a
   naive implementation would have read `IsInspected` *after* it was cleared and silently dropped the
   +8 bonus. The check-in path now captures `roomWasInspected` before assignment — verified by test.

**Test-harness defects caught (not game bugs), fixed:**

4. **Ledger did not know about commissions.** "Balance matches posted revenue − costs" failed
   ($2,833.30 vs $2,872.00) because OTA commission is a new, legitimate cash outflow. The harness now
   recomputes commission from the channel rule independently, plus tracks folio settlements and tips.
5. **Fragile "a vacant room exists" assumption.** The mid-repair test assumed a vacant room at a fixed
   time; the new spawn mix shifted the simulation and occupied every room. It now waits (bounded) for
   a vacancy instead of assuming one.
6. **Wrong absolute count in the lost & found test.** The test asserted "0 open items" after one
   return, but housekeeping had genuinely found three during the run. The assertion now checks the
   *delta* (−1) — the feature was working correctly.

No behavioural regression surfaced in the Phase 1 checks: all 88 previously passing checks still pass
unchanged.

---

## 5. What was changed

**New domain files** (all plain serializable data, no MonoBehaviours):

- `Hotel/BookingChannel.cs` — `WalkIn` / `OtaBookNow`, 10 % commission rule, localized label keys.
- `Hotel/FolioData.cs` — `ExtraChargeType` + catalog (minibar $25, laundry $18, breakfast $15),
  `FolioCharge`, `FolioData` with one-shot `Settle()`.
- `Hotel/GuestReview.cs` — 1–5★ review DTO storing a **localization key**, not English text.
- `Hotel/LostItemData.cs` — watch / phone / passport / sunglasses, with owner and room.

**Modified** (16 files): `GuestData` (VIP, preference, blacklist, channel, match flags),
`HotelManager` (folios, reviews, star rating, blacklist, lost & found, inspection, KPI audit),
`HousekeepingManager` (25 % lost-item roll on cleaning completion), `NightAuditReport` (ADR, RevPAR,
sellable rooms, extras, commission, maintenance, net), `HotelSaveData` (v2 + defaults),
`EconomyManager` (`ExtraRevenue`, `Commission` categories), `GuestSpawner` (V/R mix, preference picks,
star-rated arrival pacing), `GameManager` (all new wiring, still the only composition root),
`LocalizationKeys` + `LocalizationManager` (+47 keys × 2 languages = 104 total), `RoomController` (inspection,
last-guest memory), `FrontDeskUI` (VIP tag, preference/channel/folio lines, Blacklist, Inspect,
Lost & Found + Return), `HUDManager` (star rating), `NightAuditUI` (7 new KPI lines),
`SceneBootstrap` (two-column audit panel, new desk controls, floor numbers for 201/202).

**Architecture preserved:** no manager references another manager; every new link is a
`System.Action` subscribed in `GameManager` (`HourChanged → ProcessHourlyExtraCharges`,
`FolioSettled → ExtraRevenue`, `CommissionCharged → Commission`, `TransactionRecorded → audit P&L`,
`LostItemFound → RegisterLostItem`). All money is `decimal` at runtime and integer cents in JSON.

---

## 6. Limitations (honest scope)

- **No Unity Editor / device here.** The scene is compiled and exercised through the shim, not
  rendered. Layout of the widened desk panel (720 px) and the two-column audit panel (660 px) was
  computed, **not looked at** — please eyeball those two panels on first Play.
- **Arabic text shaping/Font Asset** is not exercised: the harness validates the *strings*, not
  RTL glyph shaping in TextMeshPro.
- **Random events** (extras, lost items) are exercised through both direct calls and the live hourly
  loop, but the RNG is seeded per run; distribution is not statistically validated.
- **Phase 1 UI bug list** unchanged; the web prototype in `web_prototype/` was **not** modified in
  this phase (it mirrors Phase 1 rules only).

---

## 7. Recommendation

Phase 2 is functionally complete and verified to the extent this environment allows: **155/155
checks, 0 errors, 0 warnings, 0 missing localization keys, v1 saves still load.**

Nothing is committed. On your approval I will commit the 4 new scripts, the 16 modified files and
the extended `.qa/Program.cs` (suggested message: *"Phase 2: VIP profiles, folios, PMS audit KPIs,
lost & found, booking channels and reviews"*) and push to `origin/main`.
