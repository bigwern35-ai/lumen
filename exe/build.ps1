# Builds Lumen.exe and the update files in one step.
#   powershell -ExecutionPolicy Bypass -File exe\build.ps1 [-UpdateBase https://raw.githubusercontent.com/OWNER/lumen/main/app/]
# To ship an update: raise APP_VERSION in Lumen\index.html, run this, upload publish\app\* to the update location.
param([string]$UpdateBase = '')

$ErrorActionPreference = 'Stop'
$root  = Split-Path $PSScriptRoot -Parent
$app   = Join-Path $root 'Lumen'
$out   = Join-Path $root 'publish'
$files = 'index.html', 'sw.js', 'manifest.webmanifest', 'icon-192.png', 'icon-512.png'

$html = Get-Content (Join-Path $app 'index.html') -Raw
$m = [regex]::Match($html, 'const APP_VERSION = (\d+);')
if (-not $m.Success) { throw 'APP_VERSION not found in index.html' }
$version = [int]$m.Groups[1].Value

# version.json: version number + SHA-256 of every file (the updater refuses files that don't match)
$hashes = [ordered]@{}
foreach ($f in $files) { $hashes[$f] = (Get-FileHash (Join-Path $app $f) -Algorithm SHA256).Hash.ToLower() }
$manifest = [ordered]@{ version = $version; files = $hashes } | ConvertTo-Json -Depth 3
[IO.File]::WriteAllText((Join-Path $app 'version.json'), $manifest, (New-Object Text.UTF8Encoding $false))

# where updates come from (empty = updates off)
if ($UpdateBase -and -not $UpdateBase.EndsWith('/')) { $UpdateBase += '/' }
$cfg = "static partial class Program { const string UpdateBase = `"$UpdateBase`"; }"
[IO.File]::WriteAllText((Join-Path $PSScriptRoot 'Config.cs'), $cfg)

$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$res = ($files + 'version.json') | ForEach-Object { "/resource:$(Join-Path $app $_),app.$_" }
New-Item -ItemType Directory -Force (Join-Path $out 'app') | Out-Null
# the files to upload for live updates (exe users) and the web app (GitHub Pages serves docs/)
$docs = Join-Path $root 'docs'
New-Item -ItemType Directory -Force $docs | Out-Null
($files + 'version.json') | ForEach-Object { Copy-Item (Join-Path $app $_) (Join-Path $out 'app') -Force; Copy-Item (Join-Path $app $_) $docs -Force }
if (-not (Test-Path (Join-Path $docs '.nojekyll'))) { New-Item -ItemType File (Join-Path $docs '.nojekyll') | Out-Null }

$tmp = Join-Path $env:TEMP 'Lumen-build.exe'
& $csc /nologo /optimize+ /target:winexe "/win32icon:$(Join-Path $app 'lumen.ico')" "/out:$tmp" @res (Join-Path $PSScriptRoot 'Lumen.cs') (Join-Path $PSScriptRoot 'Config.cs')
if ($LASTEXITCODE -ne 0) { throw 'compile failed' }
try { Copy-Item $tmp (Join-Path $out 'Lumen.exe') -Force -ErrorAction Stop }
catch { Write-Warning "publish\Lumen.exe is in use (running, or held by antivirus); the update files were still built. New exe: $tmp" }
"Built Lumen.exe v$version  (updates: $(if ($UpdateBase) { $UpdateBase } else { 'off' }))"
