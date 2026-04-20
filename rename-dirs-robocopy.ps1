$root = 'd:\Truestage\Git\Trustage-git\Prism'

$pairs = @(
    @('src\TruStage.Adaptor.AlphaCccu',       'src\Prism.Pipeline.AlphaCccu'),
    @('src\TruStage.Adaptor.Core',            'src\Prism.Pipeline.Core'),
    @('src\TruStage.Adaptor.CreditUnionJson', 'src\Prism.Pipeline.CreditUnionJson'),
    @('src\TruStage.Adaptor.DELTA_CU',        'src\Prism.Pipeline.DELTA_CU'),
    @('src\TruStage.Adaptor.Kafka',           'src\Prism.Pipeline.Kafka'),
    @('src\TruStage.Adaptor.Listeners',       'src\Prism.Pipeline.Listeners'),
    @('src\TruStage.Adaptor.Messaging',       'src\Prism.Pipeline.Messaging'),
    @('src\TruStage.Adaptor.Persistence',     'src\Prism.Pipeline.Persistence'),
    @('src\TruStage.Adaptor.Runner',          'src\Prism.Pipeline.Runner'),
    @('tests\TruStage.Adaptor.AlphaCccu.Tests',       'tests\Prism.Pipeline.AlphaCccu.Tests'),
    @('tests\TruStage.Adaptor.Core.Tests',            'tests\Prism.Pipeline.Core.Tests'),
    @('tests\TruStage.Adaptor.CreditUnionJson.Tests', 'tests\Prism.Pipeline.CreditUnionJson.Tests'),
    @('tests\TruStage.Adaptor.DELTA_CU.Tests',        'tests\Prism.Pipeline.DELTA_CU.Tests'),
    @('tests\TruStage.Adaptor.OmegaFcu.Tests',        'tests\Prism.Pipeline.OmegaFcu.Tests')
)

foreach ($pair in $pairs) {
    $src = Join-Path $root $pair[0]
    $dst = Join-Path $root $pair[1]
    if (-not (Test-Path $src)) { Write-Host "SKIP: $($pair[0])"; continue }

    Write-Host "Copying: $($pair[0]) -> $($pair[1])..."
    # /E = copy subdirs including empty, /COPYALL = all file attributes
    # /R:0 /W:0 = no retries (skip locked files)
    robocopy "$src" "$dst" /E /COPYALL /R:0 /W:0 /NP /NFL /NDL | Out-Null

    if (Test-Path $dst) {
        Write-Host "  Copy OK. Removing old: $($pair[0])"
        Remove-Item $src -Recurse -Force -ErrorAction SilentlyContinue
        if (Test-Path $src) {
            Write-Host "  WARNING: Could not fully remove $($pair[0]) (some files locked)"
        } else {
            Write-Host "  Old dir removed OK."
        }
    } else {
        Write-Host "  FAIL: copy did not produce $dst"
    }
}
Write-Host "Done."
