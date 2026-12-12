# Проверка, что номер версии совпадает во всех файлах (CI, release.yml и tools\release.ps1).
#   powershell -ExecutionPolicy Bypass -File tools\check-versions.ps1            — сверить с <Version> в csproj
#   powershell -ExecutionPolicy Bypass -File tools\check-versions.ps1 1.7.7      — сверить с заданной версией
param([string]$Expected)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)

function Read([string]$rel) { [IO.File]::ReadAllText((Join-Path $root $rel)) }
function Find([string]$rel, [string]$pattern) {
  $m = [regex]::Matches((Read $rel), $pattern)
  if ($m.Count -eq 0) { return @("${rel}: не найдено") }
  return @($m | ForEach-Object { $_.Groups['v'].Value })
}

# @(...) обязательно: функция с одним результатом возвращает строку, и [0] дал бы первый символ («1»).
$csproj = @(Find 'src\Metamorph.App\Metamorph.App.csproj' '<Version>(?<v>[^<]+)</Version>')
if (-not $Expected) { $Expected = [string]$csproj[0] }
$checks = [ordered]@{
  'src\Metamorph.App\Metamorph.App.csproj'      = $csproj
  'src\Metamorph.App\Properties\AssemblyInfo.cs'  = Find 'src\Metamorph.App\Properties\AssemblyInfo.cs' 'Assembly(?:File|Informational)?Version\("(?<v>\d+\.\d+\.\d+)'
  'src\Metamorph.Core\Properties\AssemblyInfo.cs' = Find 'src\Metamorph.Core\Properties\AssemblyInfo.cs' 'Assembly(?:File|Informational)?Version\("(?<v>\d+\.\d+\.\d+)'
  'src\Metamorph.App\app.manifest'                = Find 'src\Metamorph.App\app.manifest' '<assemblyIdentity version="(?<v>\d+\.\d+\.\d+)'
  'installer\Metamorph.iss'                       = Find 'installer\Metamorph.iss' '#define AppVersion "(?<v>[^"]+)"'
  'build-installer.cmd'                           = Find 'build-installer.cmd' 'if not defined VERSION set "VERSION=(?<v>\d[^"]*)"'
}
$bad = @()
foreach ($k in $checks.Keys) {
  foreach ($v in $checks[$k]) { if ($v -ne $Expected) { $bad += "${k}: $v" } }
}
if ($bad) { throw "Версия должна быть $Expected везде, но:`n$($bad -join "`n")`nИсправить: powershell -ExecutionPolicy Bypass -File tools\release.ps1 <версия>" }
"OK: версия $Expected во всех файлах."
