using System.Collections.Generic;
using System.Text;
using HotelTycoon.Audio;
using HotelTycoon.Core;
using HotelTycoon.Hotel;
using HotelTycoon.Interaction;
using HotelTycoon.Progression;
using HotelTycoon.Staff;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HotelTycoon.UI
{
    /// <summary>
    /// The hotel owner's management screen: room upgrades, staff hire/fire and the
    /// floor 2 expansion. It renders state and forwards clicks to UpgradeManager /
    /// StaffManager; it never spends money or mutates a room itself, so every rule
    /// stays testable without a UI.
    ///
    /// Buttons are wired once in Initialize, so a closed panel costs no per-frame work.
    /// </summary>
    public sealed class ManagementUI : MonoBehaviour
    {
        [Header("Root")]
        [SerializeField] private GameObject _panel;

        [Tooltip("Player controller used to release the mouse while the panel is open.")]
        [SerializeField] private FirstPersonController _player;

        [SerializeField] private bool _allowKeyboardToggle = true;
        [SerializeField] private KeyCode _toggleKey = KeyCode.M;

        [Header("Text")]
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _balanceText;
        [SerializeField] private TMP_Text _roomText;
        [SerializeField] private TMP_Text _staffText;
        [SerializeField] private TMP_Text _floorText;
        [SerializeField] private TMP_Text _statusText;
        [SerializeField] private TMP_Text _hintText;

        [Header("Phase 4")]
        [SerializeField] private TMP_Text _pricingText;
        [SerializeField] private TMP_Text _milestoneText;
        [SerializeField] private Button _muteButton;

        [Header("Buttons")]
        [SerializeField] private Button _openButton;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _prevRoomButton;
        [SerializeField] private Button _nextRoomButton;
        [SerializeField] private Button _floorButton;

        [Tooltip("One button per PricingCatalog step, in step order (-20% .. +20%).")]
        [SerializeField] private Button[] _priceButtons;

        [Tooltip("One button per RoomUpgradeCatalog entry, in catalog order.")]
        [SerializeField] private Button[] _upgradeButtons;

        [Tooltip("One button per StaffCatalog role, in catalog order.")]
        [SerializeField] private Button[] _hireButtons;

        private readonly List<RoomController> _rooms = new List<RoomController>();

        private HotelManager _hotel;
        private UpgradeManager _upgrades;
        private StaffManager _staff;
        private EconomyManager _economy;
        private LocalizationManager _localization;
        private PricingManager _pricing;
        private MilestoneManager _milestones;
        private AudioManager _audio;

        private int _roomIndex;
        private bool _isOpen;

        private RoomController CurrentRoom =>
            _rooms.Count == 0 ? null : _rooms[Mathf.Clamp(_roomIndex, 0, _rooms.Count - 1)];

        public bool IsOpen => _isOpen;

        public void Initialize(
            HotelManager hotel,
            UpgradeManager upgrades,
            StaffManager staff,
            EconomyManager economy,
            LocalizationManager localization,
            FirstPersonController player,
            PricingManager pricing = null,
            MilestoneManager milestones = null,
            AudioManager audio = null)
        {
            _hotel = hotel;
            _upgrades = upgrades;
            _staff = staff;
            _economy = economy;
            _localization = localization;
            _pricing = pricing;
            _milestones = milestones;
            _audio = audio;
            _player = player != null ? player : _player;

            WireButtons();

            if (_hotel != null)
            {
                _hotel.HotelStateChanged += HandleStateChanged;
            }

            if (_upgrades != null)
            {
                _upgrades.RoomUpgraded += HandleRoomUpgraded;
                _upgrades.RoomUpgradeFailed += HandleUpgradeFailed;
                _upgrades.FloorTwoUnlockAttempted += HandleFloorTwoAttempt;
            }

            if (_staff != null)
            {
                _staff.StaffChanged += HandleStaffChanged;
            }

            if (_economy != null)
            {
                _economy.BalanceChanged += HandleBalanceChanged;
            }

            if (_localization != null)
            {
                _localization.LanguageChanged += HandleLanguageChanged;
            }

            if (_pricing != null)
            {
                _pricing.PriceChanged += HandlePriceChanged;
            }

            if (_milestones != null)
            {
                _milestones.MilestoneCompleted += HandleMilestoneCompleted;
            }

            if (_audio != null)
            {
                _audio.MuteChanged += HandleMuteChanged;
            }

            if (_panel != null)
            {
                _panel.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            UnwireButtons();

            if (_hotel != null)
            {
                _hotel.HotelStateChanged -= HandleStateChanged;
            }

            if (_upgrades != null)
            {
                _upgrades.RoomUpgraded -= HandleRoomUpgraded;
                _upgrades.RoomUpgradeFailed -= HandleUpgradeFailed;
                _upgrades.FloorTwoUnlockAttempted -= HandleFloorTwoAttempt;
            }

            if (_staff != null)
            {
                _staff.StaffChanged -= HandleStaffChanged;
            }

            if (_economy != null)
            {
                _economy.BalanceChanged -= HandleBalanceChanged;
            }

            if (_localization != null)
            {
                _localization.LanguageChanged -= HandleLanguageChanged;
            }

            if (_pricing != null)
            {
                _pricing.PriceChanged -= HandlePriceChanged;
            }

            if (_milestones != null)
            {
                _milestones.MilestoneCompleted -= HandleMilestoneCompleted;
            }

            if (_audio != null)
            {
                _audio.MuteChanged -= HandleMuteChanged;
            }
        }

        private void Update()
        {
            if (_allowKeyboardToggle && Input.GetKeyDown(_toggleKey))
            {
                Toggle();
                return;
            }

            if (_isOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
            }
        }

        // ----- Open / close --------------------------------------------------

        public void Toggle()
        {
            if (_isOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        public void Open()
        {
            if (_isOpen)
            {
                return;
            }

            _isOpen = true;

            if (_panel != null)
            {
                _panel.SetActive(true);
            }

            if (_player != null)
            {
                _player.SetLookEnabled(false);
            }

            RefreshRooms();
            RefreshLabels();
        }

        public void Close()
        {
            if (!_isOpen)
            {
                return;
            }

            _isOpen = false;

            if (_panel != null)
            {
                _panel.SetActive(false);
            }

            if (_player != null)
            {
                _player.SetLookEnabled(true);
            }
        }

        // ----- Actions -------------------------------------------------------

        private void OnUpgrade(int index)
        {
            RoomUpgradeType type = RoomUpgradeCatalog.At(index);
            if (type == RoomUpgradeType.None || CurrentRoom == null || _upgrades == null)
            {
                return;
            }

            _upgrades.TryPurchase(CurrentRoom, type);
            RefreshLabels();
        }

        private void OnStaff(int index)
        {
            StaffRole role = StaffCatalog.At(index);
            if (role == StaffRole.None || _staff == null)
            {
                return;
            }

            if (_staff.IsHired(role))
            {
                _staff.TryFire(role);
                SetStatus(_localization.Get(LocKeys.NoticeStaffFired, RoleLabel(role)));
            }
            else
            {
                bool hired = _staff.TryHire(role);
                SetStatus(_localization.Get(
                    hired ? LocKeys.NoticeStaffHired : LocKeys.ManageRosterFull,
                    RoleLabel(role)));
            }

            RefreshLabels();
        }

        private void OnFloorTwo()
        {
            if (_upgrades != null)
            {
                _upgrades.TryUnlockFloorTwo();
            }

            RefreshLabels();
        }

        private void OnPrice(int index)
        {
            if (_pricing == null || !_pricing.SetStep(index))
            {
                return;
            }

            RefreshLabels();
        }

        private void OnMute()
        {
            if (_audio == null)
            {
                return;
            }

            _audio.ToggleMute();
            RefreshLabels();
        }

        private void OnPrevRoom()
        {
            if (_rooms.Count == 0)
            {
                return;
            }

            _roomIndex = (_roomIndex - 1 + _rooms.Count) % _rooms.Count;
            RefreshLabels();
        }

        private void OnNextRoom()
        {
            if (_rooms.Count == 0)
            {
                return;
            }

            _roomIndex = (_roomIndex + 1) % _rooms.Count;
            RefreshLabels();
        }

        // ----- Events --------------------------------------------------------

        private void HandleRoomUpgraded(RoomController room, RoomUpgradeType type)
        {
            SetStatus(_localization.Get(
                LocKeys.ManagePurchased,
                _localization.Get(RoomUpgradeCatalog.LocKeyOf(type)),
                room != null ? room.RoomNumber : "—"));

            RefreshLabels();
        }

        private void HandleUpgradeFailed(RoomUpgradePurchaseResult result)
        {
            switch (result)
            {
                case RoomUpgradePurchaseResult.AlreadyOwned:
                    SetStatus(_localization.Get(LocKeys.ManageAlreadyOwned));
                    break;
                case RoomUpgradePurchaseResult.CannotAfford:
                    SetStatus(_localization.Get(LocKeys.ManageNoCash));
                    break;
                default:
                    SetStatus(_localization.Get(LocKeys.ManageUpgradeUnavailable));
                    break;
            }
        }

        private void HandleFloorTwoAttempt(FloorTwoUnlockResult result)
        {
            switch (result)
            {
                case FloorTwoUnlockResult.Unlocked:
                    SetStatus(_localization.Get(LocKeys.NoticeFloorTwo));
                    break;
                case FloorTwoUnlockResult.NotEnoughStars:
                    SetStatus(_localization.Get(LocKeys.ManageFloorNotEnoughStars,
                        HotelManager.FloorTwoRequiredStars.ToString("0.0")));
                    break;
                case FloorTwoUnlockResult.CannotAfford:
                    SetStatus(_localization.Get(LocKeys.ManageNoCash));
                    break;
                default:
                    SetStatus(_localization.Get(LocKeys.ManageFloorUnlocked));
                    break;
            }
        }

        private void HandleStateChanged()
        {
            if (!_isOpen)
            {
                return;
            }

            // The room list can change when floor 2 opens, so re-read it defensively.
            if (_rooms.Count != CountRooms())
            {
                RefreshRooms();
            }

            RefreshLabels();
        }

        private void HandleStaffChanged()
        {
            if (_isOpen)
            {
                RefreshLabels();
            }
        }

        private void HandleBalanceChanged(decimal balance, decimal delta)
        {
            if (_isOpen)
            {
                RefreshLabels();
            }
        }

        private void HandleLanguageChanged(GameLanguage language)
        {
            if (_isOpen)
            {
                RefreshLabels();
            }
        }

        private void HandlePriceChanged(int step, decimal multiplier)
        {
            if (_isOpen)
            {
                RefreshLabels();
            }
        }

        private void HandleMilestoneCompleted(MilestoneData data)
        {
            if (_isOpen)
            {
                RefreshLabels();
            }
        }

        private void HandleMuteChanged(bool muted)
        {
            if (_isOpen)
            {
                RefreshLabels();
            }
        }

        // ----- Rendering -----------------------------------------------------

        private void RefreshRooms()
        {
            _rooms.Clear();

            if (_hotel == null)
            {
                return;
            }

            IReadOnlyList<RoomController> rooms = _hotel.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                if (rooms[i] != null)
                {
                    _rooms.Add(rooms[i]);
                }
            }

            if (_roomIndex >= _rooms.Count)
            {
                _roomIndex = 0;
            }
        }

        private int CountRooms()
        {
            return _hotel != null ? _hotel.TotalRoomCount : 0;
        }

        private void RefreshLabels()
        {
            if (_localization == null)
            {
                return;
            }

            if (_titleText != null)
            {
                _titleText.text = _localization.Get(LocKeys.ManageTitle);
            }

            if (_balanceText != null)
            {
                _balanceText.text = _localization.Get(LocKeys.ManageBalance,
                    CurrencyFormatter.Format(_economy != null ? _economy.Balance : 0m));
            }

            if (_hintText != null)
            {
                _hintText.text = _localization.Get(LocKeys.ManageHint);
            }

            SetButtonLabel(_closeButton, _localization.Get(LocKeys.ManageClose));
            SetButtonLabel(_prevRoomButton, _localization.Get(LocKeys.FrontDeskPrev));
            SetButtonLabel(_nextRoomButton, _localization.Get(LocKeys.FrontDeskNext));

            RoomController room = CurrentRoom;

            if (_roomText != null)
            {
                _roomText.text = room == null
                    ? _localization.Get(LocKeys.ManageNoRooms)
                    : _localization.Get(
                        LocKeys.ManageRoomLine,
                        room.RoomNumber,
                        CurrencyFormatter.Format(room.NightlyRate),
                        room.UpgradeCount,
                        RoomUpgradeCatalog.Count);
            }

            RefreshUpgradeButtons(room);
            RefreshStaffButtons();
            RefreshFloorSection();
            RefreshPricing();
            RefreshMilestones();
            RefreshMute();
        }

        private void RefreshPricing()
        {
            int step = _pricing != null ? _pricing.StepIndex : PricingCatalog.BaseStep;

            if (_pricingText != null)
            {
                _pricingText.text = _localization.Get(
                    LocKeys.PricingLine,
                    _localization.Get(PricingCatalog.StepLocKey(step)),
                    CurrencyFormatter.Format(_hotel != null ? _hotel.AverageNightlyRate : 0m));
            }

            if (_priceButtons == null)
            {
                return;
            }

            for (int i = 0; i < _priceButtons.Length; i++)
            {
                Button button = _priceButtons[i];
                if (button == null)
                {
                    continue;
                }

                button.interactable = _pricing != null && i != step;
                SetButtonLabel(button, _localization.Get(PricingCatalog.StepLocKey(i)));
            }
        }

        private void RefreshMilestones()
        {
            if (_milestoneText == null || _milestones == null)
            {
                return;
            }

            StringBuilder builder = new StringBuilder();
            builder.Append(_localization.Get(
                LocKeys.MilestoneHeader, _milestones.CompletedCount, _milestones.TotalCount));

            for (int i = 0; i < MilestoneCatalog.Count; i++)
            {
                MilestoneDefinition definition = MilestoneCatalog.All[i];
                bool done = _milestones.IsCompleted(definition.Id);

                builder.Append('\n');
                builder.Append(_localization.Get(
                    LocKeys.MilestoneLine,
                    _localization.Get(done ? LocKeys.MilestoneDoneMark : LocKeys.MilestonePendingMark),
                    _localization.Get(definition.TitleKey),
                    CurrencyFormatter.Format(definition.Reward)));
            }

            _milestoneText.text = builder.ToString();
        }

        private void RefreshMute()
        {
            if (_muteButton == null)
            {
                return;
            }

            bool muted = _audio != null && _audio.Muted;
            SetButtonLabel(_muteButton, _localization.Get(muted ? LocKeys.AudioUnmute : LocKeys.AudioMute));
        }

        private void RefreshUpgradeButtons(RoomController room)
        {
            if (_upgradeButtons == null)
            {
                return;
            }

            for (int i = 0; i < _upgradeButtons.Length; i++)
            {
                Button button = _upgradeButtons[i];
                if (button == null)
                {
                    continue;
                }

                RoomUpgradeType type = RoomUpgradeCatalog.At(i);
                RoomUpgradeDefinition definition = RoomUpgradeCatalog.DefinitionOf(type);

                if (definition == null || room == null)
                {
                    button.interactable = false;
                    continue;
                }

                bool owned = room.HasUpgrade(type);
                button.interactable = !owned && (_upgrades == null || _upgrades.CanPurchase(room, type));

                SetButtonLabel(button, owned
                    ? _localization.Get(LocKeys.ManageUpgradeOwned,
                        _localization.Get(definition.LocKey))
                    : _localization.Get(
                        LocKeys.ManageUpgradeBuy,
                        _localization.Get(definition.LocKey),
                        CurrencyFormatter.Format(definition.Price)));
            }
        }

        private void RefreshStaffButtons()
        {
            if (_hireButtons == null || _staff == null)
            {
                return;
            }

            for (int i = 0; i < _hireButtons.Length; i++)
            {
                Button button = _hireButtons[i];
                if (button == null)
                {
                    continue;
                }

                StaffRole role = StaffCatalog.At(i);
                if (role == StaffRole.None)
                {
                    button.interactable = false;
                    continue;
                }

                bool hired = _staff.IsHired(role);
                button.interactable = hired || _staff.StaffCount < _staff.MaxStaff;

                SetButtonLabel(button, _localization.Get(
                    hired ? LocKeys.ManageStaffHired : LocKeys.ManageStaffLine,
                    RoleLabel(role),
                    CurrencyFormatter.Format(StaffCatalog.WageOf(role))));
            }

            if (_staffText != null)
            {
                _staffText.text = _localization.Get(
                    LocKeys.ManagePayrollLine,
                    _staff.StaffCount,
                    _staff.MaxStaff,
                    CurrencyFormatter.Format(_staff.DailyPayroll));
            }
        }

        private void RefreshFloorSection()
        {
            bool unlocked = _hotel != null && _hotel.IsFloorTwoUnlocked;

            if (_floorText != null)
            {
                _floorText.text = unlocked
                    ? _localization.Get(LocKeys.ManageFloorUnlocked,
                        _hotel != null ? _hotel.SellableRoomCount : 0)
                    : _localization.Get(LocKeys.ManageFloorRequirements,
                        HotelManager.FloorTwoRequiredStars.ToString("0.0"),
                        _hotel != null ? _hotel.StarRating.ToString("0.0") : "0.0");
            }

            if (_floorButton == null)
            {
                return;
            }

            _floorButton.interactable = _hotel != null && _hotel.CanUnlockFloorTwo;

            SetButtonLabel(_floorButton, unlocked
                ? _localization.Get(LocKeys.ManageFloorUnlockedShort)
                : _localization.Get(LocKeys.ManageFloorButton,
                    CurrencyFormatter.Format(_upgrades != null ? _upgrades.FloorTwoCost : 0m)));
        }

        private string RoleLabel(StaffRole role)
        {
            return _localization.Get(StaffCatalog.LocKeyOf(role));
        }

        private void SetStatus(string message)
        {
            if (_statusText != null)
            {
                _statusText.text = message;
            }
        }

        private static void SetButtonLabel(Button button, string label)
        {
            if (button == null)
            {
                return;
            }

            TMP_Text text = button.GetComponentInChildren<TMP_Text>();
            if (text != null)
            {
                text.text = label;
            }
        }

        // ----- Wiring --------------------------------------------------------

        private void WireButtons()
        {
            if (_openButton != null)
            {
                _openButton.onClick.AddListener(Open);
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.AddListener(Close);
            }

            if (_prevRoomButton != null)
            {
                _prevRoomButton.onClick.AddListener(OnPrevRoom);
            }

            if (_nextRoomButton != null)
            {
                _nextRoomButton.onClick.AddListener(OnNextRoom);
            }

            if (_floorButton != null)
            {
                _floorButton.onClick.AddListener(OnFloorTwo);
            }

            if (_muteButton != null)
            {
                _muteButton.onClick.AddListener(OnMute);
            }

            if (_priceButtons != null)
            {
                for (int i = 0; i < _priceButtons.Length; i++)
                {
                    if (_priceButtons[i] == null)
                    {
                        continue;
                    }

                    int index = i;
                    _priceButtons[i].onClick.AddListener(() => OnPrice(index));
                }
            }

            if (_upgradeButtons != null)
            {
                for (int i = 0; i < _upgradeButtons.Length; i++)
                {
                    if (_upgradeButtons[i] == null)
                    {
                        continue;
                    }

                    int index = i;
                    _upgradeButtons[i].onClick.AddListener(() => OnUpgrade(index));
                }
            }

            if (_hireButtons != null)
            {
                for (int i = 0; i < _hireButtons.Length; i++)
                {
                    if (_hireButtons[i] == null)
                    {
                        continue;
                    }

                    int index = i;
                    _hireButtons[i].onClick.AddListener(() => OnStaff(index));
                }
            }
        }

        private void UnwireButtons()
        {
            if (_openButton != null)
            {
                _openButton.onClick.RemoveListener(Open);
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveListener(Close);
            }

            if (_prevRoomButton != null)
            {
                _prevRoomButton.onClick.RemoveListener(OnPrevRoom);
            }

            if (_nextRoomButton != null)
            {
                _nextRoomButton.onClick.RemoveListener(OnNextRoom);
            }

            if (_floorButton != null)
            {
                _floorButton.onClick.RemoveListener(OnFloorTwo);
            }

            if (_muteButton != null)
            {
                _muteButton.onClick.RemoveListener(OnMute);
            }
        }
    }
}
