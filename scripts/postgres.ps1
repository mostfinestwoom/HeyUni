# Funciones compartidas: un clúster PostgreSQL propio, sin Docker y sin tocar otras bases instaladas.
$ErrorActionPreference = 'Stop'

function Find-PostgresBin {
    $found = Get-ChildItem "$env:ProgramFiles\PostgreSQL\*\bin\initdb.exe" -ErrorAction SilentlyContinue |
        Sort-Object { [int]($_.FullName -replace '.*PostgreSQL\\(\d+)\\.*', '$1') } -Descending | Select-Object -First 1
    if (-not $found) { throw 'No se encontró PostgreSQL. Instálalo o usa Docker: docker compose up' }
    $found.DirectoryName
}

function Get-FreePort {
    $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
    $listener.Start()
    try { $listener.LocalEndpoint.Port } finally { $listener.Stop() }
}

function New-Cluster([string]$Bin, [string]$Path, [string]$Password) {
    New-Item -ItemType Directory -Force $Path | Out-Null
    $file = Join-Path $Path 'init-password'
    [IO.File]::WriteAllText($file, $Password)
    try {
        & "$Bin\initdb.exe" -D "$Path\data" -U heyuni_admin --auth=scram-sha-256 "--pwfile=$file" --encoding=UTF8 --locale=C | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'initdb falló' }
    } finally { Remove-Item -LiteralPath $file }
}

function Start-Cluster([string]$Bin, [string]$Path, [int]$Port) {
    # Se redirige la salida a archivos: si el servidor heredara la consola, el script no terminaría nunca.
    $process = Start-Process "$Bin\pg_ctl.exe" -WindowStyle Hidden -PassThru `
        -ArgumentList '-D', "`"$Path\data`"", '-l', "`"$Path\postgres.log`"", '-o', "`"-h 127.0.0.1 -p $Port`"", '-w', 'start' `
        -RedirectStandardOutput "$Path\start.log" -RedirectStandardError "$Path\start-error.log"
    $process.WaitForExit()
    & "$Bin\pg_isready.exe" -h 127.0.0.1 -p $Port -q
    if ($LASTEXITCODE -ne 0) { throw "PostgreSQL no arrancó; revisa $Path\postgres.log" }
}

function Stop-Cluster([string]$Bin, [string]$Path) {
    if (Test-Path "$Path\data\postmaster.pid") { & "$Bin\pg_ctl.exe" -D "$Path\data" -m fast -w stop | Out-Null }
}
