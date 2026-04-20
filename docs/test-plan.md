# Prism Pipeline — Test Plan & Test Inventory

## Overview

This document describes the testing strategy, test project structure, current test inventory, known failures, and instructions for running the test suite.

---

## Table of Contents

1. [Test Projects](#1-test-projects)
2. [How to Run Tests](#2-how-to-run-tests)
3. [Test Inventory — Core](#3-test-inventory--core)
4. [Test Inventory — CreditUnionJson](#4-test-inventory--creditunionjson)
5. [Known Failures](#5-known-failures)
6. [Testing Strategy](#6-testing-strategy)
7. [Adding Tests for a New Credit Union Pipeline](#7-adding-tests-for-a-new-credit-union-pipeline)

---

## 1. Test Projects

| Project | Path | Focus |
|---|---|---|
| `Prism.Pipeline.Core.Tests` | `tests/Prism.Pipeline.Core.Tests/` | Shared readers, factories, utilities, models |
| `Prism.Pipeline.CreditUnionJson.Tests` | `tests/Prism.Pipeline.CreditUnionJson.Tests/` | Keystone JSON pipeline mappers + end-to-end pipeline |

**Framework:** xUnit 2.9.2
**Assertions:** FluentAssertions 6.12.2
**Mocking:** Moq 4.20.72
**Target:** .NET 8

---

## 2. How to Run Tests

### Run all tests
```bash
dotnet test
```

### Run a specific project
```bash
dotnet test tests/Prism.Pipeline.Core.Tests/
dotnet test tests/Prism.Pipeline.CreditUnionJson.Tests/
```

### Run with detailed output
```bash
dotnet test --verbosity normal
```

### Run with code coverage
```bash
dotnet test --collect:"XPlat Code Coverage"
```

### Run a single test by name (filter)
```bash
dotnet test --filter "FullyQualifiedName~ParseDollarsToCents"
```

---

## 3. Test Inventory — Core

**Total: 44 tests (44 passing)**

### `Models/PipelineResultTests.cs`
| Test | Status |
|---|---|
| `Success_SetsIsSuccessTrue` | PASS |
| `Success_SetsMetadata` | PASS |
| `Failure_HasNoRecords_AndIsSuccessFalse` | PASS |
| `Partial_WithErrors_IsSuccessFalse` | PASS |
| `TotalRows_EqualsRecordsPlusErrors` | PASS |
| `ProcessedAt_IsApproximatelyUtcNow` | PASS |

### `Readers/FileReaderFactoryTests.cs`
| Test | Status |
|---|---|
| `GetReader_KnownExtension_ReturnsReader` (file.csv, file.CSV, file.json, file.JSON, file.xml, file.xls, file.xlsx) | PASS (7 cases) |
| `IsSupported_ReturnsCorrectResult` (.csv, .xlsx, .pdf) | PASS (3 cases) |
| `GetReader_UnknownExtension_ThrowsUnsupportedFileFormatException` | PASS |

### `Readers/CsvFileReaderTests.cs`
| Test | Status |
|---|---|
| `SupportedExtensions_ContainsCsv` | PASS |
| `ReadAsync_FileNotFound_ThrowsFileNotFoundException` | PASS |
| `ReadAsync_WrongExtension_ThrowsUnsupportedFileFormatException` | PASS |
| `ReadAsync_ValidCsvFile_ReturnsAllRows` | PASS |
| `ReadAsync_ValidCsvFile_MapsHeadersCorrectly` | PASS |

### `Readers/JsonFileReaderTests.cs`
| Test | Status |
|---|---|
| `ReadAsync_InlineArray_ReturnsRecords` | PASS |
| `ReadAsync_ValidJsonFile_ReturnsAllRows` | PASS |
| `ReadAsync_ValidJsonFile_MapsFieldsCorrectly` | PASS |

### `Readers/XmlFileReaderTests.cs`
| Test | Status |
|---|---|
| `ReadAsync_ValidXmlFile_ReturnsAllRows` | PASS |
| `ReadAsync_ValidXmlFile_MapsFieldsCorrectly` | PASS |

### `Utilities/PipelineParsingHelpersTests.cs`
| Test | Status |
|---|---|
| `ParseDate_BlankOrNull_ReturnsNull` (3 cases) | PASS |
| `ParseDate_ValidExactFormat_ReturnsDate` | PASS |
| `ParseDate_SecondFormatMatches_ReturnsDate` | PASS |
| `ParseDate_FallbackParsing_WorksForIsoDate` | PASS |
| `ParseDate_UnparsableValue_ReturnsNull` | PASS |
| `ParseDate_ValueWithLeadingTrailingSpaces_Trimmed` | PASS |
| `ParseDollarsToCents_BlankOrNull_ReturnsNull` (3 cases) | PASS |
| `ParseDollarsToCents_WholeNumber_ReturnsCents` | PASS |
| `ParseDollarsToCents_DecimalAmount_RoundsCorrectly` | PASS |
| `ParseDollarsToCents_HalfCentRoundsAwayFromZero` | PASS |
| `ParseDollarsToCents_NegativeValue_ReturnsNegativeCents` | PASS |
| `ParseDollarsToCents_NonNumericString_ReturnsNull` | PASS |
| `ParseDollarsToCents_DollarSignAndCommas_Stripped` | PASS |

---

## 4. Test Inventory — CreditUnionJson

**Total: 94 tests (94 passing)**

### `Mappers/KeystoneMemberMapperTests.cs`
Tests that `KeystoneMemberMapper` correctly maps JSON source fields onto `MemberRecord`: name fields, date of birth, SSN, address, enrollment date, `ProcessedAt` population, and null/blank handling.

### `Mappers/KeystoneAccountMapperTests.cs`
Tests that `KeystoneAccountMapper` maps account numbers, balances (dollars → cents conversion), and `CreditUnionId` propagation.

### `Mappers/KeystoneLoanMapperTests.cs`
Tests that `KeystoneLoanMapper` maps loan balances, loan types, and open/close dates.

### `Mappers/KeystoneTransactionMapperTests.cs`
Tests that `KeystoneTransactionMapper` maps transaction amounts, types, posted dates, and descriptions.

### `CreditUnionJsonPipelineTests.cs`
| Test | Status |
|---|---|
| `CreditUnionId_ReturnsCorrectId` | PASS |
| `ProcessFileAsync_ValidExport_ReturnsMappedMembers` | PASS |
| `ProcessFileAsync_EmptyMemberList_ReturnsSuccessWithZeroCounts` | PASS |
| `ProcessFileAsync_JointOwners_CreatesOneRecordPerMemberPerShare` | PASS |

---

## 5. Known Failures

No known failures. All 44 Core tests and 94 CreditUnionJson tests pass.

**Previously failing (resolved 2026-03-13):** 6 integration reader tests (`CsvFileReaderTests`, `JsonFileReaderTests`, `XmlFileReaderTests`) were failing because `sample-data/CREDIT_UNION_A/` did not exist. The `.csproj` links that directory into `TestData/` at build output via `CopyToOutputDirectory`, so the fix was creating the sample data files:

```
sample-data/CREDIT_UNION_A/members.csv   (5 data rows)
sample-data/CREDIT_UNION_A/members.json  (2 members, flat array)
sample-data/CREDIT_UNION_A/members.xml   (2 <Member> elements under <Members>)
```

---

## 6. Testing Strategy

### Unit tests
- **Mappers** (`IDataMapper<TSource, TCanonical>`) are pure functions — no I/O — and are tested in full isolation with hand-crafted source objects.
- **Parsing utilities** (`PipelineParsingHelpers`) are tested exhaustively including edge cases (nulls, blanks, currency symbols, rounding).
- **Model factories** (`PipelineResult`) verify state transitions and computed properties.

### Integration / reader tests
- Reader tests (`CsvFileReaderTests`, `JsonFileReaderTests`, `XmlFileReaderTests`) read real files from `TestData/` to validate end-to-end parsing behaviour.
- Pipeline tests (`CreditUnionJsonPipelineTests`) exercise the full pipeline pipeline against an in-memory JSON payload.

### What is NOT tested (out of scope for unit tests)
- Kafka producer/consumer wiring — covered by local Docker integration environment.
- Azure SQL persistence — covered by deployment integration tests.
- File inbox polling — manual / smoke tested via the Runner console app.

---

## 7. Adding Tests for a New Credit Union Pipeline

When creating a new pipeline (e.g. `Prism.Pipeline.CreditUnionB`), create a matching test project `Prism.Pipeline.CreditUnionB.Tests` and include the following:

1. **Mapper tests** — one test class per mapper (`MemberMapper`, `AccountMapper`, `LoanMapper`, `TransactionMapper`).  Cover:
   - Happy-path field mapping
   - Null / blank source fields → null target fields
   - Dollar-to-cents conversion via `PipelineParsingHelpers`
   - Date parsing with the CU's expected format(s)

2. **Pipeline end-to-end test** — one `CreditUnionBPipelineTests` class. Cover:
   - `CreditUnionId` property returns correct constant
   - `ProcessFileAsync` with a valid sample export returns expected record count
   - `ProcessFileAsync` with an empty file returns `Success` with zero counts
   - Any CU-specific business rules (e.g. joint owners, multiple account types)

3. **Test data** — place sample files under `TestData/<CREDIT_UNION_B>/` and add `CopyToOutputDirectory` to the `.csproj`.
