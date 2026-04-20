$backup = 'D:\Truestage\Git\Trustage-git\TruStage_Adaptor_POC'
$prism  = 'D:\Truestage\Git\Trustage-git\Prism'

# Source dirs to recover: old name -> new name in Prism
$missing = @(
    # src
    @('src\TruStage.Adaptor.AlphaCccu',       'src\Prism.Pipeline.AlphaCccu'),
    @('src\TruStage.Adaptor.CreditUnionJson', 'src\Prism.Pipeline.CreditUnionJson'),
    @('src\TruStage.Adaptor.DELTA_CU',        'src\Prism.Pipeline.DELTA_CU'),
    @('src\TruStage.Adaptor.Kafka',           'src\Prism.Pipeline.Kafka'),
    @('src\TruStage.Adaptor.Listeners',       'src\Prism.Pipeline.Listeners'),
    @('src\TruStage.Adaptor.Messaging',       'src\Prism.Pipeline.Messaging'),
    @('src\TruStage.Adaptor.Persistence',     'src\Prism.Pipeline.Persistence'),
    @('src\TruStage.Adaptor.Runner',          'src\Prism.Pipeline.Runner'),
    # tests
    @('tests\TruStage.Adaptor.AlphaCccu.Tests',       'tests\Prism.Pipeline.AlphaCccu.Tests'),
    @('tests\TruStage.Adaptor.Core.Tests',            'tests\Prism.Pipeline.Core.Tests'),
    @('tests\TruStage.Adaptor.CreditUnionJson.Tests', 'tests\Prism.Pipeline.CreditUnionJson.Tests'),
    @('tests\TruStage.Adaptor.DELTA_CU.Tests',        'tests\Prism.Pipeline.DELTA_CU.Tests'),
    @('tests\TruStage.Adaptor.OmegaFcu.Tests',        'tests\Prism.Pipeline.OmegaFcu.Tests')
)

foreach ($pair in $missing) {
    $src = Join-Path $backup $pair[0]
    $dst = Join-Path $prism  $pair[1]

    if (Test-Path $dst) {
        Write-Host "SKIP (already exists): $($pair[1])"
        continue
    }

    if (-not (Test-Path $src)) {
        Write-Host "ERROR: backup source not found: $src"
        continue
    }

    Write-Host "Copying from backup: $($pair[0]) -> $($pair[1])"
    # Copy source files (exclude bin/ and obj/ — they'll rebuild)
    robocopy "$src" "$dst" /E /COPY:DAT /R:1 /W:0 /NP /XD bin obj
    Write-Host "  Done (exit $LASTEXITCODE)"
}

Write-Host ""
Write-Host "Now applying rename content replacement to recovered dirs..."

$extensions = @('*.cs','*.csproj','*.json','*.xml','*.txt')
$replacements = @(
    [string[]]@('TruStage.Adaptor',    'Prism.Pipeline'),
    [string[]]@('TruStage.Adapter',    'Prism.Pipeline'),
    [string[]]@('TruStage',            'Prism'),
    [string[]]@('trustage-adaptor',    'prism-pipeline'),
    [string[]]@('trustage_adaptor',    'prism_pipeline'),
    [string[]]@('trustage',            'prism'),
    [string[]]@('Adaptor',             'Pipeline'),
    [string[]]@('adaptor',             'pipeline'),
    [string[]]@('ADAPTOR',             'PIPELINE'),
    [string[]]@('Adapter',             'Pipeline'),
    [string[]]@('adapter',             'pipeline'),
    [string[]]@('ADAPTER',             'PIPELINE')
)

$recoveredDirs = $missing | ForEach-Object { Join-Path $prism $_[1] } | Where-Object { Test-Path $_ }
$files = $recoveredDirs | ForEach-Object {
    Get-ChildItem -Path $_ -Recurse -Include $extensions -File
}

$changedCount = 0
foreach ($file in $files) {
    $content = Get-Content $file.FullName -Raw -Encoding UTF8
    if ($null -eq $content) { continue }
    $changed = $false
    foreach ($p in $replacements) {
        if ($content.Contains($p[0])) {
            $content = $content.Replace($p[0], $p[1])
            $changed = $true
        }
    }
    if ($changed) {
        Set-Content $file.FullName $content -Encoding UTF8 -NoNewline
        $changedCount++
    }
}
Write-Host "Content replacement done. Files updated: $changedCount"

# Rename .csproj files in recovered dirs
foreach ($pair in $missing) {
    $dst = Join-Path $prism $pair[1]
    if (-not (Test-Path $dst)) { continue }
    Get-ChildItem -Path $dst -Filter '*.csproj' |
        Where-Object { $_.Name -match 'TruStage|Adaptor|Adapter' } |
        ForEach-Object {
            $newName = $_.Name `
                -replace 'TruStage\.Adaptor\.', 'Prism.Pipeline.' `
                -replace 'TruStage\.Adapter\.', 'Prism.Pipeline.' `
                -replace 'TruStage\.',           'Prism.'          `
                -replace 'Adaptor',              'Pipeline'        `
                -replace 'Adapter',              'Pipeline'
            if ($newName -ne $_.Name) {
                Write-Host "Renaming csproj: $($_.Name) -> $newName"
                Rename-Item $_.FullName $newName
            }
        }
}
Write-Host "All done."
