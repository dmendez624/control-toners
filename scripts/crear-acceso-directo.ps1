<#
.SYNOPSIS
  Crea el acceso directo "Control de Tóner" en el escritorio, apuntando a "Control de Toner.bat".
.EXAMPLE
  powershell -ExecutionPolicy Bypass -File scripts\crear-acceso-directo.ps1
#>
$raiz = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$bat = Join-Path $raiz 'Control de Toner.bat'
$destino = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Control de Tóner.lnk'

$shell = New-Object -ComObject WScript.Shell
$lnk = $shell.CreateShortcut($destino)
$lnk.TargetPath = $bat
$lnk.WorkingDirectory = $raiz
$lnk.WindowStyle = 7   # minimizada
$lnk.IconLocation = "$env:SystemRoot\System32\shell32.dll,16"   # icono de impresora
$lnk.Description = 'Abre el sistema de Control de Tóner'
$lnk.Save()
"Acceso directo creado: $destino"
