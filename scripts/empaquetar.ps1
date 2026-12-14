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

  Cada paquete lleva toner\version.txt con el commit: así se sabe qué versión está instalada en el servidor.

  Con -Desde <commit> arma un paquete de SOLO CAMBIOS (Escritorio\control-toner_cambios_DDMMAA.zip): publica
  también la versión <commit> (la que está en el servidor) y deja en toner\ únicamente los archivos que cambiaron.
  No lleva Sql\, web.config ni appsettings.Production.json. Trae CAMBIOS.txt con la lista de archivos y avisa si
  hay migraciones de base de datos.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File scripts\empaquetar.ps1

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File scripts\empaquetar.ps1 -Desde de2b1b2
#>
param([string]$Desde)
$ErrorActionPreference = 'Stop'

$raiz    = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$trabajo = Join-Path $raiz 'artifacts\paquete'
$app     = Join-Path $trabajo 'toner'
$fecha   = Get-Date -Format 'ddMMyy'
$nombre  = if ($Desde) { "control-toner_cambios_$fecha.zip" } else { "control-toner_$fecha.zip" }
$zip     = Join-Path ([Environment]::GetFolderPath('Desktop')) $nombre

$commit = (& git -C $raiz rev-parse --short HEAD).Trim()
if (& git -C $raiz status --porcelain) { Write-Host "  AVISO: hay cambios sin commit; el paquete los incluye pero version.txt dice $commit." -ForegroundColor Yellow }

# win-x64 dependiente del runtime (lo pone el Hosting Bundle): sin binarios de Linux/Mac ni idiomas que no se usan.
# Sin Data\Seed ni appsettings.Development.json.
function Publicar([string]$proyecto, [string]$destino) {
    & dotnet publish $proyecto -c Release -o $destino --nologo -v q -r win-x64 --self-contained false -p:SatelliteResourceLanguages=es
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish falló ($proyecto)." }
    Remove-Item (Join-Path $destino 'Data\Seed') -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $destino 'appsettings.Development.json') -Force -ErrorAction SilentlyContinue
}

Write-Host "1/5 Publicando en Release..."
if (Test-Path $trabajo) { Remove-Item $trabajo -Recurse -Force }
Publicar (Join-Path $raiz 'src\ControlToner\ControlToner.csproj') $app
Set-Content (Join-Path $app 'version.txt') "Control de Tóner · commit $commit · paquete $(Get-Date -Format 'dd/MM/yyyy HH:mm')" -Encoding UTF8

