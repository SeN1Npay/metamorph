# Metamorph: one-time patches for files that are not shipped in the archive.
#  1) AssistantEngine.cs  - Meta understands reminders, alarm, tasks, notes, focus.
#  2) BarModuleFactory.cs - bar modules "media"/"music" (Metamorph player), "focus", "reminder".
# Run from the Metamorph folder:  powershell -ExecutionPolicy Bypass -File patch-assistant.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$ok = $true

function Patch-File([string]$rel, [string]$marker, $patches) {
  $file = Join-Path $root $rel
  if (-not (Test-Path $file)) { Write-Host "Not found: $rel" -ForegroundColor Red; return $false }
  $bytes = [IO.File]::ReadAllBytes($file)
  $bom = ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)
  $text = [IO.File]::ReadAllText($file)
  if ($text.Contains($marker)) { Write-Host "Already patched: $rel" -ForegroundColor Green; return $true }
  foreach ($p in $patches) {
    $count = ([regex]::Matches($text, [regex]::Escape($p.Anchor))).Count
    if ($count -ne 1) { Write-Host "FAILED ($count matches) in ${rel}: $($p.Anchor)" -ForegroundColor Red; Write-Host 'This file was not changed. Send this output to the assistant.'; return $false }
    if ($p.ContainsKey('Replace')) { $text = $text.Replace($p.Anchor, $p.Replace) } else { $text = $text.Replace($p.Anchor, $p.Insert + $p.Anchor) }
  }
  Copy-Item $file "$file.bak" -Force
  [IO.File]::WriteAllText($file, $text, (New-Object Text.UTF8Encoding($bom)))
  Write-Host "Patched: $rel (backup: .bak)" -ForegroundColor Green
  return $true
}

$engine = 'src\Metamorph.Core\Metamorph.Core.Assistant\AssistantEngine.cs'
$text0 = ''
if (Test-Path (Join-Path $root $engine)) { $text0 = [IO.File]::ReadAllText((Join-Path $root $engine)) }
$nl = "`n"; if ($text0.Contains("`r`n")) { $nl = "`r`n" }
$t2 = "`t`t"
$r1 = Patch-File $engine 'AssistantExtensions' @(
  @{ Anchor = 'Intent intent = IntentParser.Parse(text);';
     Insert = "AssistantReply? extensionReply = await AssistantExtensions.TryHandleAsync(text, source);$nl$t2" + "if ((object?)extensionReply != null)$nl$t2{$nl$t2`treturn extensionReply;$nl$t2}$nl$t2" },
  @{ Anchor = 'list.Add(new LlmTool("mascot",';
     Insert = "list.AddRange(AssistantExtensions.Tools.Select((ExtensionTool t) => t.Tool));$nl$t2" },
  @{ Anchor = 'return (Result: "error: unknown tool", Mood: null);';
     Insert = "string? extensionResult = await AssistantExtensions.TryRunToolAsync(call2.Name, args, source);$nl$t2" + "if (extensionResult != null)$nl$t2{$nl$t2`treturn (Result: extensionResult, Mood: MascotAction.Happy);$nl$t2}$nl$t2" }
)
$r2 = Patch-File 'src\Metamorph.App\Metamorph.App.Bar\BarModuleFactory.cs' 'Metamorph.App.Plus.MusicBarModule' @(
  @{ Anchor = '"media" => new MediaModule(context),';
     Replace = '"media" => new Metamorph.App.Plus.MusicBarModule(context), "music" => new Metamorph.App.Plus.MusicBarModule(context), "focus" => new Metamorph.App.Plus.FocusBarModule(context), "reminder" => new Metamorph.App.Plus.ReminderBarModule(context),' }
)
if (-not ($r1 -and $r2)) { exit 1 }
Write-Host 'All patches are in place.' -ForegroundColor Green
