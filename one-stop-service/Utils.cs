using System;

namespace Gov.Jag.Lcrb.OneStopService
{
    public static class Utils
    {
        public static string FormatPostalCode(string input)
        {
            string result = null;
            if (input != null)
            {
                result = input.ToUpper().Replace(" ", "");
            }
            return result;
        }

        public static string ParseGuid(string guid)
        {
            string result = null;
            Guid guidValue;
            if (Guid.TryParse(guid, out guidValue))
            {
                result = guidValue.ToString();
            }
            return result;
        }

        // LCSD-8784 OpenShift appears to be running in UTC time. So use UtcNow to avoid ambiguity.
        public static string GetUtcTimeStamp()
        {
            return DateTime.UtcNow.ToString("yyyy-MM-dd-HH.mm.ss.000000");
        }

        public static DateTime GetPacificNow()
        {
            TimeZoneInfo pacificZone;
            try
            {
                pacificZone = TimeZoneInfo.FindSystemTimeZoneById("America/Vancouver");
            }
            catch (TimeZoneNotFoundException)
            {
                pacificZone = TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time");
            }

            return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, pacificZone);
        }
    }
}
