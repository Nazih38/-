using HotelTycoon.Core;
using HotelTycoon.Hotel;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HotelTycoon.UI
{
    /// <summary>
    /// Modal report shown when the clock reaches the audit hour. It only renders the
    /// NightAuditReport payload and resumes time on approval; it owns no figures and
    /// performs no economy work.
    /// </summary>
    public sealed class NightAuditUI : MonoBehaviour
    {
        [Header("Root")]
        [SerializeField] private GameObject _panel;

        [Header("Text")]
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _occupancyText;
        [SerializeField] private TMP_Text _roomNightsText;
        [SerializeField] private TMP_Text _revenueText;
        [SerializeField] private TMP_Text _guestsText;
        [SerializeField] private TMP_Text _hintText;

        [Header("Buttons")]
        [SerializeField] private Button _approveButton;

        private TimeManager _time;
        private LocalizationManager _localization;

        public void Initialize(HotelManager hotel, TimeManager time, LocalizationManager localization)
        {
            _time = time;
            _localization = localization;

            if (hotel != null)
            {
                hotel.NightAuditCompleted += ShowReport;
            }

            if (_approveButton != null)
            {
                _approveButton.onClick.AddListener(Approve);
            }

            if (_panel != null)
            {
                _panel.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (_approveButton != null)
            {
                _approveButton.onClick.RemoveListener(Approve);
            }
        }

        private void ShowReport(NightAuditReport report)
        {
            if (report == null || _panel == null || _localization == null)
            {
                return;
            }

            _panel.SetActive(true);

            if (_titleText != null)
            {
                _titleText.text = _localization.Get(LocKeys.NightAuditTitle, report.day);
            }

            if (_occupancyText != null)
            {
                int percent = Mathf.RoundToInt(report.OccupancyRatio * 100f);
                _occupancyText.text = _localization.Get(
                    LocKeys.NightAuditOccupancy,
                    report.occupiedRooms,
                    report.totalRooms,
                    percent);
            }

            if (_roomNightsText != null)
            {
                _roomNightsText.text = _localization.Get(LocKeys.NightAuditRoomNights, report.roomNights);
            }

            if (_revenueText != null)
            {
                _revenueText.text = _localization.Get(
                    LocKeys.NightAuditRevenue,
                    CurrencyFormatter.Format(report.RoomRevenue));
            }

            if (_guestsText != null)
            {
                _guestsText.text = _localization.Get(LocKeys.NightAuditGuests, report.guestsInHouse);
            }

            if (_hintText != null)
            {
                _hintText.text = _localization.Get(LocKeys.NightAuditHint);
            }

            if (_approveButton != null)
            {
                TMP_Text label = _approveButton.GetComponentInChildren<TMP_Text>();
                if (label != null)
                {
                    label.text = _localization.Get(LocKeys.NightAuditApprove);
                }
            }
        }

        private void Approve()
        {
            if (_panel != null)
            {
                _panel.SetActive(false);
            }

            if (_time != null)
            {
                _time.Resume();
            }
        }
    }
}
