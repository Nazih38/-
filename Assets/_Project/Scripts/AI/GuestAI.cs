using System;
using System.Collections;
using HotelTycoon.Hotel;
using UnityEngine;
using UnityEngine.AI;

namespace HotelTycoon.AI
{
    /// <summary>
    /// A single guest body in the world. One coroutine runs its whole lifecycle
    /// (arrive -> wait -> stay -> leave) and it reacts to HotelManager events instead
    /// of polling the clock or the front desk. No Update() method, no per-frame work
    /// while a guest is simply waiting in a room.
    /// </summary>
    public sealed class GuestAI : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField, Min(0.1f)] private float _moveSpeed = 1.5f;
        [SerializeField, Min(0.01f)] private float _arrivalTolerance = 0.25f;

        [Tooltip("How long a guest waits at the desk before leaving unhappy, in real seconds.")]
        [SerializeField, Min(1f)] private float _patienceSeconds = 60f;

        [Header("Optional navigation")]
        [Tooltip("If assigned (or found on the prefab) and on a baked NavMesh, it is used for movement.")]
        [SerializeField] private NavMeshAgent _agent;

        private GuestData _data;
        private HotelManager _hotel;
        private Vector3 _frontDeskPoint;
        private Vector3 _exitPoint;
        private Vector3 _roomPoint;
        private bool _hasRoomPoint;

        public GuestData Data => _data;

        /// <summary>Raised once, just before the guest object is destroyed.</summary>
        public event Action<GuestData> Departed;

        /// <summary>
        /// Injected by GuestSpawner. Dependencies are passed in (no singleton lookups),
        /// which keeps the guest testable and scene-agnostic.
        /// </summary>
        public void Initialize(GuestData data, HotelManager hotel, Vector3 frontDeskPoint, Vector3 exitPoint)
        {
            _data = data;
            _hotel = hotel;
            _frontDeskPoint = frontDeskPoint;
            _exitPoint = exitPoint;

            if (_data != null)
            {
                _data.EnsureId();
            }

            if (_agent == null)
            {
                _agent = GetComponent<NavMeshAgent>();
            }

            if (_agent != null)
            {
                _agent.speed = _moveSpeed;
            }

            if (_hotel != null)
            {
                _hotel.GuestCheckedIn += HandleGuestCheckedIn;
            }

            TryResolveRoomPoint();
            StartCoroutine(LifecycleRoutine());
        }

        private void OnDestroy()
        {
            if (_hotel != null)
            {
                _hotel.GuestCheckedIn -= HandleGuestCheckedIn;
            }
        }

        private IEnumerator LifecycleRoutine()
        {
            if (_data == null)
            {
                yield break;
            }

            // 1) Wait at the front desk, but only for a bounded time.
            if (_data.state == GuestState.Waiting)
            {
                yield return MoveTo(_frontDeskPoint);

                // A receptionist slows queue patience decay by half, so the guest waits
                // twice as long before giving up (Phase 3).
                float patience = _patienceSeconds * (_hotel != null ? _hotel.PatienceMultiplier : 1f);
                float waited = 0f;

                while (_data.state == GuestState.Waiting && waited < patience)
                {
                    waited += Time.deltaTime;
                    yield return null;
                }

                if (_data.state != GuestState.Staying)
                {
                    // Never got a room: leaves unhappy, which later feeds reviews.
                    _data.AdjustSatisfaction(-30f);
                    _data.state = GuestState.CheckingOut;
                    yield return MoveTo(_exitPoint);
                    Depart();
                    yield break;
                }
            }

            // 2) Stay in the room until HotelManager checks the guest out.
            if (_data.state == GuestState.Staying)
            {
                if (!_hasRoomPoint)
                {
                    TryResolveRoomPoint();
                }

                if (_hasRoomPoint)
                {
                    yield return MoveTo(_roomPoint);
                }

                while (_data.state == GuestState.Staying)
                {
                    yield return null;
                }
            }

            // 3) Leave the property.
            yield return MoveTo(_exitPoint);
            Depart();
        }

        private void HandleGuestCheckedIn(GuestData guest, RoomController room)
        {
            if (_data == null || guest == null || _data.guestId != guest.guestId || room == null)
            {
                return;
            }

            _roomPoint = room.InteractionPoint;
            _hasRoomPoint = true;
        }

        private void TryResolveRoomPoint()
        {
            _hasRoomPoint = false;

            if (_hotel == null || _data == null || string.IsNullOrEmpty(_data.roomId))
            {
                return;
            }

            if (_hotel.TryGetRoom(_data.roomId, out RoomController room) && room != null)
            {
                _roomPoint = room.InteractionPoint;
                _hasRoomPoint = true;
            }
        }

        /// <summary>
        /// Uses a NavMeshAgent when one is usable, otherwise moves the transform
        /// directly so the MVP is fully playable even before a NavMesh is baked.
        /// Both paths have a timeout so a bad target can never hang a guest forever.
        /// </summary>
        private IEnumerator MoveTo(Vector3 target)
        {
            const float timeoutSeconds = 30f;

            if (_agent != null && _agent.isActiveAndEnabled && _agent.isOnNavMesh)
            {
                _agent.SetDestination(target);

                float elapsed = 0f;
                while (elapsed < timeoutSeconds &&
                       (_agent.pathPending || _agent.remainingDistance > _arrivalTolerance))
                {
                    elapsed += Time.deltaTime;
                    yield return null;
                }

                if (_agent.isOnNavMesh)
                {
                    _agent.ResetPath();
                }

                yield break;
            }

            float timer = 0f;
            float toleranceSquared = _arrivalTolerance * _arrivalTolerance;

            while (timer < timeoutSeconds &&
                   (transform.position - target).sqrMagnitude > toleranceSquared)
            {
                transform.position = Vector3.MoveTowards(
                    transform.position,
                    target,
                    _moveSpeed * Time.deltaTime);

                timer += Time.deltaTime;
                yield return null;
            }
        }

        private void Depart()
        {
            if (_data != null)
            {
                _data.state = GuestState.Departed;
                Departed?.Invoke(_data);
            }

            Destroy(gameObject);
        }
    }
}
