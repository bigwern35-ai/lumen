# Tiny local web server for Lumen (http://127.0.0.1:43117/).
# Only listens on this PC, only serves files from this folder, and quits after 3 idle minutes.
param([int]$Port = 43117, [int]$IdleMinutes = 3)

$root = [IO.Path]::GetFullPath($PSScriptRoot).TrimEnd('\') + '\'
$types = @{
  '.html' = 'text/html; charset=utf-8'; '.js' = 'text/javascript; charset=utf-8'
  '.webmanifest' = 'application/manifest+json'; '.png' = 'image/png'; '.svg' = 'image/svg+xml'; '.json' = 'application/json'
}

$listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, $Port)
try { $listener.Start() } catch { exit 0 }   # already running
$last = Get-Date

while ($true) {
  if (-not $listener.Pending()) {
    if (((Get-Date) - $last).TotalMinutes -ge $IdleMinutes) { break }
    Start-Sleep -Milliseconds 100
    continue
  }
  $client = $listener.AcceptTcpClient()
  $last = Get-Date
  try {
    $client.ReceiveTimeout = 3000
    $stream = $client.GetStream()
    $reader = [IO.StreamReader]::new($stream)
    $line = $reader.ReadLine()
    while ($reader.ReadLine()) { }   # skip headers
    $path = (($line -split ' ')[1] -replace '\?.*$', '')
    if (-not $path -or $path -eq '/') { $path = '/index.html' }
    $full = [IO.Path]::GetFullPath((Join-Path $root ([Uri]::UnescapeDataString($path.TrimStart('/')))))
    if ($full.StartsWith($root, [StringComparison]::OrdinalIgnoreCase) -and (Test-Path -LiteralPath $full -PathType Leaf) -and $full -notmatch '\.(ps1|cmd)$') {
      $body = [IO.File]::ReadAllBytes($full)
      $type = $types[[IO.Path]::GetExtension($full).ToLower()]
      if (-not $type) { $type = 'application/octet-stream' }
      $status = '200 OK'
    } else {
      $body = [Text.Encoding]::UTF8.GetBytes('Not found'); $type = 'text/plain'; $status = '404 Not Found'
    }
    $head = "HTTP/1.1 $status`r`nContent-Type: $type`r`nContent-Length: $($body.Length)`r`nCache-Control: no-cache`r`nConnection: close`r`n`r`n"
    $hb = [Text.Encoding]::ASCII.GetBytes($head)
    $stream.Write($hb, 0, $hb.Length)
    $stream.Write($body, 0, $body.Length)
  } catch { } finally { $client.Close() }
}
$listener.Stop()
