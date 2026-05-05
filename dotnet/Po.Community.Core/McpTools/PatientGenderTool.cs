using Hl7.Fhir.Model;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Po.Community.Core.Extensions;
using Po.Community.Core.Models;
using Po.Community.Core.Utilities;

namespace Po.Community.Core.McpTools;

public class PatientGenderTool : IMcpTool
{
    private const string PatientIdParameter = "patientId";

    public string Name { get; } = "GetPatientGender";

    public string? Description { get; } = "Retrieves the administrative gender of a patient.";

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

    public List<string> FhirScopes { get; } = ["patient/Patient.read"];

    public async Task<CallToolResult> HandleAsync(
        HttpContext httpContext,
        McpServer mcpServer,
        IServiceProvider serviceProvider,
        CallToolRequestParams context
    )
    {
        // 1. Resolve Patient ID from context or arguments
        var patientId = httpContext.GetPatientIdIfContextExists();
        if (string.IsNullOrWhiteSpace(patientId))
        {
            patientId = context.GetRequiredArgumentValue(PatientIdParameter);
        }

        // 2. Fetch the Patient Resource
        var fhirClient = httpContext.CreateFhirClientWithContext();
        var patient = await fhirClient.ReadAsync<Patient>($"Patient/{patientId}");

        if (patient is null)
        {
            return McpToolUtilities.CreateTextToolResponse(
                "The patient could not be found.",
                isError: true
            );
        }

        // 3. Extract Gender
        // patient.Gender is an enum (Male, Female, Other, Unknown)
        var gender = patient.Gender?.ToString() ?? "Unknown";

        return McpToolUtilities.CreateTextToolResponse(
            $"The patient's gender is: {gender}"
        );
    }
}