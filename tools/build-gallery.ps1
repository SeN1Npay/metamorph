# Пересобирает gallery/index.json из файлов gallery/themes/*.json (и gallery/packages/*.mmtheme).
#   powershell -ExecutionPolicy Bypass -File tools\build-gallery.ps1          — обновить index.json
#   powershell -ExecutionPolicy Bypass -File tools\build-gallery.ps1 -Check   — только проверить (CI)
param([switch]$Check)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$gallery = Join-Path $root 'gallery'
$utf8 = New-Object Text.UTF8Encoding($false)

function ReadJson([string]$text) { return ($text.TrimStart([char]0xFEFF) | ConvertFrom-Json) }

$builtIn = @{}
foreach ($f in Get-ChildItem (Join-Path $root 'themes') -Filter *.json) {
  $builtIn[(ReadJson ([IO.File]::ReadAllText($f.FullName, $utf8))).id] = $true
}

$errors = New-Object System.Collections.Generic.List[string]
$entries = New-Object System.Collections.Generic.List[object]
$seen = @{}
$files = @(Get-ChildItem (Join-Path $gallery 'themes') -Filter *.json -ErrorAction SilentlyContinue) +
         @(Get-ChildItem (Join-Path $gallery 'packages') -Filter *.mmtheme -ErrorAction SilentlyContinue)
foreach ($f in $files | Sort-Object Name) {
  $rel = (Split-Path -Leaf $f.DirectoryName) + '/' + $f.Name
  try {
    if ($f.Extension -eq '.mmtheme') {
      Add-Type -AssemblyName System.IO.Compression.FileSystem
      $zip = [IO.Compression.ZipFile]::OpenRead($f.FullName)
      try {
        $entry = $zip.GetEntry('theme.json'); if (-not $entry) { throw 'no theme.json inside' }
        $reader = New-Object IO.StreamReader($entry.Open()); $j = ReadJson $reader.ReadToEnd(); $reader.Dispose()
      } finally { $zip.Dispose() }
    } else {
      $j = ReadJson ([IO.File]::ReadAllText($f.FullName, $utf8))
    }
  } catch { $errors.Add("${rel}: не читается как тема ($($_.Exception.Message))"); continue }
  if ($j.id -notmatch '^[a-z0-9][a-z0-9-]{0,63}$') { $errors.Add("${rel}: id '$($j.id)' — только a-z, 0-9 и дефис"); continue }
  if ($f.BaseName -ne $j.id) { $errors.Add("${rel}: имя файла должно совпадать с id ($($j.id))") }
  if (-not $j.name) { $errors.Add("${rel}: нет name") }
  if ($builtIn.ContainsKey($j.id)) { $errors.Add("${rel}: id '$($j.id)' уже занят встроенной темой") }
  if ($seen.ContainsKey($j.id)) { $errors.Add("${rel}: id '$($j.id)' повторяется") }
  $seen[$j.id] = $true
  $p = $j.palette
  $preview = @()
  if ($p) { foreach ($k in 'background', 'surface', 'accent', 'accent2', 'green', 'yellow', 'red', 'foreground') { if ($p.$k) { $preview += [string]$p.$k } } }
  if ($preview.Count -eq 0) { $errors.Add("${rel}: нет palette") }
  $entries.Add([ordered]@{
    id          = [string]$j.id
    name        = [string]$j.name
    author      = if ($j.author) { [string]$j.author } else { '' }
    description = if ($j.description) { [string]$j.description } else { '' }
    url         = $rel
    sha256      = (Get-FileHash $f.FullName -Algorithm SHA256).Hash
    preview     = $preview
  })
}
if ($entries.Count -eq 0) { $errors.Add('в gallery/themes нет ни одной темы') }
if ($errors.Count -gt 0) { $errors | ForEach-Object { Write-Host $_ -ForegroundColor Red }; exit 1 }

function Q([string]$s) {
  $sb = New-Object Text.StringBuilder('"')
  foreach ($ch in $s.ToCharArray()) {
    switch ($ch) {
      '"' { [void]$sb.Append('\"') } '\' { [void]$sb.Append('\\') }
      "`n" { [void]$sb.Append('\n') } "`r" { [void]$sb.Append('\r') } "`t" { [void]$sb.Append('\t') }
      default { if ([int]$ch -lt 32) { [void]$sb.AppendFormat('\u{0:x4}', [int]$ch) } else { [void]$sb.Append($ch) } }
    }
  }
  return $sb.Append('"').ToString()
}
$items = foreach ($e in $entries) {
  $fields = foreach ($k in 'id', 'name', 'author', 'description', 'url', 'sha256') { '      ' + (Q $k) + ': ' + (Q $e[$k]) }
  $fields += '      "preview": [' + (($e.preview | ForEach-Object { Q $_ }) -join ', ') + ']'
  "    {`n" + ($fields -join ",`n") + "`n    }"
}
$json = "{`n  `"version`": 1,`n  `"themes`": [`n" + ($items -join ",`n") + "`n  ]`n}"
$indexFile = Join-Path $gallery 'index.json'
if ($Check) {
  $current = if (Test-Path $indexFile) { ReadJson ([IO.File]::ReadAllText($indexFile, $utf8)) } else { $null }
  $a = if ($current) { $current | ConvertTo-Json -Depth 6 -Compress } else { '' }
  $b = ($json | ConvertFrom-Json) | ConvertTo-Json -Depth 6 -Compress
  if (-not $a) { $a = '' }
  if ($a -ne $b) { Write-Host 'gallery/index.json устарел: запустите tools/build-gallery.ps1 и закоммитьте результат.' -ForegroundColor Red; exit 1 }
  Write-Host "OK: gallery/index.json актуален ($($entries.Count) тем)."
} else {
  [IO.File]::WriteAllText($indexFile, $json + "`n", $utf8)
  Write-Host "gallery/index.json: $($entries.Count) тем."
}