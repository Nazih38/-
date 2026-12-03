namespace HotelTycoon.Core
{
    /// <summary>
    /// Every player-facing string is addressed through one of these keys.
    /// Adding a language means adding a column to LocalizationManager, not
    /// touching UI scripts. Keys are stable and safe to reuse in prefabs.
    /// </summary>
    public static class LocKeys
    {
        // HUD
        public const string GameTitle = "hud.title";
        public const string HudDay = "hud.day";
        public const string HudClock = "hud.clock";
        public const string HudMoney = "hud.money";
        public const string HudOccupancy = "hud.occupancy";
        public const string HudHousekeeping = "hud.housekeeping";
        public const string HudSpeed = "hud.speed";
        public const string HudPaused = "hud.paused";
        public const string HudSpeedNormal = "hud.speed.normal";
        public const string HudSpeedFast = "hud.speed.fast";
        public const string HudSpeedUltra = "hud.speed.ultra";
        public const string HudStars = "hud.stars";

        // Room status / interaction prompts
        public const string RoomStatusVacant = "room.status.vacant";
        public const string RoomStatusOccupied = "room.status.occupied";
        public const string RoomStatusNeedsCleaning = "room.status.needsCleaning";
        public const string RoomStatusUnderMaintenance = "room.status.maintenance";
        public const string PromptRoomIdle = "prompt.room.idle";
        public const string PromptRoomBusy = "prompt.room.busy";
        public const string RoomTypeSingle = "room.type.single";
        public const string RoomTypeDouble = "room.type.double";
        public const string RoomTypeSuite = "room.type.suite";

        // Front desk
        public const string FrontDeskTitle = "frontdesk.title";
        public const string FrontDeskNoGuest = "frontdesk.noGuest";
        public const string FrontDeskNoRoom = "frontdesk.noRoom";
        public const string FrontDeskGuestLine = "frontdesk.guestLine";
        public const string FrontDeskRoomLine = "frontdesk.roomLine";
        public const string FrontDeskCheckIn = "frontdesk.checkIn";
        public const string FrontDeskPrev = "frontdesk.prev";
        public const string FrontDeskNext = "frontdesk.next";
        public const string FrontDeskClose = "frontdesk.close";
        public const string FrontDeskHint = "frontdesk.hint";
        public const string FrontDeskWaitingCount = "frontdesk.waitingCount";
        public const string FrontDeskSuccess = "frontdesk.success";
        public const string FrontDeskVip = "frontdesk.vip";
        public const string FrontDeskPreferenceLine = "frontdesk.preferenceLine";
        public const string FrontDeskChannelLine = "frontdesk.channelLine";
        public const string FrontDeskFolioLine = "frontdesk.folioLine";
        public const string FrontDeskBlacklist = "frontdesk.blacklist";
        public const string FrontDeskInspect = "frontdesk.inspect";
        public const string FrontDeskInspected = "frontdesk.inspected";
        public const string FrontDeskLostFound = "frontdesk.lostFound";
        public const string FrontDeskLostFoundEmpty = "frontdesk.lostFoundEmpty";
        public const string FrontDeskLostItemLine = "frontdesk.lostItemLine";
        public const string FrontDeskReturnItem = "frontdesk.returnItem";

        // Night audit
        public const string NightAuditTitle = "audit.title";
        public const string NightAuditOccupancy = "audit.occupancy";
        public const string NightAuditRoomNights = "audit.roomNights";
        public const string NightAuditRevenue = "audit.revenue";
        public const string NightAuditGuests = "audit.guests";
        public const string NightAuditHint = "audit.hint";
        public const string NightAuditApprove = "audit.approve";
        public const string NightAuditSellable = "audit.sellable";
        public const string NightAuditAdr = "audit.adr";
        public const string NightAuditRevPar = "audit.revpar";
        public const string NightAuditExtras = "audit.extras";
        public const string NightAuditCommission = "audit.commission";
        public const string NightAuditMaintenance = "audit.maintenance";
        public const string NightAuditNetProfit = "audit.netProfit";

        // Gameplay notifications
        public const string NoticeGuestArrived = "notice.guestArrived";
        public const string NoticeGuestCheckedOut = "notice.guestCheckedOut";
        public const string NoticeCleaningQueued = "notice.cleaningQueued";
        public const string NoticeCleaningDone = "notice.cleaningDone";
        public const string NoticeMaintenanceStarted = "notice.maintenanceStarted";
        public const string NoticeMaintenanceDone = "notice.maintenanceDone";
        public const string NoticeMaintenanceUnaffordable = "notice.maintenanceUnaffordable";
        public const string NoticeMaintenanceUnavailable = "notice.maintenanceUnavailable";
        public const string NoticeSaved = "notice.saved";
        public const string NoticeLoaded = "notice.loaded";
        public const string NoticeNothingToLoad = "notice.noSave";
        public const string NoticeBlacklisted = "notice.blacklisted";
        public const string NoticeInspected = "notice.inspected";
        public const string NoticeLostItemFound = "notice.lostItemFound";
        public const string NoticeLostItemReturned = "notice.lostItemReturned";
        public const string NoticeExtraCharge = "notice.extraCharge";
        public const string NoticeFolioSettled = "notice.folioSettled";
        public const string NoticeReviewReceived = "notice.reviewReceived";
        public const string NoticeStarsChanged = "notice.starsChanged";

        // Check-in failure reasons
        public const string FailNoGuest = "fail.noGuest";
        public const string FailNoRoom = "fail.noRoom";
        public const string FailRoomBusy = "fail.roomBusy";
        public const string FailPartyTooLarge = "fail.partyTooLarge";
        public const string FailCannotAfford = "fail.cannotAfford";
        public const string FailGuestGone = "fail.guestGone";
        public const string FailGuestBlacklisted = "fail.guestBlacklisted";

        // Extra charges / lost & found / reviews / channels / preferences
        public const string ExtraMinibar = "extras.minibar";
        public const string ExtraLaundry = "extras.laundry";
        public const string ExtraBreakfast = "extras.breakfast";

        public const string LostItemWatch = "lostItem.watch";
        public const string LostItemPhone = "lostItem.phone";
        public const string LostItemPassport = "lostItem.passport";
        public const string LostItemSunglasses = "lostItem.sunglasses";

        public const string ReviewStars5 = "review.stars5";
        public const string ReviewStars4 = "review.stars4";
        public const string ReviewStars3 = "review.stars3";
        public const string ReviewStars2 = "review.stars2";
        public const string ReviewStars1 = "review.stars1";
        public const string ReviewLostItemReturned = "review.lostItemReturned";

        public const string PreferenceNone = "pref.none";
        public const string PreferenceHighFloor = "pref.highFloor";
        public const string PreferenceQuietRoom = "pref.quietRoom";
        public const string PreferenceSuiteOnly = "pref.suiteOnly";

        public const string ChannelWalkIn = "channel.walkIn";
        public const string ChannelOta = "channel.ota";

        // Management screen (Phase 3)
        public const string ManageTitle = "manage.title";
        public const string ManageBalance = "manage.balance";
        public const string ManageClose = "manage.close";
        public const string ManageHint = "manage.hint";
        public const string ManageNoRooms = "manage.noRooms";
        public const string ManageRoomLine = "manage.roomLine";
        public const string ManageUpgradeBuy = "manage.upgradeBuy";
        public const string ManageUpgradeOwned = "manage.upgradeOwned";
        public const string ManageUpgradeNone = "manage.upgradeNone";
        public const string ManageUpgradeUnavailable = "manage.upgradeUnavailable";
        public const string ManagePurchased = "manage.purchased";
        public const string ManageAlreadyOwned = "manage.alreadyOwned";
        public const string ManageNoCash = "manage.noCash";
        public const string ManageRosterFull = "manage.rosterFull";
        public const string ManageStaffLine = "manage.staffLine";
        public const string ManageStaffHired = "manage.staffHired";
        public const string ManagePayrollLine = "manage.payrollLine";
        public const string ManageFloorButton = "manage.floorButton";
        public const string ManageFloorRequirements = "manage.floorRequirements";
        public const string ManageFloorUnlocked = "manage.floorUnlocked";
        public const string ManageFloorUnlockedShort = "manage.floorUnlockedShort";
        public const string ManageFloorNotEnoughStars = "manage.floorNotEnoughStars";

        // Room upgrades
        public const string UpgradeSmartTv = "upgrade.smartTv";
        public const string UpgradePremiumBed = "upgrade.premiumBed";
        public const string UpgradeLuxuryAc = "upgrade.luxuryAc";
        public const string UpgradeDecorPackage = "upgrade.decorPackage";

        // Staff roles
        public const string StaffNone = "staff.none";
        public const string StaffHousekeeper = "staff.housekeeper";
        public const string StaffReceptionist = "staff.receptionist";
        public const string StaffMaintenanceTech = "staff.maintenanceTech";

        // Phase 3 notifications
        public const string NoticeStaffHired = "notice.staffHired";
        public const string NoticeStaffFired = "notice.staffFired";
        public const string NoticePayroll = "notice.payroll";
        public const string NoticeRoomUpgraded = "notice.roomUpgraded";
        public const string NoticeFloorTwo = "notice.floorTwo";

        // Night audit P&L lines (Phase 3)
        public const string NightAuditPayroll = "audit.payroll";
        public const string NightAuditUtilities = "audit.utilities";

        // Maintenance task descriptions
        public const string MaintenanceGuestReported = "maintenance.guestReported";

        // ----- Phase 4 · random events --------------------------------------
        public const string EventTouristWaveTitle = "event.touristWave.title";
        public const string EventTouristWaveDesc = "event.touristWave.desc";
        public const string EventPowerOutageTitle = "event.powerOutage.title";
        public const string EventPowerOutageDesc = "event.powerOutage.desc";
        public const string EventInspectorTitle = "event.inspector.title";
        public const string EventInspectorDesc = "event.inspector.desc";
        public const string EventNoiseTitle = "event.noise.title";
        public const string EventNoiseDesc = "event.noise.desc";

        public const string EventChoiceAcknowledge = "event.choice.acknowledge";
        public const string EventChoicePayGenerator = "event.choice.payGenerator";
        public const string EventChoiceWaitOutage = "event.choice.waitOutage";
        public const string EventChoiceAddressNoise = "event.choice.addressNoise";
        public const string EventChoiceIgnoreNoise = "event.choice.ignoreNoise";

        public const string EventBannerLine = "event.banner.line";
        public const string EventNoActive = "event.none";

        public const string NoticeEventTriggered = "notice.eventTriggered";
        public const string NoticeGeneratorPaid = "notice.generatorPaid";
        public const string NoticeOutagePenalty = "notice.outagePenalty";
        public const string NoticeNoisePenalty = "notice.noisePenalty";
        public const string NoticeNoiseHandled = "notice.noiseHandled";
        public const string NoticeTouristWave = "notice.touristWave";
        public const string NoticeInspectorArrived = "notice.inspectorArrived";
        public const string NoticeInspectorGrant = "notice.inspectorGrant";
        public const string NoticeInspectorNoGrant = "notice.inspectorNoGrant";

        public const string ReviewInspectorGrant = "review.inspectorGrant";
        public const string ReviewInspectorNoGrant = "review.inspectorNoGrant";

        // ----- Phase 4 · dynamic pricing ------------------------------------
        public const string PricingTitle = "pricing.title";
        public const string PricingLine = "pricing.line";
        public const string PricingStepMinus20 = "pricing.step.minus20";
        public const string PricingStepMinus10 = "pricing.step.minus10";
        public const string PricingStepBase = "pricing.step.base";
        public const string PricingStepPlus10 = "pricing.step.plus10";
        public const string PricingStepPlus20 = "pricing.step.plus20";
        public const string NoticePriceChanged = "notice.priceChanged";

        // ----- Phase 4 · milestones -----------------------------------------
        public const string MilestoneFirstCheckInTitle = "milestone.firstCheckIn.title";
        public const string MilestoneFirstCheckInDesc = "milestone.firstCheckIn.desc";
        public const string MilestoneFirstInspectionTitle = "milestone.firstInspection.title";
        public const string MilestoneFirstInspectionDesc = "milestone.firstInspection.desc";
        public const string MilestoneFirstUpgradeTitle = "milestone.firstUpgrade.title";
        public const string MilestoneFirstUpgradeDesc = "milestone.firstUpgrade.desc";
        public const string MilestoneFirstHireTitle = "milestone.firstHire.title";
        public const string MilestoneFirstHireDesc = "milestone.firstHire.desc";
        public const string MilestoneFourStarsTitle = "milestone.fourStars.title";
        public const string MilestoneFourStarsDesc = "milestone.fourStars.desc";
        public const string MilestoneFloorTwoTitle = "milestone.floorTwo.title";
        public const string MilestoneFloorTwoDesc = "milestone.floorTwo.desc";

        public const string MilestoneHeader = "milestone.header";
        public const string MilestoneLine = "milestone.line";
        public const string MilestoneDoneMark = "milestone.mark.done";
        public const string MilestonePendingMark = "milestone.mark.pending";
        public const string NoticeMilestone = "notice.milestone";

        // ----- Phase 4 · audio ----------------------------------------------
        public const string AudioMute = "audio.mute";
        public const string AudioUnmute = "audio.unmute";
        public const string NoticeAudioMuted = "notice.audioMuted";
        public const string NoticeAudioUnmuted = "notice.audioUnmuted";
    }
}
