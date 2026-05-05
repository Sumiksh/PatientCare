using Hl7.Fhir.Model;
using Hl7.Fhir.Rest;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Po.Community.Core.Extensions;
using Po.Community.Core.Models;
using Po.Community.Core.Utilities;

namespace Po.Community.Core.McpTools;

public class PatientMedicationTool : IMcpTool
{
    private const string PatientIdParameter = "patientId";
    public string Name { get; } = "GetPatientMedications";
    public string? Description { get; } = "Retrieves formal medication records and scans clinical documents (text/PDF) for prescriptions and drug history from structured and unstructured documents.";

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

    // Updated scopes to include DocumentReference for unstructured data
    public List<string> FhirScopes { get; } = ["patient/Patient.rs", "patient/MedicationRequest.rs", "patient/MedicationStatement.rs", "patient/DocumentReference.rs"];

    public async Task<CallToolResult> HandleAsync(
        HttpContext httpContext,
        McpServer mcpServer,
        IServiceProvider serviceProvider,
        CallToolRequestParams context
    )
    {
        var patientId = httpContext.GetPatientIdIfContextExists() ?? context.GetRequiredArgumentValue(PatientIdParameter);
        var fhirClient = httpContext.CreateFhirClientWithContext();
        var report = $"### Medication Analysis for Patient: {patientId}\n\n";

        try
        {
            // 1. Check Structured Medication Buckets
            var reqBundle = await fhirClient.SearchAsync<MedicationRequest>(new SearchParams().Add("patient", $"Patient/{patientId}"));
            var statBundle = await fhirClient.SearchAsync<MedicationStatement>(new SearchParams().Add("subject", $"Patient/{patientId}"));

            report += "#### [1] Structured Medication Records:\n";
            var structuredFound = false;

            foreach (var m in reqBundle.Entry.Select(e => (MedicationRequest)e.Resource)) {
                report += $"- [Prescription] {m.Medication?.ToString() ?? "Unknown"} (Status: {m.Status})\n";
                structuredFound = true;
            }
            foreach (var s in statBundle.Entry.Select(e => (MedicationStatement)e.Resource)) {
                report += $"- [Statement] {s.Medication?.ToString() ?? "Unknown"} (Status: {s.Status})\n";
                structuredFound = true;
            }
            if (!structuredFound) report += "* No structured medication records found.\n";

            // 2. Scan Document Context (Text & PDF)
            var docBundle = await fhirClient.SearchAsync<DocumentReference>(new SearchParams().Add("patient", $"Patient/{patientId}"));
            report += "\n#### [2] Actionable Documents (Unstructured):\n";

            foreach (var entry in docBundle.Entry.Select(e => (DocumentReference)e.Resource))
            {
                var attachment = entry.Content?.FirstOrDefault()?.Attachment;
                var mimeType = attachment?.ContentType ?? "unknown";
                var title = entry.Description ?? "Clinical Note";

                // TEXT PROCESSING: Safe, native C# (No external DLLs)
                if (mimeType.Contains("text/plain") && attachment?.Url != null)
                {
                    try {
                        var binary = await fhirClient.ReadAsync<Binary>(attachment.Url);
                        var text = System.Text.Encoding.UTF8.GetString(binary.Content);
                        report += $"\n**SOURCE: {title} (Text)**\n> {text}\n";
                    } catch { report += $"\n**SOURCE: {title}** (Text available but unreadable)\n"; }
                }
                // PDF PROPAGATION: Use SHARP to let the AI read the file content
                else if (mimeType.Contains("pdf"))
                {
                    report += $"\n**SOURCE: {title} (PDF Document)**\n";
                    report += $"- Document ID: {entry.Id}\n";
                    report += "- Action: AI, please use the platform's internal document tool to extract medication names from this ID.\n";
                }
            }

            return McpToolUtilities.CreateTextToolResponse(report);
        }
        catch (Exception ex)
        {
            return McpToolUtilities.CreateTextToolResponse($"Medication Tool Error: {ex.Message}", isError: true);
        }
    }
}