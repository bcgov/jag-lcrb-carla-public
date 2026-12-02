using System;
using Gov.Lclb.Cllb.Public.Utils;
using Xunit;

namespace Gov.Lclb.Cllb.Public.Test
{
    public class DateUtilityTests
    {
        [Theory]
        [InlineData(-7, 21, 12)]
        [InlineData(-8, 20, 12)]
        [InlineData(5.5, 9, 13)]
        public void FormatDateAtOffsetUsesCityOffset(double offset, int hour, int day)
        {
            var utc = new DateTime(2026, 7, 13, 4, 0, 0, DateTimeKind.Unspecified);
            var result = DateUtility.FormatDateAtOffset(utc, (decimal)offset);
            Assert.Equal(hour, result.Hour);
            Assert.Equal(day, result.Day);
        }

        [Fact]
        public void FormatDateAtOffsetRejectsMissingOrInvalidOffset()
        {
            Assert.Throws<ArgumentException>(() => DateUtility.FormatDateAtOffset(DateTime.UtcNow, null));
            Assert.Throws<ArgumentException>(() => DateUtility.FormatDateAtOffset(DateTime.UtcNow, 1.234m));
        }
    }
}
