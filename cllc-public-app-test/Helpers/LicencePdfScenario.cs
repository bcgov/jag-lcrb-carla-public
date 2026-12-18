using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Gov.Lclb.Cllb.Interfaces;
using Gov.Lclb.Cllb.Public.Controllers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Xrm.Sdk;
using Moq;

namespace Gov.Lclb.Cllb.Public.Test.Helpers
{
    /// <summary>
    /// Builds an in-memory licence (with endorsements, service areas, hours and terms), runs
    /// LicensesController.GetLicencePDF against a mocked Dataverse client, and captures the
    /// parameters (the HTML fragments) that would be sent to the PDF service.
    /// The mocked queries emulate the filtering done by the real Dataverse queries
    /// (active-only, cancelled endorsements excluded), so the controller logic can be tested.
    /// </summary>
    public class LicencePdfScenario
    {
        public static readonly Guid LicenceId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        private static readonly Guid LicenceTypeId = Guid.Parse("00000000-0000-0000-0000-000000000002");
        private static readonly Guid LicenceeId = Guid.Parse("00000000-0000-0000-0000-000000000003");
        private static readonly Guid EstablishmentId = Guid.Parse("00000000-0000-0000-0000-000000000004");
        private static readonly Guid SubCategoryId = Guid.Parse("00000000-0000-0000-0000-000000000005");
        private static readonly Guid ThirdPartyId = Guid.Parse("00000000-0000-0000-0000-000000000006");

        public const string LicenceNumber = "100001";
        public const string LicenceeName = "Test Licencee Ltd.";
        public const string EstablishmentName = "Test Establishment";

        public string LicenceTypeName { get; set; } = "Test Licence Type";
        public bool LicenceExists { get; set; } = true;
        public bool FailEndorsementServiceAreaLookup { get; set; }
        public bool FailInitialEndorsementServiceAreaLookup { get; set; }
        public string SubCategoryName { get; set; }
        public string ThirdPartyOperatorName { get; set; }
        public DateTime? EffectiveDate { get; set; } = new DateTime(2024, 1, 15);
        public DateTime? ExpiryDate { get; set; } = new DateTime(2025, 3, 31);

        public List<adoxio_applicationtermsconditionslimitation> Terms { get; } = new();
        public List<adoxio_endorsement> Endorsements { get; } = new();
        public List<adoxio_servicearea> ServiceAreas { get; } = new();
        public List<adoxio_hoursofservice> Hours { get; } = new();

        public Dictionary<string, string> Parameters { get; private set; }
        public string Template { get; private set; }
        public IActionResult Result { get; private set; }

        public LicencePdfScenario WithLicenceType(string name, string subCategory = null)
        {
            LicenceTypeName = name;
            SubCategoryName = subCategory;
            return this;
        }

        public LicencePdfScenario WithThirdPartyOperator(string name)
        {
            ThirdPartyOperatorName = name;
            return this;
        }

        public LicencePdfScenario WithTerm(string text, bool active = true)
        {
            Terms.Add(new adoxio_applicationtermsconditionslimitation
            {
                adoxio_applicationtermsconditionslimitationId = Guid.NewGuid(),
                adoxio_Licence = new EntityReference("adoxio_licences", LicenceId),
                adoxio_TermsandConditions = text,
                statecode = active
                    ? adoxio_applicationtermsconditionslimitation_statecode.Active
                    : adoxio_applicationtermsconditionslimitation_statecode.Inactive
            });
            return this;
        }

        /// <summary>Adds an endorsement and returns it, so hours and areas can be attached to it.</summary>
        public adoxio_endorsement AddEndorsement(
            string name,
            adoxio_endorsement_statuscode status = adoxio_endorsement_statuscode.Active,
            adoxio_endorsement_statecode state = adoxio_endorsement_statecode.Active)
        {
            var endorsement = new adoxio_endorsement
            {
                adoxio_endorsementId = Guid.NewGuid(),
                adoxio_name = name,
                adoxio_Licence = new EntityReference("adoxio_licences", LicenceId),
                statuscode = status,
                statecode = state
            };

            Endorsements.Add(endorsement);
            return endorsement;
        }

