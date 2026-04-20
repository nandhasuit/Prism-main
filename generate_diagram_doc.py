from docx import Document
from docx.shared import Pt, RGBColor, Inches, Cm
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.enum.table import WD_TABLE_ALIGNMENT
from docx.oxml.ns import qn
from docx.oxml import OxmlElement
import copy

doc = Document()

# ── Page margins ──────────────────────────────────────────────────────────────
for section in doc.sections:
    section.top_margin    = Cm(1.8)
    section.bottom_margin = Cm(1.8)
    section.left_margin   = Cm(2.0)
    section.right_margin  = Cm(2.0)

# ── Helpers ───────────────────────────────────────────────────────────────────
def set_cell_bg(cell, hex_color):
    tc   = cell._tc
    tcPr = tc.get_or_add_tcPr()
    shd  = OxmlElement('w:shd')
    shd.set(qn('w:val'),   'clear')
    shd.set(qn('w:color'), 'auto')
    shd.set(qn('w:fill'),  hex_color)
    tcPr.append(shd)

def set_cell_border(cell, edges=('top','bottom','left','right'), color='CCCCCC', size='4'):
    tc   = cell._tc
    tcPr = tc.get_or_add_tcPr()
    tcBorders = OxmlElement('w:tcBorders')
    for edge in edges:
        el = OxmlElement(f'w:{edge}')
        el.set(qn('w:val'),   'single')
        el.set(qn('w:sz'),    size)
        el.set(qn('w:space'), '0')
        el.set(qn('w:color'), color)
        tcBorders.append(el)
    tcPr.append(tcBorders)

def heading(text, level=1, color='1F3864'):
    p  = doc.add_paragraph()
    p.paragraph_format.space_before = Pt(14 if level == 1 else 8)
    p.paragraph_format.space_after  = Pt(4)
    run = p.add_run(text)
    run.bold      = True
    run.font.size = Pt(16 if level == 1 else 13)
    run.font.color.rgb = RGBColor.from_string(color)
    return p

def subheading(text, color='2E74B5'):
    p   = doc.add_paragraph()
    p.paragraph_format.space_before = Pt(10)
    p.paragraph_format.space_after  = Pt(2)
    run = p.add_run(text)
    run.bold      = True
    run.font.size = Pt(11)
    run.font.color.rgb = RGBColor.from_string(color)

def body(text, indent=0):
    p = doc.add_paragraph()
    p.paragraph_format.left_indent  = Cm(indent * 0.6)
    p.paragraph_format.space_before = Pt(0)
    p.paragraph_format.space_after  = Pt(3)
    run = p.add_run(text)
    run.font.size = Pt(10)
    return p

def mono(text, indent=0, color='1F3864'):
    p  = doc.add_paragraph()
    p.paragraph_format.left_indent  = Cm(indent * 0.5)
    p.paragraph_format.space_before = Pt(0)
    p.paragraph_format.space_after  = Pt(1)
    run = p.add_run(text)
    run.font.name = 'Courier New'
    run.font.size = Pt(9)
    run.font.color.rgb = RGBColor.from_string(color)
    return p

def hr():
    p = doc.add_paragraph()
    pPr = p._p.get_or_add_pPr()
    pBdr = OxmlElement('w:pBdr')
    bottom = OxmlElement('w:bottom')
    bottom.set(qn('w:val'),   'single')
    bottom.set(qn('w:sz'),    '6')
    bottom.set(qn('w:space'), '1')
    bottom.set(qn('w:color'), '2E74B5')
    pBdr.append(bottom)
    pPr.append(pBdr)

def styled_table(headers, rows, header_bg='2E74B5', alt_bg='EBF3FB'):
    col_count = len(headers)
    tbl = doc.add_table(rows=1 + len(rows), cols=col_count)
    tbl.style = 'Table Grid'
    tbl.alignment = WD_TABLE_ALIGNMENT.CENTER

    # Header row
    hdr_cells = tbl.rows[0].cells
    for i, h in enumerate(headers):
        hdr_cells[i].text = h
        hdr_cells[i].paragraphs[0].runs[0].bold = True
        hdr_cells[i].paragraphs[0].runs[0].font.size = Pt(10)
        hdr_cells[i].paragraphs[0].runs[0].font.color.rgb = RGBColor(0xFF, 0xFF, 0xFF)
        hdr_cells[i].paragraphs[0].alignment = WD_ALIGN_PARAGRAPH.CENTER
        set_cell_bg(hdr_cells[i], header_bg)

    # Data rows
    for ri, row_data in enumerate(rows):
        data_cells = tbl.rows[ri + 1].cells
        bg = alt_bg if ri % 2 == 0 else 'FFFFFF'
        for ci, val in enumerate(row_data):
            data_cells[ci].text = val
            data_cells[ci].paragraphs[0].runs[0].font.size = Pt(9)
            set_cell_bg(data_cells[ci], bg)
    doc.add_paragraph()
    return tbl

