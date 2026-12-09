# Builds the native Lumen.exe (WebView2 window) into dist\Lumen\ and dist\Lumen-Windows.zip.
#   powershell -ExecutionPolicy Bypass -File app\build.ps1 -WebView2Package <folder of the unzipped Microsoft.Web.WebView2 NuGet package>
param([Parameter(Mandatory)][string]$WebView2Package)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$dist = Join-Path $root 'dist\Lumen'
New-Item -ItemType Directory -Force $dist | Out-Null
$lib = Join-Path $WebView2Package 'lib\net462'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /optimize+ /target:winexe /platform:x64 "/win32icon:$(Join-Path $root 'Lumen\lumen.ico')" "/out:$(Join-Path $dist 'Lumen.exe')" `
  "/reference:$(Join-Path $lib 'Microsoft.Web.WebView2.Core.dll')" "/reference:$(Join-Path $lib 'Microsoft.Web.WebView2.WinForms.dll')" `
  /reference:System.Windows.Forms.dll /reference:System.Drawing.dll (Join-Path $PSScriptRoot 'LumenApp.cs')
if ($LASTEXITCODE -ne 0) { throw 'compile failed' }
# Microsoft's own signed WebView2 files sit next to the exe
Copy-Item (Join-Path $lib 'Microsoft.Web.WebView2.Core.dll'), (Join-Path $lib 'Microsoft.Web.WebView2.WinForms.dll') $dist -Force
Copy-Item (Join-Path $WebView2Package 'runtimes\win-x64\native\WebView2Loader.dll') $dist -Force
Copy-Item (Join-Path $PSScriptRoot 'README.txt') $dist -Force
$zip = Join-Path $root 'dist\Lumen-Windows.zip'
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path $dist -DestinationPath $zip
"Built $(Join-Path $dist 'Lumen.exe') and $zip ($((Get-Item $zip).Length) bytes)"
