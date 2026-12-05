param(
    [string]$EditorVersion = '2022.3.8f1',
    [string]$ProjectPath = (Join-Path $env:TEMP ('FMach-UnityProbe-' + [Guid]::NewGuid().ToString('N')))
)
$ErrorActionPreference = 'Stop'
if (Test-Path -LiteralPath $ProjectPath) { throw "Probe destination already exists: $ProjectPath" }
$cli = Get-Command unity -ErrorAction SilentlyContinue
$unity = if ($cli) { $cli.Source } else { Join-Path $env:LOCALAPPDATA 'Unity/bin/unity.exe' }
if (!(Test-Path -LiteralPath $unity)) { throw 'Unity CLI was not found.' }
$source = Join-Path $PSScriptRoot '../../Common/Common/Script/FMach/TSMath'
foreach ($relative in @('Assets/FMach', 'Assets/Editor', 'Packages', 'ProjectSettings')) {
    New-Item -ItemType Directory -Path (Join-Path $ProjectPath $relative) -Force | Out-Null
}
Copy-Item (Join-Path $source '*.cs') (Join-Path $ProjectPath 'Assets/FMach')
Copy-Item (Join-Path $PSScriptRoot 'FMachRuntimeProbe.cs') (Join-Path $ProjectPath 'Assets')
Copy-Item (Join-Path $PSScriptRoot 'FMachProbeBuild.cs') (Join-Path $ProjectPath 'Assets/Editor')
'{"dependencies":{}}' | Set-Content (Join-Path $ProjectPath 'Packages/manifest.json') -Encoding utf8
"m_EditorVersion: $EditorVersion" | Set-Content (Join-Path $ProjectPath 'ProjectSettings/ProjectVersion.txt') -Encoding utf8
foreach ($backend in @('Mono', 'Il2Cpp')) {
    $env:FMACH_PROBE_OUTPUT = Join-Path $ProjectPath "Build/$backend/FMProbe.exe"
    $buildLog = Join-Path $ProjectPath "$backend-build.log"
    & $unity run $ProjectPath --editor-version $EditorVersion --timeout 900 --log-file $buildLog --no-tail -- -nographics -executeMethod "FMachProbeBuild.$backend"
    if ($LASTEXITCODE -ne 0) { throw "$backend build failed; see $buildLog" }
    $result = Join-Path $ProjectPath "$backend-result.txt"
    $playerLog = Join-Path $ProjectPath "$backend-player.log"
    $playerArgs = @('-batchmode', '-nographics', '-fmachOut', ('"' + $result + '"'), '-logFile', ('"' + $playerLog + '"'))
    $player = Start-Process -FilePath $env:FMACH_PROBE_OUTPUT -ArgumentList $playerArgs -Wait -PassThru -WindowStyle Hidden
    if ($player.ExitCode -ne 0 -or !(Test-Path -LiteralPath "$result.values") -or (Get-Content -LiteralPath $result -First 1) -ne 'status=ok') {
        throw "$backend player failed; see result and player log in $ProjectPath"
    }
    Write-Host "$backend`: $(Get-Content -LiteralPath $result -Raw)"
    Get-Content -LiteralPath "$result.perf"
}
$monoHash = (Get-FileHash (Join-Path $ProjectPath 'Mono-result.txt.values') -Algorithm SHA256).Hash
$il2cppHash = (Get-FileHash (Join-Path $ProjectPath 'Il2Cpp-result.txt.values') -Algorithm SHA256).Hash
if ($monoHash -ne $il2cppHash) { throw "Mono and IL2CPP raw outputs differ: $ProjectPath" }
Write-Host "Raw output SHA-256: $monoHash"
Write-Host "Probe project and logs: $ProjectPath"
