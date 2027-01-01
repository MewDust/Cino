$ErrorActionPreference = 'Stop'
$cinoRootManifest = Join-Path $PSScriptRoot 'pluginmaster.json'
$cinoManifestText = [System.IO.File]::ReadAllText($cinoRootManifest)
$cinoPlugins = @(ConvertFrom-Json -InputObject $cinoManifestText)
$cinoPluginFolders = [ordered]@{
    AutoTreasureHunt = 'DigPlugins'
    DrawPre = 'KdyPre'
}

if (-not $cinoManifestText.TrimStart().StartsWith('[')) {
    throw 'pluginmaster.json must contain a JSON array.'
}
if ($cinoPlugins.Count -ne $cinoPluginFolders.Count) {
    throw 'The unified manifest must contain AutoTreasureHunt and DrawPre exactly once.'
}
foreach ($cinoPluginId in $cinoPluginFolders.Keys) {
    $cinoMatching = @($cinoPlugins | Where-Object { $_.InternalName -eq $cinoPluginId })
    if ($cinoMatching.Count -ne 1) { throw "Missing or duplicate plugin: $cinoPluginId" }
    $cinoPluginDirectory = Join-Path $PSScriptRoot $cinoPluginFolders[$cinoPluginId]
    if (-not (Test-Path -LiteralPath $cinoPluginDirectory -PathType Container)) {
        throw "Missing plugin directory: $cinoPluginDirectory"
    }
}

foreach ($cinoPluginFolder in $cinoPluginFolders.Values) {
    $cinoCompatibilityPath = Join-Path (Join-Path $PSScriptRoot $cinoPluginFolder) 'pluginmaster.json'
    [System.IO.File]::WriteAllText($cinoCompatibilityPath, $cinoManifestText, [System.Text.UTF8Encoding]::new($false))
    Write-Output "Synced $cinoPluginFolder/pluginmaster.json"
}
