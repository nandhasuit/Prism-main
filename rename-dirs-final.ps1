$root = 'd:\Truestage\Git\Trustage-git\Prism'

$pairs = @(
    # src dirs (Core already copied above)
    @('src\TruStage.Adaptor.Core',            'src\Prism.Pipeline.Core'),
    @('src\TruStage.Adaptor.AlphaCccu',       'src\Prism.Pipeline.AlphaCccu'),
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

    # Copy if dst doesn't exist yet (or src still exists)
    if (Test-Path $src) {
        if (-not (Test-Path $dst)) {
            Write-Host "Copying: $($pair[0]) -> $($pair[1])"
            robocopy "$src" "$dst" /E /COPYALL /R:1 /W:0 /NP
            # robocopy exit 0=no change, 1=copied ok, 2+=differences — all non-error in our use
        } else {
            Write-Host "Dst exists, skipping copy: $($pair[1])"
        }

        # Delete old
        Write-Host "  Removing: $($pair[0])"
        Remove-Item $src -Recurse -Force -ErrorAction SilentlyContinue
        if (Test-Path $src) {
            Write-Host "  WARNING: Could not fully delete $($pair[0]) (files still locked)"
        } else {
            Write-Host "  Removed OK."
        }
    } else {
        Write-Host "SKIP (src gone): $($pair[0])"
    }
}
Write-Host "All done."
