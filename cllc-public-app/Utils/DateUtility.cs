using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Gov.Lclb.Cllb.Public.Utils
{
    public class DateUtility
    {
        public static DateTime FormatDateAtOffset(DateTime inputDate, decimal? offsetHours)
        {
            if (!offsetHours.HasValue || offsetHours < -14 || offsetHours > 14 ||
                decimal.Truncate(offsetHours.Value * 60) != offsetHours.Value * 60)
                throw new ArgumentException("The event city must have a valid UTC offset.", nameof(offsetHours));

            var utc = new DateTimeOffset(DateTime.SpecifyKind(inputDate, DateTimeKind.Utc));
            return utc.ToOffset(TimeSpan.FromMinutes((double)(offsetHours.Value * 60))).DateTime;
        }

        public static DateTime? FormatDatePacific(DateTimeOffset? inputDate)
        {
            TimeZoneInfo hwZone;
            try
            {
                hwZone = TimeZoneInfo.FindSystemTimeZoneById("America/Vancouver");
            }
            catch (TimeZoneNotFoundException)
            {
                hwZone = TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time");
            }

            DateTime? result = inputDate.HasValue
                ? TimeZoneInfo.ConvertTimeFromUtc(inputDate.Value.DateTime, hwZone)
                : (DateTime?)null;
            return result;
        }

        /// <summary>
        /// Today's date in Pacific Time, regardless of the server's timezone.
        /// </summary>
        public static DateTime GetPacificToday()
        {
            return FormatDatePacific(DateTimeOffset.UtcNow).Value.Date;
        }
    }
}