        /// <summary>Adds a service area attached to the licence (and optionally to an endorsement).</summary>
        public adoxio_servicearea AddServiceArea(
            string location,
            int? capacity = 50,
            adoxio_servicearea_adoxio_areacategory? category = adoxio_servicearea_adoxio_areacategory.YesService,
            int areaNumber = 1,
            bool active = true,
            bool? temporaryExtension = null,
            adoxio_endorsement endorsement = null,
            bool attachToLicence = true)
        {
            var area = new adoxio_servicearea
            {
                adoxio_serviceareaId = Guid.NewGuid(),
                adoxio_arealocation = location,
                adoxio_capacity = capacity,
                adoxio_areacategory = category,
                adoxio_areanumber = areaNumber,
                adoxio_TemporaryExtensionArea = temporaryExtension,
                statecode = active ? adoxio_servicearea_statecode.Active : adoxio_servicearea_statecode.Inactive
            };

            if (attachToLicence)
            {
                area.adoxio_LicenceId = new EntityReference("adoxio_licences", LicenceId);
            }

            if (endorsement != null)
            {
                area.adoxio_Endorsement = new EntityReference("adoxio_endorsement", endorsement.Id);
            }

            ServiceAreas.Add(area);
            return area;
        }

        /// <summary>
        /// Adds a weekly hours record, Monday to Sunday opening 08:00 and closing 17:00. Attached to the
        /// endorsement when supplied, otherwise to the licence itself.
        /// </summary>
        public adoxio_hoursofservice AddHours(adoxio_endorsement endorsement = null, bool active = true)
        {
            var open = adoxio_servicehoursoptionsethours._0800AM;
            var close = adoxio_servicehoursoptionsethours._0500PM;

            var hours = new adoxio_hoursofservice
            {
                adoxio_hoursofserviceId = Guid.NewGuid(),
                adoxio_Licence = new EntityReference("adoxio_licences", LicenceId),
                adoxio_MondayOpen = open,
                adoxio_MondayClose = close,
                adoxio_TuesdayOpen = open,
                adoxio_TuesdayClose = close,
                adoxio_WednesdayOpen = open,
                adoxio_WednesdayClose = close,
                adoxio_ThursdayOpen = open,
                adoxio_ThursdayClose = close,
                adoxio_FridayOpen = open,
                adoxio_FridayClose = close,
                adoxio_SaturdayOpen = open,
                adoxio_SaturdayClose = close,
                adoxio_SundayOpen = open,
                adoxio_SundayClose = close,
                statecode = active ? adoxio_hoursofservice_statecode.Active : adoxio_hoursofservice_statecode.Inactive
            };

            if (endorsement != null)
            {
                hours.adoxio_Endorsement = new EntityReference("adoxio_endorsement", endorsement.Id);
            }

            Hours.Add(hours);
            return hours;
        }

