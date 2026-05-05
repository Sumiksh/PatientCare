using Hl7.Fhir.Model;
using Hl7.Fhir.Rest;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Po.Community.Core.Extensions;
using Po.Community.Core.Models;
using Po.Community.Core.Utilities;


namespace Po.Community.Core.McpTools;

public class PatientObservationTool : IMcpTool
{
    private const string PatientIdParameter = "patientId";

    public string Name { get; } = "GetPatientObservations";

    public string? Description { get; } = "Retrieves formal clinical observations (vitals, labs) and scans clinical documents (text/PDF) for recorded clinical data from structured and unstructured documents.";

    public List<McpToolArgument> Arguments { get; } =
    [
        new McpToolArgument
        {
            Type = "string",
            Name = PatientIdParameter,
            Description = "The id of the patient. Optional if context already exists.",
            IsRequired = false,
        },
    ];

    // Updated to include DocumentReference for unstructured observation data
    public List<string> FhirScopes { get; } = ["patient/Patient.rs", "patient/Observation.rs", "patient/DocumentReference.rs"];

    public async Task<CallToolResult> HandleAsync(
        HttpContext httpContext,
        McpServer mcpServer,
        IServiceProvider serviceProvider,
        CallToolRequestParams context
    )
    {
        var patientId = httpContext.GetPatientIdIfContextExists() ?? context.GetRequiredArgumentValue(PatientIdParameter);
        var fhirClient = httpContext.CreateFhirClientWithContext();
        var report = $"### Clinical Observation Analysis for Patient: {patientId}\n\n";

        try
        {
            // 1. Retrieve Structured Observations
            var searchParams = new SearchParams()
                .Add("patient", $"Patient/{patientId}")
                .OrderBy("-date")
                .LimitTo(10);

            var obsBundle = await fhirClient.SearchAsync<Observation>(searchParams);

            report += "#### [1] Structured Vitals & Lab Results:\n";
            if (obsBundle.Entry.Count == 0)
            {
                report += "* No structured observation records found.\n";
            }
            else
            {
                foreach (var entry in obsBundle.Entry.Select(e => (Observation)e.Resource))
                {
                    var name = entry.Code?.Text ?? "Unknown Test";
                    string resultValue = entry.Value switch
                    {
                        Quantity q => $"{q.Value}{q.Unit}",
                        CodeableConcept c => c.Text,
                        FhirString s => s.Value,
                        _ => "No numerical value recorded"
                    };
                    var date = entry.Effective?.ToString() ?? "Unknown date";
                    report += $"- **{name}**: {resultValue} (Date: {date})\n";
                }
            }

            // 2. Scan Document Context (Text & PDF) for hidden observations
            var docBundle = await fhirClient.SearchAsync<DocumentReference>(new SearchParams().Add("patient", $"Patient/{patientId}"));
            report += "\n#### [2] Actionable Documents (Unstructured):\n";

            var docFound = false;
            foreach (var entry in docBundle.Entry.Select(e => (DocumentReference)e.Resource))
            {
                var attachment = entry.Content?.FirstOrDefault()?.Attachment;
                var mimeType = attachment?.ContentType ?? "unknown";
                var title = entry.Description ?? "Clinical Note";

                if (mimeType.Contains("text/plain") && attachment?.Url != null)
                {
                    docFound = true;
                    try
                    {
                        var binary = await fhirClient.ReadAsync<Binary>(attachment.Url);
                        var text = System.Text.Encoding.UTF8.GetString(binary.Content);
                        report += $"\n**SOURCE: {title} (Text)**\n> {text}\n";
                    }
                    catch { report += $"\n**SOURCE: {title}** (Text available but unreadable)\n"; }
                }
                else if (mimeType.Contains("pdf"))
                {
                    docFound = true;
                    report += $"\n**SOURCE: {title} (PDF Document)**\n";
                    report += $"- Document ID: {entry.Id}\n";
                    report += "- Action: AI, please use the platform's internal document tool to extract vitals or lab values from this ID.\n";
                }
            }

            if (!docFound) report += "* No clinical documents found for scanning.\n";

            return McpToolUtilities.CreateTextToolResponse(report);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[ERROR] Observation Tool Failed: {ex.Message}");
            return McpToolUtilities.CreateTextToolResponse($"Observation Tool Error: {ex.Message}", isError: true);
        }
    }
}