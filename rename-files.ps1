$root = 'd:\Truestage\Git\Trustage-git\Prism'

# Rename .csproj files
Get-ChildItem -Path $root -Recurse -Filter "*.csproj" |
  Where-Object { $_.Name -match "TruStage|Adaptor|Adapter" } |
  ForEach-Object {
      $newName = $_.Name `
          -replace "TruStage\.Adaptor\.", "Prism.Pipeline." `
          -replace "TruStage\.Adapter\.", "Prism.Pipeline." `
          -replace "TruStage\.",          "Prism."          `
          -replace "Adaptor",             "Pipeline"        `
          -replace "Adapter",             "Pipeline"
      if ($newName -ne $_.Name) {
          Write-Host "Renaming: $($_.Name) -> $newName"
          Rename-Item -Path $_.FullName -NewName $newName
      }
  }

# Rename solution files
Get-ChildItem -Path $root -MaxDepth 1 |
  Where-Object { $_.Name -match "TruStage|Adaptor" -and $_.Name -match "\.(sln|slnx)$" } |
  ForEach-Object {
      $newName = $_.Name `
          -replace "TruStage_Adaptor", "Prism_Pipeline" `
          -replace "TruStage\.Adaptor", "Prism.Pipeline" `
          -replace "TruStage", "Prism"
      if ($newName -ne $_.Name) {
          Write-Host "Renaming: $($_.Name) -> $newName"
          Rename-Item -Path $_.FullName -NewName $newName
      }
  }

Write-Host "File renames done."
