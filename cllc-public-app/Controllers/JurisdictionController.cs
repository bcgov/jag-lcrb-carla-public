extern alias DV;
using IDataverseClient = DV::Gov.Lclb.Cllb.Interfaces.IDataverseClient;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Gov.Lclb.Cllb.Public.Contexts;
using Gov.Lclb.Cllb.Public.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Xrm.Sdk;

namespace Gov.Lclb.Cllb.Public.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class JurisdictionController : ControllerBase
    {
        private readonly IDataverseClient _dataverse;

        public JurisdictionController(IDataverseClient dataverse)
        {
            _dataverse = dataverse;
        }

        [HttpGet]
        [AllowAnonymous]
        public JsonResult GetJurisdictions([FromServices] AppDbContext db)
        {
            return new JsonResult(db.GetJurisdictions());
        }
        /// <summary>Returns distinct jurisdiction names associated with a Canadian postal code.</summary>
        [HttpGet("postal-code")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(PostalCodeJurisdictionsResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<PostalCodeJurisdictionsResponse>> GetJurisdictionsByPostalCode(
            [FromQuery] string postalCode, CancellationToken cancellationToken)
        {
            var normalized = postalCode?.Trim().ToUpperInvariant();
            if (normalized == null ||
                !Regex.IsMatch(normalized, @"\A[ABCEGHJ-NPRSTVXY][0-9][ABCEGHJ-NPRSTV-Z] ?[0-9][ABCEGHJ-NPRSTV-Z][0-9]\z"))
            {
                ModelState.AddModelError(nameof(postalCode), "Provide a valid Canadian postal code, for example V0R 2J0.");
                return ValidationProblem(ModelState);
            }

            normalized = normalized.Replace(" ", "");
            var rows = await _dataverse.GetJurisdictionRowsByPostalCodeAsync(normalized, cancellationToken);
            if (rows.Count == 0)
                return NotFound();

            var localGovernments = rows
                .Select(row => row.GetAttributeValue<AliasedValue>("city.adoxio_lginid")?.Value)
                .OfType<EntityReference>()
                .GroupBy(lgin => lgin.Id)
                .Select(group => group.First())
                .ToList();
            var localGovernmentOptions = await Task.WhenAll(localGovernments.Select(async lgin =>
            {
                var name = lgin.Name ?? throw new InvalidOperationException("Local government lookup name is missing.");
                var account = await _dataverse.GetAccountByLginLinkIdAsync(lgin.Id.ToString(), cancellationToken);
                return new LocalGovernmentOptionResponse(lgin.Id.ToString(), name, account?.WebSiteURL);
            }));

            return Ok(new PostalCodeJurisdictionsResponse(
                normalized,
                AggregateNames(rows, "area.adoxio_name"),
                AggregateNames(rows, "district.adoxio_name"),
                AggregateNames(rows, "city.adoxio_cityid"),
                AggregateNames(rows, "city.adoxio_policejurisdictionid"),
                AggregateNames(rows, "city.adoxio_lginid"),
                rows.Select(row => row.GetAttributeValue<AliasedValue>("city.adoxio_policejurisdictionid")?.Value)
                    .OfType<EntityReference>()
                    .GroupBy(police => police.Id)
                    .Select(group => new PoliceJurisdictionOptionResponse(group.Key.ToString(),
                        group.First().Name ?? throw new InvalidOperationException("Police jurisdiction lookup name is missing.")))
                    .OrderBy(police => police.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList(),
                localGovernmentOptions.OrderBy(lgin => lgin.Name, StringComparer.OrdinalIgnoreCase).ToList()));
        }

        private static string AggregateNames(IList<Entity> rows, string attribute)
        {
            var names = rows
                .Select(row => row.GetAttributeValue<AliasedValue>(attribute)?.Value)
                .Select(value => value switch
                {
                    string name => name,
                    EntityReference lookup => lookup.Name,
                    null => null,
                    _ => throw new InvalidOperationException($"Unexpected value type for {attribute}.")
                })
                .Where(name => name != null)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return names.Count == 0 ? null : string.Join(", ", names);
        }
    }
}
