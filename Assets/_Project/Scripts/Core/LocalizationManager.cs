using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace HotelTycoon.Core
{
    public enum GameLanguage
    {
        English = 0,
        Arabic = 1
    }

    /// <summary>
    /// Lightweight localization service. UI scripts ask for keys, never literals.
    /// English and Arabic are built in, and designers can override or add entries
    /// per language from the inspector (<see cref="_overrides"/>), so shipping a
    /// new language never requires touching gameplay scripts.
    /// </summary>
    public sealed class LocalizationManager : MonoBehaviour, ISaveable
    {
        [Serializable]
        private sealed class LocalizationEntry
        {
            public string key;
            public string value;
        }

        [Serializable]
        private sealed class LocalizationTableOverride
        {
            public GameLanguage language;
            public List<LocalizationEntry> entries = new List<LocalizationEntry>();
        }

        [Header("Language")]
        [SerializeField] private GameLanguage _defaultLanguage = GameLanguage.English;

        [Tooltip("Optional inspector overrides layered on top of the built-in tables.")]
        [SerializeField] private List<LocalizationTableOverride> _overrides = new List<LocalizationTableOverride>();

        private readonly Dictionary<string, string> _active = new Dictionary<string, string>(64);
        private GameLanguage _language;

        public event Action<GameLanguage> LanguageChanged;

        public GameLanguage Language => _language;
        public bool IsRightToLeft => _language == GameLanguage.Arabic;

        public void Initialize()
        {
            SetLanguage(_defaultLanguage, notify: false);
        }

        public void SetLanguage(GameLanguage language, bool notify = true)
        {
            _language = language;
            Rebuild();
            if (notify)
            {
                LanguageChanged?.Invoke(_language);
            }
        }

        /// <summary>Returns the translated string, or the key itself when missing.</summary>
        public string Get(string key)
        {
            return !string.IsNullOrEmpty(key) && _active.TryGetValue(key, out string value) ? value : key;
        }

        /// <summary>
        /// Safe formatting variant: missing keys degrade to the key, never to an exception.
        /// Call this during event/UI refreshes, not every frame.
        /// </summary>
        public string Get(string key, params object[] args)
        {
            string template = Get(key);
            if (args == null || args.Length == 0)
            {
                return template;
            }

            try
            {
                return string.Format(CultureInfo.InvariantCulture, template, args);
            }
            catch (FormatException)
            {
                Debug.LogWarning($"[Localization] Format mismatch for key '{key}': '{template}'");
                return template;
            }
        }

        /// <summary>Rebuilds the active lookup: English fallback, then the selected language.</summary>
        private void Rebuild()
        {
            _active.Clear();

            // English acts as the fallback layer so a partially translated language
            // still shows readable text instead of raw keys.
            foreach (KeyValuePair<string, string> pair in EnglishDefaults)
            {
                _active[pair.Key] = pair.Value;
            }

            if (_language == GameLanguage.Arabic)
            {
                foreach (KeyValuePair<string, string> pair in ArabicDefaults)
                {
                    _active[pair.Key] = pair.Value;
                }
            }

            for (int i = 0; i < _overrides.Count; i++)
            {
                LocalizationTableOverride table = _overrides[i];
                if (table == null || table.language != _language || table.entries == null)
                {
                    continue;
                }

                for (int j = 0; j < table.entries.Count; j++)
                {
                    LocalizationEntry entry = table.entries[j];
                    if (entry != null && !string.IsNullOrEmpty(entry.key))
                    {
                        _active[entry.key] = entry.value;
                    }
                }
            }
        }

        public void WriteTo(HotelSaveData data)
        {
            data.language = (int)_language;
        }

        public void ReadFrom(HotelSaveData data)
        {
            SetLanguage((GameLanguage)data.language);
        }

        private static readonly Dictionary<string, string> EnglishDefaults = new Dictionary<string, string>
        {
            { LocKeys.GameTitle, "Sunset Bay Hotel" },
            { LocKeys.HudDay, "Day {0}" },
            { LocKeys.HudClock, "{0:00}:{1:00}" },
            { LocKeys.HudMoney, "Balance {0}" },
            { LocKeys.HudOccupancy, "Rooms {0}/{1} · {2}% occupied" },
            { LocKeys.HudHousekeeping, "Housekeeping queue: {0}" },
            { LocKeys.HudSpeed, "Speed: {0}" },
            { LocKeys.HudPaused, "Paused" },
            { LocKeys.HudSpeedNormal, "Normal" },
            { LocKeys.HudSpeedFast, "Fast" },
            { LocKeys.HudSpeedUltra, "Ultra" },
            { LocKeys.HudStars, "Hotel {0}/5 ★" },

            { LocKeys.RoomStatusVacant, "Vacant" },
            { LocKeys.RoomStatusOccupied, "Occupied" },
            { LocKeys.RoomStatusNeedsCleaning, "Needs cleaning" },
            { LocKeys.RoomStatusUnderMaintenance, "Under maintenance" },
            { LocKeys.PromptRoomIdle, "Room {0} · {1}  [E] Request maintenance" },
            { LocKeys.PromptRoomBusy, "Room {0} · {1}" },
            { LocKeys.RoomTypeSingle, "Single" },
            { LocKeys.RoomTypeDouble, "Double" },
            { LocKeys.RoomTypeSuite, "Suite" },

            { LocKeys.FrontDeskTitle, "Front Desk" },
            { LocKeys.FrontDeskNoGuest, "No guests are waiting." },
            { LocKeys.FrontDeskNoRoom, "No vacant rooms." },
            { LocKeys.FrontDeskGuestLine, "{0} · party of {1} · {2} nights\nSatisfaction {3}% · budget {4}" },
            { LocKeys.FrontDeskRoomLine, "Room {0} · {1} · {2}/night · sleeps {3}" },
            { LocKeys.FrontDeskCheckIn, "Check in" },
            { LocKeys.FrontDeskPrev, "⟨ Prev" },
            { LocKeys.FrontDeskNext, "Next ⟩" },
            { LocKeys.FrontDeskClose, "Close" },
            { LocKeys.FrontDeskHint, "F to close · pick a guest and a room, then confirm." },
            { LocKeys.FrontDeskWaitingCount, "Waiting: {0}" },
            { LocKeys.FrontDeskSuccess, "{0} checked into room {1}." },
            { LocKeys.FrontDeskVip, "VIP" },
            { LocKeys.FrontDeskPreferenceLine, "Prefers: {0}" },
            { LocKeys.FrontDeskChannelLine, "Booking: {0}" },
            { LocKeys.FrontDeskFolioLine, "Extras on folio: {0}" },
            { LocKeys.FrontDeskBlacklist, "Blacklist" },
            { LocKeys.FrontDeskInspect, "Inspect room" },
            { LocKeys.FrontDeskInspected, "Inspected ✓" },
            { LocKeys.FrontDeskLostFound, "Lost & found ({0})" },
            { LocKeys.FrontDeskLostFoundEmpty, "Nothing left behind in the rooms." },
            { LocKeys.FrontDeskLostItemLine, "{0} · room {1} · {2}" },
            { LocKeys.FrontDeskReturnItem, "Return" },

            { LocKeys.NightAuditTitle, "Night audit · Day {0}" },
            { LocKeys.NightAuditOccupancy, "Occupied rooms: {0}/{1} ({2}%)" },
            { LocKeys.NightAuditRoomNights, "Room nights posted: {0}" },
            { LocKeys.NightAuditRevenue, "Room revenue posted: {0}" },
            { LocKeys.NightAuditGuests, "Guests in house: {0}" },
            { LocKeys.NightAuditHint, "The hotel clock is paused. Review the numbers, then start the new day." },
            { LocKeys.NightAuditApprove, "Start new day" },
            { LocKeys.NightAuditSellable, "Sellable rooms: {0} (out-of-order excluded)" },
            { LocKeys.NightAuditAdr, "ADR: {0}" },
            { LocKeys.NightAuditRevPar, "RevPAR: {0}" },
            { LocKeys.NightAuditExtras, "Extras revenue: {0}" },
            { LocKeys.NightAuditCommission, "OTA commissions: -{0}" },
            { LocKeys.NightAuditMaintenance, "Maintenance costs: -{0}" },
            { LocKeys.NightAuditNetProfit, "Net daily profit: {0}" },

            { LocKeys.NoticeGuestArrived, "{0} has arrived and is waiting at the front desk." },
            { LocKeys.NoticeGuestCheckedOut, "{0} checked out of room {1}." },
            { LocKeys.NoticeCleaningQueued, "Room {0} needs housekeeping." },
            { LocKeys.NoticeCleaningDone, "Room {0} is clean and available." },
            { LocKeys.NoticeMaintenanceStarted, "Maintenance started in room {0}." },
            { LocKeys.NoticeMaintenanceDone, "Room {0} is back in service." },
            { LocKeys.NoticeMaintenanceUnaffordable, "Not enough cash for the maintenance call-out." },
            { LocKeys.NoticeMaintenanceUnavailable, "Maintenance cannot be requested for that room." },
            { LocKeys.NoticeSaved, "Game saved." },
            { LocKeys.NoticeLoaded, "Save loaded." },
            { LocKeys.NoticeNothingToLoad, "No save file found." },
            { LocKeys.NoticeBlacklisted, "{0} is blacklisted and will be refused." },
            { LocKeys.NoticeInspected, "Room {0} is inspected and ready for the next guest." },
            { LocKeys.NoticeLostItemFound, "{0} was found in room {1}." },
            { LocKeys.NoticeLostItemReturned, "{0} returned · +{1}" },
            { LocKeys.NoticeExtraCharge, "{0} · {1} posted to the folio." },
            { LocKeys.NoticeFolioSettled, "{0} settled extras: {1}" },
            { LocKeys.NoticeReviewReceived, "{0} rated the stay {1}/5." },
            { LocKeys.NoticeStarsChanged, "Hotel rating is now {0}/5." },

            { LocKeys.FailNoGuest, "Select a guest first." },
            { LocKeys.FailNoRoom, "Select a vacant room first." },
            { LocKeys.FailRoomBusy, "That room is not available." },
            { LocKeys.FailPartyTooLarge, "The room cannot host that party size." },
            { LocKeys.FailCannotAfford, "The guest cannot afford this stay." },
            { LocKeys.FailGuestGone, "That guest is no longer waiting." },
            { LocKeys.FailGuestBlacklisted, "This guest is blacklisted at our front desk." },

            { LocKeys.ExtraMinibar, "Minibar" },
            { LocKeys.ExtraLaundry, "Laundry" },
            { LocKeys.ExtraBreakfast, "Breakfast" },

            { LocKeys.LostItemWatch, "Watch" },
            { LocKeys.LostItemPhone, "Phone" },
            { LocKeys.LostItemPassport, "Passport" },
            { LocKeys.LostItemSunglasses, "Sunglasses" },

            { LocKeys.ReviewStars5, "Perfect stay, we will be back." },
            { LocKeys.ReviewStars4, "Very good, only a couple of small things." },
            { LocKeys.ReviewStars3, "Fine for the price." },
            { LocKeys.ReviewStars2, "Disappointing; the room was not what we expected." },
            { LocKeys.ReviewStars1, "We will not be staying here again." },
            { LocKeys.ReviewLostItemReturned, "They returned my lost item. Wonderful service." },

            { LocKeys.PreferenceNone, "No preference" },
            { LocKeys.PreferenceHighFloor, "High floor" },
            { LocKeys.PreferenceQuietRoom, "Quiet room" },
            { LocKeys.PreferenceSuiteOnly, "Suite only" },

            { LocKeys.ChannelWalkIn, "Walk-in" },
            { LocKeys.ChannelOta, "BookNow (OTA)" },

            { LocKeys.MaintenanceGuestReported, "Guest reported a maintenance issue" },

            // Phase 3 · management
            { LocKeys.ManageTitle, "Hotel management" },
            { LocKeys.ManageBalance, "Balance {0}" },
            { LocKeys.ManageClose, "Close" },
            { LocKeys.ManageHint, "M to close · upgrades are permanent per room · payroll and utilities post at the 03:00 audit." },
            { LocKeys.ManageNoRooms, "No rooms available." },
            { LocKeys.ManageRoomLine, "Room {0} · {1}/night · {2}/{3} upgrades" },
            { LocKeys.ManageUpgradeBuy, "{0} · {1}" },
            { LocKeys.ManageUpgradeOwned, "{0} ✓" },
            { LocKeys.ManageUpgradeNone, "Upgrade" },
            { LocKeys.ManageUpgradeUnavailable, "That upgrade cannot be installed right now." },
            { LocKeys.ManagePurchased, "{0} installed in room {1}." },
            { LocKeys.ManageAlreadyOwned, "That upgrade is already installed in this room." },
            { LocKeys.ManageNoCash, "Not enough cash for that purchase." },
            { LocKeys.ManageRosterFull, "No free slot for {0}: the team is full." },
            { LocKeys.ManageStaffLine, "{0} · {1}/day" },
            { LocKeys.ManageStaffHired, "{0} ✓ hired" },
            { LocKeys.ManagePayrollLine, "Team {0}/{1} · payroll {2}/day" },
            { LocKeys.ManageFloorButton, "Unlock floor 2 · {0}" },
            { LocKeys.ManageFloorRequirements, "Floor 2 needs {0}★ · the hotel is at {1}★" },
            { LocKeys.ManageFloorUnlocked, "Floor 2 is open · {0} sellable rooms" },
            { LocKeys.ManageFloorUnlockedShort, "Floor 2 unlocked ✓" },
            { LocKeys.ManageFloorNotEnoughStars, "Floor 2 needs a {0}★ rating." },

            { LocKeys.UpgradeSmartTv, "Smart TV" },
            { LocKeys.UpgradePremiumBed, "Premium bed" },
            { LocKeys.UpgradeLuxuryAc, "Luxury AC" },
            { LocKeys.UpgradeDecorPackage, "Decor package" },

            { LocKeys.StaffNone, "Staff" },
            { LocKeys.StaffHousekeeper, "Housekeeper" },
            { LocKeys.StaffReceptionist, "Receptionist" },
            { LocKeys.StaffMaintenanceTech, "Maintenance tech" },

            { LocKeys.NoticeStaffHired, "{0} hired." },
            { LocKeys.NoticeStaffFired, "{0} dismissed." },
            { LocKeys.NoticePayroll, "Payroll paid: {0}" },
            { LocKeys.NoticeRoomUpgraded, "{0} installed in room {1}." },
            { LocKeys.NoticeFloorTwo, "Floor 2 is open: 4 more rooms are now sellable." },

            { LocKeys.NightAuditPayroll, "Payroll: -{0}" },
            { LocKeys.NightAuditUtilities, "Utilities: -{0}" },

            // Phase 4 · random events
            { LocKeys.EventTouristWaveTitle, "Tourist wave" },
            { LocKeys.EventTouristWaveDesc,
                "The town is buzzing: arrivals are 50% faster and guest budgets are 20% higher for the rest of the day." },
            { LocKeys.EventPowerOutageTitle, "Power outage" },
            { LocKeys.EventPowerOutageDesc,
                "The block lost power. Pay for the emergency generator or wait it out." },
            { LocKeys.EventInspectorTitle, "Mystery quality inspector" },
            { LocKeys.EventInspectorDesc,
                "A quality inspector booked a room. An inspected room with at least one upgrade earns a {0} excellence grant." },
            { LocKeys.EventNoiseTitle, "Noise complaint" },
            { LocKeys.EventNoiseDesc, "A guest is complaining about noise from the neighbouring room." },

            { LocKeys.EventChoiceAcknowledge, "Got it" },
            { LocKeys.EventChoicePayGenerator, "Emergency generator · {0}" },
            { LocKeys.EventChoiceWaitOutage, "Wait it out" },
            { LocKeys.EventChoiceAddressNoise, "Address it now" },
            { LocKeys.EventChoiceIgnoreNoise, "Ignore it" },

            { LocKeys.EventBannerLine, "{0} — {1}" },
            { LocKeys.EventNoActive, "No events today" },

            { LocKeys.NoticeEventTriggered, "Today's event: {0}" },
            { LocKeys.NoticeGeneratorPaid, "Emergency generator paid: {0}" },
            { LocKeys.NoticeOutagePenalty, "The outage cost every guest 10 satisfaction." },
            { LocKeys.NoticeNoisePenalty, "Ignored noise cost neighbouring guests 12 satisfaction." },
            { LocKeys.NoticeNoiseHandled, "The noise complaint was settled." },
            { LocKeys.NoticeTouristWave, "Tourist wave: arrivals +50%, budgets +20%." },
            { LocKeys.NoticeInspectorArrived, "A quality inspector is waiting at the front desk." },
            { LocKeys.NoticeInspectorGrant, "Excellence grant awarded: {0}" },
            { LocKeys.NoticeInspectorNoGrant, "The inspector left without awarding a grant." },

            { LocKeys.ReviewInspectorGrant, "Spotless upgraded room. An example for the whole industry." },
            { LocKeys.ReviewInspectorNoGrant, "Acceptable stay, but the room did not stand out." },

            // Phase 4 · dynamic pricing
            { LocKeys.PricingTitle, "Nightly pricing" },
            { LocKeys.PricingLine, "Rate {0} · average {1}" },
            { LocKeys.PricingStepMinus20, "-20%" },
            { LocKeys.PricingStepMinus10, "-10%" },
            { LocKeys.PricingStepBase, "0%" },
            { LocKeys.PricingStepPlus10, "+10%" },
            { LocKeys.PricingStepPlus20, "+20%" },
            { LocKeys.NoticePriceChanged, "Nightly prices set to {0}." },

            // Phase 4 · milestones
            { LocKeys.MilestoneFirstCheckInTitle, "First check-in" },
            { LocKeys.MilestoneFirstCheckInDesc, "Welcome your first guest." },
            { LocKeys.MilestoneFirstInspectionTitle, "First inspected room" },
            { LocKeys.MilestoneFirstInspectionDesc, "Inspect a clean room before a guest arrives." },
            { LocKeys.MilestoneFirstUpgradeTitle, "First room upgrade" },
            { LocKeys.MilestoneFirstUpgradeDesc, "Install an upgrade in any room." },
            { LocKeys.MilestoneFirstHireTitle, "First staff hire" },
            { LocKeys.MilestoneFirstHireDesc, "Hire your first team member." },
            { LocKeys.MilestoneFourStarsTitle, "Reach 4.0 stars" },
            { LocKeys.MilestoneFourStarsDesc, "Lift the hotel rating to four stars." },
            { LocKeys.MilestoneFloorTwoTitle, "Unlock floor 2" },
            { LocKeys.MilestoneFloorTwoDesc, "Open the expansion wing." },

            { LocKeys.MilestoneHeader, "Milestones {0}/{1}" },
            { LocKeys.MilestoneLine, "{0} {1} · {2}" },
            { LocKeys.MilestoneDoneMark, "✓" },
            { LocKeys.MilestonePendingMark, "○" },
            { LocKeys.NoticeMilestone, "Milestone complete: {0} +{1}" },

            // Phase 4 · audio
            { LocKeys.AudioMute, "Mute audio" },
            { LocKeys.AudioUnmute, "Unmute audio" },
            { LocKeys.NoticeAudioMuted, "Audio muted." },
            { LocKeys.NoticeAudioUnmuted, "Audio unmuted." }
        };

        private static readonly Dictionary<string, string> ArabicDefaults = new Dictionary<string, string>
        {
            { LocKeys.GameTitle, "فندق سانسيت باي" },
            { LocKeys.HudDay, "اليوم {0}" },
            { LocKeys.HudClock, "{0:00}:{1:00}" },
            { LocKeys.HudMoney, "الرصيد {0}" },
            { LocKeys.HudOccupancy, "الغرف {0}/{1} · نسبة الإشغال {2}%" },
            { LocKeys.HudHousekeeping, "قائمة التنظيف: {0}" },
            { LocKeys.HudSpeed, "السرعة: {0}" },
            { LocKeys.HudPaused, "متوقف مؤقتًا" },
            { LocKeys.HudSpeedNormal, "عادي" },
            { LocKeys.HudSpeedFast, "سريع" },
            { LocKeys.HudSpeedUltra, "فائق" },
            { LocKeys.HudStars, "تقييم الفندق {0}/5 ★" },

            { LocKeys.RoomStatusVacant, "شاغرة" },
            { LocKeys.RoomStatusOccupied, "مشغولة" },
            { LocKeys.RoomStatusNeedsCleaning, "بحاجة إلى تنظيف" },
            { LocKeys.RoomStatusUnderMaintenance, "تحت الصيانة" },
            { LocKeys.PromptRoomIdle, "الغرفة {0} · {1}  [E] طلب صيانة" },
            { LocKeys.PromptRoomBusy, "الغرفة {0} · {1}" },
            { LocKeys.RoomTypeSingle, "فردية" },
            { LocKeys.RoomTypeDouble, "مزدوجة" },
            { LocKeys.RoomTypeSuite, "جناح" },

            { LocKeys.FrontDeskTitle, "مكتب الاستقبال" },
            { LocKeys.FrontDeskNoGuest, "لا يوجد ضيوف في الانتظار." },
            { LocKeys.FrontDeskNoRoom, "لا توجد غرف شاغرة." },
            { LocKeys.FrontDeskGuestLine, "{0} · عدد الضيوف {1} · {2} ليالٍ\nالرضا {3}% · الميزانية {4}" },
            { LocKeys.FrontDeskRoomLine, "الغرفة {0} · {1} · {2} لليلة · تتسع لـ {3}" },
            { LocKeys.FrontDeskCheckIn, "تسجيل الوصول" },
            { LocKeys.FrontDeskPrev, "⟨ السابق" },
            { LocKeys.FrontDeskNext, "التالي ⟩" },
            { LocKeys.FrontDeskClose, "إغلاق" },
            { LocKeys.FrontDeskHint, "F للإغلاق · اختر ضيفًا وغرفة ثم أكّد." },
            { LocKeys.FrontDeskWaitingCount, "في الانتظار: {0}" },
            { LocKeys.FrontDeskSuccess, "تم تسجيل {0} في الغرفة {1}." },
            { LocKeys.FrontDeskVip, "كبار الشخصيات" },
            { LocKeys.FrontDeskPreferenceLine, "يفضل: {0}" },
            { LocKeys.FrontDeskChannelLine, "قناة الحجز: {0}" },
            { LocKeys.FrontDeskFolioLine, "إضافات على الحساب: {0}" },
            { LocKeys.FrontDeskBlacklist, "حظر" },
            { LocKeys.FrontDeskInspect, "فحص الغرفة" },
            { LocKeys.FrontDeskInspected, "تم الفحص ✓" },
            { LocKeys.FrontDeskLostFound, "المفقودات ({0})" },
            { LocKeys.FrontDeskLostFoundEmpty, "لا توجد أشياء منسية في الغرف." },
            { LocKeys.FrontDeskLostItemLine, "{0} · الغرفة {1} · {2}" },
            { LocKeys.FrontDeskReturnItem, "إرجاع" },

            { LocKeys.NightAuditTitle, "التدقيق الليلي · اليوم {0}" },
            { LocKeys.NightAuditOccupancy, "الغرف المشغولة: {0}/{1} ({2}%)" },
            { LocKeys.NightAuditRoomNights, "ليالٍ محتسبة: {0}" },
            { LocKeys.NightAuditRevenue, "إيراد الغرف المحتسب: {0}" },
            { LocKeys.NightAuditGuests, "الضيوف في الفندق: {0}" },
            { LocKeys.NightAuditHint, "ساعة الفندق متوقفة. راجع الأرقام ثم ابدأ اليوم الجديد." },
            { LocKeys.NightAuditApprove, "بدء يوم جديد" },
            { LocKeys.NightAuditSellable, "الغرف القابلة للبيع: {0} (بدون الغرف المعطلة)" },
            { LocKeys.NightAuditAdr, "متوسط سعر الغرفة (ADR): {0}" },
            { LocKeys.NightAuditRevPar, "الإيراد لكل غرفة متاحة (RevPAR): {0}" },
            { LocKeys.NightAuditExtras, "إيراد الإضافات: {0}" },
            { LocKeys.NightAuditCommission, "عمولات منصات الحجز: -{0}" },
            { LocKeys.NightAuditMaintenance, "تكاليف الصيانة: -{0}" },
            { LocKeys.NightAuditNetProfit, "صافي الربح اليومي: {0}" },

            { LocKeys.NoticeGuestArrived, "وصل {0} وينتظر في مكتب الاستقبال." },
            { LocKeys.NoticeGuestCheckedOut, "غادر {0} الغرفة {1}." },
            { LocKeys.NoticeCleaningQueued, "الغرفة {0} بحاجة إلى تنظيف." },
            { LocKeys.NoticeCleaningDone, "الغرفة {0} نظيفة ومتاحة." },
            { LocKeys.NoticeMaintenanceStarted, "بدأت الصيانة في الغرفة {0}." },
            { LocKeys.NoticeMaintenanceDone, "عادت الغرفة {0} إلى الخدمة." },
            { LocKeys.NoticeMaintenanceUnaffordable, "لا يوجد مال كافٍ لطلب الصيانة." },
            { LocKeys.NoticeMaintenanceUnavailable, "لا يمكن طلب صيانة لهذه الغرفة." },
            { LocKeys.NoticeSaved, "تم حفظ اللعبة." },
            { LocKeys.NoticeLoaded, "تم تحميل الحفظ." },
            { LocKeys.NoticeNothingToLoad, "لا يوجد ملف حفظ." },
            { LocKeys.NoticeBlacklisted, "تم حظر {0} وسيُرفض عند الوصول." },
            { LocKeys.NoticeInspected, "تم فحص الغرفة {0} وهي جاهزة للضيف القادم." },
            { LocKeys.NoticeLostItemFound, "تم العثور على {0} في الغرفة {1}." },
            { LocKeys.NoticeLostItemReturned, "تم إرجاع {0} · +{1}" },
            { LocKeys.NoticeExtraCharge, "{0} · تمت إضافة {1} إلى الحساب." },
            { LocKeys.NoticeFolioSettled, "تمت تسوية إضافات {0}: {1}" },
            { LocKeys.NoticeReviewReceived, "قيّم {0} الإقامة {1}/5." },
            { LocKeys.NoticeStarsChanged, "تقييم الفندق الآن {0}/5." },

            { LocKeys.FailNoGuest, "اختر ضيفًا أولًا." },
            { LocKeys.FailNoRoom, "اختر غرفة شاغرة أولًا." },
            { LocKeys.FailRoomBusy, "هذه الغرفة غير متاحة." },
            { LocKeys.FailPartyTooLarge, "الغرفة لا تتسع لعدد الضيوف." },
            { LocKeys.FailCannotAfford, "الضيف لا يستطيع تحمّل تكلفة الإقامة." },
            { LocKeys.FailGuestGone, "هذا الضيف لم يعد في الانتظار." },
            { LocKeys.FailGuestBlacklisted, "هذا الضيف محظور في مكتب الاستقبال." },

            { LocKeys.ExtraMinibar, "المني بار" },
            { LocKeys.ExtraLaundry, "الغسيل" },
            { LocKeys.ExtraBreakfast, "الفطور" },

            { LocKeys.LostItemWatch, "ساعة" },
            { LocKeys.LostItemPhone, "هاتف" },
            { LocKeys.LostItemPassport, "جواز سفر" },
            { LocKeys.LostItemSunglasses, "نظارات شمسية" },

            { LocKeys.ReviewStars5, "إقامة رائعة، سنعود بالتأكيد." },
            { LocKeys.ReviewStars4, "جيدة جدًا، مع ملاحظتين بسيطتين." },
            { LocKeys.ReviewStars3, "مقبولة مقابل السعر." },
            { LocKeys.ReviewStars2, "مخيبة للآمال؛ الغرفة لم تكن كما توقعنا." },
            { LocKeys.ReviewStars1, "لن نقيم هنا مرة أخرى." },
            { LocKeys.ReviewLostItemReturned, "أعادوا لي غرضي المفقود. خدمة رائعة." },

            { LocKeys.PreferenceNone, "بدون تفضيل" },
            { LocKeys.PreferenceHighFloor, "طابق مرتفع" },
            { LocKeys.PreferenceQuietRoom, "غرفة هادئة" },
            { LocKeys.PreferenceSuiteOnly, "جناح فقط" },

            { LocKeys.ChannelWalkIn, "حضور مباشر" },
            { LocKeys.ChannelOta, "BookNow (منصة حجز)" },

            { LocKeys.MaintenanceGuestReported, "أبلغ الضيف عن مشكلة صيانة" },

            // المرحلة 3 · الإدارة
            { LocKeys.ManageTitle, "إدارة الفندق" },
            { LocKeys.ManageBalance, "الرصيد {0}" },
            { LocKeys.ManageClose, "إغلاق" },
            { LocKeys.ManageHint, "M للإغلاق · التحسينات دائمة لكل غرفة · الرواتب والمرافق تُحتسب في تدقيق 03:00." },
            { LocKeys.ManageNoRooms, "لا توجد غرف متاحة." },
            { LocKeys.ManageRoomLine, "الغرفة {0} · {1} لليلة · التحسينات {2}/{3}" },
            { LocKeys.ManageUpgradeBuy, "{0} · {1}" },
            { LocKeys.ManageUpgradeOwned, "{0} ✓" },
            { LocKeys.ManageUpgradeNone, "تحسين" },
            { LocKeys.ManageUpgradeUnavailable, "لا يمكن تركيب هذا التحسين الآن." },
            { LocKeys.ManagePurchased, "تم تركيب {0} في الغرفة {1}." },
            { LocKeys.ManageAlreadyOwned, "هذا التحسين مُركّب بالفعل في هذه الغرفة." },
            { LocKeys.ManageNoCash, "النقد غير كافٍ لهذه العملية." },
            { LocKeys.ManageRosterFull, "لا يوجد مكان شاغر لـ {0}: الفريق مكتمل." },
            { LocKeys.ManageStaffLine, "{0} · {1} يوميًا" },
            { LocKeys.ManageStaffHired, "{0} ✓ مُعيَّن" },
            { LocKeys.ManagePayrollLine, "الفريق {0}/{1} · الرواتب {2} يوميًا" },
            { LocKeys.ManageFloorButton, "فتح الطابق الثاني · {0}" },
            { LocKeys.ManageFloorRequirements, "الطابق الثاني يتطلب {0}★ · تقييم الفندق {1}★" },
            { LocKeys.ManageFloorUnlocked, "الطابق الثاني مفتوح · {0} غرفة قابلة للبيع" },
            { LocKeys.ManageFloorUnlockedShort, "الطابق الثاني مفتوح ✓" },
            { LocKeys.ManageFloorNotEnoughStars, "الطابق الثاني يتطلب تقييم {0}★." },

            { LocKeys.UpgradeSmartTv, "تلفاز ذكي" },
            { LocKeys.UpgradePremiumBed, "سرير فاخر" },
            { LocKeys.UpgradeLuxuryAc, "تكييف فاخر" },
            { LocKeys.UpgradeDecorPackage, "حزمة ديكور" },

            { LocKeys.StaffNone, "الموظفون" },
            { LocKeys.StaffHousekeeper, "عاملة تنظيف" },
            { LocKeys.StaffReceptionist, "موظف استقبال" },
            { LocKeys.StaffMaintenanceTech, "فني صيانة" },

            { LocKeys.NoticeStaffHired, "تم تعيين {0}." },
            { LocKeys.NoticeStaffFired, "تم إنهاء خدمة {0}." },
            { LocKeys.NoticePayroll, "تم دفع الرواتب: {0}" },
            { LocKeys.NoticeRoomUpgraded, "تم تركيب {0} في الغرفة {1}." },
            { LocKeys.NoticeFloorTwo, "الطابق الثاني مفتوح: 4 غرف إضافية قابلة للبيع." },

            { LocKeys.NightAuditPayroll, "الرواتب: -{0}" },
            { LocKeys.NightAuditUtilities, "المرافق: -{0}" },

            // المرحلة 4 · الأحداث العشوائية
            { LocKeys.EventTouristWaveTitle, "موجة سياحية" },
            { LocKeys.EventTouristWaveDesc,
                "المدينة مزدحمة: الوصول أسرع بنسبة 50% وميزانيات الضيوف أعلى بنسبة 20% لبقية اليوم." },
            { LocKeys.EventPowerOutageTitle, "انقطاع الكهرباء" },
            { LocKeys.EventPowerOutageDesc,
                "انقطعت الكهرباء عن الحي. ادفع للمولد الاحتياطي أو انتظر حتى تعود." },
            { LocKeys.EventInspectorTitle, "مفتش جودة سري" },
            { LocKeys.EventInspectorDesc,
                "حجز مفتش جودة غرفة. الغرفة المفتشة التي تحتوي على ترقية واحدة على الأقل تمنح منحة تميز بقيمة {0}." },
            { LocKeys.EventNoiseTitle, "شكوى ضوضاء" },
            { LocKeys.EventNoiseDesc, "أحد الضيوف يشتكي من ضوضاء الغرفة المجاورة." },

            { LocKeys.EventChoiceAcknowledge, "حسنًا" },
            { LocKeys.EventChoicePayGenerator, "المولد الاحتياطي · {0}" },
            { LocKeys.EventChoiceWaitOutage, "انتظر حتى تعود" },
            { LocKeys.EventChoiceAddressNoise, "معالجتها الآن" },
            { LocKeys.EventChoiceIgnoreNoise, "تجاهلها" },

            { LocKeys.EventBannerLine, "{0} — {1}" },
            { LocKeys.EventNoActive, "لا أحداث اليوم" },

            { LocKeys.NoticeEventTriggered, "حدث اليوم: {0}" },
            { LocKeys.NoticeGeneratorPaid, "تم دفع المولد الاحتياطي: {0}" },
            { LocKeys.NoticeOutagePenalty, "كلف انقطاع الكهرباء كل ضيف 10 نقاط رضا." },
            { LocKeys.NoticeNoisePenalty, "كلفت الضوضاء المتجاهلة الضيوف المجاورين 12 نقطة رضا." },
            { LocKeys.NoticeNoiseHandled, "تمت تسوية شكوى الضوضاء." },
            { LocKeys.NoticeTouristWave, "موجة سياحية: الوصول +50% والميزانيات +20%." },
            { LocKeys.NoticeInspectorArrived, "مفتش جودة ينتظر في مكتب الاستقبال." },
            { LocKeys.NoticeInspectorGrant, "تم منح منحة التميز: {0}" },
            { LocKeys.NoticeInspectorNoGrant, "غادر المفتش دون منح أي منحة." },

            { LocKeys.ReviewInspectorGrant, "غرفة مطورة نظيفة تمامًا. مثال يحتذى به في القطاع." },
            { LocKeys.ReviewInspectorNoGrant, "إقامة مقبولة، لكن الغرفة لم تكن مميزة." },

            // المرحلة 4 · التسعير الديناميكي
            { LocKeys.PricingTitle, "أسعار الليلة" },
            { LocKeys.PricingLine, "السعر {0} · المتوسط {1}" },
            { LocKeys.PricingStepMinus20, "-20%" },
            { LocKeys.PricingStepMinus10, "-10%" },
            { LocKeys.PricingStepBase, "0%" },
            { LocKeys.PricingStepPlus10, "+10%" },
            { LocKeys.PricingStepPlus20, "+20%" },
            { LocKeys.NoticePriceChanged, "تم ضبط أسعار الليلة على {0}." },

            // المرحلة 4 · الإنجازات
            { LocKeys.MilestoneFirstCheckInTitle, "أول تسجيل وصول" },
            { LocKeys.MilestoneFirstCheckInDesc, "رحّب بأول ضيف لك." },
            { LocKeys.MilestoneFirstInspectionTitle, "أول فحص غرفة" },
            { LocKeys.MilestoneFirstInspectionDesc, "افحص غرفة نظيفة قبل وصول الضيف." },
            { LocKeys.MilestoneFirstUpgradeTitle, "أول ترقية غرفة" },
            { LocKeys.MilestoneFirstUpgradeDesc, "ركّب ترقية في أي غرفة." },
            { LocKeys.MilestoneFirstHireTitle, "أول تعيين موظف" },
            { LocKeys.MilestoneFirstHireDesc, "وظّف أول عضو في الفريق." },
            { LocKeys.MilestoneFourStarsTitle, "الوصول إلى 4.0 نجوم" },
            { LocKeys.MilestoneFourStarsDesc, "ارفع تقييم الفندق إلى أربع نجوم." },
            { LocKeys.MilestoneFloorTwoTitle, "فتح الطابق الثاني" },
            { LocKeys.MilestoneFloorTwoDesc, "افتح جناح التوسعة." },

            { LocKeys.MilestoneHeader, "الإنجازات {0}/{1}" },
            { LocKeys.MilestoneLine, "{0} {1} · {2}" },
            { LocKeys.MilestoneDoneMark, "✓" },
            { LocKeys.MilestonePendingMark, "○" },
            { LocKeys.NoticeMilestone, "اكتمل الإنجاز: {0} +{1}" },

            // المرحلة 4 · الصوت
            { LocKeys.AudioMute, "كتم الصوت" },
            { LocKeys.AudioUnmute, "إلغاء كتم الصوت" },
            { LocKeys.NoticeAudioMuted, "تم كتم الصوت." },
            { LocKeys.NoticeAudioUnmuted, "تم إلغاء كتم الصوت." }
        };
    }
}
