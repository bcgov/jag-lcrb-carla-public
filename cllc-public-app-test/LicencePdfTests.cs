using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Gov.Lclb.Cllb.Interfaces;
using Gov.Lclb.Cllb.Public.Test.Helpers;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Gov.Lclb.Cllb.Public.Test
{
    /// <summary>
    /// Tests the HTML fragments that LicensesController.GetLicencePDF sends to the PDF service for the licence template.
    /// The PDF itself is not generated.
    ///
    /// Trait "Behaviour":
    ///   Stable  - behaviour that was unchanged by the PDF rule update (these passed before and after).
    ///   Updated - tests rewritten or added for the new PDF rules (all licence types):
    ///               - all active endorsements print (state and status both Active), in a fixed order, unlisted names last
    ///               - only Special Event Area and Lounge endorsements print their hours; every other endorsement prints a header
    ///               - one CAPACITY table with the active "Yes - Service" areas of the licence and of its active endorsements
    /// </summary>
    [Trait("Category", "LicencePdf")]
    public class LicencePdfTests
    {
        private const string Sea = "Special Event Area Endorsement";
        private const string Lounge = "Lounge Area Endorsement";
        private const string OnSiteStore = "On-Site Store Endorsement";
        private const string Catering = "Catering Endorsement";

        private static int Count(string html, string pattern) => Regex.Matches(html, pattern).Count;

        // ------------------------------------------------------------------
        // General
        // ------------------------------------------------------------------

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task Licence_UsesLiquorLicenceTemplate_AndReturnsPdfFile()
        {
            var scenario = new LicencePdfScenario();
            await scenario.RenderAsync();

            Assert.Equal("liquor_licence", scenario.Template);

            var file = Assert.IsType<FileContentResult>(scenario.Result);
            Assert.Equal("application/pdf", file.ContentType);
            Assert.Equal($"{LicencePdfScenario.LicenceNumber}.pdf", file.FileDownloadName);
        }

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task Licence_PopulatesBasicFields()
        {
            var scenario = new LicencePdfScenario();
            var parameters = await scenario.RenderAsync();

            Assert.Equal(LicencePdfScenario.LicenceNumber, parameters["licenceNumber"]);
            Assert.Equal(LicencePdfScenario.LicenceeName, parameters["licencee"]);
            Assert.Equal(LicencePdfScenario.EstablishmentName, parameters["establishmentName"]);
            Assert.Equal("1 Test Street", parameters["establishmentStreet"]);
            Assert.Equal("Testville, B.C.", parameters["establishmentCity"]);
            Assert.Equal(scenario.EffectiveDate.Value.ToString("MMMM dd, yyyy"), parameters["effectiveDate"]);
            Assert.Equal(scenario.ExpiryDate.Value.ToString("MMMM dd, yyyy"), parameters["expiryDate"]);
        }

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task Licence_WithNoEndorsementsAreasHoursOrTerms_HasEmptySections()
        {
            var parameters = await new LicencePdfScenario().RenderAsync();

            Assert.Equal("", parameters["endorsementsText"]);
            Assert.Equal("", parameters["serviceAreaText"]);
            Assert.Equal("", parameters["storeHours"]);
            Assert.Equal("", parameters["restrictionsText"]);
            Assert.Equal("", parameters["thirdPartyText"]);
        }

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task Licence_Missing_Throws()
        {
            var scenario = new LicencePdfScenario { LicenceExists = false };

            await Assert.ThrowsAsync<Exception>(() => scenario.RenderAsync());
        }

        [Theory]
        [Trait("Behaviour", "Stable")]
        [InlineData("Restaurant", "Liquor", "Licence")]
        [InlineData("Marketing", "Cannabis", "Licence")]
        [InlineData("Cannabis Retail Store", "Cannabis", "Licence")]
        [InlineData("Section 119 Authorization", "Cannabis", "Authorization")]
        [InlineData("S119 CRS Authorization", "Cannabis", "Authorization")]
        public async Task Licence_UsesWordingForTheLicenceType(string licenceType, string keyWord, string documentType)
        {
            var parameters = await new LicencePdfScenario().WithLicenceType(licenceType).RenderAsync();

            Assert.Equal(keyWord, parameters["keyWord"]);
            Assert.Equal(documentType, parameters["dType"]);
        }

        [Theory]
        [Trait("Behaviour", "Stable")]
        [InlineData("Marketing")]
        [InlineData("Agent")]
        public async Task MarketingAndAgentLicences_UseLicenceeAddress_AndNoEstablishment(string licenceType)
        {
            var parameters = await new LicencePdfScenario().WithLicenceType(licenceType).RenderAsync();

            Assert.Equal("N/A", parameters["establishmentName"]);
            Assert.Equal("2 Licencee Street", parameters["establishmentStreet"]);
            Assert.Equal("Licenceeville", parameters["establishmentCity"]);
            Assert.Equal("V2V 2V2", parameters["establishmentPostalCode"]);
        }

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task ManufacturerLicence_WithSubCategory_UsesSubCategoryAsLicenceType()
        {
            var parameters = await new LicencePdfScenario().WithLicenceType("Manufacturer", "Test Sub Category").RenderAsync();

            Assert.Equal("Test Sub Category", parameters["licenceType"]);
        }

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task ManufacturerLicence_WithoutSubCategory_UsesLicenceTypeName()
        {
            var parameters = await new LicencePdfScenario().WithLicenceType("Manufacturer").RenderAsync();

            Assert.Equal("Manufacturer", parameters["licenceType"]);
        }

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task NonManufacturerLicence_IgnoresSubCategory()
        {
            var parameters = await new LicencePdfScenario().WithLicenceType("Restaurant", "Test Sub Category").RenderAsync();

            Assert.Equal("Restaurant", parameters["licenceType"]);
        }

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task Licence_WithThirdPartyOperator_PrintsOperator()
        {
            var parameters = await new LicencePdfScenario().WithThirdPartyOperator("Test Operator Inc.").RenderAsync();

            Assert.Contains("Third Party Operator", parameters["thirdPartyText"]);
            Assert.Contains("Test Operator Inc.", parameters["thirdPartyText"]);
        }

        // ------------------------------------------------------------------
        // Terms and conditions
        // ------------------------------------------------------------------

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task TermsAndConditions_PrintsActiveTermsOnly()
        {
            var parameters = await new LicencePdfScenario()
                .WithTerm("Active term one")
                .WithTerm("Active term two")
                .WithTerm("Inactive term", active: false)
                .RenderAsync();

            Assert.Contains("<li>Active term one</li>", parameters["restrictionsText"]);
            Assert.Contains("<li>Active term two</li>", parameters["restrictionsText"]);
            Assert.DoesNotContain("Inactive term", parameters["restrictionsText"]);
        }

        // ------------------------------------------------------------------
        // Licence level hours of sale
        // ------------------------------------------------------------------

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task LicenceHours_ArePrintedAsHoursOfSale()
        {
            var scenario = new LicencePdfScenario();
            scenario.AddHours();

            var parameters = await scenario.RenderAsync();

            Assert.Contains("HOURS OF SALE", parameters["storeHours"]);
            Assert.Contains("08:00", parameters["storeHours"]);
            Assert.Contains("17:00", parameters["storeHours"]);
            Assert.Equal(7, Count(parameters["storeHours"], "08:00"));
            Assert.Equal(7, Count(parameters["storeHours"], "17:00"));
        }

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task LicenceHours_Inactive_AreNotPrinted()
        {
            var scenario = new LicencePdfScenario();
            scenario.AddHours(active: false);

            var parameters = await scenario.RenderAsync();

            Assert.Equal("", parameters["storeHours"]);
        }

        [Theory]
        [Trait("Behaviour", "Stable")]
        [InlineData("Wine Store")]
        [InlineData("Licensee Retail Store")]
        [InlineData("Rural Licensee Retail Store")]
        public async Task LicenceHours_AreNotPrinted_ForRetailStoreLicenceTypes(string licenceType)
        {
            var scenario = new LicencePdfScenario().WithLicenceType(licenceType);
            scenario.AddHours();

            var parameters = await scenario.RenderAsync();

            Assert.Equal("", parameters["storeHours"]);
        }

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task LicenceHours_DoNotIncludeEndorsementHours()
        {
            var scenario = new LicencePdfScenario();
            var endorsement = scenario.AddEndorsement(Sea);
            scenario.AddHours(endorsement);

            var parameters = await scenario.RenderAsync();

            Assert.Equal("", parameters["storeHours"]);
        }

        // ------------------------------------------------------------------
        // Service areas (capacity)
        // ------------------------------------------------------------------

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task ServiceAreas_ArePrintedInCapacityTable_WithLocationAndCapacity()
        {
            var scenario = new LicencePdfScenario();
            scenario.AddServiceArea("Area One", 60, areaNumber: 1);
            scenario.AddServiceArea("Area Two", 45, areaNumber: 2);

            var parameters = await scenario.RenderAsync();
            var html = parameters["serviceAreaText"];

            Assert.Contains("CAPACITY", html);
            Assert.Contains("<td>Area One</td><td>60</td>", html);
            Assert.Contains("<td>Area Two</td><td>45</td>", html);
            Assert.Equal(2, Count(html, "class='area'"));
        }

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task ServiceAreas_AreOrderedByAreaNumber()
        {
            var scenario = new LicencePdfScenario();
            scenario.AddServiceArea("Third Area", areaNumber: 3);
            scenario.AddServiceArea("First Area", areaNumber: 1);
            scenario.AddServiceArea("Second Area", areaNumber: 2);

            var html = (await scenario.RenderAsync())["serviceAreaText"];

            Assert.True(html.IndexOf("First Area") < html.IndexOf("Second Area"));
            Assert.True(html.IndexOf("Second Area") < html.IndexOf("Third Area"));
        }

        // Existing behaviour: the last row is padded with (areaCount % 4) filler cells. (Padding to a full row of four
        // would be 4 - (areaCount % 4); the current logic doesn't do that, and this test records it as it is.)
        [Theory]
        [Trait("Behaviour", "Stable")]
        [InlineData(1, 1)]
        [InlineData(2, 2)]
        [InlineData(3, 3)]
        [InlineData(4, 0)]
        [InlineData(5, 1)]
        [InlineData(8, 0)]
        public async Task ServiceAreas_AreLaidOutFourPerRow_WithFillerCells(int areaCount, int expectedFillerCells)
        {
            var scenario = new LicencePdfScenario();
            for (var i = 1; i <= areaCount; i++)
            {
                scenario.AddServiceArea($"Area {i}", areaNumber: i);
            }

            var html = (await scenario.RenderAsync())["serviceAreaText"];

            Assert.Equal(areaCount, Count(html, "class='area'"));
            Assert.Equal(expectedFillerCells, Count(html, "class='space'"));
        }

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task ServiceAreas_CategoryNo_AreNotPrinted()
        {
            var scenario = new LicencePdfScenario();
            scenario.AddServiceArea("Printed Area", category: adoxio_servicearea_adoxio_areacategory.YesService, areaNumber: 1);
            scenario.AddServiceArea("Hidden Area", category: adoxio_servicearea_adoxio_areacategory.No, areaNumber: 2);

            var html = (await scenario.RenderAsync())["serviceAreaText"];

            Assert.Contains("Printed Area", html);
            Assert.DoesNotContain("Hidden Area", html);
        }

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task ServiceAreas_Inactive_AreNotPrinted()
        {
            var scenario = new LicencePdfScenario();
            scenario.AddServiceArea("Active Area", areaNumber: 1);
            scenario.AddServiceArea("Inactive Area", areaNumber: 2, active: false);

            var html = (await scenario.RenderAsync())["serviceAreaText"];

            Assert.Contains("Active Area", html);
            Assert.DoesNotContain("Inactive Area", html);
        }

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task ServiceAreas_TemporaryExtensionAreas_AreNotPrinted()
        {
            var scenario = new LicencePdfScenario();
            scenario.AddServiceArea("Regular Area", areaNumber: 1, temporaryExtension: false);
            scenario.AddServiceArea("Unset Area", areaNumber: 2, temporaryExtension: null);
            scenario.AddServiceArea("Temporary Area", areaNumber: 3, temporaryExtension: true);

            var html = (await scenario.RenderAsync())["serviceAreaText"];

            Assert.Contains("Regular Area", html);
            Assert.Contains("Unset Area", html);
            Assert.DoesNotContain("Temporary Area", html);
        }

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task ServiceAreas_WithoutLocationOrCapacity_AreNotPrinted()
        {
            var scenario = new LicencePdfScenario();
            scenario.AddServiceArea("Complete Area", 10, areaNumber: 1);
            scenario.AddServiceArea("No Capacity Area", capacity: null, areaNumber: 2);
            scenario.AddServiceArea(null, 20, areaNumber: 3);

            var html = (await scenario.RenderAsync())["serviceAreaText"];

            Assert.Contains("Complete Area", html);
            Assert.DoesNotContain("No Capacity Area", html);
            Assert.Equal(1, Count(html, "class='area'"));
        }

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task ServiceAreas_WhenLicenceHasNone_HasNoCapacitySection()
        {
            var parameters = await new LicencePdfScenario().RenderAsync();

            Assert.DoesNotContain("CAPACITY", parameters["serviceAreaText"]);
        }

        [Theory]
        [Trait("Behaviour", "Updated")]
        [InlineData(adoxio_servicearea_adoxio_areacategory.YesOutside)]
        [InlineData(null)]
        public async Task ServiceAreas_OtherThanYesService_AreNotPrinted(adoxio_servicearea_adoxio_areacategory? category)
        {
            var scenario = new LicencePdfScenario();
            scenario.AddServiceArea("Printed Area", category: adoxio_servicearea_adoxio_areacategory.YesService, areaNumber: 1);
            scenario.AddServiceArea("Other Area", category: category, areaNumber: 2);

            var html = (await scenario.RenderAsync())["serviceAreaText"];

            Assert.Contains("Printed Area", html);
            Assert.DoesNotContain("Other Area", html);
        }

        [Fact]
        [Trait("Behaviour", "Updated")]
        public async Task ServiceAreas_WhenNoneQualify_HaveNoCapacitySection()
        {
            var scenario = new LicencePdfScenario();
            scenario.AddServiceArea("Hidden Area", category: adoxio_servicearea_adoxio_areacategory.No);
            scenario.AddServiceArea("Inactive Area", active: false);

            var html = (await scenario.RenderAsync())["serviceAreaText"];

            Assert.Equal("", html);
        }

        [Theory]
        [Trait("Behaviour", "Updated")]
        [InlineData("Test Licence Type", Sea)]
        [InlineData("Test Licence Type", Lounge)]
        [InlineData("Manufacturer", Sea)]
        [InlineData("Manufacturer", Lounge)]
        [InlineData("Wine Store", Lounge)]
        public async Task ServiceAreas_ArePrinted_EvenWhenLicenceHasSeaOrLoungeEndorsement(string licenceType, string endorsementName)
        {
            var scenario = new LicencePdfScenario().WithLicenceType(licenceType);
            scenario.AddEndorsement(endorsementName);
            scenario.AddServiceArea("Licence Area", 60);

            var html = (await scenario.RenderAsync())["serviceAreaText"];

            Assert.Contains("CAPACITY", html);
            Assert.Contains("<td>Licence Area</td><td>60</td>", html);
        }

        [Fact]
        [Trait("Behaviour", "Updated")]
        public async Task ServiceAreas_AttachedOnlyToAnEndorsement_ArePrintedInCapacityTable()
        {
            var scenario = new LicencePdfScenario();
            var endorsement = scenario.AddEndorsement(Catering);
            scenario.AddServiceArea("Endorsement Only Area", 25, endorsement: endorsement, attachToLicence: false);

            var parameters = await scenario.RenderAsync();

            Assert.Contains("<td>Endorsement Only Area</td><td>25</td>", parameters["serviceAreaText"]);
            Assert.DoesNotContain("Endorsement Only Area", parameters["endorsementsText"]);
        }

        [Fact]
        [Trait("Behaviour", "Updated")]
        public async Task ServiceAreas_WhenAnEndorsementAreaLookupFails_DoesNotGenerateAnIncompleteLicence()
        {
            var scenario = new LicencePdfScenario { FailEndorsementServiceAreaLookup = true };
            scenario.AddServiceArea("Licence Area", 60);
            scenario.AddEndorsement(Lounge);

            await Assert.ThrowsAsync<InvalidOperationException>(() => scenario.RenderAsync());

            Assert.Null(scenario.Parameters);
        }

        [Fact]
        [Trait("Behaviour", "Updated")]
        public async Task ServiceAreas_WhenTheInitialEndorsementAreaLookupFails_DoesNotGenerateAnIncompleteLicence()
        {
            var scenario = new LicencePdfScenario { FailInitialEndorsementServiceAreaLookup = true };
            scenario.AddServiceArea("Licence Area", 60);
            scenario.AddEndorsement(Lounge);

            await Assert.ThrowsAsync<InvalidOperationException>(() => scenario.RenderAsync());

            Assert.Null(scenario.Parameters);
        }

        [Fact]
        [Trait("Behaviour", "Updated")]
        public async Task ServiceAreas_AttachedToBothLicenceAndEndorsement_ArePrintedOnce()
        {
            var scenario = new LicencePdfScenario();
            var endorsement = scenario.AddEndorsement(Lounge);
            scenario.AddServiceArea("Shared Area", endorsement: endorsement, attachToLicence: true);

            var html = (await scenario.RenderAsync())["serviceAreaText"];

            Assert.Equal(1, Count(html, "Shared Area"));
        }

        [Fact]
        [Trait("Behaviour", "Updated")]
        public async Task ServiceAreas_FromLicenceAndEndorsements_AreSortedTogetherByAreaNumber()
        {
            var scenario = new LicencePdfScenario();
            var endorsement = scenario.AddEndorsement(Catering);
            scenario.AddServiceArea("Third Area", areaNumber: 3);
            scenario.AddServiceArea("First Area", areaNumber: 1, endorsement: endorsement, attachToLicence: false);
            scenario.AddServiceArea("Second Area", areaNumber: 2);

            var html = (await scenario.RenderAsync())["serviceAreaText"];

            Assert.True(html.IndexOf("First Area") >= 0);
            Assert.True(html.IndexOf("First Area") < html.IndexOf("Second Area"));
            Assert.True(html.IndexOf("Second Area") < html.IndexOf("Third Area"));
        }

        [Fact]
        [Trait("Behaviour", "Updated")]
        public async Task ServiceAreas_OfAnEndorsement_ApplyTheSameFilters()
        {
            var scenario = new LicencePdfScenario();
            var endorsement = scenario.AddEndorsement(Catering);
            scenario.AddServiceArea("Good Area", endorsement: endorsement, attachToLicence: false, areaNumber: 1);
            scenario.AddServiceArea("Inactive Area", endorsement: endorsement, attachToLicence: false, areaNumber: 2, active: false);
            scenario.AddServiceArea("Hidden Area", endorsement: endorsement, attachToLicence: false, areaNumber: 3, category: adoxio_servicearea_adoxio_areacategory.No);
            scenario.AddServiceArea("Temporary Area", endorsement: endorsement, attachToLicence: false, areaNumber: 4, temporaryExtension: true);

            var html = (await scenario.RenderAsync())["serviceAreaText"];

            Assert.Contains("Good Area", html);
            Assert.DoesNotContain("Inactive Area", html);
            Assert.DoesNotContain("Hidden Area", html);
            Assert.DoesNotContain("Temporary Area", html);
        }

        [Theory]
        [Trait("Behaviour", "Updated")]
        [InlineData(adoxio_endorsement_statuscode.Cancelled)]
        [InlineData(adoxio_endorsement_statuscode.Suspended)]
        [InlineData(adoxio_endorsement_statuscode.Inactive)]
        public async Task ServiceAreas_OnlyAttachedToANonActiveEndorsement_AreNotPrinted(adoxio_endorsement_statuscode status)
        {
            var scenario = new LicencePdfScenario();
            var endorsement = scenario.AddEndorsement(Catering, status: status);
            scenario.AddServiceArea("Endorsement Only Area", endorsement: endorsement, attachToLicence: false);

            var html = (await scenario.RenderAsync())["serviceAreaText"];

            Assert.DoesNotContain("Endorsement Only Area", html);
        }

        // ------------------------------------------------------------------
        // Endorsements
        // ------------------------------------------------------------------

        [Theory]
        [Trait("Behaviour", "Stable")]
        [InlineData(Sea, "HOURS OF SALE FOR SPECIAL EVENT AREA ENDORSEMENT")]
        [InlineData(Lounge, "HOURS OF SALE FOR LOUNGE AREA ENDORSEMENT")]
        public async Task SeaAndLoungeEndorsements_PrintTheirHours(string endorsementName, string expectedHeading)
        {
            var scenario = new LicencePdfScenario();
            var endorsement = scenario.AddEndorsement(endorsementName);
            scenario.AddHours(endorsement);

            var html = (await scenario.RenderAsync())["endorsementsText"];

            Assert.Contains(expectedHeading, html);
            Assert.Equal(7, Count(html, "08:00"));
            Assert.Equal(7, Count(html, "17:00"));
        }

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task LicenceWithSeaAndLoungeEndorsements_PrintsBothHoursTables()
        {
            var scenario = new LicencePdfScenario();
            scenario.AddHours(scenario.AddEndorsement(Lounge));
            scenario.AddHours(scenario.AddEndorsement(Sea));

            var html = (await scenario.RenderAsync())["endorsementsText"];

            Assert.Contains("HOURS OF SALE FOR SPECIAL EVENT AREA ENDORSEMENT", html);
            Assert.Contains("HOURS OF SALE FOR LOUNGE AREA ENDORSEMENT", html);
        }

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task SeaEndorsement_WithInactiveHours_DoesNotPrintThem()
        {
            var scenario = new LicencePdfScenario();
            var endorsement = scenario.AddEndorsement(Sea);
            scenario.AddHours(endorsement, active: false);

            var html = (await scenario.RenderAsync())["endorsementsText"];

            Assert.DoesNotContain("HOURS OF SALE FOR", html);
        }

        // These endorsements only print a header, even when they have hours records. On-site store hours are never printed.
        [Theory]
        [Trait("Behaviour", "Updated")]
        [InlineData(OnSiteStore)]
        [InlineData(Catering)]
        [InlineData("Off-Site Store Endorsement")]
        [InlineData("Patron Participation Entertainment Endorsement")]
        [InlineData("Temporary Use Area Endorsement")]
        [InlineData("Picnic Area Endorsement")]
        [InlineData("Temporary Off-Site Sales Endorsement")]
        public async Task HeaderOnlyEndorsements_PrintOnlyAnApprovedHeader(string endorsementName)
        {
            var scenario = new LicencePdfScenario();
            var endorsement = scenario.AddEndorsement(endorsementName);
            scenario.AddHours(endorsement);

            var html = (await scenario.RenderAsync())["endorsementsText"];

            Assert.Equal($"<h3>{endorsementName} Approved</h3>", html);
        }

        [Fact]
        [Trait("Behaviour", "Updated")]
        public async Task OffSiteStoreEndorsement_WithoutCatering_PrintsItsOwnHeader()
        {
            var scenario = new LicencePdfScenario();
            scenario.AddEndorsement("Off-Site Store Endorsement");

            var html = (await scenario.RenderAsync())["endorsementsText"];

            Assert.Equal("<h3>Off-Site Store Endorsement Approved</h3>", html);
        }

        [Fact]
        [Trait("Behaviour", "Updated")]
        public async Task OffSiteStoreAndCateringEndorsements_EachPrintTheirOwnHeaderOnce()
        {
            var scenario = new LicencePdfScenario();
            scenario.AddEndorsement("Off-Site Store Endorsement");
            scenario.AddEndorsement(Catering);

            var html = (await scenario.RenderAsync())["endorsementsText"];

            Assert.Equal(1, Count(html, "Off-Site Store Endorsement Approved"));
            Assert.Equal(1, Count(html, $"{Catering} Approved"));
        }

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task Endorsements_ArePrintedInTheFixedOrder()
        {
            var scenario = new LicencePdfScenario();
            scenario.AddEndorsement(Catering);
            scenario.AddEndorsement(OnSiteStore);
            scenario.AddHours(scenario.AddEndorsement(Lounge));
            scenario.AddHours(scenario.AddEndorsement(Sea));

            var html = (await scenario.RenderAsync())["endorsementsText"];

            var sea = html.IndexOf("SPECIAL EVENT AREA ENDORSEMENT");
            var lounge = html.IndexOf("LOUNGE AREA ENDORSEMENT");
            var store = html.IndexOf($"{OnSiteStore} Approved");
            var catering = html.IndexOf($"{Catering} Approved");

            Assert.True(sea >= 0 && sea < lounge);
            Assert.True(lounge < store);
            Assert.True(store < catering);
        }

        [Fact]
        [Trait("Behaviour", "Stable")]
        public async Task Endorsements_Cancelled_AreNotPrinted()
        {
            var scenario = new LicencePdfScenario();
            scenario.AddEndorsement(Catering);
            scenario.AddEndorsement(OnSiteStore, status: adoxio_endorsement_statuscode.Cancelled);

            var html = (await scenario.RenderAsync())["endorsementsText"];

            Assert.Contains($"{Catering} Approved", html);
            Assert.DoesNotContain(OnSiteStore, html);
        }

        [Theory]
        [Trait("Behaviour", "Updated")]
        [InlineData(adoxio_endorsement_statuscode.Suspended)]
        [InlineData(adoxio_endorsement_statuscode.Inactive)]
        public async Task Endorsements_SuspendedOrInactiveStatus_AreNotPrinted(adoxio_endorsement_statuscode status)
        {
            var scenario = new LicencePdfScenario();
            scenario.AddEndorsement(OnSiteStore);
            scenario.AddEndorsement(Catering, status: status);

            var html = (await scenario.RenderAsync())["endorsementsText"];

            Assert.Contains($"{OnSiteStore} Approved", html);
            Assert.DoesNotContain(Catering, html);
        }

        [Fact]
        [Trait("Behaviour", "Updated")]
        public async Task Endorsements_WithInactiveState_AreNotPrinted()
        {
            var scenario = new LicencePdfScenario();
            scenario.AddEndorsement(OnSiteStore);
            scenario.AddEndorsement(Catering, state: adoxio_endorsement_statecode.Inactive);

            var html = (await scenario.RenderAsync())["endorsementsText"];

            Assert.Contains($"{OnSiteStore} Approved", html);
            Assert.DoesNotContain(Catering, html);
        }

        [Fact]
        [Trait("Behaviour", "Updated")]
        public async Task Endorsements_WithAnUnlistedName_PrintAHeader_AfterTheListedOnes()
        {
            var scenario = new LicencePdfScenario();
            scenario.AddEndorsement("Some Other Endorsement");
            scenario.AddEndorsement(Catering);

            var html = (await scenario.RenderAsync())["endorsementsText"];

            Assert.Contains("<h3>Some Other Endorsement Approved</h3>", html);
            Assert.True(html.IndexOf($"{Catering} Approved") < html.IndexOf("Some Other Endorsement Approved"));
        }

        [Fact]
        [Trait("Behaviour", "Updated")]
        public async Task SeaEndorsement_DoesNotPrintAMaximumCapacityBlock_ItsAreasAreInTheCapacityTable()
        {
            var scenario = new LicencePdfScenario();
            var endorsement = scenario.AddEndorsement(Sea);
            scenario.AddHours(endorsement);
            scenario.AddServiceArea("Event Area", 30, endorsement: endorsement, attachToLicence: false);

            var parameters = await scenario.RenderAsync();

            Assert.DoesNotContain("MAXIMUM CAPACITY", parameters["endorsementsText"]);
            Assert.DoesNotContain("Event Area", parameters["endorsementsText"]);
            Assert.Contains("<td>Event Area</td><td>30</td>", parameters["serviceAreaText"]);
        }

        [Theory]
        [Trait("Behaviour", "Updated")]
        [InlineData(Sea)]
        [InlineData(Lounge)]
        public async Task SeaAndLoungeEndorsements_WithNoHours_PrintAHeader(string endorsementName)
        {
            var scenario = new LicencePdfScenario();
            scenario.AddEndorsement(endorsementName);

            var html = (await scenario.RenderAsync())["endorsementsText"];

            Assert.Equal($"<h3>{endorsementName} Approved</h3>", html);
        }
    }
}
