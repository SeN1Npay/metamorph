# Metamorph: smoother dock (magnify, hide/show, appear, labels) + less stutter.
# Run from the Metamorph folder:  powershell -ExecutionPolicy Bypass -File patch-dock-smooth.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$file = Join-Path $root 'src\Metamorph.App\Metamorph.App.Dock\DockWindow.cs'
if (-not (Test-Path $file)) { Write-Host "Not found: $file"; Write-Host 'Put this script into the Metamorph folder (where build.sh is).'; exit 1 }
$bytes = [IO.File]::ReadAllBytes($file)
$bom = ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)
$script:text = [IO.File]::ReadAllText($file)
if ($script:text.Contains('_smoothPointerMain')) { Write-Host 'Dock is already patched.'; exit 0 }
$script:fail = $false
function Patch([string]$old, [string]$new, [int]$expected = 1) {
  $count = ([regex]::Matches($script:text, [regex]::Escape($old))).Count
  if ($count -ne $expected) { Write-Host "FAILED ($count of $expected): $old" -ForegroundColor Red; $script:fail = $true; return }
  $script:text = $script:text.Replace($old, $new)
  Write-Host "ok: $($old.Substring(0, [Math]::Min(70, $old.Length)))"
}

# 1. new fields
Patch 'private double _lastFrame;' 'private double _lastFrame; private TimeSpan _lastRenderingTime; private double? _smoothPointerMain; private System.Drawing.Rectangle _lastBackdropRect; private int _lastBackdropRadius = -1; private bool _backdropHidden; private string? _labelMeasuredText;'

# 2. WPF may raise Rendering several times per frame - do the work once per real frame
Patch 'double dt = Math.Clamp(now - _lastFrame, 0.0, 0.05);' 'if (e is RenderingEventArgs re) { if (re.RenderingTime == _lastRenderingTime) { return; } _lastRenderingTime = re.RenderingTime; } double dt = Math.Clamp(now - _lastFrame, 0.0, 0.05);'

# 3. softer springs (still scaled by dock.animationSpeed from the theme)
Patch 'dockItem2.Scale = DockLayout.Approach(dockItem2.Scale, array5[k], dt, 16.0 * animationSpeed);' 'dockItem2.Scale = DockLayout.Approach(dockItem2.Scale, array5[k], dt, 11.0 * animationSpeed);'
Patch 'dockItem2.Lift = DockLayout.Approach(dockItem2.Lift, num5, dt, 16.0 * animationSpeed);' 'dockItem2.Lift = DockLayout.Approach(dockItem2.Lift, num5, dt, 11.0 * animationSpeed);'
Patch 'dockItem2.Appear = DockLayout.Approach(dockItem2.Appear, num4, dt, 9.0 * animationSpeed);' 'dockItem2.Appear = DockLayout.Approach(dockItem2.Appear, num4, dt, 7.0 * animationSpeed);'
Patch 'dockItem2.MainOffset = DockLayout.Approach(dockItem2.MainOffset, 0.0, dt, 12.0 * animationSpeed);' 'dockItem2.MainOffset = DockLayout.Approach(dockItem2.MainOffset, 0.0, dt, 9.0 * animationSpeed);'
Patch '_hide = DockLayout.Approach(_hide, num7, dt, 8.0 * animationSpeed);' '_hide = DockLayout.Approach(_hide, num7, dt, 6.5 * animationSpeed);'
Patch '_labelOpacity = DockLayout.Approach(_labelOpacity, num3, dt, 14.0 * speed);' '_labelOpacity = DockLayout.Approach(_labelOpacity, num3, dt, 10.0 * speed);'

# 4. magnification follows a smoothed cursor instead of jumping with every mouse move
Patch 'double[] array5 = DockLayout.TargetScales(array4, array2, flag2 ? _pointerMain : null, _maxScale, _s.MagnifyRange * (_base + (double)_s.Spacing));' 'double? smoothPointer = SmoothPointer(flag2, dt, animationSpeed); if (smoothPointer.HasValue && _pointerMain.HasValue && Math.Abs(smoothPointer.Value - _pointerMain.Value) > 0.05) { flag = true; } double[] array5 = DockLayout.TargetScales(array4, array2, smoothPointer, _maxScale, _s.MagnifyRange * (_base + (double)_s.Spacing));'
Patch 'private double BounceValue(DockItem item, double now)' 'private double? SmoothPointer(bool active, double dt, double speed) { if (!active || !_pointerMain.HasValue) { _smoothPointerMain = null; return null; } double target = _pointerMain.Value; _smoothPointerMain = _smoothPointerMain.HasValue ? DockLayout.Approach(_smoothPointerMain.Value, target, dt, 20.0 * speed) : target; return _smoothPointerMain; } private double BounceValue(DockItem item, double now)'

# 5. blur backdrop window is moved only when its rectangle really changes (was: every frame)
Patch '_backdrop.Follow(rect, radius);' 'if (_backdropHidden || rect != _lastBackdropRect || radius != _lastBackdropRadius) { _backdropHidden = false; _lastBackdropRect = rect; _lastBackdropRadius = radius; _backdrop.Follow(rect, radius); }'
Patch '_backdrop.Conceal();' 'if (!_backdropHidden) { _backdrop.Conceal(); _backdropHidden = true; }' 2

# 6. app name label is measured only when its text changes (was: every frame)
Patch '_label.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));' 'if (_labelMeasuredText != _labelText.Text) { _label.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity)); _labelMeasuredText = _labelText.Text; }'

# 7. heavy window list refresh waits while the mouse is over the dock (removes periodic hitches)
$rx = [regex]'_refreshPeriodic\.Tick \+= delegate\s*\{'
$m = $rx.Matches($script:text).Count
if ($m -ne 1) { Write-Host "FAILED ($m of 1): _refreshPeriodic.Tick" -ForegroundColor Red; $script:fail = $true }
else { $script:text = $rx.Replace($script:text, '$0 if (_hovering && _animating) { return; }', 1); Write-Host 'ok: _refreshPeriodic.Tick' }

if ($script:fail) { Write-Host 'Nothing was changed. Send this output to the assistant.' -ForegroundColor Red; exit 1 }
Copy-Item $file "$file.bak" -Force
[IO.File]::WriteAllText($file, $script:text, (New-Object Text.UTF8Encoding($bom)))
Write-Host ''
Write-Host 'Done. Backup: DockWindow.cs.bak' -ForegroundColor Green
Write-Host 'Now rebuild:  dotnet publish src/Metamorph.App/Metamorph.App.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o artifacts/publish'
