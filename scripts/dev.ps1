<#
.SYNOPSIS
Arranca HeyUni con un solo comando: crea su propio PostgreSQL en .local, migra, carga datos ficticios e inicia la web.
.DESCRIPTION
No necesita Docker ni toca otras bases instaladas. Las contraseñas se generan al azar y quedan en .local, fuera de Git.
Abre http://localhost:5080. Ctrl+C detiene la web y la base.
#>
param([switch]$Reset)
. "$PSScriptRoot\postgres.ps1"
$bin = Find-PostgresBin
$root = Split-Path $PSScriptRoot
$cluster = Join-Path $root '.local\pg'
$secretsFile = Join-Path $cluster 'secrets.json'
$project = Join-Path $root 'src\HeyUni.Api'

if ($Reset -and (Test-Path $cluster)) { Stop-Cluster $bin $cluster; Remove-Item -LiteralPath $cluster -Recurse -Force }
if (-not (Test-Path $secretsFile)) {
    if (Test-Path "$cluster\data") { throw "Falta $secretsFile. Ejecuta .\scripts\dev.ps1 -Reset para crear la base de nuevo." }
    $secrets = @{ admin = [guid]::NewGuid().ToString('N'); migrator = [guid]::NewGuid().ToString('N'); runtime = [guid]::NewGuid().ToString('N') }
    New-Cluster $bin $cluster $secrets.admin
    $secrets | ConvertTo-Json | Out-File $secretsFile -Encoding ascii
}
$secrets = Get-Content $secretsFile -Raw | ConvertFrom-Json
Stop-Cluster $bin $cluster
$port = Get-FreePort
$connection = { param($database, $user, $password) "Host=127.0.0.1;Port=$port;Database=$database;Username=$user;Password=$password" }
$names = 'ConnectionStrings__Admin', 'ConnectionStrings__Migrator', 'ConnectionStrings__Runtime', 'DemoLogin', 'PGPASSWORD'
try {
    Start-Cluster $bin $cluster $port
    $env:PGPASSWORD = $secrets.admin
    $server = '-h', '127.0.0.1', '-p', $port, '-U', 'heyuni_admin'
    if (-not (& "$bin\psql.exe" @server -d postgres -tAc "select 1 from pg_database where datname = 'heyuni'")) { & "$bin\createdb.exe" @server heyuni }
    Remove-Item Env:PGPASSWORD
    $env:ConnectionStrings__Admin = & $connection 'heyuni' 'heyuni_admin' $secrets.admin
    $env:ConnectionStrings__Migrator = & $connection 'heyuni' 'heyuni_migrator' $secrets.migrator
    $env:ConnectionStrings__Runtime = & $connection 'heyuni' 'heyuni_app' $secrets.runtime
    $env:DemoLogin = 'demo.alba'
    dotnet build $project --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw 'La compilación falló' }
    dotnet run --project $project --no-build -- provision migrate seed
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo preparar la base' }
    # El servidor web no recibe las credenciales que permiten cambiar el esquema.
    Remove-Item Env:ConnectionStrings__Admin, Env:ConnectionStrings__Migrator
    dotnet run --project $project --no-build
} finally {
    $names | ForEach-Object { Remove-Item "Env:$_" -ErrorAction SilentlyContinue }
    Stop-Cluster $bin $cluster
}
