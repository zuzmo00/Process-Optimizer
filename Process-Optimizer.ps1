param([ValidateSet("start","stop")][string]$Action)
if (!$Action) {
    $choice = Read-Host "1 - Inditas, 2 - Leallitas"
    if ($choice -eq '1') { $Action = 'start' }
    elseif ($choice -eq '2') { $Action = 'stop' }
    else { return }
}
$original = Get-Location
$oldTarget = $env:API_TARGET
$oldEnvironment = $env:ASPNETCORE_ENVIRONMENT
try {
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$api = Join-Path $root 'Process_Optimizer_Backend\ProjectOptimizerAPI'
$ui = Join-Path $root 'Process_Optimizer_Frontend'
$state = Join-Path $env:TEMP ('ProcessOptimizer-' + [BitConverter]::ToString(
    [Security.Cryptography.SHA256]::Create().ComputeHash([Text.Encoding]::UTF8.GetBytes($root.ToLowerInvariant()))
).Replace('-', '') + '.json')

function Test-ListeningPort($port) {
    foreach ($address in '::1','127.0.0.1') {
        $ip = [Net.IPAddress]::Parse($address)
        $client = [Net.Sockets.TcpClient]::new($ip.AddressFamily)
        try {
            $task = $client.ConnectAsync($ip, $port)
            if ($task.Wait(350) -and $client.Connected) { return $true }
        } catch [AggregateException] {
            continue
        } finally { $client.Dispose() }
    }
    return $false
}

function Stop-Optimizer {
    if (Test-Path -LiteralPath $state) {
        foreach ($entry in (Get-Content -Raw -LiteralPath $state | ConvertFrom-Json)) {
            $process = Get-Process -Id $entry.id -ErrorAction SilentlyContinue
            if ($process -and $process.ProcessName -in 'node','dotnet' -and
                $process.ProcessName -eq $entry.name -and
                $process.StartTime.ToUniversalTime().Ticks.ToString() -eq $entry.started) {
                Stop-Process -InputObject $process
                $null = $process.WaitForExit(5000)
            }
        }
        Remove-Item -LiteralPath $state
    }
    # Recognize the original launcher by its command lines and project title.
    foreach ($port in 5173,5212) {
        if (!(Test-ListeningPort $port)) { continue }
        $owners = Get-NetTCPConnection -LocalPort $port -State Listen | Select-Object -ExpandProperty OwningProcess -Unique
        foreach ($owner in $owners) {
            $proc = Get-CimInstance Win32_Process -Filter "ProcessId=$owner"
            if ($port -eq 5212 -and $proc.Name -eq 'dotnet.exe' -and
                $proc.CommandLine -like '*ProjectOptimizerAPI.dll*--urls http://localhost:5212*') {
                Stop-Process -Id $owner
            } elseif ($port -eq 5173 -and $proc.Name -eq 'node.exe' -and
                $proc.CommandLine -like '*vite.js*--host localhost --port 5173 --strictPort --open*') {
                $page = Invoke-WebRequest http://localhost:5173/ -UseBasicParsing -TimeoutSec 4
                if ($page.Content.Contains('<title>process-optimizer</title>')) { Stop-Process -Id $owner }
            }
        }
    }
    Start-Sleep -Milliseconds 500
    foreach ($port in 5173,5212) {
        if (Test-ListeningPort $port) { throw "A port meg foglalt: $port" }
    }
    Write-Host 'Process Optimizer leallitva. Mindket port szabad.'
}

if ($Action -eq 'stop') { Stop-Optimizer; return }
if ($Action -ne 'start') { throw 'Hasznalat: Process-Optimizer.ps1 start | stop' }
foreach ($port in 5173,5212) {
    if (Test-ListeningPort $port) { throw "Foglalt port: $port. Ellenorizd a futo alkalmazasokat." }
}
Set-Location -LiteralPath $ui
if (!(Test-Path 'node_modules\vite\bin\vite.js')) {
    npm.cmd ci
    if ($LASTEXITCODE) { throw 'npm ci hiba' }
}
Set-Location -LiteralPath $api
dotnet build ProjectOptimizerAPI.csproj --nologo
if ($LASTEXITCODE) { throw 'Backend forditasi hiba' }

$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:API_TARGET = 'http://127.0.0.1:5212'
$started = @()
try {
    $started += Start-Process dotnet -ArgumentList 'bin\Debug\net8.0\ProjectOptimizerAPI.dll --urls http://localhost:5212' -WorkingDirectory $api -WindowStyle Hidden -PassThru
    $started += Start-Process node -ArgumentList 'node_modules\vite\bin\vite.js --host localhost --port 5173 --strictPort' -WorkingDirectory $ui -WindowStyle Hidden -PassThru
    $started | ForEach-Object {
        [pscustomobject]@{ id=$_.Id; name=$_.ProcessName; started=$_.StartTime.ToUniversalTime().Ticks.ToString() }
    } | ConvertTo-Json | Set-Content -LiteralPath $state
    for ($i=0; $i -lt 60; $i++) {
        Start-Sleep -Milliseconds 500
        if ($started.HasExited -contains $true) { throw 'Az egyik szerver leallt inditas kozben.' }
        if ((Test-ListeningPort 5212) -and (Test-ListeningPort 5173)) {
            Write-Host 'http://localhost:5173/ - Leallitas: .\Process-Optimizer.ps1 stop'
            if ($env:OPT_NO_BROWSER -ne '1') { Start-Process 'http://localhost:5173/' }
            return
        }
    }
    throw 'Inditasi idotullepes.'
} catch {
    foreach ($process in $started) {
        if (!$process.HasExited) { Stop-Process -InputObject $process }
    }
    throw
}

} finally {
    Set-Location -LiteralPath $original.Path
    $env:API_TARGET = $oldTarget
    $env:ASPNETCORE_ENVIRONMENT = $oldEnvironment
}

