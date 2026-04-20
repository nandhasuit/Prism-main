$root = 'd:\Truestage\Git\Trustage-git\Prism'
$files = Get-ChildItem -Path $root -Recurse -Include '*.cs' -File |
    Where-Object {
        $p = $_.FullName
        $p -notmatch '[\\/]\.git[\\/]' -and
        $p -notmatch '[\\/]bin[\\/]' -and
        $p -notmatch '[\\/]obj[\\/]'
    }

$replacements = @(
    @('using CuPipeline.Observability.Extensions;', 'using CuAdapter.Observability.Extensions;'),
    @('using CuPipeline.Observability;', 'using CuAdapter.Observability;'),
    @('CuPipeline.Observability', 'CuAdapter.Observability')
)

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
        Write-Host "Fixed: $($file.Name)"
    }
}
Write-Host "Done. Files updated: $changedCount"
