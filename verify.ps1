$root = 'd:\Truestage\Git\Trustage-git\Prism'

$files = Get-ChildItem -Path $root -Recurse -Include '*.cs','*.csproj','*.yaml','*.json','*.yml' -File |
    Where-Object {
        $p = $_.FullName
        $p -notmatch '\\\.git\\' -and
        $p -notmatch '\\bin\\' -and
        $p -notmatch '\\obj\\'
    }

$hits = $files | Select-String -Pattern 'TruStage|Adaptor' -CaseSensitive
Write-Host "Remaining hits: $($hits.Count)"
$hits | Select-Object -First 30 | ForEach-Object {
    Write-Host "$($_.Filename):$($_.LineNumber): $($_.Line.Trim())"
}

# Also check directory names
Write-Host "`nRemaining old directory names:"
Get-ChildItem -Path $root -Recurse -Directory |
    Where-Object { $_.Name -match 'TruStage|Adaptor|Adapter' } |
    Select-Object FullName
