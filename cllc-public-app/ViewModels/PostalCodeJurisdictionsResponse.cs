using System.Collections.Generic;
using Newtonsoft.Json;

namespace Gov.Lclb.Cllb.Public.ViewModels
{
    /// <summary>Distinct jurisdiction names for a postal code, matching the postal-code SQL summary.</summary>
    public sealed record PostalCodeJurisdictionsResponse(
        [property: JsonProperty("postal")] string Postal,
        [property: JsonProperty("area_names")] string AreaNames,
        [property: JsonProperty("city_district_names")] string CityDistrictNames,
        [property: JsonProperty("sep_city_names")] string SepCityNames,
        [property: JsonProperty("police_jurisdictions")] string PoliceJurisdictions,
        [property: JsonProperty("lgin_names")] string LginNames,
        [property: JsonProperty("policeJurisdictionOptions")] IReadOnlyList<PoliceJurisdictionOptionResponse> PoliceJurisdictionOptions,
        [property: JsonProperty("localGovernmentOptions")] IReadOnlyList<LocalGovernmentOptionResponse> LocalGovernmentOptions);

    /// <summary>A police jurisdiction that can be selected and saved on an application.</summary>
    public sealed record PoliceJurisdictionOptionResponse(
        [property: JsonProperty("id")] string Id,
        [property: JsonProperty("name")] string Name);

    /// <summary>A local government or Indigenous Nation that can be selected on an application.</summary>
    public sealed record LocalGovernmentOptionResponse(
        [property: JsonProperty("id")] string Id,
        [property: JsonProperty("name")] string Name,
        [property: JsonProperty("websiteUrl")] string WebsiteUrl);
}