def box_block(lines, bg='F0F4FA', border_color='2E74B5'):
    """Render a list of text lines inside a single-cell shaded table (code/diagram block)."""
    tbl = doc.add_table(rows=1, cols=1)
    tbl.style = 'Table Grid'
    cell = tbl.rows[0].cells[0]
    set_cell_bg(cell, bg)
    set_cell_border(cell, color=border_color, size='6')
    cell.paragraphs[0]._p.getparent().remove(cell.paragraphs[0]._p)  # clear default para
    for line in lines:
        p   = cell.add_paragraph()
        p.paragraph_format.space_before = Pt(0)
        p.paragraph_format.space_after  = Pt(0)
        run = p.add_run(line)
        run.font.name = 'Courier New'
        run.font.size = Pt(8.5)
        run.font.color.rgb = RGBColor.from_string('1F3864')
    doc.add_paragraph()

# ══════════════════════════════════════════════════════════════════════════════
# TITLE PAGE
# ══════════════════════════════════════════════════════════════════════════════
p = doc.add_paragraph()
p.alignment = WD_ALIGN_PARAGRAPH.CENTER
p.paragraph_format.space_before = Pt(40)
run = p.add_run('TruStage Adaptor POC')
run.bold      = True
run.font.size = Pt(26)
run.font.color.rgb = RGBColor.from_string('1F3864')

p2 = doc.add_paragraph()
p2.alignment = WD_ALIGN_PARAGRAPH.CENTER
run2 = p2.add_run('Architecture & Repository Diagram')
run2.font.size = Pt(16)
run2.font.color.rgb = RGBColor.from_string('2E74B5')

doc.add_paragraph()
p3 = doc.add_paragraph()
p3.alignment = WD_ALIGN_PARAGRAPH.CENTER
run3 = p3.add_run('19 source projects  •  10 test projects  •  5 pipeline stages  •  5 active CUs  •  50 Kafka topics')
run3.font.size = Pt(10)
run3.font.color.rgb = RGBColor.from_string('595959')

doc.add_page_break()

# ══════════════════════════════════════════════════════════════════════════════
# 1. PIPELINE DATA FLOW
# ══════════════════════════════════════════════════════════════════════════════
heading('1. Pipeline Data Flow')
hr()
body('Files arrive in Azure Blob Storage and flow through five Kafka-connected microservice stages before being written to Azure SQL Server.')
doc.add_paragraph()

