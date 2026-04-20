$root = 'd:\Truestage\Git\Trustage-git\Prism'

$pairs = @(
    # src dirs
    @('src\TruStage.Adaptor.AlphaCccu',       'src\Prism.Pipeline.AlphaCccu'),
    @('src\TruStage.Adaptor.Core',            'src\Prism.Pipeline.Core'),
    @('src\TruStage.Adaptor.CreditUnionJson', 'src\Prism.Pipeline.CreditUnionJson'),
    @('src\TruStage.Adaptor.DELTA_CU',        'src\Prism.Pipeline.DELTA_CU'),
    @('src\TruStage.Adaptor.Kafka',           'src\Prism.Pipeline.Kafka'),
    @('src\TruStage.Adaptor.Listeners',       'src\Prism.Pipeline.Listeners'),
    @('src\TruStage.Adaptor.Messaging',       'src\Prism.Pipeline.Messaging'),
    @('src\TruStage.Adaptor.Persistence',     'src\Prism.Pipeline.Persistence'),
    @('src\TruStage.Adaptor.Runner',          'src\Prism.Pipeline.Runner'),
    # test dirs
    @('tests\TruStage.Adaptor.AlphaCccu.Tests',       'tests\Prism.Pipeline.AlphaCccu.Tests'),
    @('tests\TruStage.Adaptor.Core.Tests',            'tests\Prism.Pipeline.Core.Tests'),
    @('tests\TruStage.Adaptor.CreditUnionJson.Tests', 'tests\Prism.Pipeline.CreditUnionJson.Tests'),
    @('tests\TruStage.Adaptor.DELTA_CU.Tests',        'tests\Prism.Pipeline.DELTA_CU.Tests'),
    @('tests\TruStage.Adaptor.OmegaFcu.Tests',        'tests\Prism.Pipeline.OmegaFcu.Tests')
)

foreach ($pair in $pairs) {
    $src = Join-Path $root $pair[0]
    $dst = Join-Path $root $pair[1]
    if (Test-Path $src) {
        try {
            [System.IO.Directory]::Move($src, $dst)
            Write-Host "OK: $($pair[0]) -> $($pair[1])"
        } catch {
            Write-Host "FAIL: $($pair[0]) -> $_.Exception.Message"
            # Fallback: cmd ren
            $parent = Split-Path $src -Parent
            $oldName = Split-Path $src -Leaf
            $newName = Split-Path $dst -Leaf
            cmd /c "ren `"$src`" `"$newName`"" 2>&1
            if (Test-Path $dst) {
                Write-Host "  cmd ren OK: $oldName -> $newName"
            } else {
                Write-Host "  cmd ren also FAILED for $oldName"
            }
        }
    } else {
        Write-Host "SKIP (not found): $($pair[0])"
    }
}
Write-Host "Done."
