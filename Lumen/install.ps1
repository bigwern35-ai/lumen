# Installs Lumen for the current user (no admin needed):
# copies it to %LOCALAPPDATA%\Programs\Lumen and adds Desktop + Start menu shortcuts.
param([switch]$Uninstall)

$dest  = Join-Path $env:LOCALAPPDATA 'Programs\Lumen'
$links = @(
  (Join-Path ([Environment]::GetFolderPath('Desktop')) 'Lumen.lnk'),
  (Join-Path ([Environment]::GetFolderPath('Programs')) 'Lumen.lnk')
)

if ($Uninstall) {
  $links | Where-Object { Test-Path $_ } | Remove-Item -Force
  if (Test-Path $dest) { Remove-Item $dest -Recurse -Force }
  Write-Host 'Lumen has been removed.'
  exit 0
}

New-Item -ItemType Directory -Force -Path $dest | Out-Null
Get-ChildItem -LiteralPath $PSScriptRoot -File |
  Where-Object { $_.Name -notin @('Install Lumen.cmd') } |
  Copy-Item -Destination $dest -Force

$shell = New-Object -ComObject WScript.Shell
foreach ($l in $links) {
  $s = $shell.CreateShortcut($l)
  $s.TargetPath       = Join-Path $dest 'Start Lumen.cmd'
  $s.WorkingDirectory = $dest
  $s.IconLocation     = (Join-Path $dest 'lumen.ico') + ',0'
  $s.WindowStyle      = 7          # start minimised: no console flash
  $s.Description      = 'Lumen music player'
  $s.Save()
}
Write-Host 'Lumen is installed. Opening it now...'
Start-Process -FilePath (Join-Path $dest 'Start Lumen.cmd') -WindowStyle Minimized
