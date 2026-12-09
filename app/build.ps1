# Builds the native Lumen.exe (WebView2 window) as ONE file: dist\Lumen.exe (Microsoft's WebView2 files are embedded).
#   powershell -ExecutionPolicy Bypass -File app\build.ps1 -WebView2Package <folder of the unzipped Microsoft.Web.WebView2 NuGet package>
param([Parameter(Mandatory)][string]$WebView2Package)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$lib = Join-Path $WebView2Package 'lib\net462'
$core = Join-Path $lib 'Microsoft.Web.WebView2.Core.dll'
$wf   = Join-Path $lib 'Microsoft.Web.WebView2.WinForms.dll'
$ldr  = Join-Path $WebView2Package 'runtimes\win-x64\native\WebView2Loader.dll'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /optimize+ /target:winexe /platform:x64 "/win32icon:$(Join-Path $root 'Lumen\lumen.ico')" "/out:$(Join-Path $dist 'Lumen.exe')" `
  "/reference:$core" "/reference:$wf" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll `
  "/resource:$core,lib.Microsoft.Web.WebView2.Core.dll" "/resource:$wf,lib.Microsoft.Web.WebView2.WinForms.dll" "/resource:$ldr,lib.WebView2Loader.dll" `
  (Join-Path $PSScriptRoot 'LumenApp.cs')
if ($LASTEXITCODE -ne 0) { throw 'compile failed' }
"Built $(Join-Path $dist 'Lumen.exe') ($((Get-Item (Join-Path $dist 'Lumen.exe')).Length) bytes)"
