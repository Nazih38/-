using System.Collections;
using HotelTycoon.Core;
using HotelTycoon.Events;
using HotelTycoon.Hotel;
using HotelTycoon.Housekeeping;
using HotelTycoon.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HotelTycoon.UI
{
    /// <summary>
    /// Always-on HUD. It is a pure listener: managers raise events, the HUD renders.
    /// Clock refreshes are de-duplicated by displayed minute, so ultra speed never
    /// allocates a new string more than once per visible minute.
    /// </summary>
    public sealed class HUDManager : MonoBehaviour
    {
        [Header("Text")]
        [SerializeField] private TMP_Text _dayText;
        [SerializeField] private TMP_Text _clockText;
        [SerializeField] private TMP_Text _moneyText;
        [SerializeField] private TMP_Text _occupancyText;
        [SerializeField] private TMP_Text _housekeepingText;
        [SerializeField] private TMP_Text _starsText;
        [SerializeField] private TMP_Text _speedText;
        [SerializeField] private TMP_Text _promptText;
        [SerializeField] private TMP_Text _notificationText;

        [Header("Notifications")]
        [SerializeField, Min(0.5f)] private float _notificationSeconds = 3.5f;

        [Header("Random event banner (Phase 4)")]
        [SerializeField] private GameObject _eventPanel;
        [SerializeField] private TMP_Text _eventText;

        [Tooltip("Two buttons: the first and second choice of the active event.")]
        [SerializeField] private Button[] _eventChoiceButtons;

        [Header("Hotkeys")]
        [Tooltip("1 = normal, 2 = fast, 3 = ultra. Read once per frame; no allocation.")]
        [SerializeField] private bool _enableSpeedHotkeys = true;

        private TimeManager _time;
        private EconomyManager _economy;
        private HotelManager _hotel;
        private HousekeepingManager _housekeeping;
        private PlayerInteraction _playerInteraction;
        private LocalizationManager _localization;
        private EventManager _events;

        private Coroutine _notificationRoutine;
        private int _lastDay = -1;
        private int _lastHour = -1;
        private int _lastMinute = -1;

        public void Initialize(
            TimeManager time,
            EconomyManager economy,
            HotelManager hotel,
            HousekeepingManager housekeeping,
            PlayerInteraction playerInteraction,
            LocalizationManager localization,
            EventManager events = null)
        {
            _time = time;
            _economy = economy;
            _hotel = hotel;
            _housekeeping = housekeeping;
            _playerInteraction = playerInteraction;
            _localization = localization;
            _events = events;

            if (_time != null)
            {
                _time.ClockTicked += HandleClockTicked;
                _time.SpeedChanged += HandleSpeedChanged;
            }

            if (_economy != null)
            {
                _economy.BalanceChanged += HandleBalanceChanged;
            }

            if (_hotel != null)
            {
                _hotel.HotelStateChanged += RefreshOccupancy;
                _hotel.StarRatingChanged += HandleStarRatingChanged;
            }

            if (_housekeeping != null)
            {
                _housekeeping.HousekeepingChanged += RefreshHousekeeping;
            }

            if (_playerInteraction != null)
            {
                _playerInteraction.PromptChanged += HandlePromptChanged;
            }

            if (_localization != null)
            {
                _localization.LanguageChanged += HandleLanguageChanged;
            }

            WireEventButtons();

            if (_events != null)
            {
                _events.EventTriggered += HandleEventTriggered;
                _events.EventResolved += HandleEventResolved;
                _events.EventExpired += HandleEventExpired;
                _events.EventCleared += HandleEventCleared;
            }

            RefreshEvent();

            if (_promptText != null)
            {
                _promptText.gameObject.SetActive(false);
            }

            if (_notificationText != null)
            {
                _notificationText.gameObject.SetActive(false);
            }

            RefreshAll();
        }

        private void Update()
        {
            // Time is paused by the night audit, so the player needs a way to fast-forward
            // without waiting through a whole in-game day at 1x.
            if (!_enableSpeedHotkeys || _time == null)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.Alpha1))
            {
                _time.SetSpeed(GameSpeed.Normal);
            }
            else if (Input.GetKeyDown(KeyCode.Alpha2))
            {
                _time.SetSpeed(GameSpeed.Fast);
            }
            else if (Input.GetKeyDown(KeyCode.Alpha3))
            {
                _time.SetSpeed(GameSpeed.Ultra);
            }
        }

        private void OnDestroy()
        {
            if (_time != null)
            {
                _time.ClockTicked -= HandleClockTicked;
                _time.SpeedChanged -= HandleSpeedChanged;
            }

            if (_economy != null)
            {
                _economy.BalanceChanged -= HandleBalanceChanged;
            }

            if (_hotel != null)
            {
                _hotel.HotelStateChanged -= RefreshOccupancy;
                _hotel.StarRatingChanged -= HandleStarRatingChanged;
            }

            if (_housekeeping != null)
            {
                _housekeeping.HousekeepingChanged -= RefreshHousekeeping;
            }

            if (_playerInteraction != null)
            {
                _playerInteraction.PromptChanged -= HandlePromptChanged;
            }

            if (_localization != null)
            {
                _localization.LanguageChanged -= HandleLanguageChanged;
            }

            UnwireEventButtons();

            if (_events != null)
            {
                _events.EventTriggered -= HandleEventTriggered;
                _events.EventResolved -= HandleEventResolved;
                _events.EventExpired -= HandleEventExpired;
                _events.EventCleared -= HandleEventCleared;
            }
        }

        // ----- Event handlers -----------------------------------------------

        private void HandleClockTicked()
        {
            if (_time == null)
            {
                return;
            }

            if (_time.Day == _lastDay && _time.Hour == _lastHour && _time.Minute == _lastMinute)
            {
                return;
            }

            _lastDay = _time.Day;
            _lastHour = _time.Hour;
            _lastMinute = _time.Minute;
            RefreshClock();
        }

        private void HandleSpeedChanged(GameSpeed speed)
        {
            RefreshSpeed();
        }

        private void HandleBalanceChanged(decimal balance, decimal delta)
        {
            RefreshMoney();
        }

        private void HandlePromptChanged(string prompt)
        {
            if (_promptText == null)
            {
                return;
            }

            bool hasPrompt = !string.IsNullOrEmpty(prompt);
            _promptText.text = prompt;
            _promptText.gameObject.SetActive(hasPrompt);
        }

        private void HandleLanguageChanged(GameLanguage language)
        {
            RefreshAll();
            RefreshEvent();
        }

        private void HandleStarRatingChanged(float stars)
        {
            RefreshStars();
        }

        // ----- Refresh ------------------------------------------------------

        public void RefreshAll()
        {
            RefreshClock();
            RefreshMoney();
            RefreshOccupancy();
            RefreshHousekeeping();
            RefreshStars();
            RefreshSpeed();
        }

        private void RefreshClock()
        {
            if (_localization == null || _time == null)
            {
                return;
            }

            if (_dayText != null)
            {
                _dayText.text = _localization.Get(LocKeys.HudDay, _time.Day);
            }

            if (_clockText != null)
            {
                _clockText.text = _localization.Get(LocKeys.HudClock, _time.Hour, _time.Minute);
            }
        }

        private void RefreshMoney()
        {
            if (_moneyText == null || _economy == null || _localization == null)
            {
                return;
            }

            _moneyText.text = _localization.Get(
                LocKeys.HudMoney,
                CurrencyFormatter.Format(_economy.Balance));
        }

        private void RefreshOccupancy()
        {
            if (_occupancyText == null || _hotel == null || _localization == null)
            {
                return;
            }

            int percent = Mathf.RoundToInt(_hotel.OccupancyRatio * 100f);
            _occupancyText.text = _localization.Get(
                LocKeys.HudOccupancy,
                _hotel.OccupiedRoomCount,
                _hotel.TotalRoomCount,
                percent);
        }

        private void RefreshHousekeeping()
        {
            if (_housekeepingText == null || _housekeeping == null || _localization == null)
            {
                return;
            }

            _housekeepingText.text = _localization.Get(
                LocKeys.HudHousekeeping,
                _housekeeping.PendingCleaningCount);
        }

        private void RefreshStars()
        {
            if (_starsText == null || _hotel == null || _localization == null)
            {
                return;
            }

            _starsText.text = _localization.Get(
                LocKeys.HudStars,
                _hotel.StarRating.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
        }

        private void RefreshSpeed()
        {
            if (_speedText == null || _time == null || _localization == null)
            {
                return;
            }

            string label;

            switch (_time.Speed)
            {
                case GameSpeed.Paused:
                    label = _localization.Get(LocKeys.HudPaused);
                    break;
                case GameSpeed.Fast:
                    label = _localization.Get(LocKeys.HudSpeedFast);
                    break;
                case GameSpeed.Ultra:
                    label = _localization.Get(LocKeys.HudSpeedUltra);
                    break;
                default:
                    label = _localization.Get(LocKeys.HudSpeedNormal);
                    break;
            }

            _speedText.text = _localization.Get(LocKeys.HudSpeed, label);
        }

        // ----- Random event banner -------------------------------------------

        private void HandleEventTriggered(HotelEventData data)
        {
            RefreshEvent();
        }

        private void HandleEventResolved(HotelEventData data, EventChoice choice, bool applied)
        {
            RefreshEvent();
        }

        private void HandleEventExpired(HotelEventData data)
        {
            RefreshEvent();
        }

        private void HandleEventCleared()
        {
            RefreshEvent();
        }

        /// <summary>
        /// Renders the active event and its two possible answers. When nothing is
        /// pending the banner is hidden, so the HUD stays clean on calm days.
        /// </summary>
        public void RefreshEvent()
        {
            bool pending = _events != null && _events.HasPendingEvent;

            if (_eventPanel != null)
            {
                _eventPanel.SetActive(pending);
            }

            if (!pending)
            {
                if (_eventText != null)
                {
                    _eventText.text = string.Empty;
                }

                SetEventButton(0, null);
                SetEventButton(1, null);
                return;
            }

            HotelEventDefinition definition = EventCatalog.DefinitionOf(_events.ActiveEvent.Type);
            if (definition == null || _localization == null)
            {
                return;
            }

            if (_eventText != null)
            {
                _eventText.text = _localization.Get(
                    LocKeys.EventBannerLine,
                    _localization.Get(definition.TitleKey),
                    _localization.Get(definition.DescriptionKey,
                        CurrencyFormatter.Format(_events.InspectorGrant)));
            }

            SetEventButton(0, definition.FirstChoice);
            SetEventButton(1, definition.HasSecondChoice ? definition.SecondChoice : EventChoice.None);
        }

        private void SetEventButton(int index, EventChoice? choice)
        {
            if (_eventChoiceButtons == null || index >= _eventChoiceButtons.Length)
            {
                return;
            }

            Button button = _eventChoiceButtons[index];
            if (button == null)
            {
                return;
            }

            EventChoice value = choice ?? EventChoice.None;
            bool visible = choice.HasValue && value != EventChoice.None;
            button.gameObject.SetActive(visible);

            if (!visible || _localization == null)
            {
                return;
            }

            string label = value == EventChoice.PayGenerator && _events != null
                ? _localization.Get(EventCatalog.ChoiceLocKey(value),
                    CurrencyFormatter.Format(_events.GeneratorCost))
                : _localization.Get(EventCatalog.ChoiceLocKey(value));

            TMP_Text text = button.GetComponentInChildren<TMP_Text>();
            if (text != null)
            {
                text.text = label;
            }
        }

        private void OnEventChoice(int index)
        {
            if (_events == null || !_events.HasPendingEvent)
            {
                return;
            }

            HotelEventDefinition definition = EventCatalog.DefinitionOf(_events.ActiveEvent.Type);
            if (definition == null)
            {
                return;
            }

            EventChoice choice = index == 0
                ? definition.FirstChoice
                : (definition.HasSecondChoice ? definition.SecondChoice : EventChoice.None);

            if (choice == EventChoice.None)
            {
                return;
            }

            _events.Resolve(choice);
            RefreshEvent();
        }

        private void WireEventButtons()
        {
            if (_eventChoiceButtons == null)
            {
                return;
            }

            for (int i = 0; i < _eventChoiceButtons.Length; i++)
            {
                Button button = _eventChoiceButtons[i];
                if (button == null)
                {
                    continue;
                }

                int index = i;
                button.onClick.AddListener(() => OnEventChoice(index));
            }
        }

        private void UnwireEventButtons()
        {
            if (_eventChoiceButtons == null)
            {
                return;
            }

            for (int i = 0; i < _eventChoiceButtons.Length; i++)
            {
                Button button = _eventChoiceButtons[i];
                if (button != null)
                {
                    button.onClick.RemoveAllListeners();
                }
            }
        }

        // ----- Notifications -------------------------------------------------

        /// <summary>Shows a short toast. GameManager passes an already-localized string.</summary>
        public void ShowNotification(string message)
        {
            if (_notificationText == null || string.IsNullOrEmpty(message))
            {
                return;
            }

            _notificationText.text = message;
            _notificationText.gameObject.SetActive(true);

            if (_notificationRoutine != null)
            {
                StopCoroutine(_notificationRoutine);
            }

            _notificationRoutine = StartCoroutine(HideNotificationRoutine());
        }

        private IEnumerator HideNotificationRoutine()
        {
            yield return new WaitForSecondsRealtime(_notificationSeconds);

            if (_notificationText != null)
            {
                _notificationText.gameObject.SetActive(false);
            }

            _notificationRoutine = null;
        }
    }
}
