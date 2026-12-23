namespace Gov.Lclb.Cllb.Interfaces.AzureBlobStorage.Utilities;

public static class DynamicsEntityConstants
{
    private static readonly IReadOnlyDictionary<string, string> Prefixes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Account"] = "account",
        ["Application"] = "adoxio_application",
        ["Contact"] = "contact",
        ["Worker"] = "adoxio_worker",
        ["Worker Qualification"] = "adoxio_worker",
        ["Event"] = "adoxio_event",
        ["federal_report"] = "adoxio_federalreportexport",
        ["Federal Report Export"] = "adoxio_federalreportexport",
        ["Licence"] = "adoxio_licences",
        ["Special Event"] = "adoxio_specialevent",
        ["Knowledge Article Template"] = "msdyn_knowledgearticletemplate",
        ["Subscriber"] = "lead",
        ["Contravention"] = "adoxio_contravention",
        ["Investigation Request"] = "adoxio_investigationrequest",
        ["Partner Contact"] = "adoxio_externalcontact",
        ["Product"] = "product",
        ["Security Clearance (Individual)"] = "adoxio_personalhistorysummary",
        ["Opportunity"] = "opportunity",
        ["Sales Literature"] = "salesliterature",
        ["SPD Export"] = "adoxio_spdexports",
        ["Communication List"] = "list",
        ["Investigation Enforcement"] = "adoxio_complianceinvestigation",
        ["Article"] = "kbarticle",
        ["Endorsement"] = "adoxio_endorsement",
        ["Establishment Incident"] = "adoxio_establishmentincident",
        ["Legal Entity"] = "adoxio_legalentity",
        ["Association"] = "adoxio_legalentity",
        ["Access Requests"] = "Access Requests",
        ["LDB Order"] = "adoxio_ldborder",
        ["Quote"] = "quote",
        ["Enforcement Action"] = "adoxio_enforcementaction",
        ["Partner Profile"] = "adoxio_externalprofile",
        ["Document"] = "adoxio_document",
        ["Inspection"] = "incident",
        ["adoxio_incident"] = "incident",
        ["Category"] = "category",
        ["Status Counter"] = "adoxio_statuscounter",
        ["Knowledge Article"] = "knowledgearticle",
        ["Violation Ticket"] = "adoxio_violationticket",
        ["Documents"] = "Shared Documents",
        ["Document Location"] = "sharepointdocumentlocation",
        ["Portal Comment"] = "adx_portalcomment",
        ["Investigation"] = "adoxio_investigation",
        ["Playbook activity"] = "msdyn_playbookactivity",
        ["Complaint"] = "adoxio_complaint",
    };

    public static string GetEntityPrefix(string entityName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entityName);
        if (Prefixes.TryGetValue(entityName, out var prefix))
        {
            return prefix;
        }
        return Prefixes.Values.FirstOrDefault(value => string.Equals(value, entityName, StringComparison.OrdinalIgnoreCase))
            ?? entityName;
    }
}
