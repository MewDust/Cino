param([switch]$SkipBuild)
$ErrorActionPreference = 'Stop'
$drawPreProject = $PSScriptRoot
$drawPreProjectVersion = ([xml](Get-Content -LiteralPath (Join-Path $drawPreProject 'DrawPre.csproj') -Raw)).Project.PropertyGroup.Version
$drawPreManifestVersion = (Get-Content -LiteralPath (Join-Path $drawPreProject 'DrawPre.json') -Raw | ConvertFrom-Json).AssemblyVersion
if ($drawPreProjectVersion -notmatch '^\d+\.[0-9]\.[0-9]\.[0-9]$' -or $drawPreProjectVersion -ne $drawPreManifestVersion) {
    throw '版本号须四段一致，后三段每段满10向左进1，例如 0.1.2.9 -> 0.1.3.0。'
}
if (-not $SkipBuild) {
    dotnet build (Join-Path $drawPreProject 'DrawPre.csproj') -c Release --nologo
    if ($LASTEXITCODE -ne 0) { throw 'DrawPre build failed' }
}
$drawPreBuild = Join-Path $drawPreProject 'bin\Release'
$drawPreDist = Join-Path $drawPreProject 'dist'
$drawPreStage = Join-Path $drawPreDist 'DrawPre'
New-Item -ItemType Directory -Path $drawPreStage -Force | Out-Null
foreach ($drawPreObsolete in @('Microsoft.CodeAnalysis.dll','Microsoft.CodeAnalysis.CSharp.dll','Roslyn-ThirdPartyNotices.rtf')) {
    $drawPreOldStageFile = Join-Path $drawPreStage $drawPreObsolete
    if (Test-Path -LiteralPath $drawPreOldStageFile -PathType Leaf) { Remove-Item -LiteralPath $drawPreOldStageFile }
}
foreach ($drawPreFile in @('DrawPre.dll', 'DrawPre.json', 'DrawPre.deps.json', 'DrawPre.pdb')) {
    Copy-Item -LiteralPath (Join-Path $drawPreBuild $drawPreFile) -Destination $drawPreStage -Force
}
Copy-Item -LiteralPath (Join-Path $drawPreProject 'README.md') -Destination $drawPreStage -Force
Copy-Item -LiteralPath (Join-Path $drawPreProject 'KDY适配记录.md') -Destination $drawPreStage -Force
$drawPreWebRoot = Join-Path $drawPreBuild 'UIRoot'
foreach ($drawPreWebRequired in @('index.html','app.js','app.css','vendor\uimoe\uimoe.css','vendor\uimoe\uimoe.js','vendor\uimoe\svg-B8uUaKcr.js','vendor\uimoe\LICENSE','vendor\fonts\MochiyPopOne-400-latin.ttf','vendor\fonts\MPLUSRounded1c-400-latin.ttf','vendor\fonts\MPLUSRounded1c-700-latin.ttf','vendor\fonts\MochiyPopOne-OFL.txt','vendor\fonts\MPLUSRounded1c-OFL.txt','THIRD-PARTY.md')) {
    if (-not (Test-Path -LiteralPath (Join-Path $drawPreWebRoot $drawPreWebRequired) -PathType Leaf)) { throw ('WebUI asset missing: ' + $drawPreWebRequired) }
}
$drawPreWebStage = Join-Path $drawPreStage 'UIRoot'
New-Item -ItemType Directory -Path $drawPreWebStage -Force | Out-Null
Get-ChildItem -LiteralPath $drawPreWebRoot -File -Recurse | ForEach-Object {
    $drawPreAssetRelative = [IO.Path]::GetRelativePath($drawPreWebRoot, $_.FullName)
    $drawPreAssetTarget = Join-Path $drawPreWebStage $drawPreAssetRelative
    New-Item -ItemType Directory -Path ([IO.Path]::GetDirectoryName($drawPreAssetTarget)) -Force | Out-Null
    Copy-Item -LiteralPath $_.FullName -Destination $drawPreAssetTarget -Force
}
$drawPreVersion = (Get-Content -LiteralPath (Join-Path $drawPreBuild 'DrawPre.json') -Raw | ConvertFrom-Json).AssemblyVersion
$drawPreZip = Join-Path $drawPreDist "DrawPre-$drawPreVersion.zip"
Compress-Archive -Path (Join-Path $drawPreStage '*') -DestinationPath $drawPreZip -Force
Write-Output $drawPreZip
