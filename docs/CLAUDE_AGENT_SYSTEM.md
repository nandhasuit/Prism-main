# Generic Data Ingestion Pipeline — Claude Agent System Design

> **Purpose:** Defines the complete set of Claude agents, skills (slash commands), CLAUDE.md instructions, hooks, and memory structures needed to scaffold and build an event-driven microservices data ingestion pipeline for any data format (CSV, JSON, XML, TXT, etc.) in any domain.
>
> **Reference implementation:** The Prism Pipeline POC in this repository is the baseline pattern all agents are designed to replicate.

---

## Table of Contents

1. [System Overview](#system-overview)
2. [Agent Catalog](#agent-catalog)
3. [Skills — Slash Commands](#skills--slash-commands)
4. [CLAUDE.md Instructions](#claudemd-instructions)
5. [Hooks](#hooks)
6. [Memory Structure](#memory-structure)
7. [End-to-End Workflow](#end-to-end-workflow)
8. [File Locations Reference](#file-locations-reference)

---

## System Overview

The system consists of seven specialized agents, each owning a distinct phase of pipeline construction. Together they can take a domain description + sample data file all the way to a deployable, tested microservices pipeline.

```
User input (domain + format + sample file)
           │
           ▼
┌─────────────────────┐
│  pipeline-architect │  ← Designs structure, services, Kafka topics, canonical model
└─────────┬───────────┘
          │
          ▼
┌─────────────────────┐
│   schema-analyst    │  ← Reads sample file, infers schema, maps to canonical model
└─────────┬───────────┘
          │
    ┌─────┴──────┬───────────────┐
    ▼            ▼               ▼
┌──────────┐ ┌───────────┐ ┌────────────┐
│ pipeline- │ │ validator-│ │   infra-   │
│ builder  │ │  builder  │ │  builder   │
└──────┬───┘ └─────┬─────┘ └────┬───────┘
       │           │             │
       └─────┬─────┘             │
             ▼                   ▼
      ┌────────────┐      ┌─────────────┐
      │   test-    │      │  pipeline-  │
      │  builder   │      │   auditor   │
      └────────────┘      └─────────────┘
```

**Scope of each agent:**

| Agent | Owns | Reads | Writes |
|-------|------|-------|--------|
| `pipeline-architect` | Project structure & design | Requirements (text) | Architecture plan |
| `schema-analyst` | Schema inference | Sample data file | Schema + canonical model proposal |
| `pipeline-builder` | Format pipeline code | Schema analysis | `*Pipeline.cs`, mapper, DI extension |
| `validator-builder` | Validation logic | Canonical model + rules | Gate 1 + Gate 2 validators |
| `infra-builder` | Infrastructure files | Service list + config | Dockerfiles, K8s YAMLs, docker-compose |
| `test-builder` | Unit test coverage | Source files to test | `*.Tests` project files |
| `pipeline-auditor` | Completeness review | Entire project | Checklist report with pass/fail |

---

## Agent Catalog

### 1. pipeline-architect

**File:** `~/.claude/agents/pipeline-architect.md`
**Trigger:** Start of any new pipeline project

**What it does:**
- Takes a brief description (domain, source format(s), destination, team constraints)
- Designs the complete project structure: solution layout, library projects, service projects, test projects
- Defines all Kafka topic names following the `{sourceId_lowercase}_{stage}_listener` convention
- Proposes a canonical domain model (what the normalized data looks like regardless of source format)
- Defines the `ICanonicalPipeline` extension point and what `ProcessFileAsync()` must return
- Recommends configuration sections (`appsettings.json` keys)
- Designs multi-source strategy (how to add a second source format later without changing pipeline services)

**Input:**
```
Domain: [e.g., insurance claims, payroll, medical records]
Source format(s): [CSV | JSON | XML | TXT | mixed]
Destination: [Azure SQL | PostgreSQL | Cosmos DB | etc.]
Cloud: [Azure | AWS | GCP]
Any team conventions to follow: [optional]
```

**Output:** A structured design document covering all of the above, ready to hand to `pipeline-builder` and `infra-builder`.

---

### 2. schema-analyst

**File:** `~/.claude/agents/schema-analyst.md`
**Trigger:** When you have a sample data file and need a canonical model

**What it does:**
- Reads a sample file in any format (CSV, JSON, XML, TXT with delimiters)
- Inventories every field: name, inferred type, nullability, cardinality estimates, value examples
- Proposes C# record/class definitions for the canonical model
- Generates a field-level mapping table: source field name → canonical field name + transformation note
- Identifies edge cases: empty strings vs null, inconsistent date formats, numeric strings, nested vs flat
- Proposes Gate 1 structural validations (required fields, non-empty collections, non-null primary keys)
- Proposes Gate 2 business rule validations (value ranges, referential integrity, duplicate detection)

**Input:**
```
File path: [absolute path to sample file]
Domain context: [brief description of what the data represents]
Primary key field(s): [which field(s) uniquely identify a record]
```

**Output:** Schema inventory + canonical model C# definitions + mapping table + suggested validation rules.

---

### 3. pipeline-builder

**File:** `~/.claude/agents/pipeline-builder.md`
**Trigger:** When you have a schema analysis and need the format pipeline implemented

**What it does:**
- Generates a complete `ICanonicalPipeline` implementation for the given source format
- Implements the parser (CSV deserialization, JSON deserialization, XML parsing, delimited TXT parsing)
- Implements static mapper classes (one per entity type) following the static mapper pattern
- Uses `DateOnly` for date-only fields (no `DateTime` unless time component is present)
- Captures per-record errors without aborting the batch (returns `(result, errors)`)
- Generates a `services.AddSourceFormatPipeline()` DI extension method
- Follows zero-warning policy: no unused variables, proper nullability annotations (`?` types)

**Input:**
```
Source format: [CSV | JSON | XML | TXT]
Schema analysis: [output from schema-analyst, or paste field list]
Canonical model: [C# types the pipeline must produce]
SourceId: [the identifier for this source, e.g. "PayrollCsv", "ClaimsXml"]
```

**Output:** `{SourceId}Pipeline.cs`, `{Entity}Mapper.cs` files, `ServiceCollectionExtensions.cs`.

---

### 4. validator-builder

**File:** `~/.claude/agents/validator-builder.md`
**Trigger:** When you have a canonical model and need validation logic for Gate 1 and Gate 2

**What it does:**
- Generates **Gate 1** structural validator: checks collection non-empty, required IDs non-null, required string fields non-empty
- Generates **Gate 2** business rules validator: numeric ranges, date bounds, referential integrity, duplicate detection, format checks (e.g. regex patterns)
- Follows the `IPipelineValidationService` interface pattern
- Returns strongly-typed `ValidationResult` with per-record and per-field error detail
- Writes a `ValidationSidecar` containing snapshots at each stage (Source → Transformed → ReadyForProd)
- Respects the `BatchAbortThresholdPercent` concept (configurable abort if too many records fail)

**Input:**
```
Canonical model: [C# record/class types]
Gate 1 rules: [list of structural requirements]
Gate 2 rules: [list of business rules, e.g. "credit score 300-850", "amount >= 0"]
```

**Output:** `Gate1StructuralValidator.cs`, `Gate2BusinessRuleValidator.cs`, `ValidationResult.cs`, `ValidationSidecar.cs`.

---

### 5. infra-builder

**File:** `~/.claude/agents/infra-builder.md`
**Trigger:** When the pipeline services are defined and you need infra files

**What it does:**
- Generates a **multi-stage Dockerfile** per service (SDK build stage + minimal runtime stage)
- Generates **Kubernetes Deployment YAML** per service with: resource limits, liveness/readiness probes on `/healthz`, init container waiting for Kafka readiness, correct port, namespace
- Generates **docker-compose.yml** with: Kafka (KRaft mode), Kafka UI, SQL Server 2022, Azurite (blob emulator)
- Generates **ConfigMap** (non-sensitive config) and **Secret** (connection strings) K8s templates
- Generates **K8s Jobs**: `db-migrate-job.yaml` and `topic-provisioner-job.yaml`
- Generates **NGINX Ingress** config exposing only the trigger/webhook service publicly

**Input:**
```
Services: [list of service names with ports, e.g. webhook:8080, ingestion:8081]
Namespace: [K8s namespace]
Registry: [container registry URL]
Kafka bootstrap: [e.g. kafka:9092]
Cloud: [Azure | AWS | GCP]
```

**Output:** `k8s/` directory structure with all manifests, `Dockerfiles/` per service, `docker-compose.yml`.

---

### 6. test-builder

**File:** `~/.claude/agents/test-builder.md`
**Trigger:** After pipeline, validator, or listener code is written

**What it does:**
- Generates **xUnit** test projects with **Moq** and **FluentAssertions**
- Creates `[Theory]` + `[InlineData]` tests for validation edge cases (null, empty, boundary values)
- Creates `[Fact]` tests for happy-path and failure-path scenarios
- Follows `Should_[ExpectedBehavior]_When_[Condition]` naming convention
- Uses **builder helpers** for constructing complex test objects (avoids long constructor chains)
- Uses **fake providers** for pipelines instead of mocks where state is needed
- Generates tests for: pipeline mapping correctness, Gate 1 failures, Gate 2 failures, listener retry/DLQ routing, repository interactions

**Input:**
```
Source files to test: [list of .cs files or project paths]
Focus: [pipeline | validator | listener | repository | all]
```

**Output:** `*.Tests` project with test files, one `*Tests.cs` per source class.

---

### 7. pipeline-auditor

**File:** `~/.claude/agents/pipeline-auditor.md`
**Trigger:** Before a PR or after completing a pipeline implementation

**What it does:**
- Walks the entire project and checks each item in a 25-point completeness checklist
- Verifies: all ICanonicalPipeline methods implemented, DI registrations present, Kafka topics follow naming convention, health endpoints exist, Dockerfiles exist per service, EF migrations present, tests exist per pipeline and validator, appsettings has all required sections, no hardcoded connection strings, DateOnly used for date fields, zero-warning policy (no `#pragma warning disable`)
- Reports each item as ✅ PASS, ❌ FAIL, or ⚠️ WARNING
- For each FAIL, provides the exact file path(s) where the issue was found and a one-line fix instruction

**Input:**
```
Project root: [path to solution root]
```

**Output:** Structured audit report with pass/fail/warning per checkpoint and actionable fix notes.

---

## Skills — Slash Commands

Skills are slash commands users invoke directly. Each composes one or more agents into a guided workflow.

### `/scaffold-pipeline`

**Purpose:** Full interactive wizard to scaffold a new pipeline project from scratch.

**Flow:**
1. Prompts for: domain name, source format(s), destination DB, cloud provider
2. Launches `pipeline-architect` → produces design plan
3. Asks user to confirm or adjust the design
4. Scaffolds the solution: creates `.sln`, project folders, base interfaces, `appsettings.json`, `docker-compose.yml`
5. Registers the workflow in memory (`pipeline-registry.md`)

**Usage:** `/scaffold-pipeline`

---

### `/add-source`

**Purpose:** Add a new data source format pipeline to an existing pipeline.

**Flow:**
1. Prompts for: source format, path to sample file, SourceId
2. Launches `schema-analyst` on the sample file
3. Launches `pipeline-builder` with the schema output
4. Launches `validator-builder` with the canonical model
5. Launches `test-builder` for the new pipeline and validator
6. Reports what files were created and reminds to add SourceId to `Pipeline:ActiveSourceIds`

**Usage:** `/add-source`

---

### `/infer-schema`

**Purpose:** Analyze a sample data file and produce a canonical model proposal — without writing any code.

**Flow:**
1. Prompts for: file path, domain context, primary key field(s)
2. Launches `schema-analyst`
3. Outputs the schema inventory, canonical model C# types, and mapping table to the conversation for user review

**Usage:** `/infer-schema`

---

### `/add-rules`

**Purpose:** Add or update validation rules for an existing pipeline.

**Flow:**
1. Prompts for: which validator (Gate 1 or Gate 2), which canonical model, the new rules (natural language)
2. Launches `validator-builder` in update mode
3. Writes the updated validator files

**Usage:** `/add-rules`

---

### `/gen-infra`

**Purpose:** Generate or regenerate all infrastructure files for the pipeline.

**Flow:**
1. Reads service list from the solution (or prompts if not found)
2. Prompts for: namespace, registry URL, environment (dev/staging/prod)
3. Launches `infra-builder`
4. Writes all files to `k8s/` and `k8s/dockerfiles/`

**Usage:** `/gen-infra`

---

### `/gen-tests`

**Purpose:** Generate or regenerate unit tests for specified components.

**Flow:**
1. Prompts for: which components to test (or "all")
2. Launches `test-builder` per component
3. Writes test files, updates `.csproj` references

**Usage:** `/gen-tests`

---

### `/audit-pipeline`

**Purpose:** Run the completeness audit and get a pass/fail report.

**Flow:**
1. Reads project root from context (or prompts)
2. Launches `pipeline-auditor`
3. Prints the full checklist report

**Usage:** `/audit-pipeline`

---

## CLAUDE.md Instructions

Place a `CLAUDE.md` file at the root of any pipeline project. Claude reads this file at the start of every conversation and follows these rules without needing to be told.

### Template

```markdown
# Pipeline Project — Claude Instructions

## Architecture
This is an event-driven microservices data ingestion pipeline. Services communicate
exclusively via Kafka topics. Azure Blob Storage (pipeline-temp/) is the cross-pod
file bus. Never add direct HTTP calls between pipeline stage services.

## .NET Standards
- Target framework: net8.0
- Treat all warnings as errors (zero-warning policy). Never use `#pragma warning disable`.
- Use `DateOnly` for date-only fields. Never use `DateTime` when there is no time component.
- Use `System.Text.Json` only. Never add `Newtonsoft.Json`.
- All mappers must be static classes with static methods. No instance state in mappers.

## Pipeline Conventions
- New format pipelines implement `ICanonicalPipeline` (in Core project).
- New pipeline stage listeners inherit from `KafkaStageListenerBase<TInput, TOutput>`.
- All stage listeners only implement `ProcessAsync()` — retry/DLQ/offset logic is in the base class.
- Kafka topic naming: `{sourceId_lowercase}_{stage}_listener` and `{sourceId_lowercase}_{stage}_dlq`.
- Consumer group naming: `{appName}-{sourceId}-{stage}`.
- Register new pipelines via `builder.Services.Add{SourceId}Pipeline()` extension method in the pipeline project.

## Validation Gates
- Gate 1 (structural): fail = route entire batch to DLQ, pipeline blocked.
- Gate 2 (business rules): fail = strip bad records, batch continues with clean records.
- Gate 3 (reconciliation): fail = data already saved, log error, mark report as partial.
- Abort if error rate exceeds `BatchAbortThresholdPercent` (default 20%) in the Transform stage.

## Testing
- Test framework: xUnit + Moq + FluentAssertions.
- Test method naming: `Should_[ExpectedBehavior]_When_[Condition]`.
- Use `[Theory]` + `[InlineData]` for boundary/edge-case tests.
- Never mock the database in integration tests.
- Use builder helpers for constructing complex canonical model objects in tests.

## ID Generation
- Entity IDs that must be deterministic: use SHA-256 hash of the natural key.
- Format: lowercase hex string, no dashes.

## Configuration
- Follow 12-factor: base in appsettings.json, overrides via environment variables.
- Double-underscore convention for nested env vars: `Kafka__BootstrapServers`.
- Never hardcode connection strings. Always use `IConfiguration` or `IOptions<T>`.

## Before Opening a PR
Run `/audit-pipeline` and resolve all FAIL items.
```

---

## Hooks

Hooks run shell commands automatically in response to Claude's tool usage. Add these to `~/.claude/settings.json` under the `hooks` key.

### Full Hook Configuration

```json
{
  "hooks": {
    "PostToolUse": [
      {
        "matcher": "Write",
        "hooks": [
          {
            "type": "command",
            "command": "node -e \"const p=process.env.CLAUDE_TOOL_INPUT_FILE_PATH||''; if(p.endsWith('Pipeline.cs') && p.includes('/src/')) { console.log('[HOOK] New pipeline written: remember to register it via builder.Services.Add...() in the pipeline project ServiceCollectionExtensions and add the SourceId to Pipeline:ActiveSourceIds in appsettings.json'); }\""
          }
        ]
      },
      {
        "matcher": "Write",
        "hooks": [
          {
            "type": "command",
            "command": "node -e \"const p=process.env.CLAUDE_TOOL_INPUT_FILE_PATH||''; if(p.endsWith('Listener.cs') && p.includes('/src/')) { console.log('[HOOK] New listener written: verify it inherits from KafkaStageListenerBase<TInput, TOutput> and only overrides ProcessAsync().'); }\""
          }
        ]
      },
      {
        "matcher": "Write",
        "hooks": [
          {
            "type": "command",
            "command": "node -e \"const p=process.env.CLAUDE_TOOL_INPUT_FILE_PATH||''; if(p.endsWith('Mapper.cs') && p.includes('/src/')) { console.log('[HOOK] New mapper written: verify the class and all methods are static (static class with static methods, no instance state).'); }\""
          }
        ]
      },
      {
        "matcher": "Edit",
        "hooks": [
          {
            "type": "command",
            "command": "node -e \"const p=process.env.CLAUDE_TOOL_INPUT_FILE_PATH||''; if(p.endsWith('appsettings.json')) { console.log('[HOOK] appsettings.json modified: verify ConnectionStrings, BlobStorage, Kafka, and Pipeline sections are all present and no connection strings are hardcoded.'); }\""
          }
        ]
      }
    ],
    "PreToolUse": [
      {
        "matcher": "Bash",
        "hooks": [
          {
            "type": "command",
            "command": "node -e \"const cmd=process.env.CLAUDE_TOOL_INPUT_COMMAND||''; if(cmd.includes('dotnet build') && !cmd.includes('-warnaserror') && !cmd.includes('--no-incremental')) { console.log('[HOOK] Reminder: build with -warnaserror to enforce zero-warning policy: dotnet build -warnaserror'); }\""
          }
        ]
      }
    ]
  }
}
```

### What Each Hook Does

| Hook | Trigger | Purpose |
|------|---------|---------|
| **PostWrite → *Pipeline.cs** | Any new pipeline file written | Reminds to register in DI and add SourceId to config |
| **PostWrite → *Listener.cs** | Any new listener file written | Reminds to check base class inheritance |
| **PostWrite → *Mapper.cs** | Any new mapper file written | Enforces static mapper pattern check |
| **PostEdit → appsettings.json** | appsettings modified | Reminds to verify all required sections are present |
| **PreBash → dotnet build** | Before any build command | Reminds to use `-warnaserror` flag |

---

## Memory Structure

Memory files persist across conversations. Each file tracks a specific concern that Claude would otherwise lose between sessions.

### Global Memory Files (`~/.claude/projects/{project}/memory/`)

#### `pipeline-registry.md`
Tracks all active pipeline projects. One entry per pipeline.

```markdown
---
name: pipeline-registry
description: Registry of all active data ingestion pipeline projects with their source formats and stages
type: project
---

| Pipeline | Root Path | Source Format(s) | SourceIds | Status |
|----------|-----------|-----------------|-----------|--------|
| [Domain Name] | /path/to/project | CSV, JSON | SourceA, SourceB | Active |
```

#### `pipeline-registry.md`
Tracks which pipelines exist and what canonical model they produce.

```markdown
---
name: pipeline-registry
description: Maps SourceIds to their pipeline class names, file formats, and canonical model output types
type: project
---

| SourceId | Format | Pipeline Class | Canonical Output Types | DI Method |
|----------|--------|--------------|----------------------|-----------|
| PayrollCsv | CSV | PayrollCsvPipeline | Employee[], PayPeriod[] | AddPayrollCsvPipeline() |
```

#### `canonical-models.md`
Stores the canonical domain model definitions for reference across conversations.

```markdown
---
name: canonical-models
description: C# type definitions for canonical domain models used across the pipeline
type: project
---

## [Pipeline Name]

\```csharp
public record CanonicalEntity(
    string Id,
    string SourceId,
    // ... fields
);
\```
```

#### `validation-rule-registry.md`
Stores the business rules per pipeline so they can be referenced when generating or updating validators.

```markdown
---
name: validation-rule-registry
description: Gate 1 and Gate 2 validation rules per pipeline, used by validator-builder agent
type: project
---

## [Pipeline Name]

### Gate 1 — Structural
- Records collection must not be empty
- PrimaryId must not be null or empty

### Gate 2 — Business Rules
- Amount must be >= 0
- Status must be one of: Active, Inactive, Pending
```

#### `infra-config.md`
Stores environment-specific infrastructure settings so `infra-builder` doesn't have to ask every time.

```markdown
---
name: infra-config
description: Infrastructure settings per environment (K8s namespace, registry, ports, cloud)
type: project
---

| Setting | Dev | Staging | Prod |
|---------|-----|---------|------|
| K8s Namespace | dev | staging | prod |
| Container Registry | myregistry.azurecr.io | ... | ... |
| Kafka Bootstrap | localhost:9092 | kafka:9092 | kafka:9092 |
| Cloud | Azure | Azure | Azure |
```

---

## End-to-End Workflow

### Starting a new pipeline from scratch

```
1. /scaffold-pipeline
   → Claude asks: domain, format, destination, cloud
   → pipeline-architect designs the structure
   → Claude scaffolds the project skeleton
   → Saves to pipeline-registry.md

2. /infer-schema  (provide sample data file path)
   → schema-analyst reads the file
   → Returns canonical model proposal
   → User reviews and approves field mappings

3. /add-source  (after schema review)
   → pipeline-builder generates the format pipeline
   → validator-builder generates Gate 1 + Gate 2 validators
   → test-builder generates tests for both
   → Saves SourceId to pipeline-registry.md

4. /gen-infra
   → infra-builder generates Dockerfiles, K8s manifests, docker-compose
   → Saves infra config to infra-config.md

5. /audit-pipeline
   → pipeline-auditor checks all 25 completeness points
   → Lists any FAILs with fix instructions

6. Fix any FAILs, then run /audit-pipeline again
   → All green → ready for PR
```

### Adding a second data source to an existing pipeline

```
1. /add-source
   → Provide new format and sample file
   → schema-analyst, pipeline-builder, validator-builder, test-builder all run
   → New SourceId registered in pipeline-registry.md
   → Update Pipeline:ActiveSourceIds in appsettings.json

2. /audit-pipeline
   → Verify new source passes all checklist items
```

### Routine maintenance

```
/add-rules       → Update Gate 2 business rules as requirements change
/gen-tests       → Regenerate tests after model changes
/audit-pipeline  → Pre-PR completeness check
```

---

## File Locations Reference

```
~/.claude/
├── agents/
│   ├── pipeline-architect.md    ← Design pipeline structure
│   ├── schema-analyst.md        ← Infer schema from sample files
│   ├── pipeline-builder.md       ← Generate format pipelines
│   ├── validator-builder.md     ← Generate Gate 1 + Gate 2 validators
│   ├── infra-builder.md         ← Generate Docker + K8s + compose files
│   ├── test-builder.md          ← Generate xUnit tests
│   └── pipeline-auditor.md      ← Completeness checklist audit
├── settings.json                ← Add hooks configuration here
└── CLAUDE.md                    ← Global instructions (optional)

{project-root}/
├── CLAUDE.md                    ← Project-specific pipeline instructions
└── docs/
    ├── TECH_STACK_GUIDE.md      ← What each technology does (this repo)
    └── CLAUDE_AGENT_SYSTEM.md   ← This file

{project-root}/.claude/          ← Optional: project-scoped agent overrides
└── agents/
    └── pipeline-auditor.md      ← Override with project-specific checklist
```

> **Tip:** Agents in `~/.claude/agents/` are available globally across all projects. Agents in `{project}/.claude/agents/` are project-scoped and override global agents of the same name.
