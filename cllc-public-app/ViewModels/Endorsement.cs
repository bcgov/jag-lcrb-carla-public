extern alias DV;
using Gov.Lclb.Cllb.Public.Utils;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IDataverseClient = DV::Gov.Lclb.Cllb.Interfaces.IDataverseClient;

namespace Gov.Lclb.Cllb.Public.ViewModels
{
    public enum EndorsementStatus
    {
        Active = 1,
        Cancelled = 845280000,
        Suspended = 845280001,
    }

    public class Endorsement
    {
        public string EndorsementId { get; set; }
        public string EndorsementName { get; set; }
        public string ApplicationTypeId { get; set; }
        public string ApplicationTypeName { get; set; }
        public List<HoursOfService> HoursOfServiceList { get; set; }
        public int AreaCapacity { get; set; }
        public bool IsActive { get; set; }

        /// <summary>
        /// Returns a simple HTML header indicating the endorsement has been approved.
        /// </summary>
        /// <returns>A string containing the HTML header.</returns>
        public string HeaderSimpleHtml()
        {
            return $@"<h3>{EndorsementName} Approved</h3>";
        }

        /// <summary>
        /// Returns an HTML representation of the endorsement's hours of sale.
        /// </summary>
        /// <param name="_dataverse">The Dataverse client used to retrieve hours of sale.</param>
        /// <returns>A string containing the HTML representation of the endorsement's hours of sale.</returns>
        public async Task<string> HeaderWithHoursOfSaleHtmlAsync(IDataverseClient _dataverse)
        {
            string htmlVal = "";

            var hours = await _dataverse.GetHoursOfSaleByEndorsementIdAsync(EndorsementId, activeOnly: true);
            if (hours.Count > 0)
            {
                var hoursVal = hours.First();
                htmlVal += $@"<h3 style=""text-align: center;"">HOURS OF SALE FOR {EndorsementName.ToUpper()}</h3>
                            <table style=""width: 100%"">
                                <tr>
                                    <th></th>
                                    <th>Monday</th>
                                    <th>Tuesday</th>
                                    <th>Wednesday</th>
                                    <th>Thursday</th>
                                    <th>Friday</th>
                                    <th>Saturday</th>
                                    <th>Sunday</th>
                                </tr>
                                <tr>
                                    <td class='hours'>Start</td>
                                    <td class='hours'>{StoreHoursUtility.ConvertOpenHoursToString((int?)hoursVal.adoxio_MondayOpen)}</td>
                                    <td class='hours'>{StoreHoursUtility.ConvertOpenHoursToString((int?)hoursVal.adoxio_TuesdayOpen)}</td>
                                    <td class='hours'>{StoreHoursUtility.ConvertOpenHoursToString((int?)hoursVal.adoxio_WednesdayOpen)}</td>
                                    <td class='hours'>{StoreHoursUtility.ConvertOpenHoursToString((int?)hoursVal.adoxio_ThursdayOpen)}</td>
                                    <td class='hours'>{StoreHoursUtility.ConvertOpenHoursToString((int?)hoursVal.adoxio_FridayOpen)}</td>
                                    <td class='hours'>{StoreHoursUtility.ConvertOpenHoursToString((int?)hoursVal.adoxio_SaturdayOpen)}</td>
                                    <td class='hours'>{StoreHoursUtility.ConvertOpenHoursToString((int?)hoursVal.adoxio_SundayOpen)}</td>
                                </tr>
                                <tr>
                                    <td class='hours'>End</td>
                                    <td class='hours'>{StoreHoursUtility.ConvertOpenHoursToString((int?)hoursVal.adoxio_MondayClose)}</td>
                                    <td class='hours'>{StoreHoursUtility.ConvertOpenHoursToString((int?)hoursVal.adoxio_TuesdayClose)}</td>
                                    <td class='hours'>{StoreHoursUtility.ConvertOpenHoursToString((int?)hoursVal.adoxio_WednesdayClose)}</td>
                                    <td class='hours'>{StoreHoursUtility.ConvertOpenHoursToString((int?)hoursVal.adoxio_ThursdayClose)}</td>
                                    <td class='hours'>{StoreHoursUtility.ConvertOpenHoursToString((int?)hoursVal.adoxio_FridayClose)}</td>
                                    <td class='hours'>{StoreHoursUtility.ConvertOpenHoursToString((int?)hoursVal.adoxio_SaturdayClose)}</td>
                                    <td class='hours'>{StoreHoursUtility.ConvertOpenHoursToString((int?)hoursVal.adoxio_SundayClose)}</td>
                                </tr>
                            </table>";
            }

            return htmlVal;
        }
    }
}