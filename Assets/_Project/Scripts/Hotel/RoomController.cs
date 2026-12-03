using System;
using System.Collections.Generic;
using HotelTycoon.AI;
using HotelTycoon.Core;
using HotelTycoon.Interaction;
using UnityEngine;

namespace HotelTycoon.Hotel
{
    /// <summary>
    /// Scene-side room. It owns its visual status and guest assignment, but never
    /// decides business rules: HotelManager tells it when to change status.
    ///
    /// Implements IInteractable so the player can inspect a room door and request
    /// maintenance without any direct reference to the player or UI.
    /// </summary>
    public sealed class RoomController : MonoBehaviour, IInteractable
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Header("Data")]
        [SerializeField] private RoomData _data = new RoomData();

        [Header("Runtime state (read-only in inspector)")]
        [SerializeField] private RoomStatus _status = RoomStatus.Vacant;

        [Header("Presentation")]
        [Tooltip("Optional point guests walk to when staying in this room.")]
        [SerializeField] private Transform _interactionAnchor;

        [Tooltip("Renderers tinted by room status (URP Lit uses _BaseColor).")]
        [SerializeField] private Renderer[] _statusRenderers;

        [SerializeField] private Color _vacantColor = new Color(0.29f, 0.86f, 0.5f);
        [SerializeField] private Color _occupiedColor = new Color(0.95f, 0.67f, 0.22f);
        [SerializeField] private Color _needsCleaningColor = new Color(0.93f, 0.35f, 0.35f);
        [SerializeField] private Color _maintenanceColor = new Color(0.55f, 0.55f, 0.6f);

        private readonly List<RoomUpgradeType> _upgrades = new List<RoomUpgradeType>();

        private MaterialPropertyBlock _propertyBlock;
        private bool _inspected;
        private decimal _priceMultiplier = 1m;

        public RoomData Data => _data;
        public RoomStatus Status => _status;

        /// <summary>
        /// A clean room can be inspected once before the next arrival. The flag is
        /// consumed at check-in and grants that guest a small satisfaction bonus.
        /// </summary>
        public bool IsInspected => _inspected;

        /// <summary>Guests who are being checked in can be asked what they left behind.</summary>
        public string LastGuestName { get; private set; } = string.Empty;

        public string LastGuestId { get; private set; } = string.Empty;
        public string RoomId => _data.roomId;
        public string RoomNumber => _data.roomNumber;
        public RoomType Type => _data.roomType;
        public int MaxOccupancy => _data.maxOccupancy;

        /// <summary>Rack rate before upgrades. This is what the save file keeps.</summary>
        public decimal BaseNightlyRate => _data.NightlyRate;

        /// <summary>Sum of the nightly lift from every upgrade bought for this room.</summary>
        public decimal UpgradeRateBonus
        {
            get
            {
                decimal total = 0m;
                for (int i = 0; i < _upgrades.Count; i++)
                {
                    total += RoomUpgradeCatalog.RateBonusOf(_upgrades[i]);
                }

                return total;
            }
        }

        /// <summary>Hotel-wide pricing stance applied to this room (1 = rack rate).</summary>
        public decimal PriceMultiplier => _priceMultiplier;

        /// <summary>
        /// What the room actually sells for: (base rate + upgrades) x the hotel price
        /// multiplier, rounded to whole cents so the economy never sees sub-cent money.
        /// </summary>
        public decimal NightlyRate
        {
            get
            {
                decimal multiplier = _priceMultiplier > 0m ? _priceMultiplier : 1m;
                return decimal.Round(
                    (BaseNightlyRate + UpgradeRateBonus) * multiplier, 2, MidpointRounding.AwayFromZero);
            }
        }

        /// <summary>Applied by HotelManager when the player changes the pricing step.</summary>
        public void SetPriceMultiplier(decimal multiplier)
        {
            _priceMultiplier = multiplier > 0m ? multiplier : 1m;
        }

        /// <summary>Satisfaction every guest of this room receives for the upgrades.</summary>
        public float UpgradeSatisfactionBonus
        {
            get
            {
                float total = 0f;
                for (int i = 0; i < _upgrades.Count; i++)
                {
                    total += RoomUpgradeCatalog.SatisfactionBonusOf(_upgrades[i]);
                }

                return total;
            }
        }

        public IReadOnlyList<RoomUpgradeType> Upgrades => _upgrades;
        public int UpgradeCount => _upgrades.Count;
        public GuestData CurrentGuest { get; private set; }
        public bool IsAvailable => _status == RoomStatus.Vacant;

        public Vector3 InteractionPoint =>
            _interactionAnchor != null ? _interactionAnchor.position : transform.position;

        /// <summary>previousStatus, newStatus.</summary>
        public event Action<RoomController, RoomStatus, RoomStatus> StatusChanged;

        /// <summary>guest is null when the room becomes empty.</summary>
        public event Action<RoomController, GuestData> GuestChanged;

        /// <summary>room, isInspected.</summary>
        public event Action<RoomController, bool> InspectionChanged;

        /// <summary>Forwarded to HotelManager so only it can authorize maintenance.</summary>
        public event Action<RoomController, string> MaintenanceRequested;

        private void Awake()
        {
            _data.EnsureId();
            _propertyBlock = new MaterialPropertyBlock();
            ApplyStatusVisual();
        }

        /// <summary>
        /// Changes room status exactly once per transition and fires a single event.
        /// All listeners (housekeeping, HUD, front desk) react to that event.
        /// </summary>
        public void SetStatus(RoomStatus newStatus)
        {
            if (_status == newStatus)
            {
                return;
            }

            RoomStatus previous = _status;
            _status = newStatus;

            // An inspection only means something for a clean, sellable room.
            if (newStatus != RoomStatus.Vacant)
            {
                ClearInspection();
            }

            ApplyStatusVisual();
            StatusChanged?.Invoke(this, previous, newStatus);
        }

        public void AssignGuest(GuestData guest)
        {
            // The inspection bonus is consumed by the guest who takes the room.
            ClearInspection();
            CurrentGuest = guest;
            GuestChanged?.Invoke(this, guest);
        }

        public void ClearGuest()
        {
            if (CurrentGuest == null)
            {
                return;
            }

            LastGuestId = CurrentGuest.guestId;
            LastGuestName = CurrentGuest.fullName;

            CurrentGuest = null;
            GuestChanged?.Invoke(this, null);
        }

        public bool HasUpgrade(RoomUpgradeType type)
        {
            return type != RoomUpgradeType.None && _upgrades.Contains(type);
        }

        /// <summary>
        /// Installs a bought upgrade. RoomController does not take payment; UpgradeManager
        /// spends the cash first and then calls this, so ownership is the only concern here.
        /// </summary>
        public bool ApplyUpgrade(RoomUpgradeType type)
        {
            if (type == RoomUpgradeType.None || RoomUpgradeCatalog.DefinitionOf(type) == null || HasUpgrade(type))
            {
                return false;
            }

            _upgrades.Add(type);
            return true;
        }

        /// <summary>Opens or closes the room to sales (floor 2 expansion).</summary>
        public void SetEnabled(bool enabled)
        {
            _data.isEnabled = enabled;
        }

        /// <summary>Marks a clean room as inspected. Returns false when it is not possible.</summary>
        public bool MarkInspected()
        {
            if (_status != RoomStatus.Vacant || _inspected)
            {
                return false;
            }

            _inspected = true;
            InspectionChanged?.Invoke(this, true);
            return true;
        }

        public void ClearInspection()
        {
            if (!_inspected)
            {
                return;
            }

            _inspected = false;
            InspectionChanged?.Invoke(this, false);
        }

        public RoomSaveState CaptureState()
        {
            return new RoomSaveState
            {
                roomId = _data.roomId,
                roomNumber = _data.roomNumber,
                floor = _data.floor,
                roomType = (int)_data.roomType,
                maxOccupancy = _data.maxOccupancy,
                nightlyRate = _data.nightlyRate,
                status = (int)_status,
                guestId = CurrentGuest != null ? CurrentGuest.guestId : string.Empty,
                inspected = _inspected,
                lastGuestId = LastGuestId,
                lastGuestName = LastGuestName,
                upgrades = CaptureUpgrades()
            };
        }

        private List<int> CaptureUpgrades()
        {
            List<int> saved = new List<int>(_upgrades.Count);
            for (int i = 0; i < _upgrades.Count; i++)
            {
                saved.Add((int)_upgrades[i]);
            }

            return saved;
        }

        /// <summary>Restores persisted data without firing gameplay decisions.</summary>
        public void ApplyState(RoomSaveState state, GuestData guest)
        {
            if (state == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(state.roomId))
            {
                _data.roomId = state.roomId;
            }

            _data.roomNumber = state.roomNumber;
            _data.floor = state.floor;
            _data.roomType = (RoomType)state.roomType;
            _data.maxOccupancy = state.maxOccupancy;
            _data.nightlyRate = state.nightlyRate;
            CurrentGuest = guest;

            // v1/v2 saves have no upgrade list: normalizing to empty keeps them valid.
            _upgrades.Clear();
            if (state.upgrades != null)
            {
                for (int i = 0; i < state.upgrades.Count; i++)
                {
                    RoomUpgradeType type = (RoomUpgradeType)state.upgrades[i];
                    if (type != RoomUpgradeType.None &&
                        RoomUpgradeCatalog.DefinitionOf(type) != null &&
                        !_upgrades.Contains(type))
                    {
                        _upgrades.Add(type);
                    }
                }
            }
            LastGuestId = state.lastGuestId ?? string.Empty;
            LastGuestName = state.lastGuestName ?? string.Empty;
            _inspected = false;

            SetStatus((RoomStatus)state.status);

            // Applying a save must not fire an inspection event for a room the player
            // never inspected, so the restored flag is set silently.
            if (state.inspected && _status == RoomStatus.Vacant)
            {
                _inspected = true;
            }
        }

        // ----- IInteractable -------------------------------------------------

        public bool CanInteract =>
            _data.isEnabled && (_status == RoomStatus.Vacant || _status == RoomStatus.NeedsCleaning);

        public string GetPrompt(LocalizationManager localization)
        {
            string statusLabel = localization.Get(_status.ToLocKey());
            string key = CanInteract ? LocKeys.PromptRoomIdle : LocKeys.PromptRoomBusy;
            return localization.Get(key, _data.roomNumber, statusLabel);
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract)
            {
                return;
            }

            // Report an issue; HotelManager decides whether a task is created.
            MaintenanceRequested?.Invoke(this, LocKeys.MaintenanceGuestReported);
        }

        // ----- Presentation --------------------------------------------------

        private void ApplyStatusVisual()
        {
            if (_propertyBlock == null || _statusRenderers == null || _statusRenderers.Length == 0)
            {
                return;
            }

            Color color = GetStatusColor(_status);
            for (int i = 0; i < _statusRenderers.Length; i++)
            {
                Renderer target = _statusRenderers[i];
                if (target == null)
                {
                    continue;
                }

                // MaterialPropertyBlock avoids instantiating materials per room.
                target.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor(BaseColorId, color);
                target.SetPropertyBlock(_propertyBlock);
            }
        }

        private Color GetStatusColor(RoomStatus status)
        {
            switch (status)
            {
                case RoomStatus.Occupied:
                    return _occupiedColor;
                case RoomStatus.NeedsCleaning:
                    return _needsCleaningColor;
                case RoomStatus.UnderMaintenance:
                    return _maintenanceColor;
                default:
                    return _vacantColor;
            }
        }
    }
}