        /// <summary>Runs the controller and captures the parameters sent to the PDF service.</summary>
        public async Task<Dictionary<string, string>> RenderAsync()
        {
            var licenceIdText = LicenceId.ToString();
            var dataverse = new Mock<IDataverseClient>();

            var licence = new adoxio_licences
            {
                adoxio_licencesId = LicenceId,
                adoxio_LicenceNumber = LicenceNumber,
                adoxio_name = LicenceNumber,
                adoxio_LicenceType = new EntityReference("adoxio_licencetype", LicenceTypeId) { Name = LicenceTypeName },
                adoxio_Licencee = new EntityReference("account", LicenceeId) { Name = LicenceeName },
                adoxio_establishment = new EntityReference("adoxio_establishment", EstablishmentId) { Name = EstablishmentName },
                adoxio_EstablishmentAddressStreet = "1 Test Street",
                adoxio_EstablishmentAddressCity = "Testville",
                adoxio_EstablishmentAddressPostalCode = "V1V 1V1",
                adoxio_EffectiveDate = EffectiveDate,
                adoxio_ExpiryDate = ExpiryDate
            };

            if (SubCategoryName != null)
            {
                licence.adoxio_LicenceSubCategoryId = new EntityReference("adoxio_licencesubcategory", SubCategoryId);
            }

            if (ThirdPartyOperatorName != null)
            {
                licence.adoxio_ThirdPartyOperatorId = new EntityReference("account", ThirdPartyId) { Name = ThirdPartyOperatorName };
            }

            dataverse.Setup(c => c.GetLicenceByIdWithChildrenAsync(licenceIdText, It.IsAny<CancellationToken>()))
                .ReturnsAsync(LicenceExists ? licence : null);

            dataverse.Setup(c => c.GetLicenceTypeByIdAsync(LicenceTypeId.ToString(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new adoxio_licencetype { adoxio_name = LicenceTypeName });

            dataverse.Setup(c => c.GetLicenceSubCategoryByIdAsync(SubCategoryId.ToString(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new adoxio_licencesubcategory { adoxio_name = SubCategoryName });

            dataverse.Setup(c => c.GetEstablishmentByIdAsync(EstablishmentId.ToString(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new adoxio_establishment { adoxio_name = EstablishmentName });

            dataverse.Setup(c => c.GetAccountByIdAsync(LicenceeId.ToString(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new Account
                {
                    Address1_Line1 = "2 Licencee Street",
                    Address1_City = "Licenceeville",
                    Address1_PostalCode = "V2V 2V2"
                });

            dataverse.Setup(c => c.GetTermsConditionsByLicenceIdAsync(licenceIdText, It.IsAny<bool>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((string id, bool activeOnly, CancellationToken ct) =>
                    (IList<adoxio_applicationtermsconditionslimitation>)Terms
                        .Where(t => !activeOnly || t.statecode != adoxio_applicationtermsconditionslimitation_statecode.Inactive)
                        .ToList());

            // The real query excludes only cancelled endorsements.
            dataverse.Setup(c => c.GetEndorsementsByLicenceIdAsync(licenceIdText, It.IsAny<CancellationToken>()))
                .ReturnsAsync((string id, CancellationToken ct) =>
                    (IList<adoxio_endorsement>)Endorsements
                        .Where(e => e.statuscode != adoxio_endorsement_statuscode.Cancelled)
                        .ToList());

            dataverse.Setup(c => c.GetOffSiteStorageByLicenceIdAsync(licenceIdText, It.IsAny<CancellationToken>()))
                .ReturnsAsync((IList<adoxio_offsitestorage>)new List<adoxio_offsitestorage>());

            dataverse.Setup(c => c.GetServiceAreasByLicenceIdAsync(licenceIdText, It.IsAny<bool>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((string id, bool activeOnly, CancellationToken ct) =>
                    (IList<adoxio_servicearea>)ServiceAreas
                        .Where(a => a.adoxio_LicenceId?.Id == LicenceId)
                        .Where(a => !activeOnly || a.statecode != adoxio_servicearea_statecode.Inactive)
                        .ToList());

            dataverse.Setup(c => c.GetServiceAreasByEndorsementIdAsync(It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((string endorsementId, bool activeOnly, CancellationToken ct) =>
                {
                    // The licence view model first looks up all endorsement areas; the controller then looks up active ones.
                    // Each lookup can be failed independently.
                    if (FailInitialEndorsementServiceAreaLookup && !activeOnly)
                    {
                        throw new InvalidOperationException("Initial endorsement service area lookup failed.");
                    }

                    if (FailEndorsementServiceAreaLookup && activeOnly)
                    {
                        throw new InvalidOperationException("Endorsement service area lookup failed.");
                    }

                    return (IList<adoxio_servicearea>)ServiceAreas
                        .Where(a => a.adoxio_Endorsement?.Id.ToString() == endorsementId)
                        .Where(a => !activeOnly || a.statecode != adoxio_servicearea_statecode.Inactive)
                        .ToList();
                });

            dataverse.Setup(c => c.GetHoursOfSaleByEndorsementIdAsync(It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((string endorsementId, bool activeOnly, CancellationToken ct) =>
                    (IList<adoxio_hoursofservice>)Hours
                        .Where(h => h.adoxio_Endorsement?.Id.ToString() == endorsementId)
                        .Where(h => !activeOnly || h.statecode != adoxio_hoursofservice_statecode.Inactive)
                        .ToList());

            // The real query filters on no endorsement and active state.
            dataverse.Setup(c => c.GetHoursOfSaleByLicenceIdNoEndorsementAsync(licenceIdText, It.IsAny<CancellationToken>()))
                .ReturnsAsync((string id, CancellationToken ct) =>
                    (IList<adoxio_hoursofservice>)Hours
                        .Where(h => h.adoxio_Endorsement == null)
                        .Where(h => h.statecode != adoxio_hoursofservice_statecode.Inactive)
                        .ToList());

            var pdf = new Mock<IPdfService>();
            pdf.Setup(p => p.GetPdf(It.IsAny<Dictionary<string, string>>(), It.IsAny<string>()))
                .Callback((Dictionary<string, string> parameters, string template) =>
                {
                    Parameters = parameters;
                    Template = template;
                })
                .ReturnsAsync(new byte[] { 1, 2, 3 });
            pdf.Setup(p => p.GetPdfHash(It.IsAny<Dictionary<string, string>>(), It.IsAny<string>()))
                .ReturnsAsync("hash");

            // The file manager client is only used to upload the PDF, and failures there are caught and logged by the controller.
            var controller = new LicensesController(
                dataverse.Object,
                new Mock<IHttpContextAccessor>().Object,
                pdf.Object,
                NullLoggerFactory.Instance,
                new MemoryCache(new MemoryCacheOptions()),
                new Mock<IWebHostEnvironment>().Object,
                null);

            Result = await controller.GetLicencePDF(licenceIdText, "licence.pdf");

            return Parameters;
        }
    }
}
