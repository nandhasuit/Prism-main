# Prism Pipeline — Azure SQL Schema & Kafka Data Flow

This document describes every table stored in Azure SQL by the Prism Pipeline pipeline, what data each table holds, and how that data flows through Kafka from a source file upload to final persistence.

---

## Table of Contents

1. [Architecture Overview](#1-architecture-overview)
2. [Kafka Topics & Pipeline Stages](#2-kafka-topics--pipeline-stages)
3. [Schema: `cfl` — Canonical Financial Data](#3-schema-cfl--canonical-financial-data)
   - [cfl.CU_Registry](#cflcu_registry)
   - [cfl.CU_Members](#cflcu_members)
   - [cfl.CU_Accounts](#cflcu_accounts)
   - [cfl.CU_Loans](#cflcu_loans)
   - [cfl.CU_Transactions](#cflcu_transactions)
   - [cfl.CU_JointOwners](#cflcu_jointowners)
4. [Schema: `audit` — Pipeline Audit Trail](#4-schema-audit--pipeline-audit-trail)
   - [audit.IngestionBatches](#auditingestionbatches)
   - [audit.PipelineValidationReports](#auditpipelinevalidationreports)
5. [Schema: `kafka` — Observability & Monitoring](#5-schema-kafka--observability--monitoring)
   - [kafka.BatchJourneys](#kafkabatchjourneys)
   - [kafka.PipelineStageTimings](#kafkapipelinestageTimings)
   - [kafka.TopicOffsets](#kafkatopicoffsets)
   - [kafka.ConsumerGroupLags](#kafkaconsumergroupLags)
   - [kafka.DlqEvents](#kafkadlqevents)
6. [Schema: `dbo` — Legacy Run Log](#6-schema-dbo--legacy-run-log)
   - [PipelineRunLogs](#pipelinerunlogs)
   - [MemberRecords](#memberrecords)
   - [PipelineRunErrors](#pipelinerunerrors)
7. [End-to-End Data Flow Diagram](#7-end-to-end-data-flow-diagram)
8. [Kafka Event Reference](#8-kafka-event-reference)

---

## 1. Architecture Overview

The pipeline processes credit union financial data files (JSON/CSV/Excel) uploaded to Azure Blob Storage. Each file flows through **5 sequential Kafka-driven pipeline stages** before the data lands in Azure SQL.

```
Azure Blob Storage
       │
       │  (Event Grid webhook on BlobCreated)
       ▼
┌──────────────┐     Kafka      ┌──────────────────┐     Kafka     ┌──────────────────────┐
│  Ingestion   │ ─────────────► │   Transform      │ ────────────► │  Schema Validation   │
│  Listener    │                │   Listener       │               │  Listener            │
└──────────────┘                └──────────────────┘               └──────────────────────┘
                                                                              │
                                                                              │ Kafka
                                                                              ▼
┌──────────────┐     Kafka      ┌─────────────────────┐
│  Publishing  │ ◄────────────  │  Rules Validation   │
│  Listener    │                │  Listener           │
└──────────────┘                └─────────────────────┘
       │
       ▼
 Azure SQL Server
 (prism.database.windows.net)
```

**Two DbContexts manage all SQL writes:**

| DbContext | Schemas | Purpose |
|---|---|---|
| `CanonicalDbContext` | `cfl.*`, `audit.*` | Final canonical financial data — no EF migrations (tables pre-exist) |
| `PipelineDbContext` | `kafka.*`, `dbo.*` | Pipeline metrics, observability, legacy run logs — managed via EF migrations |

---

## 2. Kafka Topics & Pipeline Stages

For each active Credit Union ID (e.g. `CreditUnionJson`), 10 Kafka topics are auto-provisioned:

| Topic Name | Type | Stage |
|---|---|---|
| `creditunionjson_ingestion_listener` | Main | Stage 1 — Ingestion |
| `creditunionjson_transform_listener` | Main | Stage 2 — Transform |
| `creditunionjson_schema_validation_listener` | Main | Stage 3 — Schema Validation |
| `creditunionjson_rules_validation_listener` | Main | Stage 4 — Rules Validation |
| `creditunionjson_publishing_listener` | Main | Stage 5 — Publishing |
| `creditunionjson_ingestion_dlq` | DLQ | Ingestion failures |
| `creditunionjson_transform_dlq` | DLQ | Transform failures |
| `creditunionjson_schema_validation_dlq` | DLQ | Schema validation failures |
| `creditunionjson_rules_validation_dlq` | DLQ | Rules validation failures |
| `creditunionjson_publishing_dlq` | DLQ | Publishing failures |

> Topic names are derived by lowercasing the CU ID and replacing non-alphanumeric characters with underscores.

Each stage **consumes** one main topic and **produces** to the next. On unrecoverable error (after 3 retries), the message is routed to the corresponding DLQ topic.

---

## 3. Schema: `cfl` — Canonical Financial Data

The `cfl` (Credit Union Financial) schema holds the core business data for each credit union. Tables are populated by the **Publishing Listener** (Stage 5) after all validation gates pass.

---

### cfl.CU_Registry

**What it holds:** One row per credit union registered in the system. Acts as the master configuration record for each CU.

**Populated by:** Manual onboarding / admin operations. Not written by the pipeline itself.

| Column | Type | Description |
|---|---|---|
| `CU_ID` | nvarchar(50) PK | Unique credit union identifier (e.g. `CreditUnionJson`) |
| `CU_Name` | nvarchar(200) | Full legal name of the credit union |
| `CoreBankingSystem` | nvarchar(100) | Core banking platform (e.g. `Keystone`, `Symitar`) |
| `SourceFileFormat` | nvarchar(20) | Incoming file format: `JSON`, `CSV`, `Excel` |
| `CohortId` | nvarchar | Optional grouping for multi-CU cohorts |
| `SourceBlobPath` | nvarchar(500) | Azure Blob Storage path prefix for this CU's files |
| `OnboardingStatus` | nvarchar(20) | `Active`, `Inactive`, `Onboarding` |
| `ActiveMappingVersion` | int | Current canonical mapping version number |
| `Notes` | nvarchar | Free-text notes |
| `CreatedAt` | datetime | Registry entry creation timestamp |
| `UpdatedAt` | datetime | Last modification timestamp |

---

### cfl.CU_Members

**What it holds:** Individual credit union members (account holders). One row per member per ingestion batch.

**Populated by:** Publishing Listener (Stage 5) — bulk insert of all members that passed DQ validation gates.

**Kafka origin:** Data arrives as JSON in the source blob, transformed by the `CreditUnionJsonPipeline` into `CuMember` canonical model objects, then persisted here.

| Column | Type | Description |
|---|---|---|
| `CU_ID` | nvarchar(50) PK | Credit union identifier (partition key) |
| `MemberId` | nvarchar(50) PK | Member's unique ID within the CU |
| `FirstName` | nvarchar(100) | Member's first name |
| `LastName` | nvarchar(100) | Member's last name |
| `DateOfBirth` | date | Date of birth |
| `Address` | nvarchar | Street address |
| `City` | nvarchar | City |
| `State` | nvarchar(2) | State abbreviation (e.g. `WI`) |
| `ZipCode` | nvarchar(10) | ZIP / postal code |
| `PhoneNumber` | nvarchar | Contact phone number |
| `Email` | nvarchar | Email address |
| `MembershipOpenDate` | date | Date the member opened their relationship with the CU |
| `MemberStatus` | nvarchar(20) | `Active`, `Inactive`, `Deceased`, `Suspended` |
| `CreditScore` | int | Credit score at time of ingestion |
| `Income` | decimal(18,4) | Annual income |
| `Employer` | nvarchar | Current employer name |
| `IngestionBatchId` | nvarchar(50) | FK link to `audit.IngestionBatches` |
| `EffectiveDate` | date | Data effective date from source file |
| `SourceSystemId` | nvarchar | ID in the originating core banking system |
| `SourceFileName` | nvarchar | Name of the source blob file |
| `CreatedAt` | datetime | Row insert timestamp |
| `UpdatedAt` | datetime | Row last update timestamp |

---

### cfl.CU_Accounts

**What it holds:** Financial accounts (savings, checking, money market, etc.) owned by members.

**Populated by:** Publishing Listener (Stage 5).

**Kafka origin:** Extracted from the same source file as members, mapped to `CuAccount` canonical model, then persisted here.

| Column | Type | Description |
|---|---|---|
| `CU_ID` | nvarchar(50) PK | Credit union identifier |
| `AccountId` | nvarchar(100) PK | Account's unique ID (may be synthetic if source lacks one) |
| `MemberId` | nvarchar(50) | Owning member's ID |
| `AccountType` | nvarchar(30) | Account classification: `Savings`, `Checking`, `MoneyMarket`, `CD`, `IRA` |
| `OpenDate` | date | Date account was opened |
| `AccountStatus` | nvarchar(20) | `Active`, `Closed`, `Dormant`, `Frozen` |
| `Balance` | decimal(18,4) | Current account balance |
| `AvailableBalance` | decimal(18,4) | Available (withdrawable) balance |
| `InterestRate` | decimal(10,6) | Annual interest rate (e.g. `0.045000`) |
| `MaturityDate` | date | Maturity date (applicable to CDs/term accounts) |
| `IsSyntheticKey` | bit | `1` if AccountId was generated by the pipeline (source had no key) |
| `IngestionBatchId` | nvarchar(50) | FK link to `audit.IngestionBatches` |
| `EffectiveDate` | date | Data effective date from source file |
| `SourceFileName` | nvarchar | Source blob file name |
| `CreatedAt` | datetime | Row insert timestamp |
| `UpdatedAt` | datetime | Row last update timestamp |

---

### cfl.CU_Loans

**What it holds:** Loan records for credit union members — auto loans, mortgages, personal loans, HELOCs, etc.

**Populated by:** Publishing Listener (Stage 5).

**Kafka origin:** Mapped from `CuLoan` canonical model objects extracted from the source file.

| Column | Type | Description |
|---|---|---|
| `CU_ID` | nvarchar(50) PK | Credit union identifier |
| `LoanId` | nvarchar(50) PK | Loan's unique ID |
| `MemberId` | nvarchar(50) | Borrowing member's ID |
| `LoanType` | nvarchar(30) | `Auto`, `Mortgage`, `Personal`, `HELOC`, `StudentLoan`, `CreditCard` |
| `LoanPurpose` | nvarchar(30) | Purpose of the loan (e.g. `VehiclePurchase`, `HomeRefinance`) |
| `OriginationDate` | date | Date loan was originated |
| `LoanAmount` | decimal(18,4) | Original loan amount |
| `TermMonths` | int | Loan term in months |
| `LoanChannel` | nvarchar(20) | Origination channel: `Branch`, `Online`, `Mobile`, `ThirdParty` |
| `CurrentBalance` | decimal(18,4) | Outstanding balance at time of ingestion |
| `InterestRate` | decimal(10,6) | Annual interest rate |
| `PaymentDueDate` | date | Next scheduled payment date |
| `MonthlyPaymentAmount` | decimal(18,4) | Regular monthly payment amount |
| `DelinquencyStatus` | nvarchar(20) | `Current`, `30DPD`, `60DPD`, `90DPD`, `120DPD`, `ChargedOff` |
| `DaysPastDue` | int | Days past due at time of snapshot |
| `ChargeOffDate` | date | Date charged off (if applicable) |
| `CollateralType` | nvarchar(20) | Collateral backing the loan: `Vehicle`, `RealEstate`, `Unsecured` |
| `CollateralValue` | decimal(18,4) | Appraised value of collateral |
| `CreditScoreAtOrigination` | int | Member's credit score when loan was originated |
| `DebtToIncomeRatio` | decimal(5,4) | DTI ratio (e.g. `0.3500` = 35%) |
| `IngestionBatchId` | nvarchar(50) | FK link to `audit.IngestionBatches` |
| `EffectiveDate` | date | Data effective date from source file |
| `SourceFileName` | nvarchar | Source blob file name |
| `CreatedAt` | datetime | Row insert timestamp |
| `UpdatedAt` | datetime | Row last update timestamp |

---

### cfl.CU_Transactions

**What it holds:** Individual financial transactions against member accounts — deposits, withdrawals, loan payments, transfers, etc.

**Populated by:** Publishing Listener (Stage 5). Duplicate transactions (already present from prior runs) are skipped.

**Kafka origin:** Mapped from `CuTransaction` canonical model objects. This is typically the largest table (tens of thousands of rows per ingestion run).

| Column | Type | Description |
|---|---|---|
| `CU_ID` | nvarchar(50) PK | Credit union identifier |
| `TransactionId` | nvarchar(50) PK | Transaction's unique ID (may be synthetic) |
| `AccountId` | nvarchar(100) | Account this transaction belongs to |
| `MemberId` | nvarchar(50) | Member associated with the transaction |
| `TransactionDate` | datetime | Date and time the transaction occurred |
| `Amount` | decimal(18,4) | Transaction amount (positive = credit, negative = debit) |
| `TransactionType` | nvarchar(30) | `Deposit`, `Withdrawal`, `Transfer`, `LoanPayment`, `Fee`, `Interest` |
| `Description` | nvarchar | Human-readable transaction description |
| `Channel` | nvarchar(20) | Channel: `ATM`, `Branch`, `Online`, `Mobile`, `ACH`, `Wire` |
| `BalanceAfter` | decimal(18,4) | Account balance immediately after this transaction |
| `IsSyntheticKey` | bit | `1` if TransactionId was generated by the pipeline |
| `IngestionBatchId` | nvarchar(50) | FK link to `audit.IngestionBatches` |
| `SourceFileName` | nvarchar | Source blob file name |

---

### cfl.CU_JointOwners

**What it holds:** Joint ownership relationships between members and accounts. Each row represents one joint owner on one account.

**Populated by:** Publishing Listener (Stage 5).

**Kafka origin:** Mapped from `CuJointOwner` canonical model objects.

| Column | Type | Description |
|---|---|---|
| `CU_ID` | nvarchar(50) PK | Credit union identifier |
| `PrimaryMemberId` | nvarchar(50) PK | Primary account holder's member ID |
| `JointMemberId` | nvarchar(50) PK | Joint owner's member ID |
| `AccountId` | nvarchar(100) PK | Account this joint ownership applies to |
| `RelationshipType` | nvarchar(20) | Relationship: `Spouse`, `Child`, `Parent`, `Domestic Partner`, `Other` |
| `EffectiveDate` | date | Date this joint ownership became effective |
| `IngestionBatchId` | nvarchar(50) | FK link to `audit.IngestionBatches` |

---

## 4. Schema: `audit` — Pipeline Audit Trail

The `audit` schema tracks what happened during each pipeline run, providing a full audit history.

---

### audit.IngestionBatches

**What it holds:** One row per file processed by the pipeline. Created at the start of the run and updated as the pipeline progresses.

**Populated by:** Publishing Listener (Stage 5) — written when the batch is saved to `cfl.*` tables.

| Column | Type | Description |
|---|---|---|
| `IngestionBatchId` | nvarchar(50) PK | Unique batch identifier (GUID string) |
| `CU_ID` | nvarchar(50) | Credit union this batch belongs to |
| `RunType` | nvarchar(20) | `Full` (all records) or `Delta` (incremental update) |
| `MappingVersion` | int | Canonical pipeline mapping version used |
| `SourceFilePath` | nvarchar(500) | Azure Blob Storage path of the source file |
| `PipelineRunId` | nvarchar | Optional external pipeline run correlation ID |
| `Status` | nvarchar(20) | `Queued` → `Running` → `Completed` / `Failed` |
| `RowsRead` | int | Total rows read from the source file |
| `RowsLoaded` | int | Rows successfully written to `cfl.*` tables |
| `RowsFailed` | int | Rows dropped due to DQ failures |
| `ErrorMessage` | nvarchar | Error details if status is `Failed` |
| `StartedAt` | datetime | When the batch started processing |
| `CompletedAt` | datetime | When the batch completed (null if still running) |

> **Note:** `DurationSeconds` is a **database-computed column** (not mapped to the entity). It is automatically calculated as `CompletedAt - StartedAt`.

---

### audit.PipelineValidationReports

**What it holds:** One row per ingestion batch — the complete data quality validation report. Stores summary counts plus a full JSON blob of gate details.

**Populated by:** Rules Validation Listener (Stage 4) — written after all 3 validation gates are evaluated.

| Column | Type | Description |
|---|---|---|
| `IngestionBatchId` | nvarchar(50) PK | Matches the `audit.IngestionBatches` row |
| `CU_ID` | nvarchar(50) | Credit union identifier |
| `SourceFileName` | nvarchar(500) | Source blob file name |
| `ReportedAt` | datetime | When the report was generated |
| `OverallStatus` | nvarchar(20) | `Passed`, `PartiallyPassed`, `Failed` |
| `AllGatesPassed` | bit | `1` only if all 3 gates passed with zero errors |
| `TotalErrors` | int | Total error count across all 3 gates |
| `TotalWarnings` | int | Total warning count across all 3 gates |
| `Gate1Passed` | bit | Did Gate 1 (Source → Transformed) pass? |
| `Gate1ErrorCount` | int | Error count from Gate 1 checks |
| `Gate2Passed` | bit | Did Gate 2 (Source → ReadyForProd) pass? |
| `Gate2ErrorCount` | int | Error count from Gate 2 business-rule checks |
| `Gate3Passed` | bit | Did Gate 3 (Source → Prod end-to-end) pass? |
| `Gate3ErrorCount` | int | Error count from Gate 3 DB reconciliation |
| `SourceMemberCount` | int | Member count in the raw source file |
| `SourceAccountCount` | int | Account count in the raw source file |
| `SourceLoanCount` | int | Loan count in the raw source file |
| `SourceTransactionCount` | int | Transaction count in the raw source file |
| `ProdMemberCount` | int | Members confirmed written to `cfl.CU_Members` |
| `ProdAccountCount` | int | Accounts confirmed written to `cfl.CU_Accounts` |
| `ProdLoanCount` | int | Loans confirmed written to `cfl.CU_Loans` |
| `ProdTransactionCount` | int | Transactions confirmed written to `cfl.CU_Transactions` |
| `DqBlocked` | int | Records blocked/excluded by DQ consistency checks |
| `DqWarnings` | int | Records that passed but triggered warnings |
| `GateDetailsJson` | nvarchar(max) | Full JSON of all 3 gate results, count gaps, and consistency failures |

**The 3 Validation Gates:**

| Gate | Checks | Failure Action |
|---|---|---|
| **Gate 1** — Source → Transformed | Count reconciliation (source vs transformed), required fields, status codes, date ranges | Blocks affected records |
| **Gate 2** — Source → ReadyForProd | Business rules (credit score ranges, DTI limits, balance checks, referential integrity, duplicate key check) | Blocks affected records; clean records promoted to ReadyForProd |
| **Gate 3** — Source → Prod (end-to-end) | DB count reconciliation after save (source counts must match what landed in `cfl.*`) | Reports errors; pipeline continues |

---

## 5. Schema: `kafka` — Observability & Monitoring

The `kafka` schema tables are auto-created on application startup via `PipelineDbContext.EnsureCreatedAsync()`. They capture real-time pipeline health metrics.

---

### kafka.BatchJourneys

**What it holds:** End-to-end lifecycle tracking for every file processed. One row per `CorrelationId` (one per blob upload). Updated by each of the 5 pipeline stages as they complete.

**Populated by:** All 5 listeners — each stage updates its own timestamp and counts via `KafkaMetricsRepository.UpdateBatchJourneyAsync()`.

| Column | Type | Description |
|---|---|---|
| `Id` | int PK | Auto-increment identity |
| `CorrelationId` | uniqueidentifier | Stable GUID assigned at the Event Grid webhook. Links all 5 stage events for one file. Unique constraint. |
| `BatchId` | uniqueidentifier | BatchId assigned by the Transform stage (null until Transform completes) |
| `CuId` | nvarchar(100) | Credit union identifier |
| `BlobName` | nvarchar(1000) | Original Azure Blob name (e.g. `CreditUnionJson/keystone_full_export_5k.json`) |
| `FinalStatus` | nvarchar(50) | `InProgress` → `Completed` / `Failed` |
| `IngestedAt` | datetimeoffset | Timestamp when Ingestion stage completed |
| `TransformedAt` | datetimeoffset | Timestamp when Transform stage completed |
| `SchemaValidatedAt` | datetimeoffset | Timestamp when Schema Validation stage completed |
| `RulesValidatedAt` | datetimeoffset | Timestamp when Rules Validation stage completed |
| `PublishedAt` | datetimeoffset | Timestamp when Publishing stage completed |
| `RecordsIn` | int | Total records read from source (set by Transform) |
| `RecordsDropped` | int | Records excluded by DQ gates (set by Rules Validation) |
| `RecordsOut` | int | Records successfully persisted (set by Publishing) |
| `TotalDurationMs` | bigint | Wall-clock time from `IngestedAt` → `PublishedAt` in milliseconds |

**Example — healthy run:**
```
CorrelationId : a3f2...
BlobName      : CreditUnionJson/keystone_full_export_5k.json
FinalStatus   : Completed
IngestedAt    : 2026-03-12 09:00:01
TransformedAt : 2026-03-12 09:00:04
SchemaValidatedAt: 2026-03-12 09:00:05
RulesValidatedAt : 2026-03-12 09:00:08
PublishedAt   : 2026-03-12 09:01:42
RecordsIn     : 5000
RecordsDropped: 3
RecordsOut    : 4997
TotalDurationMs: 101000
```

---

### kafka.PipelineStageTimings

**What it holds:** Duration of each individual pipeline stage for each processed message. One row is inserted every time a stage completes (success or failure).

**Populated by:** `KafkaStageListenerBase.OnStageCompletedAsync()` — called automatically after every stage completes, before producing the next event.

| Column | Type | Description |
|---|---|---|
| `Id` | int PK | Auto-increment identity |
| `CorrelationId` | uniqueidentifier | Links back to `kafka.BatchJourneys.CorrelationId` |
| `CuId` | nvarchar(100) | Credit union identifier |
| `StageName` | nvarchar(100) | Stage that completed: `Ingestion`, `Transform`, `SchemaValidation`, `RulesValidation`, `Publishing` |
| `StartedAt` | datetimeoffset | Stage start time |
| `CompletedAt` | datetimeoffset | Stage completion time |
| `DurationMs` | bigint | `CompletedAt - StartedAt` in milliseconds |

**Use case:** Query to find which stage is the bottleneck across multiple pipeline runs.

---

### kafka.TopicOffsets

**What it holds:** Periodic snapshots of each Kafka topic partition's earliest and latest offset. Collected every 60 seconds by `KafkaMetricsCollectorService`.

**Populated by:** `KafkaMetricsCollectorService` — uses Kafka AdminClient to query metadata on a timer.

| Column | Type | Description |
|---|---|---|
| `Id` | int PK | Auto-increment identity |
| `CollectedAt` | datetimeoffset | When this snapshot was taken |
| `TopicName` | nvarchar(300) | Kafka topic name (e.g. `creditunionjson_ingestion_listener`) |
| `PartitionId` | int | Partition number (0-based) |
| `EarliestOffset` | bigint | Oldest message offset available in this partition |
| `LatestOffset` | bigint | Newest message offset (= total messages produced) |

**Use case:** Detect message accumulation (growing `LatestOffset` with unchanged `EarliestOffset` = messages not consumed).

---

### kafka.ConsumerGroupLags

**What it holds:** Periodic snapshots of consumer group lag per topic-partition. Collected every 60 seconds alongside topic offsets.

**Populated by:** `KafkaMetricsCollectorService`.

| Column | Type | Description |
|---|---|---|
| `Id` | int PK | Auto-increment identity |
| `CollectedAt` | datetimeoffset | When this snapshot was taken |
| `GroupId` | nvarchar(300) | Kafka consumer group ID (e.g. `prism-pipeline-creditunionjson-ingestion`) |
| `GroupState` | nvarchar(50) | Consumer group state: `Stable`, `Empty`, `PreparingRebalance` |
| `TopicName` | nvarchar(300) | Kafka topic being consumed |
| `PartitionId` | int | Partition number |
| `CommittedOffset` | bigint | Last offset committed by the consumer group |
| `LatestOffset` | bigint | Latest offset available in the partition |
| `Lag` | bigint | `LatestOffset - CommittedOffset` — messages not yet consumed |

**Use case:** Alert if `Lag > 0` for an extended time = pipeline stuck or crashed.

---

### kafka.DlqEvents

**What it holds:** Records of messages that were routed to a Dead Letter Queue (DLQ) topic after exhausting all retry attempts. Indicates failed/unprocessable messages.

**Populated by:** `DlqMonitorService` — continuously consumes all 5 DLQ topics and inserts a row per DLQ message.

| Column | Type | Description |
|---|---|---|
| `Id` | int PK | Auto-increment identity |
| `TopicName` | nvarchar(300) | The DLQ topic the message landed on (e.g. `creditunionjson_transform_dlq`) |
| `StageName` | nvarchar(100) | Pipeline stage that failed (e.g. `Transform`) |
| `CuId` | nvarchar(100) | Credit union identifier from the message |
| `CorrelationId` | uniqueidentifier | CorrelationId from the failed message (links to `BatchJourneys`) |
| `Payload` | nvarchar(max) | Raw JSON payload of the failed message |
| `OccurredAt` | datetimeoffset | Timestamp when the failure was captured |

**Use case:** Debug why a specific file failed processing — inspect the `Payload` to see the message state at the time of failure.

---

## 6. Schema: `dbo` — Legacy Run Log

These tables were created by the initial EF migration and predate the canonical `cfl.*` schema. They store a flat record of each pipeline run for backward compatibility.

---

### PipelineRunLogs

**What it holds:** One row per pipeline execution. Summary of the run outcome.

| Column | Type | Description |
|---|---|---|
| `Id` | int PK | Auto-increment identity |
| `CreditUnionId` | nvarchar(100) | Credit union identifier |
| `SourceFilePath` | nvarchar(1000) | Path to the source file processed |
| `ProcessedAt` | datetimeoffset | When the pipeline ran |
| `TotalRows` | int | Total rows in the source file |
| `SuccessCount` | int | Rows successfully processed |
| `ErrorCount` | int | Rows that produced errors |
| `IsSuccess` | bit | Overall success flag |
| `CreatedAt` | datetimeoffset | Row creation timestamp (DB default: GETUTCDATE()) |

---

### MemberRecords

**What it holds:** Individual member records from each run — a flat denormalized copy of member data. Child of `PipelineRunLogs`.

| Column | Type | Description |
|---|---|---|
| `Id` | int PK | Auto-increment identity |
| `RunLogId` | int FK | Parent `PipelineRunLogs.Id` (cascade delete) |
| `MemberId` | nvarchar(100) | Member identifier |
| `CreditUnionId` | nvarchar(100) | Credit union identifier |
| `FirstName` | nvarchar(200) | Member first name |
| `LastName` | nvarchar(200) | Member last name |
| `DateOfBirth` | date | Date of birth |
| `SsnLastFour` | nvarchar(10) | Last 4 digits of SSN |
| `Email` | nvarchar(500) | Email address |
| `Phone` | nvarchar(50) | Phone number |
| `AddressLine1` | nvarchar(500) | Address line 1 |
| `AddressLine2` | nvarchar(500) | Address line 2 |
| `AddressCity` | nvarchar(200) | City |
| `AddressState` | nvarchar(10) | State |
| `AddressZipCode` | nvarchar(20) | ZIP code |
| `AddressCountry` | nvarchar(100) | Country |
| `AccountNumber` | nvarchar(100) | Primary account number |
| `LoanBalanceCents` | bigint | Loan balance stored in cents (avoids floating-point drift) |
| `EnrollmentDate` | date | Membership enrollment date |
| `ProcessedAt` | datetimeoffset | When this record was processed |
| `CreatedAt` | datetimeoffset | Row creation timestamp |

---

### PipelineRunErrors

**What it holds:** Field-level errors encountered during a run. Child of `PipelineRunLogs`.

| Column | Type | Description |
|---|---|---|
| `Id` | int PK | Auto-increment identity |
| `RunLogId` | int FK | Parent `PipelineRunLogs.Id` (cascade delete) |
| `RowIndex` | int | Row number in the source file where the error occurred |
| `FieldName` | nvarchar(200) | Field that caused the error (nullable) |
| `Message` | nvarchar(2000) | Error description |
| `Severity` | nvarchar(20) | `Error`, `Warning`, `Info` |
| `RawValue` | nvarchar(1000) | The raw value that failed validation |

---

## 7. End-to-End Data Flow Diagram

```
Azure Blob Storage
  └── CreditUnionJson/keystone_full_export_5k.json
          │
          │  Event Grid BlobCreated webhook → POST /ingestion
          │
          ▼
┌─────────────────────────────────────────────────────────────────────────────┐
│ Stage 1 — IngestionListener                                                 │
│  • Downloads blob to temp file                                              │
│  • Publishes BlobDownloadCompletedEvent to Kafka                            │
│  WRITES: kafka.BatchJourneys (IngestedAt, BlobName, CuId)                  │
│          kafka.PipelineStageTimings (Ingestion, DurationMs)                 │
└───────────────────────────────────┬─────────────────────────────────────────┘
                                    │ Kafka: creditunionjson_transform_listener
                                    ▼
┌─────────────────────────────────────────────────────────────────────────────┐
│ Stage 2 — TransformListener                                                 │
│  • Runs CreditUnionJsonPipeline to parse JSON                                │
│  • Maps source fields → CuMember / CuAccount / CuLoan / CuTransaction      │
│    / CuJointOwner canonical models                                          │
│  • Publishes TransformCompletedEvent                                        │
│  WRITES: kafka.BatchJourneys (TransformedAt, RecordsIn)                     │
│          kafka.PipelineStageTimings (Transform, DurationMs)                 │
└───────────────────────────────────┬─────────────────────────────────────────┘
                                    │ Kafka: creditunionjson_schema_validation_listener
                                    ▼
┌─────────────────────────────────────────────────────────────────────────────┐
│ Stage 3 — SchemaValidationListener                                          │
│  • Runs Gate 1 checks: count reconciliation, required fields, status codes  │
│  • Publishes SchemaValidationPassedEvent (or Failed → DLQ)                  │
│  WRITES: kafka.BatchJourneys (SchemaValidatedAt)                            │
│          kafka.PipelineStageTimings (SchemaValidation, DurationMs)          │
└───────────────────────────────────┬─────────────────────────────────────────┘
                                    │ Kafka: creditunionjson_rules_validation_listener
                                    ▼
┌─────────────────────────────────────────────────────────────────────────────┐
│ Stage 4 — RulesValidationListener                                           │
│  • Runs Gate 2 checks: business rules, referential integrity, duplicates    │
│  • Blocks failing records; promotes clean records to ReadyForProd           │
│  • Writes audit.PipelineValidationReports                                   │
│  • Publishes BusinessRuleValidationPassedEvent                              │
│  WRITES: audit.PipelineValidationReports (Gate1/Gate2 results)              │
│          kafka.BatchJourneys (RulesValidatedAt, RecordsDropped)             │
│          kafka.PipelineStageTimings (RulesValidation, DurationMs)           │
└───────────────────────────────────┬─────────────────────────────────────────┘
                                    │ Kafka: creditunionjson_publishing_listener
                                    ▼
┌─────────────────────────────────────────────────────────────────────────────┐
│ Stage 5 — PublishingListener                                                │
│  • Bulk saves clean records to cfl.* tables                                 │
│  • Queries DB to confirm counts (Gate 3)                                    │
│  • Updates audit.PipelineValidationReports (Gate3 result)                   │
│  • Archives blob → archive/{original-path}                                  │
│  WRITES: cfl.CU_Members                                                     │
│          cfl.CU_Accounts                                                    │
│          cfl.CU_Loans                                                       │
│          cfl.CU_Transactions                                                │
│          cfl.CU_JointOwners                                                 │
│          audit.IngestionBatches                                             │
│          audit.PipelineValidationReports (Gate3 update)                     │
│          kafka.BatchJourneys (PublishedAt, RecordsOut, TotalDurationMs)     │
│          kafka.PipelineStageTimings (Publishing, DurationMs)                │
└─────────────────────────────────────────────────────────────────────────────┘

Background Services (always running):
  KafkaMetricsCollectorService  →  kafka.TopicOffsets + kafka.ConsumerGroupLags (every 60s)
  DlqMonitorService             →  kafka.DlqEvents (on every DLQ message)
```

---

## 8. Kafka Event Reference

These are the C# record types serialized as JSON and published between pipeline stages.

### Blob Events

| Event | Published By | Consumed By | Key Fields |
|---|---|---|---|
| `BlobDiscoveredEvent` | Program.cs webhook | IngestionListener | `CuId`, `BlobUri`, `FileName`, `CorrelationId` |
| `BlobDownloadCompletedEvent` | IngestionListener | TransformListener | `CuId`, `TempFilePath`, `FileExtension`, `CorrelationId`, `OriginalBlobName` |
| `BlobDownloadFailedEvent` | IngestionListener | (terminal) | `CuId`, `BlobUri`, `ErrorMessage`, `AttemptNumber` |

### Transform Events

| Event | Published By | Consumed By | Key Fields |
|---|---|---|---|
| `TransformCompletedEvent` | TransformListener | SchemaValidationListener | `CuId`, `BatchId`, `MemberCount`, `ErrorCount`, `ResultFilePath`, `CorrelationId`, `OriginalBlobName` |
| `MemberTransformFailedEvent` | TransformListener | (terminal) | `CuId`, `BatchId`, `MemberNumber`, `ErrorMessage` |

### Validation Events

| Event | Published By | Consumed By | Key Fields |
|---|---|---|---|
| `SchemaValidationPassedEvent` | SchemaValidationListener | RulesValidationListener | `CuId`, `BatchId`, `ResultFilePath`, `CorrelationId`, `OriginalBlobName` |
| `SchemaValidationFailedEvent` | SchemaValidationListener | (terminal → DLQ) | `CuId`, `BatchId`, `Violations[]` |
| `BusinessRuleValidationPassedEvent` | RulesValidationListener | PublishingListener | `CuId`, `BatchId`, `ResultFilePath`, `ValidationFilePath`, `Warnings[]`, `CorrelationId`, `OriginalBlobName` |
| `BusinessRuleValidationFailedEvent` | RulesValidationListener | (terminal → DLQ) | `CuId`, `BatchId`, `Failures[]` |

### Publishing Events

| Event | Published By | Consumed By | Key Fields |
|---|---|---|---|
| `PublishCompletedEvent` | PublishingListener | (terminal — pipeline done) | `CuId`, `BatchId`, `RecordsPersisted`, `CorrelationId` |
| `PublishFailedEvent` | PublishingListener | (terminal → DLQ) | `CuId`, `BatchId`, `ErrorMessage` |

---

*Document generated: 2026-03-12*
