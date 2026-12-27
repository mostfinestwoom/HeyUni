<#
.SYNOPSIS
Ejecuta todas las pruebas sin Docker, sobre un PostgreSQL desechable que se borra al terminar.
.EXAMPLE
.\scripts\test.ps1 --filter-method "*Redemption*"
#>
. "$PSScriptRoot\postgres.ps1"
$bin = Find-PostgresBin
$cluster = Join-Path ([IO.Path]::GetTempPath()) ('heyuni-test-' + [guid]::NewGuid().ToString('N'))
$password = [guid]::NewGuid().ToString('N')
$port = Get-FreePort
try {
    New-Cluster $bin $cluster $password
    Start-Cluster $bin $cluster $port
    $env:HEYUNI_TEST_ADMIN = "Host=127.0.0.1;Port=$port;Database=postgres;Username=heyuni_admin;Password=$password"
    dotnet test --project "$PSScriptRoot\..\tests\HeyUni.Tests" @args
    $result = $LASTEXITCODE
} finally {
    Remove-Item Env:HEYUNI_TEST_ADMIN -ErrorAction SilentlyContinue
    Stop-Cluster $bin $cluster
    Remove-Item -LiteralPath $cluster -Recurse -Force -ErrorAction SilentlyContinue
}
exit $result
