using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Gov.Lclb.Cllb.Public.Utils
{
    public class DateUtility
    {
        public static DateTime FormatUtcAtOffset(DateTime inputDate, decimal? offsetHours)
        {
            var utc = new DateTimeOffset(DateTime.SpecifyKind(inputDate, DateTimeKind.Utc));

            if (!offsetHours.HasValue || offsetHours < -14 || offsetHours > 14 ||
                decimal.Truncate(offsetHours.Value * 60) != offsetHours.Value * 60)
            {
                // Default to Pacific Time, using the offset in effect on that date
                return TimeZoneInfo.ConvertTime(utc, GetPacificTimeZone()).DateTime;
            }

            return utc.ToOffset(TimeSpan.FromMinutes((double)(offsetHours.Value * 60))).DateTime;
        }

        private static TimeZoneInfo GetPacificTimeZone()
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("British Columbia Standard Time");
            }
            catch (TimeZoneNotFoundException)
            {
                return TimeZoneInfo.FindSystemTimeZoneById("America/Vancouver");
            }
        }

        /// <summary>
        /// Today's date in Pacific Time, regardless of the server's timezone.
        /// </summary>
        public static DateTime GetPacificToday()
        {
            return FormatUtcAtOffset(DateTime.UtcNow, null).Date;
        }
    }
}
