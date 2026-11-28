using System.Collections.Generic;
using System.Text;
using HotelTycoon.AI;
using HotelTycoon.Core;
using HotelTycoon.Hotel;
using HotelTycoon.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HotelTycoon.UI
{
    /// <summary>
    /// Check-in screen. It reads snapshots from HotelManager (CopyWaitingGuests /
    /// CopyVacantRooms) and asks HotelManager to validate the check-in; it never
    /// mutates rooms or guests itself. Buttons are wired once in Initialize, so no
    /// per-frame UI work or allocations happen while the panel is closed.
    /// </summary>
    public sealed class FrontDeskUI : MonoBehaviour
    {
        [Header("Root")]
        [SerializeField] private GameObject _panel;

        [Tooltip("Player controller used to release the mouse while the panel is open.")]
        [SerializeField] private FirstPersonController _player;

        [SerializeField] private bool _allowKeyboardToggle = true;
        [SerializeField] private KeyCode _toggleKey = KeyCode.F;

        [Header("Text")]
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _waitingCountText;
        [SerializeField] private TMP_Text _guestText;
        [SerializeField] private TMP_Text _roomText;
        [SerializeField] private TMP_Text _statusText;
        [SerializeField] private TMP_Text _hintText;
        [SerializeField] private TMP_Text _lostFoundText;

        [Header("Buttons")]
        [SerializeField] private Button _prevGuestButton;
        [SerializeField] private Button _nextGuestButton;
        [SerializeField] private Button _prevRoomButton;
        [SerializeField] private Button _nextRoomButton;
        [SerializeField] private Button _checkInButton;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _blacklistButton;
        [SerializeField] private Button _inspectButton;
        [SerializeField] private Button _returnLostItemButton;

        private readonly List<GuestData> _guests = new List<GuestData>();
        private readonly List<RoomController> _rooms = new List<RoomController>();
        private readonly List<LostItemData> _lostItems = new List<LostItemData>();
        private readonly StringBuilder _lostFoundBuilder = new StringBuilder(256);

        private HotelManager _hotel;
        private LocalizationManager _localization;
        private int _guestIndex;
        private int _roomIndex;
        private bool _isOpen;

        private GuestData CurrentGuest => _guests.Count == 0 ? null : _guests[Mathf.Clamp(_guestIndex, 0, _guests.Count - 1)];

        private RoomController CurrentRoom => _rooms.Count == 0 ? null : _rooms[Mathf.Clamp(_roomIndex, 0, _rooms.Count - 1)];

        public void Initialize(HotelManager hotel, LocalizationManager localization)
        {
            _hotel = hotel;
            _localization = localization;

            WireButtons();

            if (_hotel != null)
            {
                _hotel.HotelStateChanged += HandleHotelStateChanged;
                _hotel.LostItemRegistered += HandleLostItemChanged;
                _hotel.LostItemReturned += HandleLostItemReturned;
            }

            if (_localization != null)
            {
                _localization.LanguageChanged += HandleLanguageChanged;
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
                _hotel.HotelStateChanged -= HandleHotelStateChanged;
                _hotel.LostItemRegistered -= HandleLostItemChanged;
                _hotel.LostItemReturned -= HandleLostItemReturned;
            }

            if (_localization != null)
            {
                _localization.LanguageChanged -= HandleLanguageChanged;
            }
        }

        private void Update()
        {
            if (_allowKeyboardToggle && Input.GetKeyDown(_toggleKey))
            {
                if (_isOpen)
                {
                    Close();
                }
                else
                {
                    Open();
                }

                return;
            }

            if (_isOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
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

            SetStatusText(string.Empty);
            RefreshLists();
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

        // ----- Button handlers ----------------------------------------------

        private void OnPrevGuest()
        {
            if (_guests.Count == 0)
            {
                return;
            }

            _guestIndex = (_guestIndex - 1 + _guests.Count) % _guests.Count;
            RefreshLabels();
        }

        private void OnNextGuest()
        {
            if (_guests.Count == 0)
            {
                return;
            }

            _guestIndex = (_guestIndex + 1) % _guests.Count;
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

        private void OnCheckIn()
        {
            if (_hotel == null || _localization == null)
            {
                return;
            }

            GuestData guest = CurrentGuest;
            RoomController room = CurrentRoom;

            if (_hotel.TryCheckIn(guest, room, out CheckInFailureReason failure))
            {
                string guestName = guest != null ? guest.fullName : string.Empty;
                string roomNumber = room != null ? room.RoomNumber : string.Empty;
                SetStatusText(_localization.Get(LocKeys.FrontDeskSuccess, guestName, roomNumber));
                RefreshLists();
            }
            else
            {
                SetStatusText(GetFailureText(failure));
            }
        }

        private void OnBlacklistGuest()
        {
            if (_hotel == null || _localization == null)
            {
                return;
            }

            GuestData guest = CurrentGuest;
            if (guest == null)
            {
                SetStatusText(_localization.Get(LocKeys.FailNoGuest));
                return;
            }

            if (_hotel.BlacklistGuest(guest))
            {
                SetStatusText(_localization.Get(LocKeys.NoticeBlacklisted, guest.fullName));
                RefreshLists();
            }
        }

        private void OnInspectRoom()
        {
            if (_hotel == null || _localization == null)
            {
                return;
            }

            RoomController room = CurrentRoom;
            if (room == null)
            {
                SetStatusText(_localization.Get(LocKeys.FailNoRoom));
                return;
            }

            SetStatusText(_hotel.TryInspectRoom(room)
                ? _localization.Get(LocKeys.NoticeInspected, room.RoomNumber)
                : _localization.Get(LocKeys.FailRoomBusy));

            RefreshLabels();
        }

        private void OnReturnLostItem()
        {
            if (_hotel == null || _localization == null)
            {
                return;
            }

            _hotel.CopyOpenLostItems(_lostItems);

            if (_lostItems.Count == 0)
            {
                SetStatusText(_localization.Get(LocKeys.FrontDeskLostFoundEmpty));
                RefreshLabels();
                return;
            }

            LostItemData item = _lostItems[0];
            LostItemReturnResult result = _hotel.ReturnLostItem(item.itemId);

            if (result == LostItemReturnResult.Returned)
            {
                SetStatusText(_localization.Get(
                    LocKeys.NoticeLostItemReturned,
                    _localization.Get(item.ToLocKey()),
                    CurrencyFormatter.Format(_hotel.LostItemTip)));
            }

            RefreshLabels();
        }

        // ----- Refresh -------------------------------------------------------

        private void HandleLostItemChanged(LostItemData item)
        {
            if (_isOpen)
            {
                RefreshLostFound();
            }
        }

        private void HandleLostItemReturned(LostItemData item)
        {
            if (_isOpen)
            {
                RefreshLostFound();
            }
        }

        private void HandleHotelStateChanged()
        {
            if (_isOpen)
            {
                RefreshLists();
            }
            else
            {
                RefreshWaitingCount();
            }
        }

        private void HandleLanguageChanged(GameLanguage language)
        {
            if (_isOpen)
            {
                RefreshLabels();
            }
        }

        private void RefreshLists()
        {
            if (_hotel == null)
            {
                return;
            }

            _hotel.CopyWaitingGuests(_guests);
            _hotel.CopyVacantRooms(_rooms);

            _guestIndex = _guests.Count == 0 ? 0 : Mathf.Clamp(_guestIndex, 0, _guests.Count - 1);
            _roomIndex = _rooms.Count == 0 ? 0 : Mathf.Clamp(_roomIndex, 0, _rooms.Count - 1);

            RefreshLabels();
        }

        private void RefreshLabels()
        {
            if (_localization == null)
            {
                return;
            }

            if (_titleText != null)
            {
                _titleText.text = _localization.Get(LocKeys.FrontDeskTitle);
            }

            if (_hintText != null)
            {
                _hintText.text = _localization.Get(LocKeys.FrontDeskHint);
            }

            RefreshWaitingCount();

            GuestData guest = CurrentGuest;
            if (_guestText != null)
            {
                _guestText.text = guest != null
                    ? BuildGuestLabel(guest)
                    : _localization.Get(LocKeys.FrontDeskNoGuest);
            }

            RoomController room = CurrentRoom;
            if (_roomText != null)
            {
                _roomText.text = room != null
                    ? BuildRoomLabel(room)
                    : _localization.Get(LocKeys.FrontDeskNoRoom);
            }

            RefreshLostFound();

            if (_prevGuestButton != null)
            {
                _prevGuestButton.interactable = _guests.Count > 1;
            }

            if (_nextGuestButton != null)
            {
                _nextGuestButton.interactable = _guests.Count > 1;
            }

            if (_prevRoomButton != null)
            {
                _prevRoomButton.interactable = _rooms.Count > 1;
            }

            if (_nextRoomButton != null)
            {
                _nextRoomButton.interactable = _rooms.Count > 1;
            }

            if (_checkInButton != null)
            {
                _checkInButton.interactable = guest != null && room != null;
            }

            if (_blacklistButton != null)
            {
                _blacklistButton.interactable = _hotel != null && guest != null && !_hotel.IsBlacklisted(guest);
            }

            if (_inspectButton != null)
            {
                _inspectButton.interactable = room != null && room.Status == RoomStatus.Vacant && !room.IsInspected;
            }

            if (_returnLostItemButton != null)
            {
                _returnLostItemButton.interactable = _lostItems.Count > 0;
            }
        }

        /// <summary>
        /// One guest card: identity line, then preference, booking channel and any
        /// incidentals already on the folio. VIPs are flagged in front of the name.
        /// </summary>
        private string BuildGuestLabel(GuestData guest)
        {
            StringBuilder builder = new StringBuilder(192);

            if (guest.isVip)
            {
                builder.Append(_localization.Get(LocKeys.FrontDeskVip)).Append(" · ");
            }

            builder.Append(_localization.Get(
                LocKeys.FrontDeskGuestLine,
                guest.fullName,
                guest.partySize,
                guest.nights,
                Mathf.RoundToInt(guest.satisfaction),
                CurrencyFormatter.Format(guest.budget)));

            builder.Append('\n');
            builder.Append(_localization.Get(LocKeys.FrontDeskPreferenceLine,
                _localization.Get(guest.preference.ToLocKey())));
            builder.Append("  ·  ");
            builder.Append(_localization.Get(LocKeys.FrontDeskChannelLine,
                _localization.Get(guest.channel.ToLocKey())));

            FolioData folio = _hotel.GetFolio(guest.guestId);
            if (folio != null && folio.ChargeCount > 0)
            {
                builder.Append('\n');
                builder.Append(_localization.Get(LocKeys.FrontDeskFolioLine,
                    CurrencyFormatter.Format(folio.ExtrasTotal)));
            }

            return builder.ToString();
        }

        private string BuildRoomLabel(RoomController room)
        {
            string label = _localization.Get(
                LocKeys.FrontDeskRoomLine,
                room.RoomNumber,
                _localization.Get(room.Type.ToLocKey()),
                CurrencyFormatter.Format(room.NightlyRate),
                room.MaxOccupancy);

            if (room.IsInspected)
            {
                label += "\n" + _localization.Get(LocKeys.FrontDeskInspected);
            }

            return label;
        }

        private void RefreshLostFound()
        {
            if (_hotel == null || _localization == null)
            {
                return;
            }

            _hotel.CopyOpenLostItems(_lostItems);

            if (_lostFoundText == null)
            {
                return;
            }

            if (_lostItems.Count == 0)
            {
                _lostFoundText.text = _localization.Get(LocKeys.FrontDeskLostFoundEmpty);
                return;
            }

            _lostFoundBuilder.Clear();
            _lostFoundBuilder.Append(_localization.Get(LocKeys.FrontDeskLostFound, _lostItems.Count));

            // Itemizing every find would overflow the panel, so only the next one is shown.
            LostItemData next = _lostItems[0];
            _lostFoundBuilder.Append('\n');
            _lostFoundBuilder.Append(_localization.Get(
                LocKeys.FrontDeskLostItemLine,
                _localization.Get(next.ToLocKey()),
                next.roomNumber,
                next.guestName));

            _lostFoundText.text = _lostFoundBuilder.ToString();

            if (_returnLostItemButton != null)
            {
                _returnLostItemButton.interactable = true;
            }
        }

        private void RefreshWaitingCount()
        {
            if (_waitingCountText == null || _hotel == null || _localization == null)
            {
                return;
            }

            _waitingCountText.text = _localization.Get(LocKeys.FrontDeskWaitingCount, _hotel.WaitingGuestCount);
        }

        private void SetStatusText(string message)
        {
            if (_statusText != null)
            {
                _statusText.text = message;
            }
        }

        private string GetFailureText(CheckInFailureReason reason)
        {
            switch (reason)
            {
                case CheckInFailureReason.NoGuest:
                    return _localization.Get(LocKeys.FailNoGuest);
                case CheckInFailureReason.NoRoom:
                    return _localization.Get(LocKeys.FailNoRoom);
                case CheckInFailureReason.RoomNotAvailable:
                    return _localization.Get(LocKeys.FailRoomBusy);
                case CheckInFailureReason.PartyTooLarge:
                    return _localization.Get(LocKeys.FailPartyTooLarge);
                case CheckInFailureReason.CannotAfford:
                    return _localization.Get(LocKeys.FailCannotAfford);
                case CheckInFailureReason.GuestNotWaiting:
                    return _localization.Get(LocKeys.FailGuestGone);
                case CheckInFailureReason.GuestBlacklisted:
                    return _localization.Get(LocKeys.FailGuestBlacklisted);
                default:
                    return string.Empty;
            }
        }

        // ----- Wiring --------------------------------------------------------

        private void WireButtons()
        {
            if (_prevGuestButton != null)
            {
                _prevGuestButton.onClick.AddListener(OnPrevGuest);
            }

            if (_nextGuestButton != null)
            {
                _nextGuestButton.onClick.AddListener(OnNextGuest);
            }

            if (_prevRoomButton != null)
            {
                _prevRoomButton.onClick.AddListener(OnPrevRoom);
            }

            if (_nextRoomButton != null)
            {
                _nextRoomButton.onClick.AddListener(OnNextRoom);
            }

            if (_checkInButton != null)
            {
                _checkInButton.onClick.AddListener(OnCheckIn);
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.AddListener(Close);
            }

            if (_blacklistButton != null)
            {
                _blacklistButton.onClick.AddListener(OnBlacklistGuest);
            }

            if (_inspectButton != null)
            {
                _inspectButton.onClick.AddListener(OnInspectRoom);
            }

            if (_returnLostItemButton != null)
            {
                _returnLostItemButton.onClick.AddListener(OnReturnLostItem);
            }
        }

        private void UnwireButtons()
        {
            if (_prevGuestButton != null)
            {
                _prevGuestButton.onClick.RemoveListener(OnPrevGuest);
            }

            if (_nextGuestButton != null)
            {
                _nextGuestButton.onClick.RemoveListener(OnNextGuest);
            }

            if (_prevRoomButton != null)
            {
                _prevRoomButton.onClick.RemoveListener(OnPrevRoom);
            }

            if (_nextRoomButton != null)
            {
                _nextRoomButton.onClick.RemoveListener(OnNextRoom);
            }

            if (_checkInButton != null)
            {
                _checkInButton.onClick.RemoveListener(OnCheckIn);
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveListener(Close);
            }

            if (_blacklistButton != null)
            {
                _blacklistButton.onClick.RemoveListener(OnBlacklistGuest);
            }

            if (_inspectButton != null)
            {
                _inspectButton.onClick.RemoveListener(OnInspectRoom);
            }

            if (_returnLostItemButton != null)
            {
                _returnLostItemButton.onClick.RemoveListener(OnReturnLostItem);
            }
        }
    }
}
