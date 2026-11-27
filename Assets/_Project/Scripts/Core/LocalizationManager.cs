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

            { LocKeys.NightAuditTitle, "Night audit · Day {0}" },
            { LocKeys.NightAuditOccupancy, "Occupied rooms: {0}/{1} ({2}%)" },
            { LocKeys.NightAuditRoomNights, "Room nights posted: {0}" },
            { LocKeys.NightAuditRevenue, "Room revenue posted: {0}" },
            { LocKeys.NightAuditGuests, "Guests in house: {0}" },
            { LocKeys.NightAuditHint, "The hotel clock is paused. Review the numbers, then start the new day." },
            { LocKeys.NightAuditApprove, "Start new day" },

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

            { LocKeys.FailNoGuest, "Select a guest first." },
            { LocKeys.FailNoRoom, "Select a vacant room first." },
            { LocKeys.FailRoomBusy, "That room is not available." },
            { LocKeys.FailPartyTooLarge, "The room cannot host that party size." },
            { LocKeys.FailCannotAfford, "The guest cannot afford this stay." },
            { LocKeys.FailGuestGone, "That guest is no longer waiting." },

            { LocKeys.MaintenanceGuestReported, "Guest reported a maintenance issue" }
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

            { LocKeys.NightAuditTitle, "التدقيق الليلي · اليوم {0}" },
            { LocKeys.NightAuditOccupancy, "الغرف المشغولة: {0}/{1} ({2}%)" },
            { LocKeys.NightAuditRoomNights, "ليالٍ محتسبة: {0}" },
            { LocKeys.NightAuditRevenue, "إيراد الغرف المحتسب: {0}" },
            { LocKeys.NightAuditGuests, "الضيوف في الفندق: {0}" },
            { LocKeys.NightAuditHint, "ساعة الفندق متوقفة. راجع الأرقام ثم ابدأ اليوم الجديد." },
            { LocKeys.NightAuditApprove, "بدء يوم جديد" },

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

            { LocKeys.FailNoGuest, "اختر ضيفًا أولًا." },
            { LocKeys.FailNoRoom, "اختر غرفة شاغرة أولًا." },
            { LocKeys.FailRoomBusy, "هذه الغرفة غير متاحة." },
            { LocKeys.FailPartyTooLarge, "الغرفة لا تتسع لعدد الضيوف." },
            { LocKeys.FailCannotAfford, "الضيف لا يستطيع تحمّل تكلفة الإقامة." },
            { LocKeys.FailGuestGone, "هذا الضيف لم يعد في الانتظار." },

            { LocKeys.MaintenanceGuestReported, "أبلغ الضيف عن مشكلة صيانة" }
        };
    }
}
