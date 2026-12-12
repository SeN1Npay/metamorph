# Выпуск новой версии Metamorph одной командой:
#   powershell -ExecutionPolicy Bypass -File tools\release.ps1 1.7.7
# Меняет номер версии во всех файлах, делает коммит и тег v1.7.7 и отправляет их на GitHub.
# Дальше GitHub Actions (release.yml) сам соберёт Public-установщик и опубликует релиз.
#   -NoPush  — только локально (коммит + тег), без отправки.
# Заметки к релизу обязательны: положите заранее docs\release-notes\v1.7.7.md (он попадёт в тот же коммит).
# Перед коммитом запускаются тесты (ядро и интерфейс); если они не прошли, ничего не меняется.
param(
  [Parameter(Mandatory = $true)][string]$Version,
  [switch]$NoPush
)
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'Версия должна быть вида 1.7.7' }
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
Set-Location $root

$dirty = git status --porcelain | Where-Object { $_ -notmatch '^\?\? docs/release-notes/' -and $_ -notmatch '^A  docs/release-notes/' }
if ($dirty) { throw "Есть незакоммиченные изменения — сначала закоммитьте их:`n$($dirty -join "`n")" }
if (git tag -l "v$Version") { throw "Тег v$Version уже есть." }
$notesFile = "docs\release-notes\v$Version.md"
if (-not (Test-Path $notesFile)) { throw "Нет заметок к релизу: сначала положите $notesFile" }

$old = ([xml](Get-Content 'src\Metamorph.App\Metamorph.App.csproj')).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if ($old -eq $Version) { throw "Версия уже $Version." }

Write-Host 'Тесты ядра...'
dotnet test tests\Metamorph.Tests\Metamorph.Tests.csproj -c Release -nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Тесты ядра не прошли — релиз отменён.' }
Write-Host 'Тесты интерфейса...'
dotnet test tests\Metamorph.UiTests\Metamorph.UiTests.csproj -c Release -nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Тесты интерфейса не прошли — релиз отменён.' }

Write-Host "Metamorph $old -> $Version"
# Номер меняется регулярным выражением, а не поиском старой версии: если какой-то файл отстал
# (как было с 1.6.4 в .iss и app.manifest), он всё равно получит новый номер.
function SetVersion([string]$rel, [string]$pattern, [string]$replacement) {
  $file = Join-Path $root $rel
  $bytes = [IO.File]::ReadAllBytes($file)
  $bom = ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)
  $text = [IO.File]::ReadAllText($file)
  $rx = [regex]$pattern
  if (-not $rx.IsMatch($text)) { throw "${rel}: не найдено место для версии ($pattern)" }
  $enc = if ($rel -like '*.cmd') { New-Object Text.ASCIIEncoding } else { New-Object Text.UTF8Encoding($bom) }
  [IO.File]::WriteAllText($file, $rx.Replace($text, $replacement), $enc)
  Write-Host "  $rel"
}
SetVersion 'src\Metamorph.App\Metamorph.App.csproj' '<Version>[^<]+</Version>' "<Version>$Version</Version>"
SetVersion 'src\Metamorph.App\Properties\AssemblyInfo.cs' '(Assembly(?:File|Informational)?Version\(")\d+\.\d+\.\d+' "`${1}$Version"
SetVersion 'src\Metamorph.Core\Properties\AssemblyInfo.cs' '(Assembly(?:File|Informational)?Version\(")\d+\.\d+\.\d+' "`${1}$Version"
SetVersion 'src\Metamorph.App\app.manifest' '(<assemblyIdentity version=")\d+\.\d+\.\d+(\.\d+)?' "`${1}$Version.0"
SetVersion 'installer\Metamorph.iss' '(#define AppVersion ")[^"]+' "`${1}$Version"
SetVersion 'build-installer.cmd' '(if not defined VERSION set "VERSION=)\d[^"]*' "`${1}$Version"
& (Join-Path $root 'tools\check-versions.ps1') $Version

git add -A
git commit -q -m "Версия $Version"
if ($LASTEXITCODE -ne 0) { throw 'git commit failed' }
git tag -a "v$Version" -m "Metamorph $Version"
if ($LASTEXITCODE -ne 0) { throw 'git tag failed' }
if ($NoPush) { Write-Host "Готово локально. Отправить: git push origin HEAD; git push origin v$Version"; exit 0 }
git push origin HEAD
if ($LASTEXITCODE -ne 0) { throw 'git push failed' }
git push origin "v$Version"
if ($LASTEXITCODE -ne 0) { throw 'git push tag failed' }
$repo = (git remote get-url origin) -replace '\.git$', ''
Write-Host "Отправлено. Сборка релиза: $repo/actions  →  релиз: $repo/releases/tag/v$Version"
