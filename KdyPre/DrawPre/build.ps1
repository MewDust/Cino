param([switch]$SkipBuild)
$ErrorActionPreference = 'Stop'
$drawPreProject = $PSScriptRoot
if (-not $SkipBuild) {
    dotnet build (Join-Path $drawPreProject 'DrawPre.csproj') -c Release --nologo
    if ($LASTEXITCODE -ne 0) { throw 'DrawPre build failed' }
}
$drawPreBuild = Join-Path $drawPreProject 'bin\Release'
$drawPreDist = Join-Path $drawPreProject 'dist'
$drawPreStage = Join-Path $drawPreDist 'DrawPre'
New-Item -ItemType Directory -Path $drawPreStage -Force | Out-Null
foreach ($drawPreFile in @('DrawPre.dll', 'DrawPre.json', 'DrawPre.deps.json', 'DrawPre.pdb', 'Microsoft.CodeAnalysis.dll', 'Microsoft.CodeAnalysis.CSharp.dll')) {
    Copy-Item -LiteralPath (Join-Path $drawPreBuild $drawPreFile) -Destination $drawPreStage -Force
}
Copy-Item -LiteralPath (Join-Path $drawPreProject 'README.md') -Destination $drawPreStage -Force
Copy-Item -LiteralPath (Join-Path $drawPreProject 'KDY适配记录.md') -Destination $drawPreStage -Force
Copy-Item -LiteralPath (Join-Path $drawPreProject 'Roslyn-ThirdPartyNotices.rtf') -Destination $drawPreStage -Force
$drawPreVersion = (Get-Content -LiteralPath (Join-Path $drawPreBuild 'DrawPre.json') -Raw | ConvertFrom-Json).AssemblyVersion
$drawPreZip = Join-Path $drawPreDist "DrawPre-$drawPreVersion.zip"
Compress-Archive -Path (Join-Path $drawPreStage '*') -DestinationPath $drawPreZip -Force
Write-Output $drawPreZip
