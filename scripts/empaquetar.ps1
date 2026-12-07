<#
.SYNOPSIS
  Genera el paquete para el servidor: Escritorio\control-toner_DDMMAA.zip

.DESCRIPTION
  Contenido del zip:
    toner\          app publicada en Release, lista para C:\inetpub\wwwroot\toner en 172.16.8.10
                    (con web.config de IIS y appsettings.Production.json de PLANTILLA, sin contraseña)
    Sql\            scripts para 172.16.8.20 (restaurar, crear login_toner, verificar)
    DESPLIEGUE.md   guía paso a paso

  Por seguridad el paquete NO lleva los datos de importación (Data\Seed): así nadie puede correr
  "--importar" en el servidor y borrar la base por accidente.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File scripts\empaquetar.ps1
#>
$ErrorActionPreference = 'Stop'

$raiz    = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$trabajo = Join-Path $raiz 'artifacts\paquete'
$app     = Join-Path $trabajo 'toner'
$zip     = Join-Path ([Environment]::GetFolderPath('Desktop')) ("control-toner_{0}.zip" -f (Get-Date -Format 'ddMMyy'))

Write-Host "1/5 Publicando en Release..."
if (Test-Path $trabajo) { Remove-Item $trabajo -Recurse -Force }
# win-x64 dependiente del runtime (lo pone el Hosting Bundle): sin binarios de Linux/Mac ni idiomas que no se usan.
& dotnet publish (Join-Path $raiz 'src\ControlToner\ControlToner.csproj') -c Release -o $app --nologo -v q `
    -r win-x64 --self-contained false -p:SatelliteResourceLanguages=es
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish falló.' }

Write-Host "2/5 Ajustando para IIS..."
Remove-Item (Join-Path $app 'Data\Seed') -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $app 'appsettings.Development.json') -Force -ErrorAction SilentlyContinue
Copy-Item (Join-Path $raiz 'deploy\web.config') (Join-Path $app 'web.config') -Force
Copy-Item (Join-Path $raiz 'deploy\appsettings.Production.plantilla.json') (Join-Path $app 'appsettings.Production.json') -Force
New-Item -ItemType Directory (Join-Path $app 'logs') -Force | Out-Null
Set-Content (Join-Path $app 'logs\LEEME.txt') 'Aquí quedan los logs de ASP.NET Core cuando se pone stdoutLogEnabled="true" en web.config.' -Encoding UTF8

Write-Host "3/5 Agregando scripts SQL y guía..."
Copy-Item (Join-Path $raiz 'Sql') (Join-Path $trabajo 'Sql') -Recurse
Copy-Item (Join-Path $raiz 'DESPLIEGUE.md') (Join-Path $trabajo 'DESPLIEGUE.md')

Write-Host "4/5 Verificando el paquete..."
$errores = @()
$cfg = Get-Content (Join-Path $app 'appsettings.Production.json') -Raw -Encoding UTF8
if ($cfg -notmatch '__CONTRASEÑA__') { $errores += 'appsettings.Production.json no tiene el marcador __CONTRASEÑA__ (¿lleva una clave real?).' }
if ($cfg -notmatch '"PathBase":\s*"/toner"') { $errores += 'appsettings.Production.json no tiene PathBase /toner.' }
[xml]$web = Get-Content (Join-Path $app 'web.config') -Raw
if (-not $web.SelectSingleNode('//ipSecurity')) { $errores += 'web.config no tiene la restricción por IP.' }
if (-not (Test-Path (Join-Path $app 'ControlToner.dll'))) { $errores += 'Falta ControlToner.dll.' }
if (Test-Path (Join-Path $app 'Data\Seed')) { $errores += 'El paquete lleva Data\Seed.' }
$prohibidos = Get-ChildItem $trabajo -Recurse -File | Where-Object { $_.Extension -in '.bak', '.xlsx', '.xls', '.zip', '.pfx' }
if ($prohibidos) { $errores += 'Archivos que no deben ir: ' + ($prohibidos.Name -join ', ') }
if ($errores) { $errores | ForEach-Object { Write-Host "  ERROR: $_" -ForegroundColor Red }; throw 'El paquete no pasó la verificación.' }

Write-Host "5/5 Comprimiendo..."
if (Test-Path $zip) { Remove-Item $zip -Force }
# Entrada por entrada con "/" (estándar zip). ZipFile.CreateFromDirectory de PowerShell 5.1 escribe "\" y algunos
# descompresores aplanan las carpetas.
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$archivo = [IO.Compression.ZipFile]::Open($zip, [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($f in Get-ChildItem $trabajo -Recurse -File) {
        $nombre = $f.FullName.Substring($trabajo.Length + 1).Replace('\', '/')
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archivo, $f.FullName, $nombre, [IO.Compression.CompressionLevel]::Optimal)
    }
}
finally { $archivo.Dispose() }

$lectura = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    if ($lectura.Entries | Where-Object { $_.FullName.Contains('\') }) { throw 'El zip quedó con separadores "\".' }
    if (-not ($lectura.Entries | Where-Object { $_.FullName -eq 'toner/ControlToner.dll' })) { throw 'El zip no tiene toner/ControlToner.dll.' }
}
finally { $lectura.Dispose() }

$mb = [math]::Round((Get-Item $zip).Length / 1MB, 1)
Write-Host ""
Write-Host "Listo: $zip ($mb MB)" -ForegroundColor Green
