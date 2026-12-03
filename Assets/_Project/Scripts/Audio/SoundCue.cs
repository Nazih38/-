namespace HotelTycoon.Audio
{
    /// <summary>
    /// The handful of gameplay sounds the hotel needs. One clip per cue is assigned in
    /// the AudioManager inspector; an unassigned cue is a silent no-op, which keeps the
    /// greybox and the headless QA build completely safe.
    /// </summary>
    public enum SoundCue
    {
        ReceptionBell = 0,
        CashRegister = 1,
        TaskComplete = 2,
        AuditChime = 3,
        Notification = 4
    }

    /// <summary>How many cues exist, used to size the inspector clip array.</summary>
    public static class SoundCueCount
    {
        public const int Value = 5;
    }
}
