$root = 'd:\Truestage\Git\Trustage-git\Prism'

# Get all matching directories, sort deepest first
$dirs = Get-ChildItem -Path $root -Recurse -Directory |
    Where-Object { $_.Name -match "TruStage|Adaptor|Adapter" } |
    Sort-Object { ($_.FullName -split '\\').Count } -Descending

foreach ($dir in $dirs) {
    $newName = $dir.Name `
        -replace "TruStage\.Adaptor\.", "Prism.Pipeline." `
        -replace "TruStage\.Adapter\.", "Prism.Pipeline." `
        -replace "TruStage\.",          "Prism."          `
        -replace "Adaptor",             "Pipeline"        `
        -replace "Adapter",             "Pipeline"
    if ($newName -ne $dir.Name) {
        # Re-check the path exists (parent may have already been renamed)
        if (Test-Path $dir.FullName) {
            Write-Host "Renaming dir: $($dir.Name) -> $newName"
            Rename-Item -Path $dir.FullName -NewName $newName
        }
    }
}
Write-Host "Directory renames done."
