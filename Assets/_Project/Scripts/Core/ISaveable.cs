namespace HotelTycoon.Core
{
    /// <summary>
    /// Implemented by managers that own persistent state. GameManager calls these
    /// during save/load, so SaveLoadManager never needs a reference to any manager.
    /// </summary>
    public interface ISaveable
    {
        /// <summary>Copies live state into the save payload.</summary>
        void WriteTo(HotelSaveData data);

        /// <summary>Restores live state from a loaded payload.</summary>
        void ReadFrom(HotelSaveData data);
    }
}