box_block([
    '  ┌──────────────────────────────────────────────────────────────────────┐',
    '  │                         AZURE CLOUD                                  │',
    '  │  Azure Blob Storage ──▶ Azure Event Grid (BlobCreated)               │',
    '  │  {CuId}/                POST /webhooks/blob-events                   │',
    '  │  pipeline-temp/{corId}/ ◀──────────────────────────────────────────  │',
    '  └──────────────────────────────────────────────────────────────────────┘',
    '',
    '         ┌───────────────────────────────────────────────┐',
    '         │           Webhook Service (entry point)        │',
    '         │  Layer 1: in-memory event-ID cache (10-min TTL)│',
    '         │  Layer 2: kafka.WebhookEvents DB (30-min TTL)  │',
    '         └────────────────────┬──────────────────────────┘',
    '                              │ BlobDownloadCompletedEvent',
    '         ┌────────────────────▼──────────────────────────┐',
    '         │     {cuId}_ingestion_listener                  │',
    '         └────────────────────┬──────────────────────────┘',
    '                              │',
    '         ┌────────────────────▼──────────────────────────┐',
    '         │  Stage 1 — Ingestion Listener                  │',
    '         │  BlobPollerService (30s poll, 2hr in-mem dedup)│',
    '         └────────────────────┬──────────────────────────┘',
    '                              │ IngestionCompletedEvent',
    '         ┌────────────────────▼──────────────────────────┐',
    '         │     {cuId}_transform_listener                  │',
    '         └────────────────────┬──────────────────────────┘',
    '                              │',
    '         ┌────────────────────▼──────────────────────────┐',
    '         │  Stage 2 — Transform                           │',
    '         │  Resolves ICanonicalAdapter by CreditUnionId   │',
    '         │  ┌──────────────────────────────────────────┐  │',
    '         │  │ CreditUnionJson  (JSON)                  │  │',
    '         │  │ AlphaCccu        (XLSX / EPPlus)         │  │',
    '         │  │ SIGMA_CCCU       (CSV)                   │  │',
    '         │  │ DELTA_CU         (CSV)                   │  │',
    '         │  │ OMEGA_FCU        (CSV)                   │  │',
    '         │  └──────────────────────────────────────────┘  │',
    '         └────────────────────┬──────────────────────────┘',
    '                              │ TransformCompletedEvent',
    '         ┌────────────────────▼──────────────────────────┐',
    '         │     {cuId}_schema_validation_listener          │',
    '         └────────────────────┬──────────────────────────┘',
    '                              │',
    '         ┌────────────────────▼──────────────────────────┐',
    '         │  Stage 3 — Schema Validation  [Gate 1]         │──▶ DLQ',
    '         │  Structural check — halts entire batch on fail  │',
    '         └────────────────────┬──────────────────────────┘',
    '                              │ SchemaValidationCompletedEvent',
    '         ┌────────────────────▼──────────────────────────┐',
    '         │     {cuId}_rules_validation_listener           │',
    '         └────────────────────┬──────────────────────────┘',
    '                              │',
    '         ┌────────────────────▼──────────────────────────┐',
    '         │  Stage 4 — Rules Validation   [Gate 2]         │──▶ DLQ',
    '         │  Business rules — strips bad records, continues │',
    '         └────────────────────┬──────────────────────────┘',
    '                              │ RulesValidationCompletedEvent',
    '         ┌────────────────────▼──────────────────────────┐',
    '         │     {cuId}_publishing_listener                 │',
    '         └────────────────────┬──────────────────────────┘',
    '                              │',
    '         ┌────────────────────▼──────────────────────────┐',
    '         │  Stage 5 — Publishing          [Gate 3]        │──▶ DLQ',
    '         │  Writes to Azure SQL Server (cfl.* / audit.*)  │',
    '         │  Reconciliation — logs error, marks partial     │',
    '         └───────────────────────────────────────────────┘',
])

# ══════════════════════════════════════════════════════════════════════════════
# 2. PROJECT DEPENDENCY MAP
# ══════════════════════════════════════════════════════════════════════════════
heading('2. Project Dependency Map')
hr()

box_block([
    '  ┌─────────────────────────────────────────────────────────────────┐',
    '  │                     CORE LIBRARIES (shared)                      │',
    '  │                                                                  │',
    '  │  TruStage.Adaptor.Core            TruStage.Adaptor.Kafka         │',
    '  │  ├── ICanonicalAdapter            ├── IKafkaProducer             │',
    '  │  ├── IFileReader / IFileStreamProvider  ├── IKafkaConsumer        │',
    '  │  └── IBlobStorageService          └── ITopicNamingService        │',
    '  │                                                                  │',
    '  │  TruStage.Adaptor.Messaging       TruStage.Adaptor.Persistence   │',
    '  │  ├── BlobEvents                   ├── AdaptorDbContext            │',
    '  │  ├── TransformEvents              ├── 21 entity types             │',
    '  │  ├── ValidationEvents             └── Repositories               │',
    '  │  └── PipelineEvents                                              │',
    '  │                                                                  │',
    '  │  TruStage.Adaptor.Listeners                                      │',
    '  │  └── KafkaStageListenerBase<TIn,TOut>                            │',
    '  │      (retry · DLQ routing · offset commit — all in base class)   │',
    '  └────────────────────────┬────────────────────────────────────────┘',
    '                           │ referenced by',
    '         ┌─────────────────┼──────────────────────────┐',
    '         ▼                 ▼                          ▼',
    '  ┌────────────┐  ┌──────────────────────┐  ┌──────────────────┐',
    '  │  ADAPTERS  │  │   STAGE SERVICES     │  │ RUNNER (dev)     │',
    '  │            │  │                      │  │                  │',
    '  │ CreditUnion│◀─│ Service.Transform    │  │ All stages +     │',
    '  │   Json     │  │  (only service that  │  │ all adapters     │',
    '  │ AlphaCccu  │  │   refs adapters)     │  │ in one process   │',
    '  │ SIGMA_CCCU │  │ Service.Webhook      │  │ (local/dev only) │',
    '  │ DELTA_CU   │  │ Service.Ingestion    │  └──────────────────┘',
    '  │ OMEGA_FCU  │  │ Service.SchemaValid  │',
    '  └────────────┘  │ Service.RulesValid   │',
    '                  │ Service.Publishing   │',
    '                  │ Service.Observability│',
    '                  └──────────────────────┘',
])

