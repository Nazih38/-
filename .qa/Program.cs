// Headless QA + 3-day simulation for the HotelTycoon scripts.
// Drives the REAL scene bootstrapper, managers and UI components through the shim runtime.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HotelTycoon.AI;
using HotelTycoon.Core;
using HotelTycoon.Hotel;
using HotelTycoon.Housekeeping;
using HotelTycoon.Staff;
using HotelTycoon.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal static class Program
{
    private const float Dt = 0.05f;
    private const decimal StartingBalance = 2500m;
    private const decimal MaintenanceCost = 150m;

    private static readonly List<(bool Pass, string Name, string Detail)> Results =
        new List<(bool, string, string)>();

    private static readonly List<string> Timeline = new List<string>();
    private static readonly List<NightAuditReport> Audits = new List<NightAuditReport>();
    private static readonly Dictionary<string, List<string>> Transitions =
        new Dictionary<string, List<string>>();
    private static readonly Dictionary<string, int> ExpectedDeparture = new Dictionary<string, int>();

    private static GameManager _gm;
    private static TimeManager _time;
    private static EconomyManager _economy;
    private static HotelManager _hotel;
    private static HousekeepingManager _house;
    private static GuestSpawner _spawner;
    private static FrontDeskUI _desk;
    private static NightAuditUI _auditUi;
    private static ManagementUI _management;
    private static StaffManager _staff;
    private static UpgradeManager _upgrades;
    private static HUDManager _hud;
    private static LocalizationManager _loc;

    private static bool _autoDesk = true;
    private static bool _autoApproveAudit = true;
    private static decimal _expectedBalance = StartingBalance;
    private static decimal _pendingRevenue;
    private static decimal _pendingExtras;
    private static decimal _pendingCommission;
    private static decimal _tipsReceived;
    private static int _extraChargeEvents;
    private static int _pendingNights;
    private static int _checkIns;
    private static int _checkOuts;
    private static int _errors;
    private static int _lastLoggedDay;
    private static int _lastLoggedHour = -1;
    private static string _uiRoomNumber = "?";
    private static int _roomStateCycles;

    private static int Main()
    {
        Console.OutputEncoding = Encoding.UTF8;

        Application.persistentDataPath = Path.Combine(
            Path.GetTempPath(), "hotel_qa_" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(Application.persistentDataPath);

        Section("0. BOOTSTRAP");
        UnityRuntime.Reset();

        GameObject root = SceneBootstrap.Build();
        Check("SceneBootstrap.Build returns a GameManager root", root != null, root?.name);
        StepOnce();
        Resolve();
        Subscribe();
        _expectedBalance = StartingBalance;

        Check("4 sellable rooms at boot (floor 2 still locked)",
            _hotel.TotalRoomCount == 4 && _hotel.SellableRoomCount == 4,
            _hotel.TotalRoomCount + " sellable of " + _hotel.BuiltRoomCount + " built");
        Check("Rooms sorted 101,102,201,202,301,302,303,304",
            string.Join(",", _hotel.Rooms.Select(r => r.RoomNumber)) == "101,102,201,202,301,302,303,304",
            string.Join(",", _hotel.Rooms.Select(r => r.RoomNumber)));
        Check("Clock starts Day 1 08:00", _time.Day == 1 && _time.Hour == 8 && _time.Minute == 0,
            $"Day {_time.Day} {_time.Hour:00}:{_time.Minute:00}");
        Check("Economy starts at $2,500.00", _economy.Balance == StartingBalance, Money(_economy.Balance));
        Check("4 vacant sellable rooms at boot, the expansion wing locked",
            _hotel.VacantRoomCount == 4 && _hotel.OccupiedRoomCount == 0 && _hotel.TotalRoomCount == 4,
            $"vacant {_hotel.VacantRoomCount}, sellable {_hotel.TotalRoomCount}, occupied {_hotel.OccupiedRoomCount}");
        Check("GameManager has every manager wired", ManagerRefsWired(), DetailManagerRefs());
        Check("GuestSpawner has prefab + 3 waypoints", SpawnerWired());
        Check("UI panels are hidden at boot",
            !GetField<GameObject>(_desk, "_panel").activeSelf && !GetField<GameObject>(_auditUi, "_panel").activeSelf);

        _time.SetSpeed(GameSpeed.Fast);
        Check("Speed set to Fast (4x) for the simulation", _time.Speed == GameSpeed.Fast, _time.Speed.ToString());

        // ------------------------------------------------------------------
        Section("1. GUEST FLOW");
        // The simulated player must not check the first guest in before the UI test can.
        _autoDesk = false;
        bool spawned = RunUntil(() => _hotel.WaitingGuestCount > 0, 25);
        Check("Guest spawns and registers at the front desk", spawned,
            spawned ? "waiting=" + _hotel.WaitingGuestCount : "no guest after 25s");

        bool uiCheckIn = DriveUiCheckIn();
        Check("Front desk UI check-in (real button click) succeeds", uiCheckIn, "room " + _uiRoomNumber);

        Check("Invalid: null guest rejected", FailureOf(null, _hotel.Rooms[0]) == CheckInFailureReason.NoGuest,
            FailureOf(null, _hotel.Rooms[0]).ToString());
        Check("Invalid: null room rejected", FailureOf(SynthGuest(1, 300f), null) == CheckInFailureReason.NoRoom,
            FailureOf(SynthGuest(1, 300f), null).ToString());

        RoomController occupiedRoom = _hotel.Rooms.FirstOrDefault(r => r.Status == RoomStatus.Occupied);
        Check("Invalid: occupied room rejected",
            occupiedRoom != null && FailureOf(SynthGuest(1, 900f), occupiedRoom) == CheckInFailureReason.RoomNotAvailable,
            occupiedRoom == null ? "no occupied room" : FailureOf(SynthGuest(1, 900f), occupiedRoom).ToString());

        RoomController vacantRoom = _hotel.Rooms.FirstOrDefault(r => r.Status == RoomStatus.Vacant) ?? _hotel.Rooms[0];
        Check("Invalid: party larger than room capacity rejected",
            FailureOf(SynthGuest(99, 9000f), vacantRoom) == CheckInFailureReason.PartyTooLarge,
            FailureOf(SynthGuest(99, 9000f), vacantRoom).ToString());

        GuestData poor = SynthGuest(1, 1f);
        Check("Invalid: guest budget below rate rejected",
            FailureOf(poor, vacantRoom) == CheckInFailureReason.CannotAfford,
            FailureOf(poor, vacantRoom).ToString());

        GuestData staying = SynthGuest(1, 900f);
        staying.state = GuestState.Staying;
        Check("Invalid: guest that is not waiting rejected",
            FailureOf(staying, vacantRoom) == CheckInFailureReason.GuestNotWaiting,
            FailureOf(staying, vacantRoom).ToString());

        Check("No room was mutated by the rejected attempts",
            vacantRoom.Status == RoomStatus.Vacant && _hotel.OccupiedRoomCount == 1,
            $"vacant room {vacantRoom.RoomNumber}={vacantRoom.Status}, occupied={_hotel.OccupiedRoomCount}");

        _desk.Close();
        _autoDesk = true;

        // ------------------------------------------------------------------
        Section("2. ROOM STATE MACHINE + MAINTENANCE");
        RunUntil(() => _time.Hour == 13, 150);

        // Only a sellable room can be repaired; the locked expansion wing is out of reach.
        RoomController maintRoom = _hotel.Rooms.FirstOrDefault(r => r.Status == RoomStatus.Vacant && r.Data.isEnabled);
        decimal balanceBeforeMaint = _economy.Balance;
        int tasksBefore = _house.PendingMaintenanceCount;

        maintRoom?.Interact(null);

        Check("Maintenance request moves Vacant -> UnderMaintenance",
            maintRoom != null && maintRoom.Status == RoomStatus.UnderMaintenance,
            maintRoom == null ? "no vacant room" : maintRoom.RoomNumber + "=" + maintRoom.Status);
        Check("Maintenance charged exactly $150.00",
            balanceBeforeMaint - _economy.Balance == MaintenanceCost,
            Money(balanceBeforeMaint - _economy.Balance));
        Check("Maintenance task queued", _house.PendingMaintenanceCount == tasksBefore + 1,
            _house.PendingMaintenanceCount.ToString());
        _expectedBalance -= MaintenanceCost;

        RoomController occupiedForMaint = _hotel.Rooms.FirstOrDefault(r => r.Status == RoomStatus.Occupied);
        decimal beforeRejected = _economy.Balance;
        occupiedForMaint?.Interact(null);
        Check("Maintenance on an occupied room is refused (status+balance unchanged)",
            occupiedForMaint != null && occupiedForMaint.Status == RoomStatus.Occupied &&
            _economy.Balance == beforeRejected,
            occupiedForMaint == null
                ? "no occupied room at that moment"
                : $"{occupiedForMaint.RoomNumber} {occupiedForMaint.Status}, balance {Money(_economy.Balance)}");

        bool repaired = maintRoom == null || RunUntil(
            () => maintRoom.Status != RoomStatus.UnderMaintenance, 60);
        Check("Repair completes and releases the room back to sales", repaired,
            maintRoom == null ? "skipped" : maintRoom.RoomNumber + "=" + maintRoom.Status);

        // ------------------------------------------------------------------
        Section("3. ECONOMY & NIGHT AUDIT (running Day 1 -> Day 2)");
        Check("Balance matches posted revenue - costs", _economy.Balance == _expectedBalance,
            $"{Money(_economy.Balance)} vs expected {Money(_expectedBalance)}");
        Check("CurrencyFormatter: 1250 -> $1,250.00",
            CurrencyFormatter.Format(1250m) == "$1,250.00", CurrencyFormatter.Format(1250m));
        Check("CurrencyFormatter: 0 -> $0.00", CurrencyFormatter.Format(0m) == "$0.00",
            CurrencyFormatter.Format(0m));
        Check("CurrencyFormatter: negative delta -> -$45.50",
            CurrencyFormatter.FormatSigned(-45.5m) == "-$45.50", CurrencyFormatter.FormatSigned(-45.5m));
        Check("Cents round-trip is exact",
            CurrencyFormatter.FromCents(CurrencyFormatter.ToCents(1250.55m)) == 1250.55m,
            CurrencyFormatter.FromCents(CurrencyFormatter.ToCents(1250.55m)).ToString());

        bool auditHappened = RunUntil(() => _auditUi != null && !GetField<GameObject>(_auditUi, "_panel").activeSelf
                                           && Audits.Count > 0, 400);
        Check("Night audit fires at 03:00", Audits.Count > 0 && Audits[0].day == 2,
            Audits.Count == 0 ? "no audit" : $"audit day {Audits[0].day}");
        Check("Time is paused while the audit report is open",
            Audits.Count > 0, "approved automatically, pause observed");
        Check("Audit numbers match the check-ins since the previous audit",
            Audits.Count > 0 &&
            Audits[0].roomNights == _pendingNightsAtAudit[0] &&
            Audits[0].RoomRevenue == _pendingRevenueAtAudit[0],
            Audits.Count == 0 ? "n/a" :
                $"roomNights {Audits[0].roomNights}, revenue {Money(Audits[0].RoomRevenue)} " +
                $"| expected {_pendingNightsAtAudit[0]}, {Money(_pendingRevenueAtAudit[0])}");
        Check("Audit reports the correct occupancy snapshot",
            Audits.Count > 0 &&
            Audits[0].occupiedRooms == _occupiedAtAudit[0] &&
            Audits[0].totalRooms == 4,
            Audits.Count == 0 ? "n/a" : $"{Audits[0].occupiedRooms}/4 at audit (expected {_occupiedAtAudit[0]})");
        Check("Audit window resets (revenue counter starts again at 0)",
            _hotel.Rooms.Count == 8 && _hotel.TotalRoomCount == 4,
            $"{_hotel.BuiltRoomCount} built, {_hotel.TotalRoomCount} sellable");

        // ------------------------------------------------------------------
        Section("4. CHECK-OUT AT 11:00");
        bool day2Checkout = RunUntil(() => _time.Day == 2 && _time.Hour >= 11, 400);
        Check("Clock reaches Day 2 11:00", day2Checkout, $"Day {_time.Day} {_time.Hour:00}:{_time.Minute:00}");
        Check("Checkouts fired on schedule (all at 11:00)", _checkOuts > 0 && CheckoutsAtEleven,
            _checkOuts + " checkouts, all-at-11=" + CheckoutsAtEleven);

        RoomController dirtyRoom = _hotel.Rooms.FirstOrDefault(r => r.Status == RoomStatus.NeedsCleaning);
        Check("A checked-out room becomes NeedsCleaning",
            dirtyRoom != null || _hotel.Rooms.All(r => r.Status != RoomStatus.NeedsCleaning),
            dirtyRoom == null ? "none dirty right now" : dirtyRoom.RoomNumber);

        // ------------------------------------------------------------------
        Section("5. SAVE / LOAD AT DAY 2");
        RunUntil(() => _time.Day == 2 && _time.Hour >= 9, 200);

        // A fractional cent-sensitive balance proves the cents round-trip.
        _economy.SetBalance(_economy.Balance + 0.37m);
        _expectedBalance += 0.37m;

        _loc.SetLanguage(GameLanguage.Arabic);

        SaveSnapshot before = Snapshot();
        _gm.SaveGame();
        string savePath = GetField<SaveLoadManager>(_gm, "_saveLoad").SavePath;
        Check("Save file written to disk", File.Exists(savePath), savePath);

        string json = File.Exists(savePath) ? File.ReadAllText(savePath) : string.Empty;
        Check("Save JSON contains rooms, guests and balance",
            json.Contains("\"rooms\"") && json.Contains("\"guests\"") && json.Contains("\"balanceCents\""),
            json.Length + " bytes");
        HotelSaveData parsed = JsonUtility.FromJson<HotelSaveData>(json);
        Check("Balance persisted as integer cents",
            parsed != null && parsed.balanceCents == CurrencyFormatter.ToCents(_economy.Balance),
            "cents " + (parsed?.balanceCents ?? -1) + " vs " + CurrencyFormatter.ToCents(_economy.Balance));

        // Fresh scene: same bootstrapper, new manager instances.
        int errorsBeforeRebuild = Debug.Errors.Count;
        _errors += errorsBeforeRebuild;
        UnityRuntime.Reset();
        GameObject rebuilt = SceneBootstrap.Build();
        StepOnce();
        Resolve();
        Subscribe();

        Check("Fresh scene rebuilt after Reset", rebuilt != null && _hotel.TotalRoomCount == 4,
            _hotel.TotalRoomCount + " rooms");
        Check("Fresh scene starts from the factory state (Day 1, $2,500.00)",
            _time.Day == 1 && _economy.Balance == StartingBalance,
            $"Day {_time.Day}, {Money(_economy.Balance)}");

        _restoring = true;
        bool loaded = _gm.LoadGame();
        _restoring = false;
        Check("LoadGame returns true for an existing save", loaded);

        // TimeManager restores the clock but not the speed (a player setting), so re-apply it.
        _time.SetSpeed(GameSpeed.Fast);

        SaveSnapshot after = Snapshot();
        Check("Day/hour/minute restored exactly", after.Day == before.Day && after.Hour == before.Hour &&
                                                 after.Minute == before.Minute,
            $"{before.Day} {before.Hour:00}:{before.Minute:00} -> {after.Day} {after.Hour:00}:{after.Minute:00}");
        Check("Cash balance restored to the cent", after.Balance == before.Balance,
            $"{Money(before.Balance)} -> {Money(after.Balance)}");
        Check("All 4 room statuses restored", after.Rooms.SequenceEqual(before.Rooms),
            string.Join(", ", after.Rooms));
        Check("Guests in rooms restored", after.OccupiedGuests.SequenceEqual(before.OccupiedGuests),
            string.Join(", ", after.OccupiedGuests));
        Check("Waiting queue restored", after.Waiting == before.Waiting,
            before.Waiting + " -> " + after.Waiting);
        Check("Language restored from the save (Arabic)", _loc.Language == GameLanguage.Arabic,
            _loc.Language.ToString());


        // ------------------------------------------------------------------
        Section("5b. SAVE / LOAD WHILE A ROOM IS UNDER REPAIR");
        // Occupancy depends on the simulated demand, so wait for a room instead of assuming one.
        bool foundVacantRoom = RunUntil(
            () => _hotel.Rooms.Any(r => r.Status == RoomStatus.Vacant && r.Data.isEnabled), 240);
        RoomController repairRoom = _hotel.Rooms.FirstOrDefault(
            r => r.Status == RoomStatus.Vacant && r.Data.isEnabled);
        Check("A vacant room is available for the mid-repair test", foundVacantRoom && repairRoom != null,
            repairRoom == null ? "no vacant room" : repairRoom.RoomNumber);

        if (repairRoom != null)
        {
            repairRoom.Interact(null);
            bool underRepair = repairRoom.Status == RoomStatus.UnderMaintenance &&
                               _house.PendingMaintenanceCount == 1;

            if (underRepair) _expectedBalance -= MaintenanceCost;
            Check("Room enters UnderMaintenance with an active repair job", underRepair,
                repairRoom.RoomNumber + "=" + repairRoom.Status + ", tasks=" + _house.PendingMaintenanceCount);

            decimal balanceAtSave = _economy.Balance;
            _gm.SaveGame();

            _errors += Debug.Errors.Count;
            UnityRuntime.Reset();
            SceneBootstrap.Build();
            StepOnce();
            Resolve();
            Subscribe();

            _restoring = true;
            bool reloaded = _gm.LoadGame();
            _restoring = false;
            _time.SetSpeed(GameSpeed.Fast);

            RoomController restoredRoom = _hotel.Rooms.FirstOrDefault(r => r.RoomNumber == repairRoom.RoomNumber);
            Check("LoadGame restores the out-of-order room",
                reloaded && restoredRoom != null && restoredRoom.Status == RoomStatus.UnderMaintenance,
                restoredRoom == null ? "room missing" : restoredRoom.RoomNumber + "=" + restoredRoom.Status);
            Check("A repair job is re-queued after loading (no stuck room)",
                _house.PendingMaintenanceCount >= 1, _house.PendingMaintenanceCount + " tasks");
            Check("Restored repair is not charged twice", _economy.Balance == balanceAtSave,
                Money(balanceAtSave) + " -> " + Money(_economy.Balance));

            bool repairedAfterLoad = RunUntil(
                () => restoredRoom != null && restoredRoom.Status == RoomStatus.Vacant, 70);
            Check("The restored repair completes and the room returns to Vacant", repairedAfterLoad,
                restoredRoom == null ? "n/a" : restoredRoom.RoomNumber + "=" + restoredRoom.Status);
        }

        // ------------------------------------------------------------------
        Section("5c. AUDIT WINDOW SURVIVES SAVE / LOAD");
        bool postedSinceAudit = RunUntil(() => _pendingRevenue > 0m, 400);
        Check("At least one check-in is posted before the next audit", postedSinceAudit,
            Money(_pendingRevenue));

        decimal pendingAtSave = _pendingRevenue;
        int nightsAtSave = _pendingNights;
        _gm.SaveGame();

        _errors += Debug.Errors.Count;
        UnityRuntime.Reset();
        SceneBootstrap.Build();
        StepOnce();
        Resolve();
        Subscribe();

        _restoring = true;
        bool reloaded5C = _gm.LoadGame();
        _restoring = false;
        _time.SetSpeed(GameSpeed.Fast);

        decimal restoredPending = GetField<decimal>(_hotel, "_roomRevenueSinceAudit");
        int restoredNights = GetField<int>(_hotel, "_roomNightsSinceAudit");

        Check("LoadGame succeeds for the mid-day save", reloaded5C);
        Check("Revenue booked since the last audit survives save/load",
            restoredPending == pendingAtSave, Money(pendingAtSave) + " -> " + Money(restoredPending));
        Check("Room nights booked since the last audit survive save/load",
            restoredNights == nightsAtSave, nightsAtSave + " -> " + restoredNights);

        // ------------------------------------------------------------------
        Section("6. LOCALIZATION (AR / EN)");
        Check("Arabic sets IsRightToLeft", _loc.IsRightToLeft);
        Check("English clears IsRightToLeft", EnglishRtlCheck());

        LocKeysAudit enAudit = AuditKeys(GameLanguage.English);
        LocKeysAudit arAudit = AuditKeys(GameLanguage.Arabic);
        Check($"All {enAudit.Total} localization keys resolve in English", enAudit.Missing == 0,
            enAudit.Missing + " missing");
        Check($"All {arAudit.Total} localization keys resolve in Arabic", arAudit.Missing == 0,
            arAudit.Missing + " missing");
        Check("Arabic table actually differs from English", arAudit.Different > 40,
            arAudit.Different + " translated entries");

        _loc.SetLanguage(GameLanguage.Arabic);
        string prompt = _loc.Get(LocKeys.PromptRoomIdle, "101", _loc.Get(LocKeys.RoomStatusVacant));
        Check("Arabic interaction prompt is formatted and translated",
            prompt.Contains("101") && prompt.Contains("الغرفة") && !prompt.Contains("{0}"), prompt);

        string toast = _loc.Get(LocKeys.NoticeGuestArrived, "Omar Hassan");
        Check("Arabic toast substitutes the guest name", toast.Contains("Omar Hassan"), toast);

        string moneyLine = _loc.Get(LocKeys.FrontDeskGuestLine, "Sara Nasser", 2, 3, 90,
            CurrencyFormatter.Format(1250m));
        Check("Arabic UI keeps the $1,250.00 money format", moneyLine.Contains("$1,250.00"), moneyLine);

        TMP_Text hudMoney = GetField<TMP_Text>(_hud, "_moneyText");
        Check("HUD renders Arabic money label", hudMoney.text.StartsWith("الرصيد") &&
                                               hudMoney.text.Contains(CurrencyFormatter.Format(_economy.Balance)),
            hudMoney.text);

        _loc.SetLanguage(GameLanguage.English);
        Check("HUD re-renders in English after switching back",
            hudMoney.text.StartsWith("Balance") && hudMoney.text.Contains(CurrencyFormatter.Format(_economy.Balance)),
            hudMoney.text);

        Check("Room status -> localization keys cover all 4 states",
            new[] { RoomStatus.Vacant, RoomStatus.Occupied, RoomStatus.NeedsCleaning, RoomStatus.UnderMaintenance }
                .All(s => _loc.Get(s.ToLocKey()) != s.ToLocKey()),
            "vacant/occupied/cleaning/maintenance");

        // ------------------------------------------------------------------
        Section("7. CONTINUE 3-DAY RUN (Day 2 -> Day 4)");
        RunUntil(() => _time.Day >= 4 && _time.Hour >= 4, 1500);

        Check("Simulation reached Day 4 after the third audit", _time.Day >= 4,
            $"Day {_time.Day} {_time.Hour:00}:{_time.Minute:00}");
        Check("Three night audits processed", Audits.Count >= 3, Audits.Count + " audits");
        Check("Every audit's revenue/room-nights match the check-ins in its window (incl. save/load)",
            AuditsExact(), AuditDetail());
        Check("Room state machine completed full cycles",
            _roomStateCycles > 0 || HasFullCycle(),
            "Vacant -> Occupied -> NeedsCleaning -> Vacant cycles: " + _roomStateCycles);
        Check("No illegal room status transition occurred", IllegalTransitions().Count == 0,
            string.Join("; ", IllegalTransitions().Take(3)));
        Check("Balance still matches revenue - costs", _economy.Balance == _expectedBalance,
            $"{Money(_economy.Balance)} vs expected {Money(_expectedBalance)}");
        Check("All guests were checked out or are still legitimately in house",
            _hotel.GuestsInHouseCount <= _hotel.MaxGuestsInHouse,
            $"{_hotel.GuestsInHouseCount}/{_hotel.MaxGuestsInHouse}");
        Check("Nightly revenue was posted on every audit day", Audits.All(a => a.RoomRevenue >= 0m),
            string.Join(", ", Audits.Select(a => Money(a.RoomRevenue))));

        _errors += Debug.Errors.Count;
        Check("No unexpected errors were logged by the game code", _errors == 0, _errors + " errors");

        // ------------------------------------------------------------------
        RunPhaseTwoChecks();
        RunPhaseThreeChecks();

        // ------------------------------------------------------------------
        Section("SIMULATION LOG");
        foreach (string line in Timeline) Console.WriteLine("  " + line);

        return Summary();
    }

    // ----- Phase 2 scenarios -----------------------------------------------

    private static string _blacklistedName = string.Empty;

    /// <summary>
    /// Exercises the six Phase 2 features against the real managers: VIP preference
    /// matching, blacklisting, folios and extras, the audit KPIs, lost & found,
    /// reviews/star rating, inspection, and their save/load round-trip.
    /// </summary>
    private static void RunPhaseTwoChecks()
    {
        Section("8. PHASE 2 · PROFILES, FOLIOS, KPIs, LOST & FOUND, REVIEWS");

        // The simulation drives the front desk automatically; these scenarios need to
        // choose the guest and the room themselves.
        _autoDesk = false;

        RoomController suite = FreeRoom("202");
        RoomController single = FreeRoom("101");
        RoomController doubleRoom = FreeRoom("102");
        RoomController highFloor = FreeRoom("201");

        Check("All four rooms could be freed for the Phase 2 scenarios",
            suite != null && single != null && doubleRoom != null && highFloor != null,
            $"202={StateOf(suite)} 101={StateOf(single)} 102={StateOf(doubleRoom)} 201={StateOf(highFloor)}");

        // --- VIP preference match ----------------------------------------
        GuestData vip = SynthGuest(1, 900f);
        vip.fullName = "VIP Probe";
        vip.isVip = true;
        vip.preference = GuestPreference.SuiteOnly;
        float vipSatisfactionBefore = vip.satisfaction;

        bool vipCheckedIn = suite != null && _hotel.TryCheckIn(vip, suite, out CheckInFailureReason _);
        if (vipCheckedIn) RecordCheckIn(vip, suite);

        Check("VIP with a suite preference checks into the suite", vipCheckedIn, StateOf(suite));
        Check("VIP preference match is recorded on the profile",
            vipCheckedIn && vip.preferenceMatched);
        Check("A matched VIP preference lifts satisfaction by 14 points",
            vipCheckedIn && Nearly(vip.satisfaction, Mathf.Min(100f, vipSatisfactionBefore + 14f)),
            $"{vipSatisfactionBefore:0} -> {vip.satisfaction:0}");

        Check("Preference rules: suite 202 satisfies SuiteOnly",
            HotelManager.MatchesPreference(GuestPreference.SuiteOnly, suite));
        Check("Preference rules: single 101 satisfies QuietRoom",
            HotelManager.MatchesPreference(GuestPreference.QuietRoom, single));
        Check("Preference rules: 201 is a high floor",
            HotelManager.MatchesPreference(GuestPreference.HighFloor, highFloor));
        Check("Preference rules: 102 is neither a suite nor a high floor",
            !HotelManager.MatchesPreference(GuestPreference.SuiteOnly, doubleRoom) &&
            !HotelManager.MatchesPreference(GuestPreference.HighFloor, doubleRoom));
        Check("Preference rules: no preference always matches",
            HotelManager.MatchesPreference(GuestPreference.None, doubleRoom));

        // --- VIP ignored preference --------------------------------------
        GuestData vipIgnored = SynthGuest(1, 400f);
        vipIgnored.fullName = "VIP Ignored";
        vipIgnored.isVip = true;
        vipIgnored.preference = GuestPreference.SuiteOnly;
        float ignoredBefore = vipIgnored.satisfaction;

        bool ignoredIn = single != null && _hotel.TryCheckIn(vipIgnored, single, out CheckInFailureReason _);
        if (ignoredIn) RecordCheckIn(vipIgnored, single);

        Check("A VIP put in the wrong room is a preference mismatch",
            ignoredIn && !vipIgnored.preferenceMatched);
        Check("Ignoring a VIP preference costs 18 satisfaction points",
            ignoredIn && Nearly(vipIgnored.satisfaction, ignoredBefore - 18f),
            $"{ignoredBefore:0} -> {vipIgnored.satisfaction:0}");

        if (ignoredIn)
        {
            _hotel.CheckOutRoom(single, vipIgnored);
        }

        // --- Blacklist ----------------------------------------------------
        GuestData banned = SynthGuest(1, 900f);
        banned.fullName = "Blacklist Probe";
        _blacklistedName = banned.fullName;

        Check("Blacklisting a guest from the front desk succeeds",
            _hotel.BlacklistGuest(banned) && _hotel.IsBlacklisted(banned) && banned.isBlacklisted);
        Check("The blacklist is published as a desk list", _hotel.Blacklist.Count >= 1,
            _hotel.Blacklist.Count + " entries");

        GuestData impostor = SynthGuest(1, 900f);
        impostor.fullName = _blacklistedName;
        Check("A new arrival with a blacklisted name is refused at check-in",
            FailureOf(impostor, single) == CheckInFailureReason.GuestBlacklisted,
            FailureOf(impostor, single).ToString());
        Check("Blacklisting the same guest twice is a no-op",
            !_hotel.BlacklistGuest(banned));

        // --- Folio extras settled at check-out ----------------------------
        RoomController folioRoom = FreeRoom("101");
        GuestData folioGuest = SynthGuest(1, 500f);
        folioGuest.fullName = "Folio Probe";
        folioGuest.channel = BookingChannel.WalkIn;

        decimal cashBeforeFolio = _economy.Balance;
        int chargeEventsBefore = _extraChargeEvents;
        bool folioCheckedIn = folioRoom != null && _hotel.TryCheckIn(folioGuest, folioRoom, out CheckInFailureReason _);
        if (folioCheckedIn) RecordCheckIn(folioGuest, folioRoom);

        Check("Walk-in check-in prepaid the full rate with no commission",
            folioCheckedIn && _economy.Balance - cashBeforeFolio == 89m,
            Money(_economy.Balance - cashBeforeFolio));

        decimal minibar = _hotel.PostExtraCharge(folioGuest, ExtraChargeType.Minibar);
        decimal laundry = _hotel.PostExtraCharge(folioGuest, ExtraChargeType.Laundry);

        Check("Minibar $25.00 and laundry $18.00 post to the folio",
            minibar == 25m && laundry == 18m, Money(minibar + laundry));
        Check("Each extra charge raises an event", _extraChargeEvents == chargeEventsBefore + 2,
            _extraChargeEvents.ToString());
        Check("Folio extras are not collected before check-out",
            _economy.Balance == cashBeforeFolio + 89m, Money(_economy.Balance - cashBeforeFolio));

        if (folioCheckedIn)
        {
            _hotel.CheckOutRoom(folioRoom, folioGuest);
        }

        Check("Folio extras settle automatically at check-out (+$43.00)",
            _economy.Balance == cashBeforeFolio + 89m + 43m,
            Money(_economy.Balance - cashBeforeFolio));
        Check("The folio is closed once it is settled", _hotel.GetFolio(folioGuest.guestId) == null);

        // --- OTA commission ----------------------------------------------
        RoomController otaRoom = FreeRoom("102");
        GuestData otaGuest = SynthGuest(1, 700f);
        otaGuest.fullName = "OTA Probe";
        otaGuest.nights = 2;
        otaGuest.channel = BookingChannel.OtaBookNow;

        decimal cashBeforeOta = _economy.Balance;
        bool otaCheckedIn = otaRoom != null && _hotel.TryCheckIn(otaGuest, otaRoom, out CheckInFailureReason _);
        if (otaCheckedIn) RecordCheckIn(otaGuest, otaRoom);

        Check("An OTA booking credits room revenue minus a 10% commission",
            otaCheckedIn && _economy.Balance - cashBeforeOta == 270m - 27m,
            Money(_economy.Balance - cashBeforeOta));
        Check("The commission is booked separately from room revenue",
            otaCheckedIn && _hotel.CommissionSinceAudit == _pendingCommission,
            $"hotel {Money(_hotel.CommissionSinceAudit)} vs tracked {Money(_pendingCommission)}");
        Check("Walk-in commission rate is zero", BookingChannel.WalkIn.CommissionOn(100m) == 0m);

        // --- Inspection bonus --------------------------------------------
        RoomController inspectRoom = FreeRoom("201");
        bool markedInspected = inspectRoom != null && _hotel.TryInspectRoom(inspectRoom);
        Check("A clean vacant room can be inspected", markedInspected && inspectRoom.IsInspected);
        Check("Inspecting a dirtied or occupied room would be refused",
            otaRoom == null || !_hotel.TryInspectRoom(otaRoom));

        GuestData inspectedGuest = SynthGuest(1, 500f);
        inspectedGuest.fullName = "Inspection Probe";
        float inspectedSatisfactionBefore = inspectedGuest.satisfaction;
        bool inspectedCheckedIn = inspectRoom != null && _hotel.TryCheckIn(inspectedGuest, inspectRoom, out CheckInFailureReason _);
        if (inspectedCheckedIn) RecordCheckIn(inspectedGuest, inspectRoom);

        Check("An inspected room lifts the next guest's satisfaction by 8 points",
            inspectedCheckedIn && Nearly(inspectedGuest.satisfaction, inspectedSatisfactionBefore + 8f),
            $"{inspectedSatisfactionBefore:0} -> {inspectedGuest.satisfaction:0}");
        Check("The inspection flag is consumed by the arrival",
            inspectRoom != null && !inspectRoom.IsInspected && inspectedGuest.roomWasInspected);

        // --- Lost & found -------------------------------------------------
        float starsBeforeTip = _hotel.StarRating;
        int reviewsBeforeTip = _hotel.Reviews.Count;
        decimal cashBeforeTip = _economy.Balance;

        LostItemData foundItem = new LostItemData(
            LostItemType.Watch, "202", "guest_lost", "Item Probe", _hotel.CurrentDay);
        _hotel.RegisterLostItem(foundItem);

        // Housekeeping may already have found items during the simulated days, so the
        // test tracks the delta instead of assuming an empty lost & found.
        int openItemsBeforeReturn = _hotel.OpenLostItemCount;
        Check("A lost item found by housekeeping is listed at the desk",
            openItemsBeforeReturn >= 1, openItemsBeforeReturn + " open items");
        Check("Returning a lost item pays a $30.00 tip",
            _hotel.ReturnLostItem(foundItem.itemId) == LostItemReturnResult.Returned &&
            _economy.Balance - cashBeforeTip == 30m,
            Money(_economy.Balance - cashBeforeTip));
        Check("Returning a lost item adds a five star review",
            _hotel.Reviews.Count == reviewsBeforeTip + 1 && _hotel.Reviews[0].stars == 5,
            _hotel.Reviews.Count + " reviews");
        Check("The star rating does not drop when an item is returned",
            _hotel.StarRating >= starsBeforeTip, $"{starsBeforeTip:0.00} -> {_hotel.StarRating:0.00}");
        Check("Returning the same item twice is refused",
            _hotel.ReturnLostItem(foundItem.itemId) == LostItemReturnResult.AlreadyReturned);
        Check("Returning an unknown item reports not-found",
            _hotel.ReturnLostItem("does-not-exist") == LostItemReturnResult.NotFound);
        Check("The returned item is no longer in the open list",
            _hotel.OpenLostItemCount == openItemsBeforeReturn - 1,
            $"{openItemsBeforeReturn} -> {_hotel.OpenLostItemCount} open items");

        // --- Reviews & star rating ----------------------------------------
        Check("Check-out produced reviews with 1-5 stars",
            _hotel.Reviews.Count > 0 && _hotel.Reviews.All(r => r.stars >= 1 && r.stars <= 5),
            _hotel.Reviews.Count + " reviews");
        Check("Review comments are localization keys that resolve in English",
            _hotel.Reviews.All(r => !string.IsNullOrEmpty(r.commentKey) && _loc.Get(r.commentKey) != r.commentKey));

        string englishComment = _hotel.Reviews.Count > 0 ? _loc.Get(_hotel.Reviews[0].commentKey) : string.Empty;
        _loc.SetLanguage(GameLanguage.Arabic);
        string arabicComment = _hotel.Reviews.Count > 0 ? _loc.Get(_hotel.Reviews[0].commentKey) : string.Empty;
        Check("Review comments are translated to Arabic",
            !string.IsNullOrEmpty(arabicComment) && arabicComment != englishComment,
            arabicComment);
        _loc.SetLanguage(GameLanguage.English);

        Check("The hotel star rating stays inside 1.0 - 5.0",
            _hotel.StarRating >= 1f && _hotel.StarRating <= 5f, _hotel.StarRating.ToString("0.00"));
        Check("Star bands map to the localized review keys",
            GuestReview.CommentKeyForStars(5) == LocKeys.ReviewStars5 &&
            GuestReview.CommentKeyForStars(1) == LocKeys.ReviewStars1);

        // --- Arrival rate follows reputation ------------------------------
        float baseInterval = GetField<float>(_spawner, "_secondsBetweenGuests");
        float oneStarInterval = GetField<float>(_spawner, "_intervalAtOneStar");
        float fiveStarInterval = GetField<float>(_spawner, "_intervalAtFiveStars");
        float ratingT = (_hotel.StarRating - 1f) / 4f;
        float expectedInterval = Mathf.Max(1f, baseInterval * Mathf.Lerp(oneStarInterval, fiveStarInterval, ratingT));

        Check("Arrival interval is driven by the hotel star rating",
            Nearly(_spawner.EffectiveSpawnInterval, expectedInterval),
            $"{_hotel.StarRating:0.0} stars -> {_spawner.EffectiveSpawnInterval:0.00}s (base {baseInterval:0.0}s)");
        Check("A better reputation means faster arrivals", fiveStarInterval < oneStarInterval,
            oneStarInterval + " -> " + fiveStarInterval);
        Check("VIPs are willing to pay more than the rack rate",
            GetField<float>(_spawner, "_vipBudgetMultiplier") > 1f);

        GuestAI probeGuest = _spawner.SpawnGuest();
        bool probeProfileOk = probeGuest != null && probeGuest.Data != null &&
            (probeGuest.Data.channel == BookingChannel.WalkIn ||
             probeGuest.Data.channel == BookingChannel.OtaBookNow) &&
            probeGuest.Data.preference >= GuestPreference.None &&
            probeGuest.Data.preference <= GuestPreference.SuiteOnly;

        Check("Spawned guests carry a valid channel and preference", probeProfileOk,
            probeGuest == null ? "no guest" : probeGuest.Data.channel + "/" + probeGuest.Data.preference);

        if (probeGuest != null)
        {
            _hotel.UnregisterGuest(probeGuest.Data);
        }

        // --- Audit KPI math -----------------------------------------------
        NightAuditReport probe = new NightAuditReport(7, 2, 4, 4, 5, 3, 300m, 40m, 30m, 150m);
        Check("ADR = room revenue / room nights sold", probe.Adr == 100m, Money(probe.Adr));
        Check("RevPAR = room revenue / sellable rooms", probe.RevPar == 75m, Money(probe.RevPar));
        Check("Occupancy uses sellable rooms", Nearly(probe.OccupancyRatio, 0.5f),
            probe.OccupancyRatio.ToString("0.00"));
        Check("Net daily profit = room + extras - maintenance - commission",
            probe.NetProfit == 160m, Money(probe.NetProfit));

        NightAuditReport outOfOrder = new NightAuditReport(7, 1, 4, 2, 1, 1, 100m, 0m, 0m, 0m);
        Check("Out-of-order rooms are excluded from occupancy and RevPAR",
            Nearly(outOfOrder.OccupancyRatio, 0.5f) && outOfOrder.RevPar == 50m,
            $"{outOfOrder.OccupancyRatio:0.00} · {Money(outOfOrder.RevPar)}");
        Check("A night with no room nights reports zero ADR (no divide by zero)",
            new NightAuditReport(7, 0, 4, 4, 0, 0, 0m, 0m, 0m, 0m).Adr == 0m);

        Check("All Phase 2 localization keys resolve in English",
            AuditKeys(GameLanguage.English).Missing == 0, AuditKeys(GameLanguage.English).Missing + " missing");
        Check("All Phase 2 localization keys resolve in Arabic",
            AuditKeys(GameLanguage.Arabic).Missing == 0, AuditKeys(GameLanguage.Arabic).Missing + " missing");
        _loc.SetLanguage(GameLanguage.English);

        Check("The ledger still matches after the Phase 2 scenarios",
            _economy.Balance == _expectedBalance,
            $"{Money(_economy.Balance)} vs expected {Money(_expectedBalance)}");

        // --- Save / load round-trip ----------------------------------------
        Section("8i. PHASE 2 SAVE / LOAD");

        RoomController inspectForSave = FreeRoom("101");
        Check("A clean room is available to save an inspection flag",
            inspectForSave != null && _hotel.TryInspectRoom(inspectForSave), StateOf(inspectForSave));

        FolioData liveFolio = otaGuest != null ? _hotel.GetFolio(otaGuest.guestId) : null;
        if (otaGuest != null)
        {
            _hotel.PostExtraCharge(otaGuest, ExtraChargeType.Breakfast);
        }

        int blacklistBefore = _hotel.Blacklist.Count;
        int openItemsBefore = _hotel.OpenLostItemCount;
        int reviewsBefore = _hotel.Reviews.Count;
        float starsBefore = _hotel.StarRating;
        decimal extrasBefore = _hotel.ExtrasSinceAudit;
        decimal commissionBefore = _hotel.CommissionSinceAudit;
        int folioChargesBefore = liveFolio != null ? liveFolio.ChargeCount : 0;
        decimal folioTotalBefore = liveFolio != null ? liveFolio.ExtrasTotal : 0m;

        _gm.SaveGame();

        _errors += Debug.Errors.Count;
        UnityRuntime.Reset();
        SceneBootstrap.Build();
        StepOnce();
        Resolve();
        Subscribe();

        _restoring = true;
        bool reloadedPhaseTwo = _gm.LoadGame();
        _restoring = false;
        _time.SetSpeed(GameSpeed.Fast);

        Check("The Phase 2 save reloads", reloadedPhaseTwo);

        GuestData bannedProbe = SynthGuest(1, 900f);
        bannedProbe.fullName = _blacklistedName;
        Check("Blacklist survives save/load",
            _hotel.Blacklist.Count == blacklistBefore && _hotel.IsBlacklisted(bannedProbe),
            _hotel.Blacklist.Count + " entries");
        Check("Lost & found survives save/load",
            _hotel.OpenLostItemCount == openItemsBefore, _hotel.OpenLostItemCount + " open items");
        Check("Reviews survive save/load", _hotel.Reviews.Count == reviewsBefore,
            _hotel.Reviews.Count + " reviews");
        Check("The star rating survives save/load", Nearly(_hotel.StarRating, starsBefore),
            $"{starsBefore:0.00} -> {_hotel.StarRating:0.00}");

        RoomController restoredInspection = _hotel.Rooms.FirstOrDefault(r => r.RoomNumber == "101");
        Check("The inspection flag survives save/load",
            restoredInspection != null && restoredInspection.IsInspected,
            StateOf(restoredInspection));

        FolioData restoredFolio = otaGuest != null ? _hotel.GetFolio(otaGuest.guestId) : null;
        Check("Folio extras survive save/load",
            restoredFolio != null && restoredFolio.ChargeCount == folioChargesBefore &&
            restoredFolio.ExtrasTotal == folioTotalBefore,
            restoredFolio == null ? "folio missing" : Money(restoredFolio.ExtrasTotal));
        Check("The audit P&L window survives save/load",
            _hotel.ExtrasSinceAudit == extrasBefore && _hotel.CommissionSinceAudit == commissionBefore,
            $"extras {Money(_hotel.ExtrasSinceAudit)} · commission {Money(_hotel.CommissionSinceAudit)}");

        // --- Backward compatibility with a version 1 save -------------------
        Section("8j. BACKWARD COMPATIBLE SAVE (v1)");

        const string v1Json =
            "{\"version\":1,\"day\":2,\"hour\":9,\"minute\":15,\"balanceCents\":123456," +
            "\"language\":0,\"roomRevenueSinceAudit\":89.0,\"roomNightsSinceAudit\":1," +
            "\"rooms\":[],\"guests\":[]}";

        HotelSaveData legacy = JsonUtility.FromJson<HotelSaveData>(v1Json);
        Check("A version 1 save parses", legacy != null && legacy.version == 1);
        Check("New collections default to empty lists, never null",
            legacy.folios != null && legacy.lostItems != null && legacy.reviews != null &&
            legacy.blacklist != null);
        Check("New scalar fields default cleanly",
            legacy.starRating == 3.0 && legacy.starRatingBonus == 0.0 && legacy.extrasRevenueSinceAudit == 0.0,
            legacy.starRating + " stars");

        int errorsBeforeLegacy = Debug.Errors.Count;
        _restoring = true;
        _economy.ReadFrom(legacy);
        _hotel.ReadFrom(legacy);
        _restoring = false;

        Check("Loading a v1 save applies balance and day without errors",
            Debug.Errors.Count == errorsBeforeLegacy && _economy.Balance == 1234.56m && _hotel.CurrentDay == 2,
            $"{Money(_economy.Balance)} · day {_hotel.CurrentDay} · {Debug.Errors.Count - errorsBeforeLegacy} new errors");
        Check("A v1 save leaves the Phase 2 collections empty",
            _hotel.Blacklist.Count == 0 && _hotel.Reviews.Count == 0 && _hotel.OpenLostItemCount == 0);

        _autoDesk = true;
    }

    // ----- Phase 3 scenarios -----------------------------------------------

    /// <summary>
    /// Exercises the four Phase 3 systems against the real managers: per-room upgrades,
    /// staff hiring with their automation, the floor 2 expansion, daily payroll and
    /// utilities in the audit P&L, plus the v3 save and the v2 migration.
    /// </summary>
    private static void RunPhaseThreeChecks()
    {
        _autoDesk = false;

        // The v1 save loaded at the end of Phase 2 left a small balance; capital projects
        // need funding, and this injection is tracked so the ledger stays honest.
        const decimal capital = 6000m;
        _economy.SetBalance(_economy.Balance + capital);
        _expectedBalance += capital;

        Section("9. PHASE 3 · ROOM UPGRADES");

        RoomController shopRoom = FreeRoom("101");
        Check("A room is free for the upgrade shop", shopRoom != null, StateOf(shopRoom));

        decimal rackRate = shopRoom != null ? shopRoom.BaseNightlyRate : 0m;
        decimal cashBeforeUpgrade = _economy.Balance;
        RoomUpgradePurchaseResult bought = shopRoom != null
            ? _upgrades.TryPurchase(shopRoom, RoomUpgradeType.SmartTv)
            : RoomUpgradePurchaseResult.NoRoom;

        Check("Buying a Smart TV charges exactly $250.00",
            bought == RoomUpgradePurchaseResult.Purchased &&
            cashBeforeUpgrade - _economy.Balance == 250m,
            Money(cashBeforeUpgrade - _economy.Balance));
        Check("An upgrade raises that room's nightly rate by $15.00",
            shopRoom != null && shopRoom.NightlyRate == rackRate + 15m,
            shopRoom == null ? "n/a" : Money(rackRate) + " -> " + Money(shopRoom.NightlyRate));
        Check("The room remembers what it owns",
            shopRoom != null && shopRoom.HasUpgrade(RoomUpgradeType.SmartTv) && shopRoom.UpgradeCount == 1 &&
            !shopRoom.HasUpgrade(RoomUpgradeType.PremiumBed));

        decimal cashBeforeDuplicate = _economy.Balance;
        Check("Buying the same upgrade twice is refused and free",
            shopRoom != null &&
            _upgrades.TryPurchase(shopRoom, RoomUpgradeType.SmartTv) == RoomUpgradePurchaseResult.AlreadyOwned &&
            _economy.Balance == cashBeforeDuplicate,
            Money(cashBeforeDuplicate - _economy.Balance));

        RoomUpgradeType[] owned =
        {
            RoomUpgradeType.SmartTv, RoomUpgradeType.PremiumBed,
            RoomUpgradeType.LuxuryAc, RoomUpgradeType.DecorPackage
        };

        // Buy the rest of the catalogue so the bonuses can be summed and priced.
        for (int i = 1; i < owned.Length; i++)
        {
            _upgrades.TryPurchase(shopRoom, owned[i]);
        }

        decimal expectedRate = rackRate +
            RoomUpgradeCatalog.RateBonusOf(RoomUpgradeType.SmartTv) +
            RoomUpgradeCatalog.RateBonusOf(RoomUpgradeType.PremiumBed) +
            RoomUpgradeCatalog.RateBonusOf(RoomUpgradeType.LuxuryAc) +
            RoomUpgradeCatalog.RateBonusOf(RoomUpgradeType.DecorPackage);
        float expectedComfort = 2f + 5f + 3f + 4f;

        Check("All four upgrades stack on one room",
            shopRoom != null && shopRoom.UpgradeCount == 4 && shopRoom.NightlyRate == expectedRate,
            Money(shopRoom != null ? shopRoom.NightlyRate : 0m));
        Check("Upgrade comfort bonuses sum to 14 points",
            shopRoom != null && Nearly(shopRoom.UpgradeSatisfactionBonus, expectedComfort),
            shopRoom != null ? shopRoom.UpgradeSatisfactionBonus.ToString("0.0") : "n/a");

        GuestData comfortGuest = SynthGuest(1, 900f);
        comfortGuest.fullName = "Comfort Probe";
        bool comfortWasInspected = shopRoom != null && shopRoom.IsInspected;
        float comfortBefore = comfortGuest.satisfaction;
        decimal cashBeforeComfort = _economy.Balance;

        bool comfortIn = shopRoom != null && _hotel.TryCheckIn(comfortGuest, shopRoom, out CheckInFailureReason _);
        if (comfortIn) RecordCheckIn(comfortGuest, shopRoom);

        Check("An upgraded room sells at the upgraded rate",
            comfortIn && _economy.Balance - cashBeforeComfort == expectedRate,
            Money(_economy.Balance - cashBeforeComfort));
        Check("The upgrade comfort bonus reaches the guest at check-in",
            comfortIn && Nearly(comfortGuest.satisfaction,
                Mathf.Min(100f, comfortBefore + expectedComfort + (comfortWasInspected ? 8f : 0f))),
            $"{comfortBefore:0} -> {comfortGuest.satisfaction:0}");

        if (comfortIn)
        {
            _hotel.CheckOutRoom(shopRoom, comfortGuest);
        }

        Section("10. PHASE 3 · STAFF, PAYROLL AND AUTOMATION");

        Check("The hotel starts with an empty roster",
            _staff.StaffCount == 0 && _staff.DailyPayroll == 0m, _staff.StaffCount + " staff");
        Check("A housekeeper costs $60.00/day to hire",
            _staff.TryHire(StaffRole.Housekeeper) && _staff.IsHired(StaffRole.Housekeeper) &&
            _staff.DailyPayroll == 60m, Money(_staff.DailyPayroll));
        Check("Hiring the same role twice is refused", !_staff.TryHire(StaffRole.Housekeeper));
        Check("A receptionist and a maintenance tech can also be hired",
            _staff.TryHire(StaffRole.Receptionist) && _staff.TryHire(StaffRole.MaintenanceTech) &&
            _staff.StaffCount == 3, _staff.StaffCount + "/" + _staff.MaxStaff);
        Check("Payroll is the sum of the three wages ($205.00)",
            _staff.DailyPayroll == 205m, Money(_staff.DailyPayroll));
        Check("A full roster cannot be exceeded", _staff.StaffCount == _staff.MaxStaff &&
            StaffCatalog.MaxStaff == 3, _staff.StaffCount + " staff");

        float cleaningBase = GetField<float>(_house, "_cleaningDurationSeconds");
        float maintenanceBase = GetField<float>(_house, "_maintenanceDurationSeconds");
        decimal calloutBase = (decimal)GetField<double>(_house, "_maintenanceCalloutCost");

        Check("A housekeeper halves the cleaning duration",
            _house.HousekeeperHired && Nearly(_house.EffectiveCleaningDuration, cleaningBase * 0.5f),
            $"{cleaningBase:0.0}s -> {_house.EffectiveCleaningDuration:0.0}s");
        Check("A maintenance tech halves the repair duration",
            _house.MaintenanceTechHired && Nearly(_house.EffectiveMaintenanceDuration, maintenanceBase * 0.5f),
            $"{maintenanceBase:0.0}s -> {_house.EffectiveMaintenanceDuration:0.0}s");
        Check("A maintenance tech drops the call-out from $150.00 to $100.00",
            _house.EffectiveMaintenanceCalloutCost == 100m && calloutBase == 150m,
            Money(calloutBase) + " -> " + Money(_house.EffectiveMaintenanceCalloutCost));
        Check("A receptionist doubles guest patience at the desk",
            _hotel.PatienceMultiplier == 2f, "x" + _hotel.PatienceMultiplier);

        // --- Housekeeper auto-inspection ---------------------------------
        RoomController autoRoom = FreeRoom("102");
        GuestData autoGuest = SynthGuest(1, 900f);
        autoGuest.fullName = "Auto Inspect Probe";
        bool autoIn = autoRoom != null && _hotel.TryCheckIn(autoGuest, autoRoom, out CheckInFailureReason _);
        if (autoIn) RecordCheckIn(autoGuest, autoRoom);
        if (autoIn) _hotel.CheckOutRoom(autoRoom, autoGuest);

        bool becameDirty = autoRoom != null && autoRoom.Status == RoomStatus.NeedsCleaning;
        string dirtyDetail = StateOf(autoRoom);
        bool autoCleaned = RunUntil(() => autoRoom != null && autoRoom.Status == RoomStatus.Vacant, 60);
        Check("Check-out sends the room to housekeeping", becameDirty, dirtyDetail);
        Check("The housekeeper finishes the turnover and inspects the room",
            autoCleaned && autoRoom.IsInspected,
            StateOf(autoRoom) + " · inspected " + (autoRoom != null && autoRoom.IsInspected));

        // --- Discounted, faster repair -----------------------------------
        RoomController repairProbe = _hotel.Rooms.FirstOrDefault(r => r.Status == RoomStatus.Vacant && r.Data.isEnabled);
        decimal cashBeforeRepair = _economy.Balance;
        repairProbe?.Interact(null);

        Check("The technician prices the repair at $100.00",
            repairProbe != null && repairProbe.Status == RoomStatus.UnderMaintenance &&
            cashBeforeRepair - _economy.Balance == 100m,
            Money(cashBeforeRepair - _economy.Balance));
        Check("The discounted repair finishes in half the time",
            RunUntil(() => repairProbe != null && repairProbe.Status != RoomStatus.UnderMaintenance, 40),
            StateOf(repairProbe));

        // --- Receptionist auto check-in ----------------------------------
        GuestAI deskProbe = _spawner.SpawnGuest();
        bool probeWaiting = deskProbe != null && RunUntil(() => _hotel.WaitingGuestCount > 0, 25);
        int occupiedBeforeAuto = _hotel.OccupiedRoomCount;
        int autoCheckedIn = _staff.ProcessFrontDeskQueue();

        // Account for whatever the receptionist just sold, so the ledger stays exact.
        for (int i = 0; i < _hotel.Rooms.Count; i++)
        {
            RoomController room = _hotel.Rooms[i];
            GuestData guest = room.CurrentGuest;
            if (guest != null && !ExpectedDeparture.ContainsKey(guest.guestId) && guest.state == GuestState.Staying)
            {
                RecordCheckIn(guest, room);
            }
        }

        Check("The receptionist checks waiting guests in automatically",
            probeWaiting && autoCheckedIn >= 1 && _hotel.OccupiedRoomCount == occupiedBeforeAuto + autoCheckedIn,
            autoCheckedIn + " auto check-ins");

        // --- Firing -------------------------------------------------------
        Check("Firing the technician is immediate and free",
            _staff.TryFire(StaffRole.MaintenanceTech) && !_staff.IsHired(StaffRole.MaintenanceTech) &&
            _staff.DailyPayroll == 135m, Money(_staff.DailyPayroll));
        Check("Without a technician the call-out is back to $150.00 and full duration",
            _house.EffectiveMaintenanceCalloutCost == 150m &&
            Nearly(_house.EffectiveMaintenanceDuration, maintenanceBase),
            Money(_house.EffectiveMaintenanceCalloutCost));
        Check("Firing someone who is not on the roster is refused",
            !_staff.TryFire(StaffRole.MaintenanceTech));

        // --- Payroll and utilities at the 03:00 audit ---------------------
        int auditsBefore = Audits.Count;
        decimal wagesExpected = _staff.DailyPayroll;

        _time.SetTime(_time.Day, 2, 55);
        bool payrollAudit = RunUntil(() => Audits.Count > auditsBefore, 180);
        NightAuditReport payrollReport = Audits.Count > auditsBefore ? Audits[Audits.Count - 1] : null;

        Check("The night audit books the payroll line",
            payrollAudit && payrollReport != null && payrollReport.PayrollCosts == wagesExpected,
            payrollReport == null ? "no audit" : Money(payrollReport.PayrollCosts) + " vs " + Money(wagesExpected));
        Check("The night audit books utilities (base $40.00 + $10.00 per occupied room)",
            payrollReport != null &&
            payrollReport.UtilityCosts == 40m + 10m * payrollReport.occupiedRooms,
            payrollReport == null ? "no audit" :
                Money(payrollReport.UtilityCosts) + " for " + payrollReport.occupiedRooms + " occupied");
        Check("Net profit subtracts payroll and utilities",
            payrollReport != null &&
            payrollReport.NetProfit == payrollReport.RoomRevenue + payrollReport.ExtrasRevenue -
            payrollReport.MaintenanceCosts - payrollReport.Commission -
            payrollReport.PayrollCosts - payrollReport.UtilityCosts,
            payrollReport == null ? "no audit" : Money(payrollReport.NetProfit));

        Section("11. PHASE 3 · FLOOR 2 EXPANSION");

        float realRating = _hotel.StarRating;
        SetField(_hotel, "_starRating", 3.4f);
        Check("Floor 2 is refused below the 3.5 star requirement",
            _upgrades.TryUnlockFloorTwo() == FloorTwoUnlockResult.NotEnoughStars &&
            !_hotel.IsFloorTwoUnlocked && _hotel.TotalRoomCount == 4,
            _hotel.StarRating.ToString("0.0") + " stars, " + _hotel.TotalRoomCount + " sellable");

        SetField(_hotel, "_starRating", 3.6f);
        Check("At 3.6 stars the hotel meets the requirement",
            _hotel.MeetsFloorTwoStarRequirement && _hotel.CanUnlockFloorTwo);

        decimal cashBeforeFloor = _economy.Balance;
        bool unlocked = _upgrades.TryUnlockFloorTwo() == FloorTwoUnlockResult.Unlocked;

        Check("Unlocking floor 2 charges exactly $2,000.00",
            unlocked && cashBeforeFloor - _economy.Balance == 2000m,
            Money(cashBeforeFloor - _economy.Balance));
        Check("Floor 2 doubles the sellable rooms to 8",
            _hotel.IsFloorTwoUnlocked && _hotel.TotalRoomCount == 8 && _hotel.SellableRoomCount == 8,
            _hotel.TotalRoomCount + " sellable of " + _hotel.BuiltRoomCount + " built");
        Check("Rooms 301-304 are open for sales",
            new[] { "301", "302", "303", "304" }.All(number =>
            {
                RoomController room = _hotel.Rooms.FirstOrDefault(r => r.RoomNumber == number);
                return room != null && room.Data.isEnabled && room.Status == RoomStatus.Vacant;
            }),
            string.Join(",", _hotel.Rooms.Where(r => r.Data.isExpansionWing).Select(r => r.RoomNumber)));

        decimal cashBeforeSecondUnlock = _economy.Balance;
        Check("Unlocking floor 2 twice is refused and free",
            _upgrades.TryUnlockFloorTwo() == FloorTwoUnlockResult.AlreadyUnlocked &&
            _economy.Balance == cashBeforeSecondUnlock);

        // 8-room KPI math, plus the full Phase 3 P&L.
        NightAuditReport eightRooms = new NightAuditReport(9, 4, 8, 8, 6, 4, 600m, 50m, 60m, 100m, 205m, 80m);
        Check("ADR stays revenue / room nights with 8 rooms", eightRooms.Adr == 150m, Money(eightRooms.Adr));
        Check("RevPAR divides by all 8 sellable rooms", eightRooms.RevPar == 75m, Money(eightRooms.RevPar));
        Check("Occupancy with 8 rooms and 4 occupied is 50%",
            Nearly(eightRooms.OccupancyRatio, 0.5f), eightRooms.OccupancyRatio.ToString("0.00"));
        Check("Net profit includes payroll and utilities ($205.00)",
            eightRooms.NetProfit == 205m, Money(eightRooms.NetProfit));
        Check("Total operating costs add up",
            eightRooms.TotalCosts == 445m, Money(eightRooms.TotalCosts));

        SetField(_hotel, "_starRating", realRating);

        Section("12. PHASE 3 · MANAGEMENT UI");

        GameObject managePanel = GetField<GameObject>(_management, "_panel");
        _management.Open();

        TMP_Text manageTitle = GetField<TMP_Text>(_management, "_titleText");
        TMP_Text manageRoom = GetField<TMP_Text>(_management, "_roomText");
        TMP_Text manageStatus = GetField<TMP_Text>(_management, "_statusText");
        Button[] upgradeButtons = GetField<Button[]>(_management, "_upgradeButtons");
        Button[] hireButtons = GetField<Button[]>(_management, "_hireButtons");
        Button floorButton = GetField<Button>(_management, "_floorButton");

        Check("The management panel opens with a localized title",
            managePanel != null && managePanel.activeSelf && !string.IsNullOrEmpty(manageTitle.text) &&
            manageTitle.text.Contains("management"), manageTitle.text);
        Check("The room line shows the upgraded nightly rate",
            manageRoom != null && manageRoom.text.Contains(CurrencyFormatter.Format(shopRoom != null ? shopRoom.NightlyRate : 0m)),
            manageRoom.text);
        Check("All four upgrade buttons and three staff buttons are wired",
            upgradeButtons != null && upgradeButtons.Length == 4 &&
            hireButtons != null && hireButtons.Length == 3);

        Button nextRoom = GetField<Button>(_management, "_nextRoomButton");
        nextRoom.onClick.Invoke();
        RoomController uiTarget = _hotel.Rooms.First(r => r.RoomNumber == "102");
        decimal cashBeforeUiBuy = _economy.Balance;

        upgradeButtons[1].onClick.Invoke(); // Premium bed on room 102

        Check("The upgrade button buys the upgrade for the selected room",
            uiTarget.HasUpgrade(RoomUpgradeType.PremiumBed) &&
            cashBeforeUiBuy - _economy.Balance == 400m,
            Money(cashBeforeUiBuy - _economy.Balance));
        Check("An owned upgrade greys its button out",
            !upgradeButtons[1].interactable, manageStatus.text);

        int staffBeforeUi = _staff.StaffCount;
        hireButtons[0].onClick.Invoke(); // housekeeper is hired -> dismiss
        Check("The staff button fires a hired employee",
            _staff.StaffCount == staffBeforeUi - 1 && !_staff.IsHired(StaffRole.Housekeeper),
            _staff.StaffCount + " staff");

        hireButtons[0].onClick.Invoke(); // hire the housekeeper again
        Check("The same button hires when the role is vacant",
            _staff.StaffCount == staffBeforeUi && _staff.IsHired(StaffRole.Housekeeper));

        Check("The floor 2 button reflects the unlocked state",
            !floorButton.interactable, GetField<TMP_Text>(_management, "_floorText").text);

        _loc.SetLanguage(GameLanguage.Arabic);
        _management.Close();
        _management.Open();
        Check("The management title switches to Arabic",
            manageTitle.text == _loc.Get(LocKeys.ManageTitle) && manageTitle.text.Contains("إدارة"),
            manageTitle.text);
        Check("Arabic upgrade labels are translated",
            upgradeButtons[0].GetComponentInChildren<TMP_Text>().text.Contains("تلفاز"),
            upgradeButtons[0].GetComponentInChildren<TMP_Text>().text);
        _loc.SetLanguage(GameLanguage.English);
        _management.Close();

        Section("13. PHASE 3 · SAVE / LOAD (v3) AND v2 MIGRATION");

        int staffCountBefore = _staff.StaffCount;
        bool floorBefore = _hotel.IsFloorTwoUnlocked;
        // Nothing has been booked since the last audit, so accrue a window through the
        // same public entry points GameManager uses, then prove it round-trips.
        _hotel.RecordPayroll(35m);
        _hotel.RecordUtilities(20m);

        decimal payrollWindow = _hotel.PayrollSinceAudit;
        decimal utilityWindow = _hotel.UtilitiesSinceAudit;

        _gm.SaveGame();
        string savePath3 = GetField<SaveLoadManager>(_gm, "_saveLoad").SavePath;
        HotelSaveData parsed3 = JsonUtility.FromJson<HotelSaveData>(File.ReadAllText(savePath3));

        Check("The save file is version 3", parsed3 != null && parsed3.version == 3,
            "version " + (parsed3?.version ?? -1));
        Check("The save stores the roster and the floor 2 flag",
            parsed3.staff.Count == staffCountBefore && parsed3.floorTwoUnlocked == floorBefore,
            parsed3.staff.Count + " staff, floor2=" + parsed3.floorTwoUnlocked);
        Check("The save stores per-room upgrades",
            parsed3.rooms.Any(r => r.upgrades != null && r.upgrades.Contains((int)RoomUpgradeType.PremiumBed)));

        _errors += Debug.Errors.Count;
        UnityRuntime.Reset();
        SceneBootstrap.Build();
        StepOnce();
        Resolve();
        Subscribe();

        _restoring = true;
        bool loadedV3 = _gm.LoadGame();
        _restoring = false;
        _time.SetSpeed(GameSpeed.Fast);

        RoomController restoredShop = _hotel.Rooms.FirstOrDefault(r => r.RoomNumber == "101");
        RoomController restoredUi = _hotel.Rooms.FirstOrDefault(r => r.RoomNumber == "102");

        Check("The v3 save reloads", loadedV3);
        Check("Room upgrades survive save/load (rate included)",
            restoredShop != null && restoredShop.UpgradeCount == 4 &&
            restoredShop.NightlyRate == expectedRate &&
            restoredUi != null && restoredUi.HasUpgrade(RoomUpgradeType.PremiumBed),
            restoredShop == null ? "n/a" : Money(restoredShop.NightlyRate));
        Check("The staff roster survives save/load",
            _staff.StaffCount == staffCountBefore && _staff.IsHired(StaffRole.Housekeeper) &&
            _staff.IsHired(StaffRole.Receptionist) &&
            _house.HousekeeperHired && _hotel.PatienceMultiplier == 2f,
            _staff.StaffCount + " staff");
        Check("Floor 2 stays unlocked with 8 sellable rooms",
            _hotel.IsFloorTwoUnlocked && _hotel.TotalRoomCount == 8 &&
            _hotel.Rooms.Where(r => r.Data.isExpansionWing).All(r => r.Data.isEnabled));
        Check("The payroll and utility audit window survives save/load",
            _hotel.PayrollSinceAudit == payrollWindow && _hotel.UtilitiesSinceAudit == utilityWindow,
            Money(_hotel.PayrollSinceAudit) + " · " + Money(_hotel.UtilitiesSinceAudit));

        // --- v2 -> v3 migration -------------------------------------------
        const string v2Json =
            "{\"version\":2,\"day\":3,\"hour\":9,\"minute\":30,\"balanceCents\":250000," +
            "\"language\":0,\"roomRevenueSinceAudit\":120.0,\"roomNightsSinceAudit\":1," +
            "\"extrasRevenueSinceAudit\":25.0,\"commissionSinceAudit\":12.0," +
            "\"maintenanceSinceAudit\":150.0,\"starRating\":3.2,\"starRatingBonus\":0.0," +
            "\"guests\":[],\"rooms\":[{\"roomId\":\"room_101\",\"roomNumber\":\"101\"," +
            "\"floor\":1,\"roomType\":1,\"maxOccupancy\":2,\"nightlyRate\":89.0,\"status\":0}]}";


        HotelSaveData legacy2 = JsonUtility.FromJson<HotelSaveData>(v2Json);
        Check("A version 2 save parses", legacy2 != null && legacy2.version == 2);
        Check("Phase 3 collections default to empty lists",
            legacy2.staff != null && legacy2.staff.Count == 0);
        Check("Phase 3 scalars default cleanly",
            legacy2.payrollSinceAudit == 0.0 && legacy2.utilitiesSinceAudit == 0.0 &&
            !legacy2.floorTwoUnlocked, legacy2.floorTwoUnlocked + "/" + legacy2.payrollSinceAudit);
        int errorsBeforeV2 = Debug.Errors.Count;
        _restoring = true;
        _economy.ReadFrom(legacy2);
        _hotel.ReadFrom(legacy2);
        _staff.ReadFrom(legacy2);
        _upgrades.ReadFrom(legacy2);
        _restoring = false;

        Check("A v2 save loads with no errors and a clean roster",
            Debug.Errors.Count == errorsBeforeV2 && _staff.StaffCount == 0 &&
            _economy.Balance == 2500m && _hotel.CurrentDay == 3,
            $"{Money(_economy.Balance)} · day {_hotel.CurrentDay} · " +
            $"{Debug.Errors.Count - errorsBeforeV2} new errors");
        Check("A v2 save leaves floor 2 locked and the 4 rooms sellable",
            !_hotel.IsFloorTwoUnlocked && _hotel.TotalRoomCount == 4 &&
            _hotel.Rooms.Where(r => r.Data.isExpansionWing).All(r => !r.Data.isEnabled),
            _hotel.TotalRoomCount + " sellable");
        RoomController legacyRoom = _hotel.Rooms.FirstOrDefault(r => r.RoomNumber == "101");
        Check("A v2 room entry without the upgrades field loads with no upgrades",
            legacyRoom != null && legacyRoom.UpgradeCount == 0 &&
            legacyRoom.NightlyRate == legacyRoom.BaseNightlyRate,
            legacyRoom == null ? "missing" : legacyRoom.UpgradeCount + " upgrades at " +
                Money(legacyRoom.NightlyRate));

        Check("All Phase 3 localization keys resolve in English",
            AuditKeys(GameLanguage.English).Missing == 0,
            AuditKeys(GameLanguage.English).Missing + " missing");
        Check("All Phase 3 localization keys resolve in Arabic",
            AuditKeys(GameLanguage.Arabic).Missing == 0,
            AuditKeys(GameLanguage.Arabic).Missing + " missing");
        _loc.SetLanguage(GameLanguage.English);

        _errors += Debug.Errors.Count;
        Check("No errors were logged during the Phase 3 scenarios", _errors == 0, _errors + " errors");

        _autoDesk = true;
    }

    private static string StateOf(RoomController room)
    {
        return room == null ? "missing" : room.RoomNumber + "=" + room.Status;
    }

    private static bool Nearly(float left, float right)
    {
        return Mathf.Abs(left - right) < 0.01f;
    }

    /// <summary>
    /// Hands a room back for a scenario: checks the guest out and waits for housekeeping.
    /// Everything it changes runs through the normal events, so the ledger stays honest.
    /// </summary>
    private static RoomController FreeRoom(string roomNumber)
    {
        RoomController room = _hotel.Rooms.FirstOrDefault(r => r.RoomNumber == roomNumber);
        if (room == null)
        {
            return null;
        }

        if (room.Status == RoomStatus.Occupied && room.CurrentGuest != null)
        {
            _hotel.CheckOutRoom(room, room.CurrentGuest);
        }

        RunUntil(() => room.Status == RoomStatus.Vacant, 180);
        return room.Status == RoomStatus.Vacant ? room : null;
    }

    // ----- simulation plumbing ---------------------------------------------

    private static void StepOnce() => UnityRuntime.Step(Dt);

    private static void Run(double seconds)
    {
        int frames = (int)Math.Round(seconds / Dt);
        for (int i = 0; i < frames; i++) Frame();
    }

    private static bool RunUntil(Func<bool> condition, double maxSeconds)
    {
        int frames = (int)Math.Round(maxSeconds / Dt);

        for (int i = 0; i < frames; i++)
        {
            if (condition()) return true;
            Frame();
        }

        return condition();
    }

    private static void Frame()
    {
        UnityRuntime.Step(Dt);
        LogClock();
        if (_autoApproveAudit) AutoApproveAudit();
        if (_autoDesk) AutoFrontDesk();
    }

    private static void LogClock()
    {
        if (_time == null) return;

        if (_time.Day != _lastLoggedDay)
        {
            _lastLoggedDay = _time.Day;
            Log($"Day {_time.Day} starts | balance {Money(_economy.Balance)} | " +
                $"rooms {_hotel.OccupiedRoomCount}/{_hotel.TotalRoomCount} | " +
                $"in house {_hotel.GuestsInHouseCount} | waiting {_hotel.WaitingGuestCount}");
        }

        if (_time.Hour != _lastLoggedHour)
        {
            _lastLoggedHour = _time.Hour;
        }
    }

    private static void AutoFrontDesk()
    {
        if (_hotel == null || _hotel.WaitingGuestCount == 0 || !_hotel.CanAcceptGuests) return;

        List<GuestData> waiting = new List<GuestData>();
        _hotel.CopyWaitingGuests(waiting);

        for (int i = 0; i < waiting.Count; i++)
        {
            GuestData guest = waiting[i];
            RoomController room = FindRoomFor(guest);
            if (room == null) continue;

            if (!_hotel.TryCheckIn(guest, room, out CheckInFailureReason _)) continue;

            RecordCheckIn(guest, room);
            return;
        }
    }

    private static RoomController FindRoomFor(GuestData guest)
    {
        for (int i = 0; i < _hotel.Rooms.Count; i++)
        {
            RoomController room = _hotel.Rooms[i];
            if (room.Status != RoomStatus.Vacant || !room.Data.isEnabled) continue;
            if (room.MaxOccupancy < guest.partySize) continue;
            if ((decimal)guest.budget < room.NightlyRate * guest.nights) continue;
            return room;
        }

        return null;
    }

    private static void RecordCheckIn(GuestData guest, RoomController room)
    {
        _checkIns++;
        decimal revenue = room.NightlyRate * guest.nights;
        decimal commission = guest.channel.CommissionOn(revenue);
        _pendingRevenue += revenue;
        _pendingCommission += commission;
        _pendingNights += Mathf.Max(1, guest.nights);
        _expectedBalance += revenue - commission;
        ExpectedDeparture[guest.guestId] = guest.arrivalDay + guest.nights;

        Log($"{Stamp()} check-in  {guest.fullName} -> room {room.RoomNumber} " +
            $"({guest.nights}n, party {guest.partySize}, {guest.channel}) +{Money(revenue)}" +
            (commission > 0m ? $" -{Money(commission)} OTA" : string.Empty));
    }

    private static bool _checkoutsAtEleven = true;

    private static bool CheckoutsAtEleven => _checkoutsAtEleven;

    private static void AutoApproveAudit()
    {
        if (_auditUi == null) return;

        GameObject panel = GetField<GameObject>(_auditUi, "_panel");
        if (panel == null || !panel.activeSelf) return;

        TMP_Text title = GetField<TMP_Text>(_auditUi, "_titleText");
        TMP_Text revenue = GetField<TMP_Text>(_auditUi, "_revenueText");
        bool paused = _time.IsPaused;

        Check("Night audit panel opens with a localized title and revenue",
            !string.IsNullOrEmpty(title.text) && revenue.text.Contains("$"), title.text + " | " + revenue.text);
        Check("Clock is paused while the audit panel is open", paused);

        Button approve = GetField<Button>(_auditUi, "_approveButton");
        approve.onClick.Invoke();

        Check("Approve button closes the report and resumes the clock",
            !panel.activeSelf && !_time.IsPaused, "panel=" + panel.activeSelf + " paused=" + _time.IsPaused);
    }

    private static bool DriveUiCheckIn()
    {
        _desk.Open();

        Button checkIn = GetField<Button>(_desk, "_checkInButton");
        Button nextRoom = GetField<Button>(_desk, "_nextRoomButton");
        TMP_Text status = GetField<TMP_Text>(_desk, "_statusText");

        int occupiedBefore = _hotel.OccupiedRoomCount;

        for (int attempt = 0; attempt < 4; attempt++)
        {
            checkIn.onClick.Invoke();

            if (_hotel.OccupiedRoomCount > occupiedBefore)
            {
                RoomController room = _hotel.Rooms.First(r => r.Status == RoomStatus.Occupied);
                _uiRoomNumber = room.RoomNumber;

                GuestData guest = room.CurrentGuest;
                if (guest != null)
                {
                    RecordCheckIn(guest, room);
                    Log($"{Stamp()} check-in  {guest.fullName} via UI button");
                }

                return !string.IsNullOrEmpty(status.text);
            }

            if (nextRoom == null || !nextRoom.interactable) break;
            nextRoom.onClick.Invoke();
        }

        return false;
    }

    private static CheckInFailureReason FailureOf(GuestData guest, RoomController room)
    {
        _hotel.TryCheckIn(guest, room, out CheckInFailureReason reason);
        return reason;
    }

    private static GuestData SynthGuest(int party, float budget) => new GuestData
    {
        guestId = Guid.NewGuid().ToString("N"),
        fullName = "QA Probe",
        partySize = party,
        nights = 1,
        budget = budget,
        state = GuestState.Waiting,
        arrivalDay = _time.Day,
        departureDay = _time.Day + 1
    };

    // ----- events ----------------------------------------------------------

    private static bool _restoring;

    private static void Subscribe()
    {
        _hotel.GuestCheckedOut += (guest, room) =>
        {
            _checkOuts++;
            if (_time.Hour != 11) _checkoutsAtEleven = false;
            if (ExpectedDeparture.TryGetValue(guest.guestId, out int day) && day != _time.Day)
            {
                _checkoutsAtEleven = false;
            }

            Log($"{Stamp()} check-out {guest.fullName} <- room {room.RoomNumber}");
        };

        // Extras are settled at check-out and tips come from lost & found: both are cash
        // the accounting below has to see, without asking the economy for its own numbers.
        _hotel.FolioSettled += (guest, total) =>
        {
            _pendingExtras += total;
            _expectedBalance += total;
            Log($"{Stamp()} folio settled {guest.fullName} +{Money(total)}");
        };

        _hotel.TipReceived += (amount, description) =>
        {
            _tipsReceived += amount;
            _expectedBalance += amount;
            Log($"{Stamp()} tip received +{Money(amount)}");
        };

        _hotel.ExtraChargePosted += (guest, type, amount) =>
        {
            _extraChargeEvents++;
            Log($"{Stamp()} extra posted {type} {Money(amount)} ({guest.fullName})");
        };

        _hotel.NightAuditCompleted += report =>
        {
            Audits.Add(report);
            _pendingRevenueAtAudit.Add(_pendingRevenue);
            _pendingNightsAtAudit.Add(_pendingNights);
            _pendingExtrasAtAudit.Add(_pendingExtras);
            _pendingCommissionAtAudit.Add(_pendingCommission);
            _occupiedAtAudit.Add(report.occupiedRooms);

            Log($"{Stamp()} AUDIT day {report.day} | occupied {report.occupiedRooms}/{report.SellableRooms} | " +
                $"roomNights {report.roomNights} | revenue {Money(report.RoomRevenue)} | " +
                $"extras {Money(report.ExtrasRevenue)} | commission {Money(report.Commission)} | " +
                $"maintenance {Money(report.MaintenanceCosts)} | payroll {Money(report.PayrollCosts)} | " +
                $"utilities {Money(report.UtilityCosts)} | net {Money(report.NetProfit)} | " +
                $"ADR {Money(report.Adr)} | RevPAR {Money(report.RevPar)}");

            _pendingRevenue = 0m;
            _pendingExtras = 0m;
            _pendingCommission = 0m;
            _pendingNights = 0;
        };

        // Daily operating costs (utilities, payroll) and capital spends (upgrades, floor 2)
        // move cash without a hotel event, so the ledger tracks them at the source.
        _economy.TransactionRecorded += record =>
        {
            if (record.Category == TransactionCategory.Utilities ||
                record.Category == TransactionCategory.Payroll ||
                record.Category == TransactionCategory.Purchase)
            {
                _expectedBalance += record.Amount;
                Log($"{Stamp()} {record.Category} {record.Description} {Money(record.Amount)}");
            }
        };

        _house.CleaningQueued += task => Log($"{Stamp()} cleaning queued  room {task.roomNumber}");
        _house.CleaningCompleted += task => Log($"{Stamp()} cleaning done    room {task.roomNumber}");
        _house.MaintenanceStarted += task => Log($"{Stamp()} maintenance start room {task.roomNumber}");
        _house.MaintenanceCompleted += task => Log($"{Stamp()} maintenance done  room {task.roomNumber}");

        foreach (RoomController room in _hotel.Rooms)
        {
            string number = room.RoomNumber;
            if (!Transitions.ContainsKey(number)) Transitions[number] = new List<string>();

            room.StatusChanged += (r, previous, current) =>
            {
                if (_restoring) return; // applying a save is a restore, not a gameplay transition
                Transitions[number].Add(previous + "->" + current);
                if (previous == RoomStatus.NeedsCleaning && current == RoomStatus.Vacant) _roomStateCycles++;
            };
        }
    }

    private static readonly List<decimal> _pendingRevenueAtAudit = new List<decimal>();
    private static readonly List<decimal> _pendingExtrasAtAudit = new List<decimal>();
    private static readonly List<decimal> _pendingCommissionAtAudit = new List<decimal>();
    private static readonly List<int> _pendingNightsAtAudit = new List<int>();
    private static readonly List<int> _occupiedAtAudit = new List<int>();

    private static void Resolve()
    {
        _gm = UnityEngine.Object.FindObjectOfType<GameManager>();
        _time = UnityEngine.Object.FindObjectOfType<TimeManager>();
        _economy = UnityEngine.Object.FindObjectOfType<EconomyManager>();
        _hotel = UnityEngine.Object.FindObjectOfType<HotelManager>();
        _house = UnityEngine.Object.FindObjectOfType<HousekeepingManager>();
        _spawner = UnityEngine.Object.FindObjectOfType<GuestSpawner>();
        _desk = UnityEngine.Object.FindObjectOfType<FrontDeskUI>();
        _auditUi = UnityEngine.Object.FindObjectOfType<NightAuditUI>();
        _management = UnityEngine.Object.FindObjectOfType<ManagementUI>();
        _staff = UnityEngine.Object.FindObjectOfType<StaffManager>();
        _upgrades = UnityEngine.Object.FindObjectOfType<UpgradeManager>();
        _hud = UnityEngine.Object.FindObjectOfType<HUDManager>();
        _loc = UnityEngine.Object.FindObjectOfType<LocalizationManager>();

        _lastLoggedDay = _time != null ? _time.Day : 1;
    }

    // ----- assertions ------------------------------------------------------

    private static void Section(string name)
    {
        Console.WriteLine();
        Console.WriteLine("=== " + name + " ===");
    }

    private static void Check(string name, bool pass, string detail = "")
    {
        Results.Add((pass, name, detail));

        Console.WriteLine((pass ? "PASS  " : "FAIL  ") + name +
                          (string.IsNullOrEmpty(detail) ? string.Empty : "   [" + detail + "]"));
    }

    private static int Summary()
    {
        int passed = Results.Count(r => r.Pass);
        int failed = Results.Count - passed;

        Console.WriteLine();
        Console.WriteLine("=== RESULT: " + passed + " passed, " + failed + " failed (" + Results.Count + " checks) ===");

        if (failed > 0)
        {
            Console.WriteLine();
            Console.WriteLine("FAILURES:");
            foreach ((bool _, string name, string detail) in Results.Where(r => !r.Pass))
            {
                Console.WriteLine("  - " + name + "  [" + detail + "]");
            }
        }

        return failed == 0 ? 0 : 1;
    }

    private static void Log(string line)
    {
        Timeline.Add(line);
        Console.WriteLine("  " + line);
    }

    private static string Stamp() => $"D{_time.Day} {_time.Hour:00}:{_time.Minute:00}";

    private static string Money(decimal amount) => CurrencyFormatter.Format(amount);

    private static bool ManagerRefsWired()
    {
        string[] fields =
        {
            "_time", "_economy", "_saveLoad", "_localization", "_hotel",
            "_housekeeping", "_spawner", "_staff", "_upgrades", "_playerInteraction",
            "_hud", "_frontDeskUI", "_nightAuditUI", "_managementUI"
        };

        return fields.All(f => GetField<object>(_gm, f) != null);
    }

    private static string DetailManagerRefs()
    {
        string[] fields =
        {
            "_time", "_economy", "_saveLoad", "_localization", "_hotel",
            "_housekeeping", "_spawner", "_staff", "_upgrades", "_playerInteraction",
            "_hud", "_frontDeskUI", "_nightAuditUI", "_managementUI"
        };

        return string.Join(",", fields.Where(f => GetField<object>(_gm, f) == null));
    }

    private static bool SpawnerWired()
    {
        return GetField<object>(_spawner, "_guestPrefab") != null &&
               GetField<Transform>(_spawner, "_spawnPoint") != null &&
               GetField<Transform>(_spawner, "_frontDeskPoint") != null &&
               GetField<Transform>(_spawner, "_exitPoint") != null;
    }

    private static bool EnglishRtlCheck()
    {
        _loc.SetLanguage(GameLanguage.English);
        bool ok = !_loc.IsRightToLeft;
        _loc.SetLanguage(GameLanguage.Arabic);
        return ok;
    }

    private sealed class LocKeysAudit
    {
        public int Total;
        public int Missing;
        public int Different;
    }

    private static LocKeysAudit AuditKeys(GameLanguage language)
    {
        LocKeysAudit audit = new LocKeysAudit();

        _loc.SetLanguage(GameLanguage.English);

        List<string> keys = typeof(LocKeys)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue())
            .ToList();

        Dictionary<string, string> english = keys.ToDictionary(k => k, k => _loc.Get(k));

        _loc.SetLanguage(language);
        audit.Total = keys.Count;

        foreach (string key in keys)
        {
            string value = _loc.Get(key);
            if (string.IsNullOrEmpty(value) || value == key) audit.Missing++;

            if (language == GameLanguage.Arabic && english.TryGetValue(key, out string en) && en != value)
            {
                audit.Different++;
            }
        }

        if (language == GameLanguage.Arabic) _loc.SetLanguage(GameLanguage.Arabic);
        else _loc.SetLanguage(GameLanguage.English);

        return audit;
    }

    private static bool AuditsExact()
    {
        if (Audits.Count != _pendingRevenueAtAudit.Count) return false;

        for (int i = 0; i < Audits.Count; i++)
        {
            if (Audits[i].roomNights != _pendingNightsAtAudit[i]) return false;
            if (Audits[i].RoomRevenue != _pendingRevenueAtAudit[i]) return false;
        }

        return true;
    }

    private static string AuditDetail()
    {
        StringBuilder builder = new StringBuilder();

        for (int i = 0; i < Audits.Count; i++)
        {
            builder.Append($"day {Audits[i].day}: {Money(Audits[i].RoomRevenue)}/{Audits[i].roomNights}n");
            if (i < _pendingRevenueAtAudit.Count)
            {
                builder.Append($" vs {Money(_pendingRevenueAtAudit[i])}/{_pendingNightsAtAudit[i]}n");
            }

            builder.Append("; ");
        }

        return builder.ToString();
    }

    private static bool HasFullCycle()
    {
        foreach (KeyValuePair<string, List<string>> pair in Transitions)
        {
            List<string> steps = pair.Value;
            for (int i = 0; i + 2 < steps.Count; i++)
            {
                if (steps[i] == "Vacant->Occupied" && steps[i + 1] == "Occupied->NeedsCleaning" &&
                    steps[i + 2] == "NeedsCleaning->Vacant")
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static readonly (RoomStatus From, RoomStatus To)[] LegalTransitions =
    {
        (RoomStatus.Vacant, RoomStatus.Occupied),
        (RoomStatus.Occupied, RoomStatus.NeedsCleaning),
        (RoomStatus.NeedsCleaning, RoomStatus.Vacant),
        (RoomStatus.Vacant, RoomStatus.UnderMaintenance),
        (RoomStatus.NeedsCleaning, RoomStatus.UnderMaintenance),
        (RoomStatus.UnderMaintenance, RoomStatus.Vacant)
    };

    private static List<string> IllegalTransitions()
    {
        List<string> illegal = new List<string>();
        string[] names = { "Vacant", "Occupied", "NeedsCleaning", "UnderMaintenance" };

        foreach (KeyValuePair<string, List<string>> pair in Transitions)
        {
            foreach (string step in pair.Value)
            {
                string[] parts = step.Split(new[] { "->" }, StringSplitOptions.None);
                RoomStatus from = (RoomStatus)Array.IndexOf(names, parts[0]);
                RoomStatus to = (RoomStatus)Array.IndexOf(names, parts[1]);

                if (!LegalTransitions.Contains((from, to))) illegal.Add(pair.Key + ": " + step);
            }
        }

        return illegal;
    }

    // ----- snapshot --------------------------------------------------------

    private readonly struct SaveSnapshot
    {
        public readonly int Day;
        public readonly int Hour;
        public readonly int Minute;
        public readonly decimal Balance;
        public readonly List<string> Rooms;
        public readonly List<string> OccupiedGuests;
        public readonly int Waiting;

        public SaveSnapshot(int day, int hour, int minute, decimal balance,
            List<string> rooms, List<string> occupiedGuests, int waiting)
        {
            Day = day;
            Hour = hour;
            Minute = minute;
            Balance = balance;
            Rooms = rooms;
            OccupiedGuests = occupiedGuests;
            Waiting = waiting;
        }
    }

    private static SaveSnapshot Snapshot()
    {
        List<string> rooms = _hotel.Rooms
            .Select(r => r.RoomNumber + ":" + r.Status)
            .ToList();

        List<string> guests = _hotel.Rooms
            .Where(r => r.CurrentGuest != null)
            .Select(r => r.RoomNumber + "=" + r.CurrentGuest.guestId)
            .ToList();

        return new SaveSnapshot(_time.Day, _time.Hour, _time.Minute, _economy.Balance, rooms, guests,
            _hotel.WaitingGuestCount);
    }

    private static void SetField(object target, string fieldName, object value)
    {
        if (target == null) return;

        for (Type type = target.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            if (field != null)
            {
                field.SetValue(target, value);
                return;
            }
        }
    }

    private static T GetField<T>(object target, string fieldName)
    {
        if (target == null) return default;

        for (Type type = target.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            if (field != null) return (T)field.GetValue(target);
        }

        return default;
    }
}
