using System;
using HotelTycoon.Core;

namespace HotelTycoon.Hotel
{
    /// <summary>
    /// One review left at check-out. The comment is stored as a localization key, not
    /// as English text, so the same save renders correctly in both languages.
    /// </summary>
    [Serializable]
    public sealed class GuestReview
    {
        public string guestId = string.Empty;
        public string guestName = string.Empty;
        public int stars = 3;
        public string commentKey = string.Empty;
        public int day = 1;
        public bool vip;
        public bool ota;
        public bool preferenceMatched;

        public GuestReview()
        {
        }

        public GuestReview(string guestId, string guestName, int stars, int day, bool vip, bool ota,
            bool preferenceMatched)
        {
            this.guestId = guestId;
            this.guestName = guestName;
            this.stars = ClampStars(stars);
            this.commentKey = CommentKeyForStars(this.stars);
            this.day = day;
            this.vip = vip;
            this.ota = ota;
            this.preferenceMatched = preferenceMatched;
        }

        public static int ClampStars(int stars)
        {
            if (stars < 1)
            {
                return 1;
            }

            return stars > 5 ? 5 : stars;
        }

        public static string CommentKeyForStars(int stars)
        {
            switch (ClampStars(stars))
            {
                case 5:
                    return LocKeys.ReviewStars5;
                case 4:
                    return LocKeys.ReviewStars4;
                case 3:
                    return LocKeys.ReviewStars3;
                case 2:
                    return LocKeys.ReviewStars2;
                default:
                    return LocKeys.ReviewStars1;
            }
        }
    }
}
