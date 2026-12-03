using System;
using System.Collections.Generic;
using HotelTycoon.Core;
using HotelTycoon.Hotel;
using UnityEngine;

namespace HotelTycoon.Progression
{
    /// <summary>
    /// Tracks the six onboarding milestones and pays each reward exactly once.
    ///
    /// It never polls: GameManager forwards the gameplay events it already listens to
    /// (check-in, inspection, upgrade, hire, star rating, floor 2), and this manager
    /// turns the first occurrence into a persisted completion plus a cash reward.
    /// </summary>
    public sealed class MilestoneManager : MonoBehaviour, ISaveable
    {
        private readonly List<MilestoneData> _completed = new List<MilestoneData>();

        private EconomyManager _economy;
        private HotelManager _hotel;

        public int CompletedCount => _completed.Count;
        public int TotalCount => MilestoneCatalog.Count;
        public IReadOnlyList<MilestoneData> Completed => _completed;

        /// <summary>Raised once per milestone, with the record that was just paid.</summary>
        public event Action<MilestoneData> MilestoneCompleted;

        public void Initialize(EconomyManager economy, HotelManager hotel)
        {
            _economy = economy;
            _hotel = hotel;
        }

        public bool IsCompleted(MilestoneId id)
        {
            return Find(id) != null;
        }

        public int CompletedDay(MilestoneId id)
        {
            MilestoneData data = Find(id);
            return data == null ? 0 : data.completedDay;
        }

        /// <summary>
        /// Completes one milestone and pays its reward. Returns false for an unknown or
        /// already completed milestone, so a reward can never be paid twice.
        /// </summary>
        public bool Record(MilestoneId id)
        {
            if (id == MilestoneId.None || IsCompleted(id))
            {
                return false;
            }

            MilestoneDefinition definition = MilestoneCatalog.DefinitionOf(id);
            if (definition == null)
            {
                return false;
            }

            MilestoneData record = new MilestoneData
            {
                id = (int)id,
                completed = true,
                completedDay = _hotel != null ? _hotel.CurrentDay : 1
            };

            _completed.Add(record);

            if (definition.Reward > 0m && _economy != null)
            {
                _economy.AddRevenue(definition.Reward, TransactionCategory.Bonus,
                    "Milestone · " + id);
            }

            MilestoneCompleted?.Invoke(record);
            return true;
        }

        // ----- Gameplay hooks (called by GameManager) ------------------------

        public bool RecordCheckIn()
        {
            return Record(MilestoneId.FirstCheckIn);
        }

        public bool RecordInspection()
        {
            return Record(MilestoneId.FirstInspection);
        }

        public bool RecordUpgrade()
        {
            return Record(MilestoneId.FirstUpgrade);
        }

        public bool RecordHire()
        {
            return Record(MilestoneId.FirstStaffHire);
        }

        public bool RecordStarRating(float stars)
        {
            return stars >= 4f && Record(MilestoneId.FourStarRating);
        }

        public bool RecordFloorTwo()
        {
            return Record(MilestoneId.FloorTwoExpansion);
        }

        // ----- Persistence ---------------------------------------------------

        public void WriteTo(HotelSaveData data)
        {
            data.milestones.Clear();

            for (int i = 0; i < _completed.Count; i++)
            {
                if (_completed[i] != null)
                {
                    data.milestones.Add(_completed[i]);
                }
            }
        }

        public void ReadFrom(HotelSaveData data)
        {
            _completed.Clear();

            if (data.milestones == null)
            {
                return;
            }

            for (int i = 0; i < data.milestones.Count; i++)
            {
                MilestoneData record = data.milestones[i];
                if (record == null || !record.completed || record.Definition == null)
                {
                    continue;
                }

                if (!IsCompleted(record.Id))
                {
                    _completed.Add(record);
                }
            }
        }

        private MilestoneData Find(MilestoneId id)
        {
            for (int i = 0; i < _completed.Count; i++)
            {
                if (_completed[i] != null && _completed[i].Id == id)
                {
                    return _completed[i];
                }
            }

            return null;
        }
    }
}
