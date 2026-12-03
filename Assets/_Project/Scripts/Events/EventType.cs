using System.Collections.Generic;
using HotelTycoon.Core;

namespace HotelTycoon.Events
{
    /// <summary>
    /// One random hotel day event. The gameplay consequences live in EventManager;
    /// the catalog below only carries the localization keys and the player choices,
    /// so UI, tests and gameplay share one table.
    /// </summary>
    public enum EventType
    {
        None = 0,
        TouristWave = 1,
        PowerOutage = 2,
        QualityInspector = 3,
        NoiseComplaint = 4
    }

    /// <summary>Lifecycle of the event shown in the HUD banner.</summary>
    public enum HotelEventState
    {
        None = 0,
        Pending = 1,
        Resolved = 2,
        Expired = 3
    }

    /// <summary>The player's answer to an event. Every event uses one of these.</summary>
    public enum EventChoice
    {
        None = 0,
        Acknowledge = 1,
        PayGenerator = 2,
        WaitOutage = 3,
        AddressNoise = 4,
        IgnoreNoise = 5
    }

    /// <summary>Outcome of <see cref="EventManager.Resolve"/>.</summary>
    public enum EventResolutionResult
    {
        Resolved = 0,
        NoEvent = 1,
        AlreadyResolved = 2,
        WrongChoice = 3,
        CouldNotAfford = 4
    }

    /// <summary>Immutable definition of one event: title/description keys and choices.</summary>
    public sealed class HotelEventDefinition
    {
        public readonly EventType Type;
        public readonly string TitleKey;
        public readonly string DescriptionKey;
        public readonly EventChoice FirstChoice;
        public readonly EventChoice SecondChoice;

        public HotelEventDefinition(
            EventType type,
            string titleKey,
            string descriptionKey,
            EventChoice firstChoice,
            EventChoice secondChoice)
        {
            Type = type;
            TitleKey = titleKey;
            DescriptionKey = descriptionKey;
            FirstChoice = firstChoice;
            SecondChoice = secondChoice;
        }

        public bool HasSecondChoice => SecondChoice != EventChoice.None;
    }

    /// <summary>
    /// The four Phase 4 events. Values that affect money or satisfaction are owned by
    /// EventManager so a designer can tune them in the inspector, while the labels stay
    /// fully localized.
    /// </summary>
    public static class EventCatalog
    {
        public static readonly IReadOnlyList<HotelEventDefinition> All = new[]
        {
            new HotelEventDefinition(
                EventType.TouristWave,
                LocKeys.EventTouristWaveTitle,
                LocKeys.EventTouristWaveDesc,
                EventChoice.Acknowledge,
                EventChoice.None),
            new HotelEventDefinition(
                EventType.PowerOutage,
                LocKeys.EventPowerOutageTitle,
                LocKeys.EventPowerOutageDesc,
                EventChoice.PayGenerator,
                EventChoice.WaitOutage),
            new HotelEventDefinition(
                EventType.QualityInspector,
                LocKeys.EventInspectorTitle,
                LocKeys.EventInspectorDesc,
                EventChoice.Acknowledge,
                EventChoice.None),
            new HotelEventDefinition(
                EventType.NoiseComplaint,
                LocKeys.EventNoiseTitle,
                LocKeys.EventNoiseDesc,
                EventChoice.AddressNoise,
                EventChoice.IgnoreNoise)
        };

        public static int Count => All.Count;

        public static HotelEventDefinition DefinitionOf(EventType type)
        {
            for (int i = 0; i < All.Count; i++)
            {
                if (All[i].Type == type)
                {
                    return All[i];
                }
            }

            return null;
        }

        public static EventType At(int index)
        {
            return index < 0 || index >= All.Count ? EventType.None : All[index].Type;
        }

        public static string ChoiceLocKey(EventChoice choice)
        {
            switch (choice)
            {
                case EventChoice.Acknowledge:
                    return LocKeys.EventChoiceAcknowledge;
                case EventChoice.PayGenerator:
                    return LocKeys.EventChoicePayGenerator;
                case EventChoice.WaitOutage:
                    return LocKeys.EventChoiceWaitOutage;
                case EventChoice.AddressNoise:
                    return LocKeys.EventChoiceAddressNoise;
                case EventChoice.IgnoreNoise:
                    return LocKeys.EventChoiceIgnoreNoise;
                default:
                    return LocKeys.EventChoiceAcknowledge;
            }
        }
    }
}