# ══════════════════════════════════════════════════════════════════════════════
# 3. ALL PROJECTS TABLE
# ══════════════════════════════════════════════════════════════════════════════
heading('3. All Source Projects (19 Total)')
hr()

styled_table(
    ['#', 'Project', 'Type', 'Purpose'],
    [
        ['1',  'TruStage.Adaptor.Core',                    'Library',  'File I/O, ICanonicalAdapter, validation contracts'],
        ['2',  'TruStage.Adaptor.Kafka',                   'Library',  'Kafka producer/consumer abstraction, topic naming'],
        ['3',  'TruStage.Adaptor.Listeners',               'Library',  'KafkaStageListenerBase — retry, DLQ, offset commit'],
        ['4',  'TruStage.Adaptor.Messaging',               'Library',  'Kafka event types (Blob, Transform, Validation…)'],
        ['5',  'TruStage.Adaptor.Persistence',             'Library',  'EF Core DbContext, 21 entity types, repositories'],
        ['6',  'TruStage.Adaptor.Validation',              'Library',  'Validation orchestration (planned)'],
        ['7',  'TruStage.Adaptor.CreditUnionJson',         'Adapter',  'Reference JSON adapter'],
        ['8',  'TruStage.Adaptor.AlphaCccu',               'Adapter',  'Excel/XLSX multi-sheet adapter (EPPlus)'],
        ['9',  'TruStage.Adaptor.SIGMA_CCCU',              'Adapter',  'CSV adapter'],
        ['10', 'TruStage.Adaptor.DELTA_CU',                'Adapter',  'CSV adapter'],
        ['11', 'TruStage.Adaptor.OmegaFcu',                'Adapter',  'CSV adapter'],
        ['12', 'TruStage.Adaptor.Service.Webhook',         'Service',  'Event Grid entry point, Layer 1+2 dedup'],
        ['13', 'TruStage.Adaptor.Service.Ingestion',       'Service',  'Stage 1 — Blob download, BlobPoller'],
        ['14', 'TruStage.Adaptor.Service.Transform',       'Service',  'Stage 2 — Calls ICanonicalAdapter per CU'],
        ['15', 'TruStage.Adaptor.Service.SchemaValidation','Service',  'Stage 3 — Gate 1 (structural validation)'],
        ['16', 'TruStage.Adaptor.Service.RulesValidation', 'Service',  'Stage 4 — Gate 2 (business rules)'],
        ['17', 'TruStage.Adaptor.Service.Publishing',      'Service',  'Stage 5 — Gate 3 (write to Azure SQL)'],
        ['18', 'TruStage.Adaptor.Service.Observability',   'Service',  'Kafka metrics, DLQ monitoring, telemetry'],
        ['19', 'TruStage.Adaptor.Runner',                  'Console',  'Local monolith — all stages in one process'],
    ]
)

# ══════════════════════════════════════════════════════════════════════════════
# 4. KAFKA TOPICS
# ══════════════════════════════════════════════════════════════════════════════
heading('4. Kafka Topics (10 per CU × 5 CUs = 50 Total)')
hr()

