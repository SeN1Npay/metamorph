# Выпуск новой версии Metamorph одной командой:
#   powershell -ExecutionPolicy Bypass -File tools\release.ps1 1.6.2
# Меняет номер версии во всех файлах, делает коммит и тег v1.6.2 и отправляет их на GitHub.
# Дальше GitHub Actions (release.yml) сам соберёт Public-установщик и опубликует релиз.
#   -NoPush  — только локально (коммит + тег), без отправки.
# Заметки к релизу обязательны: положите заранее docs\release-notes\v1.6.2.md (он попадёт в тот же коммит).
# Перед коммитом запускаются тесты; если они не прошли, ничего не меняется.
param(
  [Parameter(Mandatory = $true)][string]$Version,
  [switch]$NoPush
)
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'Версия должна быть вида 1.6.2' }
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
Set-Location $root

$dirty = git status --porcelain | Where-Object { $_ -notmatch '^\?\? docs/release-notes/' -and $_ -notmatch '^A  docs/release-notes/' }
if ($dirty) { throw "Есть незакоммиченные изменения — сначала закоммитьте их:`n$($dirty -join "`n")" }
if (git tag -l "v$Version") { throw "Тег v$Version уже есть." }
$notesFile = "docs\release-notes\v$Version.md"
if (-not (Test-Path $notesFile)) { throw "Нет заметок к релизу: сначала положите $notesFile" }
Write-Host 'Тесты...'
dotnet test tests\Metamorph.Tests\Metamorph.Tests.csproj -c Release -nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Тесты не прошли — релиз отменён.' }

$old = ([xml](Get-Content 'src\Metamorph.App\Metamorph.App.csproj')).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if ($old -eq $Version) { throw "Версия уже $Version." }
Write-Host "Metamorph $old -> $Version"

function Swap([string]$rel, [string]$from, [string]$to) {
  $file = Join-Path $root $rel
  $bytes = [IO.File]::ReadAllBytes($file)
  $bom = ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)
  $text = [IO.File]::ReadAllText($file)
  if (-not $text.Contains($from)) { throw "${rel}: не найдено '$from'" }
  $enc = if ($rel -like '*.cmd') { New-Object Text.ASCIIEncoding } else { New-Object Text.UTF8Encoding($bom) }
  [IO.File]::WriteAllText($file, $text.Replace($from, $to), $enc)
  Write-Host "  $rel"
}
Swap 'src\Metamorph.App\Metamorph.App.csproj' "<Version>$old</Version>" "<Version>$Version</Version>"
Swap 'src\Metamorph.App\Properties\AssemblyInfo.cs' "`"$old" "`"$Version"
Swap 'src\Metamorph.Core\Properties\AssemblyInfo.cs' "`"$old" "`"$Version"
Swap 'src\Metamorph.App\app.manifest' "version=`"$old.0`"" "version=`"$Version.0`""
Swap 'installer\Metamorph.iss' "#define AppVersion `"$old`"" "#define AppVersion `"$Version`""
Swap 'build-installer.cmd' "set `"VERSION=$old`"" "set `"VERSION=$Version`""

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