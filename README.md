# FHIR MCP Tools Documentation

## 🏥 Project Overview

This project provides a suite of **Model Context Protocol (MCP) tools** built in .NET to bridge **Large Language Models (LLMs)** with **FHIR-based clinical data**.

The tools enable:

* Context-aware patient resolution (via HTTP session)
* Structured FHIR resource retrieval
* Hybrid processing of structured + unstructured clinical data (Text & PDF)

The design follows the **SHARP clinical context pattern**, ensuring consistent and scalable healthcare integrations.

---

## ⚙️ Features

* 🔹 Context-first patient resolution (via `HttpContext`)
* 🔹 Structured data access using FHIR APIs
* 🔹 Unstructured data extraction (Text + PDF metadata)
* 🔹 Modular MCP tool design for extensibility
* 🔹 Compatible with AI/LLM-driven workflows

---

## 📦 MCP Tools

### 1. GetPatientGender

Retrieves the administrative gender of a patient.

**FHIR Scope:**
`patient/Patient.read`

**Arguments:**

| Name      | Type   | Required | Description            |
| --------- | ------ | -------- | ---------------------- |
| patientId | string | No       | FHIR ID of the patient |

---

### 2. GetPatientConditions

Aggregates structured diagnoses and scans clinical notes for additional context.

**FHIR Scope:**
`patient/Condition.rs`
`patient/DocumentReference.rs`

**Arguments:**

| Name      | Type   | Required | Description            |
| --------- | ------ | -------- | ---------------------- |
| patientId | string | No       | FHIR ID of the patient |

**Output:**

* Structured diagnoses (FHIR Conditions)
* Extracted text from clinical notes
* PDF document metadata IDs for downstream AI processing

---

### 3. GetPatientMedications

Reconciles medication data from structured and unstructured sources.

**FHIR Scope:**
`patient/MedicationRequest.rs`
`patient/MedicationStatement.rs`

**Arguments:**

| Name      | Type   | Required | Description            |
| --------- | ------ | -------- | ---------------------- |
| patientId | string | No       | FHIR ID of the patient |

---

### 4. GetPatientObservations

Fetches recent clinical observations such as vitals and lab results.

**FHIR Scope:**
`patient/Observation.rs`
`patient/DocumentReference.rs`

**Arguments:**

| Name      | Type   | Required | Description            |
| --------- | ------ | -------- | ---------------------- |
| patientId | string | No       | FHIR ID of the patient |

**Behavior:**

* Returns the **10 most recent observations**
* Flags observations derived from document-based sources

---

## 🧩 Technical Dependencies

* `Hl7.Fhir.Model`
* `Hl7.Fhir.Rest`
* `ModelContextProtocol.Server`
* `Po.Community.Core` (Extensions & Utilities)
* `Microsoft.AspNetCore.Http`

---