styled_table(
    ['Listener topic', 'DLQ topic', 'Stage'],
    [
        ['{cuId_lower}_ingestion_listener',             '{cuId_lower}_ingestion_dlq',             'Stage 1 — Ingestion'],
        ['{cuId_lower}_transform_listener',             '{cuId_lower}_transform_dlq',             'Stage 2 — Transform'],
        ['{cuId_lower}_schema_validation_listener',     '{cuId_lower}_schema_validation_dlq',     'Stage 3 — Schema Validation'],
        ['{cuId_lower}_rules_validation_listener',      '{cuId_lower}_rules_validation_dlq',      'Stage 4 — Rules Validation'],
        ['{cuId_lower}_publishing_listener',            '{cuId_lower}_publishing_dlq',            'Stage 5 — Publishing'],
    ]
)

subheading('Active Credit Unions')
styled_table(
    ['CuId', 'Format', 'Adapter class', 'DI method'],
    [
        ['CreditUnionJson', 'JSON',  'CreditUnionJsonAdapter', 'AddCreditUnionJson()'],
        ['ALPHA_CCCU',      'XLSX',  'AlphaCccuAdapter',       'AddAlphaCccu()'],
        ['SIGMA_CCCU',      'CSV',   'SigmaCccuAdapter',       'AddSigmaCccu()'],
        ['DELTA_CU',        'CSV',   'DeltaCuAdapter',         'AddDeltaCu()'],
        ['OMEGA_FCU',       'CSV',   'OmegaFcuAdapter',        'AddOmegaFcu()'],
    ]
)

# ══════════════════════════════════════════════════════════════════════════════
# 5. KUBERNETES LAYOUT
# ══════════════════════════════════════════════════════════════════════════════
heading('5. Kubernetes Deployment Layout (AKS — namespace: trustage)')
hr()

box_block([
    '  ┌──────────────────────────────────────────────────────────────────┐',
    '  │  DEPLOYMENTS                                                      │',
    '  │  ├── trustage-webhook           (port 8080, Ingress NGINX)       │',
    '  │  ├── trustage-ingestion         (BlobPoller + IngestionListener) │',
    '  │  ├── trustage-transform         (all 5 adapters registered)      │',
    '  │  ├── trustage-schema-validation (resources.limits.memory: 1Gi)  │',
    '  │  ├── trustage-rules-validation  (resources.limits.memory: 1Gi)  │',
    '  │  ├── trustage-publishing        (resources.limits.memory: 1Gi)  │',
    '  │  └── trustage-observability     (metrics, DLQ monitor)          │',
    '  │                                                                   │',
    '  │  STATEFULSETS                                                     │',
    '  │  └── kafka  (3 replicas, port 9092)                              │',
    '  │                                                                   │',
    '  │  JOBS (one-time)                                                  │',
    '  │  ├── topic-provisioner  → creates 50 Kafka topics                │',
    '  │  └── db-migrate         → runs EF Core migrations                │',
    '  │                                                                   │',
    '  │  CONFIGURATION                                                    │',
    '  │  ├── configmap.yaml  → Kafka bootstrap, PIPELINE__ACTIVECUIDS__* │',
    '  │  └── secret.yaml     → connection strings, API keys (CI/CD)      │',
    '  └──────────────────────────────────────────────────────────────────┘',
])

styled_table(
    ['Stage', 'Deployment', 'Dockerfile', 'Consumer group suffix'],
    [
        ['1 — Ingestion',         'trustage-ingestion',         'Dockerfile.ingestion',         '-ingestion'],
        ['2 — Transform',         'trustage-transform',         'Dockerfile.transform',         '-transform'],
        ['3 — Schema Validation', 'trustage-schema-validation', 'Dockerfile.schema-validation', '-schema'],
        ['4 — Rules Validation',  'trustage-rules-validation',  'Dockerfile.rules-validation',  '-rules'],
        ['5 — Publishing',        'trustage-publishing',        'Dockerfile.publishing',        '-publishing'],
    ]
)

# ══════════════════════════════════════════════════════════════════════════════
# 6. DEDUP & IDEMPOTENCY
# ══════════════════════════════════════════════════════════════════════════════
heading('6. Dedup Layers & Idempotency')
hr()

box_block([
    '  EVENT GRID RETRY → Webhook Service',
    '  ├── Layer 1 — in-memory event-ID cache (10-min TTL)',
    '  │   Suppresses same-event retries within a pod lifetime.',
    '  └── Layer 2 — kafka.WebhookEvents DB table (30-min TTL)',
    '      Survives pod restarts; guards against Event Grid backlog floods.',
    '',
    '  BLOB POLLER → Ingestion Service',
    '  └── ConcurrentDictionary<blobName, DateTimeOffset>  (2-hr TTL)',
    '      Each blob queued once per pod lifetime.',
    '      Safe to re-queue on restart — TransactionId is SHA-256 deterministic:',
    '        raw = "{cuId}|{accountId}|{postedDate}|{amount}|{seqNo}"',
    '        transactionId = SHA256(raw)[..24].ToLowerInvariant()',
])