if ($Desde) {
    $base = (& git -C $raiz rev-parse --short $Desde).Trim()
    if ($LASTEXITCODE -ne 0) { throw "No existe el commit $Desde." }

    Write-Host "2/5 Publicando la versión del servidor ($base) para comparar..."
    $wt  = Join-Path $env:TEMP 'control-toner-base'
    $pub = Join-Path $env:TEMP 'control-toner-base-pub'
    if (Test-Path $wt) { Remove-Item $wt -Recurse -Force }
    & git -C $raiz worktree prune
    Remove-Item $wt, $pub -Recurse -Force -ErrorAction SilentlyContinue
    & git -C $raiz worktree add --detach --quiet $wt $base
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo preparar la versión base.' }
    try { Publicar (Join-Path $wt 'src\ControlToner\ControlToner.csproj') $pub }
    finally { & git -C $raiz worktree remove --force $wt; & git -C $raiz worktree prune }

    Write-Host "3/5 Dejando solo los archivos que cambiaron..."
    # Archivos de la versión del servidor que la nueva ya no trae (robocopy no los borra; no estorban).
    $sobran = @(Get-ChildItem $pub -Recurse -File | ForEach-Object { $_.FullName.Substring($pub.Length + 1) } |
        Where-Object { -not (Test-Path (Join-Path $app $_)) })
    # Byte a byte, salvo los .json de configuración, que se comparan sin fines de línea (la copia de git sale con
    # CRLF y la carpeta de trabajo puede tener LF). Lo de wwwroot va byte a byte a propósito: el manifiesto
    # staticwebassets.endpoints.json guarda tamaño y hash de cada archivo y deben coincidir con lo que se copia.
    function Iguales([string]$a, [string]$b, [string]$rel) {
        if ((Get-FileHash $a).Hash -eq (Get-FileHash $b).Hash) { return $true }
        if ($rel -like 'wwwroot\*' -or $rel -like '*.staticwebassets.*' -or $rel -notlike '*.json') { return $false }
        return ([IO.File]::ReadAllText($a) -replace "`r", '') -ceq ([IO.File]::ReadAllText($b) -replace "`r", '')
    }
    $cambiados = @()
    foreach ($f in Get-ChildItem $app -Recurse -File) {
        $rel  = $f.FullName.Substring($app.Length + 1)
        $viejo = Join-Path $pub $rel
        if ((Test-Path $viejo) -and (Iguales $viejo $f.FullName $rel)) { Remove-Item $f.FullName }
        else { $cambiados += $rel }
    }
    Get-ChildItem $app -Recurse -Directory | Sort-Object { $_.FullName.Length } -Descending |
        Where-Object { -not (Get-ChildItem $_.FullName -Force) } | Remove-Item
    Remove-Item $pub -Recurse -Force

    $migraciones = & git -C $raiz diff --name-only $base HEAD -- 'src/ControlToner/Data/Migrations'
    $texto = @(
        "Control de Tóner — paquete de SOLO CAMBIOS"
        "Versión en el servidor: $base   →   versión nueva: $commit   ($(Get-Date -Format 'dd/MM/yyyy HH:mm'))"
        ""
        "Se copia con la PARTE E de DESPLIEGUE.md (robocopy de toner\ sobre C:\inetpub\wwwroot\toner):"
        "solo reemplaza estos archivos; el resto, web.config y appsettings.Production.json quedan como están."
        ""
        "Base de datos: " + $(if ($migraciones) { "HAY MIGRACIONES NUEVAS -> sacar respaldo de la base antes (paso 2 de la Parte E)." } else { "sin cambios (no hay migraciones nuevas)." })
        ""
        "Archivos ($($cambiados.Count)):"
    ) + ($cambiados | ForEach-Object { "  toner\$_" })
    if ($sobran) { $texto += @("", "Ya no se usan (se pueden dejar o borrar a mano):") + ($sobran | ForEach-Object { "  $_" }) }
    Set-Content (Join-Path $trabajo 'CAMBIOS.txt') $texto -Encoding UTF8
}
else {
Write-Host "2/5 Ajustando para IIS..."
Copy-Item (Join-Path $raiz 'deploy\web.config') (Join-Path $app 'web.config') -Force
Copy-Item (Join-Path $raiz 'deploy\appsettings.Production.plantilla.json') (Join-Path $app 'appsettings.Production.json') -Force
New-Item -ItemType Directory (Join-Path $app 'logs') -Force | Out-Null
Set-Content (Join-Path $app 'logs\LEEME.txt') 'Aquí quedan los logs de ASP.NET Core cuando se pone stdoutLogEnabled="true" en web.config.' -Encoding UTF8

Write-Host "3/5 Agregando scripts SQL y guía..."
Copy-Item (Join-Path $raiz 'Sql') (Join-Path $trabajo 'Sql') -Recurse
Copy-Item (Join-Path $raiz 'DESPLIEGUE.md') (Join-Path $trabajo 'DESPLIEGUE.md')
}

Write-Host "4/5 Verificando el paquete..."
$errores = @()
if ($Desde) {
    foreach ($n in 'web.config', 'appsettings.Production.json', 'appsettings.json') {
        if (Test-Path (Join-Path $app $n)) { $errores += "El paquete de cambios lleva $n (no debe pisar la configuración del servidor)." }
    }
    if (-not (Get-ChildItem $app -Recurse -File | Where-Object Name -ne 'version.txt')) { $errores += 'No hay cambios en la app respecto a ' + $Desde + '.' }
}
else {
    $cfg = Get-Content (Join-Path $app 'appsettings.Production.json') -Raw -Encoding UTF8
    if ($cfg -notmatch '__CONTRASEÑA__') { $errores += 'appsettings.Production.json no tiene el marcador __CONTRASEÑA__ (¿lleva una clave real?).' }
    if ($cfg -notmatch '"PathBase":\s*"/toner"') { $errores += 'appsettings.Production.json no tiene PathBase /toner.' }
    [xml]$web = Get-Content (Join-Path $app 'web.config') -Raw
    if (-not $web.SelectSingleNode('//ipSecurity')) { $errores += 'web.config no tiene la restricción por IP.' }
    if (-not (Test-Path (Join-Path $app 'ControlToner.dll'))) { $errores += 'Falta ControlToner.dll.' }
}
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
    if (-not $Desde -and -not ($lectura.Entries | Where-Object { $_.FullName -eq 'toner/ControlToner.dll' })) { throw 'El zip no tiene toner/ControlToner.dll.' }
}
finally { $lectura.Dispose() }

$mb = [math]::Round((Get-Item $zip).Length / 1MB, 1)
Write-Host ""
if ($Desde) { Get-Content (Join-Path $trabajo 'CAMBIOS.txt') -Encoding UTF8 | ForEach-Object { Write-Host "  $_" } }
Write-Host "Listo: $zip ($mb MB)" -ForegroundColor Green
