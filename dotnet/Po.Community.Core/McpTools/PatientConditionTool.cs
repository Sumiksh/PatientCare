using Hl7.Fhir.Model;
using Hl7.Fhir.Rest;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Po.Community.Core.Extensions;
using Po.Community.Core.Models;
using Po.Community.Core.Utilities;

namespace Po.Community.Core.McpTools;

public class PatientConditionsTool : IMcpTool
{
    private const string PatientIdParameter = "patientId";

    public string Name { get; } = "GetPatientConditions";

    public string? Description { get; } = "Retrieves clinical summaries or patient condition from sturctured and unstructured documents. Scans text-based notes directly and propagates PDF metadata for seamless AI analysis via SHARP.";

    public List<McpToolArgument> Arguments { get; } =
    [
        new McpToolArgument
        {
            Type = "string",
            Name = PatientIdParameter,
            Description = "The id of the patient.",
            IsRequired = false,
        },
    ];

    public List<string> FhirScopes { get; } = ["patient/Patient.rs", "patient/Condition.rs", "patient/DocumentReference.rs"];

    public async Task<CallToolResult> HandleAsync(
        HttpContext httpContext,
        McpServer mcpServer,
        IServiceProvider serviceProvider,
        CallToolRequestParams context
    )
    {
        var patientId = httpContext.GetPatientIdIfContextExists() ?? context.GetRequiredArgumentValue(PatientIdParameter);
        var fhirClient = httpContext.CreateFhirClientWithContext();

        var output = $"### SHARP Clinical Context: {patientId}\n\n";

        try
        {
            // 1. Fetch Structured Conditions
            var conditionBundle = await fhirClient.SearchAsync<Condition>(new SearchParams().Add("patient", $"Patient/{patientId}"));

            output += "#### [1] Structured Diagnoses\n";
            if (conditionBundle.Entry.Count > 0)
            {
                foreach (var c in conditionBundle.Entry.Select(e => (Condition)e.Resource))
                {
                    output += $"- {c.Code?.Text ?? "Unknown"} (Status: {c.ClinicalStatus?.Coding?.FirstOrDefault()?.Code})\n";
                }
            }
            else
            {
                output += "* No structured condition resources found.\n";
            }

            // 2. Fetch Unstructured Document Context
            var docBundle = await fhirClient.SearchAsync<DocumentReference>(new SearchParams().Add("patient", $"Patient/{patientId}"));

            output += "\n#### [2] Actionable Documents\n";
            if (docBundle.Entry.Count > 0)
            {
                foreach (var entry in docBundle.Entry.Select(e => (DocumentReference)e.Resource))
                {
                    var attachment = entry.Content?.FirstOrDefault()?.Attachment;
                    var mimeType = attachment?.ContentType ?? "unknown";
                    var fileName = entry.Description ?? "Clinical Document";

                    // NATIVE TEXT PROCESSING: No external DLLs needed
                    if (mimeType.Contains("text/plain") && attachment?.Url != null)
                    {
                        try
                        {
                            var binary = await fhirClient.ReadAsync<Binary>(attachment.Url);
                            var textContent = System.Text.Encoding.UTF8.GetString(binary.Content);
                            output += $"\n**SOURCE: {fileName} (Text Note)**\n> {textContent}\n";
                        }
                        catch { output += $"\n**SOURCE: {fileName}** (Metadata retrieved, content deferred)\n"; }
                    }
                    // PDF PROPAGATION: Provide the ID for the SHARP call chain
                    else if (mimeType.Contains("pdf"))
                    {
                        output += $"\n**SOURCE: {fileName} (PDF)**\n";
                        output += $"- SHARP ID: {entry.Id}\n";
                        output += "- Action: Propagate to platform PDF reader for clinical extraction.\n";
                    }
                }
            }

            return McpToolUtilities.CreateTextToolResponse(output);
        }
        catch (Exception ex)
        {
            return McpToolUtilities.CreateTextToolResponse($"Clinical Context Error: {ex.Message}", isError: true);
        }
    }
}