# ══════════════════════════════════════════════════════════════════════════════
# 7. VALIDATION GATES
# ══════════════════════════════════════════════════════════════════════════════
heading('7. Validation Gates')
hr()

styled_table(
    ['Gate', 'Stage', 'On failure', 'Downstream impact'],
    [
        ['Gate 1 — Structural', 'Schema Validation', 'Halt entire batch → DLQ', 'No records written'],
        ['Gate 2 — Business rules', 'Rules Validation', 'Strip bad records, batch continues', 'Clean records written'],
        ['Gate 3 — Reconciliation', 'Publishing', 'Log error, mark report partial', 'Data already saved'],
    ]
)

body('Note: If Transform error rate exceeds BatchAbortThresholdPercent (default 20%), the entire batch is aborted before Stage 3.')

# ══════════════════════════════════════════════════════════════════════════════
# 8. INFRASTRUCTURE FILES CHANGED PER NEW CU
# ══════════════════════════════════════════════════════════════════════════════
heading('8. Files Changed When Onboarding a New Credit Union')
hr()

styled_table(
    ['File', 'Change required'],
    [
        ['src/TruStage.Adaptor.{CuId}/',                         'New adapter project (ICanonicalAdapter implementation)'],
        ['src/.../Service.Transform/*.csproj',                   'Add <ProjectReference> to new adapter'],
        ['src/.../Service.Transform/Program.cs',                 'Add builder.Services.Add{CuId}(...)'],
        ['src/.../Runner/*.csproj',                              'Add <ProjectReference> to new adapter'],
        ['src/.../Runner/Program.cs',                            'Add builder.Services.Add{CuId}(...)'],
        ['k8s/dockerfiles/Dockerfile.transform',                 'Add COPY line for new adapter .csproj'],
        ['k8s/configmap.yaml',                                   'Add PIPELINE__ACTIVECUIDS__N: "{CuId}"'],
        ['k8s/jobs/topic-provisioner-job.yaml',                  'Add 10 Kafka topics to for-loop'],
        ['tests/TruStage.Adaptor.{CuId}.Tests/',                 'New test project (adapter + mapper + DI tests)'],
    ]
)

# ══════════════════════════════════════════════════════════════════════════════
# 9. TEST PROJECTS
# ══════════════════════════════════════════════════════════════════════════════
heading('9. Test Projects (10 Total — xUnit + Moq + FluentAssertions)')
hr()

styled_table(
    ['Test project', 'Tests'],
    [
        ['TruStage.Adaptor.Core.Tests',             'File readers, adapters, validation, utilities'],
        ['TruStage.Adaptor.Kafka.Tests',            'Kafka producer/consumer, configuration'],
        ['TruStage.Adaptor.Listeners.Tests',        'KafkaStageListenerBase behaviour'],
        ['TruStage.Adaptor.Messaging.Tests',        'Event serialisation/deserialisation'],
        ['TruStage.Adaptor.Persistence.Tests',      'EF Core repositories (real DB — no mocks)'],
        ['TruStage.Adaptor.CreditUnionJson.Tests',  'JSON adapter, mappers, DI extensions'],
        ['TruStage.Adaptor.AlphaCccu.Tests',        'XLSX adapter, helpers, mappers, DI extensions'],
        ['TruStage.Adaptor.SIGMA_CCCU.Tests',       'CSV adapter, mappers, DI extensions'],
        ['TruStage.Adaptor.DELTA_CU.Tests',         'CSV adapter, mappers, DI extensions'],
        ['TruStage.Adaptor.OmegaFcu.Tests',         'CSV adapter, mappers, DI extensions'],
    ]
)

# ── Save ──────────────────────────────────────────────────────────────────────
out = r'D:\Truestage\Git\Trustage-git\TruStage_Adaptor_POC\TruStage_Architecture_Diagram.docx'
doc.save(out)
print(f'Saved: {out}')
