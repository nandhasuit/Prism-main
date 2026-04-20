$root = 'd:\Truestage\Git\Trustage-git\Prism'
$extensions = @('*.cs','*.csproj','*.sln','*.slnx','*.json','*.yaml','*.yml','*.xml','*.md','*.txt','*.env','*.example')

$replacements = @(
    [string[]]@('TruStage.Adaptor',    'Prism.Pipeline'),
    [string[]]@('TruStage.Adapter',    'Prism.Pipeline'),
    [string[]]@('TruStage',            'Prism'),
    [string[]]@('trustage-adaptor',    'prism-pipeline'),
    [string[]]@('trustage_adaptor',    'prism_pipeline'),
    [string[]]@('trustage-adapter',    'prism-pipeline'),
    [string[]]@('trustage',            'prism'),
    [string[]]@('TRUSTAGE',            'PRISM'),
    [string[]]@('Adaptor',             'Pipeline'),
    [string[]]@('adaptor',             'pipeline'),
    [string[]]@('ADAPTOR',             'PIPELINE'),
    [string[]]@('Adapter',             'Pipeline'),
    [string[]]@('adapter',             'pipeline'),
    [string[]]@('ADAPTER',             'PIPELINE'),
    [string[]]@('trustage.azurecr.io', 'prism.azurecr.io')
)

$files = Get-ChildItem -Path $root -Recurse -Include $extensions -File |
    Where-Object { $_.FullName -notmatch [regex]::Escape('.git') }

$changedCount = 0
foreach ($file in $files) {
    $content = Get-Content $file.FullName -Raw -Encoding UTF8
    if ($null -eq $content) { continue }
    $changed = $false
    foreach ($pair in $replacements) {
        if ($content.Contains($pair[0])) {
            $content = $content.Replace($pair[0], $pair[1])
            $changed = $true
        }
    }
    if ($changed) {
        Set-Content $file.FullName $content -Encoding UTF8 -NoNewline
        $changedCount++
        Write-Host "Updated: $($file.FullName)"
    }
}
Write-Host "Done. Files updated: $changedCount"
