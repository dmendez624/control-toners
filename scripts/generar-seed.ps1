<#
.SYNOPSIS
  Genera src/ControlToner/Data/Seed/seed.json a partir de los Excel históricos (ya limpios y unificados).

.DESCRIPTION
  Se ejecuta UNA vez (o cuando cambien las reglas de limpieza). Los Excel no se suben a git;
  el seed.json resultante sí, para poder re-importar aunque los Excel ya no estén.

  Reglas:
  - Historial: SEPTIEMBRE 26, OCTUBRE y NOVIEMBRE 26 (julio no: otro formato).
  - El tóner se identifica por FAMILIA + COLOR del texto (el código escrito en el Excel no es confiable).
  - HP 5800 = HP 5700/6700 (213A). 4203 = 4303 (230A).
  - Destinos: "AGENCIA X" -> X; ALTA VEREPAZ y REGIONAL A.V -> ALTA VERAPAZ.
  - Duplicados entre archivos: por clave (fecha|evento|código|cantidad|destino) se toma el MÁXIMO
    de apariciones en un mismo archivo (no la suma).
  - Duplicado confirmado: entrada 40 x W1510A del 20/11/2026 (aparece 2 veces) -> 1.
  - Conteo físico del 25/11/2026 = inventario-toners-2026-11-25 (1).xlsx.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File scripts\generar-seed.ps1
#>
param(
    [string]$Origen = (Join-Path $PSScriptRoot '..'),
    [string]$Salida = (Join-Path $PSScriptRoot '..\src\ControlToner\Data\Seed\seed.json')
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

# ---------------------------------------------------------------- lectura xlsx
function Read-XlsxRows([string]$Path) {
    $zip = [System.IO.Compression.ZipFile]::OpenRead($Path)
    try {
        function Get-Entry($name) {
            $e = $zip.Entries | Where-Object { $_.FullName -eq $name }
            if (-not $e) { return $null }
            $r = New-Object System.IO.StreamReader($e.Open()); $t = $r.ReadToEnd(); $r.Close(); [xml]$t
        }
        $ss = @(); $sx = Get-Entry 'xl/sharedStrings.xml'
        if ($sx) { foreach ($si in $sx.sst.si) { $ss += $si.InnerText } }
        $sheet = Get-Entry 'xl/worksheets/sheet1.xml'
        $rows = @()
        foreach ($row in $sheet.worksheet.sheetData.row) {
            $vals = @{}
            foreach ($c in $row.c) {
                $col = ($c.r -replace '\d', '')
                $v = $c.v
                if ($c.t -eq 's' -and $null -ne $v) { $v = $ss[[int]$v] }
                elseif ($c.t -eq 'inlineStr') { $v = $c.is.InnerText }
                $vals[$col] = $v
            }
            $rows += [pscustomobject]@{ Fila = [int]$row.r; V = $vals }
        }
        return $rows
    } finally { $zip.Dispose() }
}

# ---------------------------------------------------------------- catálogo
$imp213 = 'HP LaserJet Enterprise 5700, 6700, 6701; HP LaserJet Enterprise MFP 5800, 6800, 6801; HP LaserJet Enterprise Flow MFP 5800, 6800, 6801'
$imp202 = 'HP LaserJet Pro M254; HP LaserJet Pro MFP M280, M281'
$imp230 = 'HP LaserJet Pro 4203; HP LaserJet Pro MFP 4303'
function T($codigo, $modelo, $marca, $color, $tipo, $nombre, $imp, $desc, $min, $obj) {
    [ordered]@{ codigo = $codigo; modelo = $modelo; marca = $marca; color = $color; tipo = $tipo; nombre = $nombre
        impresoras = $imp; descripcionPedido = $desc; stockMinimo = $min; stockObjetivo = $obj }
}
# Mínimo / objetivo iniciales (editables en Catálogo): basados en consumo sep–nov y en los últimos pedidos.
$toners = @(
    (T 'W1510A' '151A' 'HP' 'Negro' 'Cartucho' 'CARTUCHO NEGRO HP 4003 (W1510A)' 'HP LaserJet Pro 4003, 4103; HP LaserJet Pro MFP 4103' 'Cartucho Negro HP LaserJet Pro 4003/4103 (151A - W1510A)' 15 40)
    (T 'CF258A' '58A' 'HP' 'Negro' 'Cartucho' 'CARTUCHO NEGRO HP M404 (CF258A)' 'HP LaserJet Pro M404; HP LaserJet Pro MFP M428' 'Cartucho Negro HP LaserJet Pro M404/MFP M428 (58A - CF258A)' 5 20)
    (T 'CF226A' '26A' 'HP' 'Negro' 'Cartucho' 'CARTUCHO NEGRO HP M402 (CF226A)' 'HP LaserJet Pro M402; HP LaserJet Pro MFP M426' 'Cartucho Negro HP LaserJet Pro M402/MFP M426 (26A - CF226A)' 2 6)
    (T 'CF280A' '80A' 'HP' 'Negro' 'Cartucho' 'CARTUCHO NEGRO HP M401 (CF280A)' 'HP LaserJet Pro 400 M401; HP LaserJet Pro 400 M425' 'Cartucho Negro HP LaserJet Pro 400 M401/M425 (80A - CF280A)' 2 6)
    (T 'CF500A' '202A' 'HP' 'Negro' 'Cartucho' 'CARTUCHO NEGRO HP M254 (CF500A)' $imp202 'Cartucho Negro HP LaserJet Pro M254/MFP M280/M281 (202A - CF500A)' 2 6)
    (T 'CF501A' '202A' 'HP' 'Cian' 'Cartucho' 'CARTUCHO CIAN HP M254 (CF501A)' $imp202 'Cartucho Cian HP LaserJet Pro M254/MFP M280/M281 (202A - CF501A)' 2 6)
    (T 'CF502A' '202A' 'HP' 'Amarillo' 'Cartucho' 'CARTUCHO AMARILLO HP M254 (CF502A)' $imp202 'Cartucho Amarillo HP LaserJet Pro M254/MFP M280/M281 (202A - CF502A)' 2 6)
    (T 'CF503A' '202A' 'HP' 'Magenta' 'Cartucho' 'CARTUCHO MAGENTA HP M254 (CF503A)' $imp202 'Cartucho Magenta HP LaserJet Pro M254/MFP M280/M281 (202A - CF503A)' 2 6)
    (T 'W2130A' '213A' 'HP' 'Negro' 'Cartucho' 'CARTUCHO NEGRO HP 5700/5800 (W2130A)' $imp213 'Cartucho de Tóner HP LaserJet Negro 5700/6700/5800/6800 (213A - W2130A)' 2 6)
    (T 'W2131A' '213A' 'HP' 'Cian' 'Cartucho' 'CARTUCHO CIAN HP 5700/5800 (W2131A)' $imp213 'Cartucho de Tóner HP LaserJet Cyan 5700/6700/5800/6800 (213A - W2131A)' 2 6)
    (T 'W2132A' '213A' 'HP' 'Amarillo' 'Cartucho' 'CARTUCHO AMARILLO HP 5700/5800 (W2132A)' $imp213 'Cartucho de Tóner HP LaserJet Yellow 5700/6700/5800/6800 (213A - W2132A)' 2 6)
    (T 'W2133A' '213A' 'HP' 'Magenta' 'Cartucho' 'CARTUCHO MAGENTA HP 5700/5800 (W2133A)' $imp213 'Cartucho de Tóner HP LaserJet Magenta 5700/6700/5800/6800 (213A - W2133A)' 2 6)
    (T 'W2300A' '230A' 'HP' 'Negro' 'Cartucho' 'CARTUCHO NEGRO HP 4203/4303 (W2300A)' $imp230 'Cartucho Negro HP LaserJet Pro 4203/MFP 4303 (230A - W2300A)' 2 6)
    (T 'W2301A' '230A' 'HP' 'Cian' 'Cartucho' 'CARTUCHO CIAN HP 4203/4303 (W2301A)' $imp230 'Cartucho Cian HP LaserJet Pro 4203/MFP 4303 (230A - W2301A)' 2 6)
    (T 'W2302A' '230A' 'HP' 'Amarillo' 'Cartucho' 'CARTUCHO AMARILLO HP 4203/4303 (W2302A)' $imp230 'Cartucho Amarillo HP LaserJet Pro 4203/MFP 4303 (230A - W2302A)' 2 6)
    (T 'W2303A' '230A' 'HP' 'Magenta' 'Cartucho' 'CARTUCHO MAGENTA HP 4203/4303 (W2303A)' $imp230 'Cartucho Magenta HP LaserJet Pro 4203/MFP 4303 (230A - W2303A)' 2 6)
    (T 'S015337' 'S015337' 'Epson' 'Negro' 'Cinta' 'CINTA EPSON LQ-590 (S015337)' 'Epson LQ-590' 'Cinta Epson S015337 Black LQ-590' 3 15)
    (T 'S015335' 'S015335' 'Epson' 'Negro' 'Cinta' 'CINTA EPSON LQ-2090/FX-2190 (S015335)' 'Epson FX-2190; Epson LQ-2090' 'Cinta Epson S015335 Black FX-2190/LQ-2090' 1 3)
    (T 'KY-MA4500' 'MA4500' 'Kyocera' 'Negro' 'Toner' 'TONER KYOCERA ECOSYS MA4500' 'Kyocera ECOSYS MA4500' 'Toner Cartridge Kyocera ECOSYS MA4500' 1 2)
)

$porColor = @{
    '202A' = @{ Negro = 'CF500A'; Cian = 'CF501A'; Amarillo = 'CF502A'; Magenta = 'CF503A' }
    '213A' = @{ Negro = 'W2130A'; Cian = 'W2131A'; Amarillo = 'W2132A'; Magenta = 'W2133A' }
    '230A' = @{ Negro = 'W2300A'; Cian = 'W2301A'; Amarillo = 'W2302A'; Magenta = 'W2303A' }
}

function Get-Color([string]$t) {
    if ($t -match 'NEGRO|BLACK') { return 'Negro' }
    if ($t -match 'CYAN|CIAN') { return 'Cian' }
    if ($t -match 'AMARILLO|YELLOW') { return 'Amarillo' }
    if ($t -match 'MAGENTA') { return 'Magenta' }
    return $null
}

function Resolve-Codigo([string]$texto) {
    $t = ($texto.ToUpper() -replace '\s+', ' ').Trim()
    $fam = $null
    if ($t -match 'KYOCERA') { return 'KY-MA4500' }
    if ($t -match 'LQ-590|S015337|SO15337') { return 'S015337' }
    if ($t -match 'LQ-2090|FX-2190|S015335') { return 'S015335' }
    if ($t -match 'W1510|4003') { return 'W1510A' }
    if ($t -match 'CF258|M404') { return 'CF258A' }
    if ($t -match 'CF280|M401') { return 'CF280A' }
    if ($t -match '5700|5800|6700|W213') { $fam = '213A' }
    elseif ($t -match '4303|4203|230A|W230') { $fam = '230A' }
    elseif ($t -match 'M254|202A|HP 254|CF50') { $fam = '202A' }
    elseif ($t -match 'CF226|M402|26A') { return 'CF226A' }
    if (-not $fam) { throw "No se reconoce el suministro: '$texto'" }
    $color = Get-Color $t
    if (-not $color) { throw "Sin color en: '$texto'" }
    return $porColor[$fam][$color]
}

function Resolve-Destino([string]$texto) {
    $d = ($texto.ToUpper() -replace '\s+', ' ').Trim()
    $d = $d -replace '^AGENCIA ', ''
    switch ($d) {
        'ALTA VEREPAZ' { return 'ALTA VERAPAZ' }
        'REGIONAL A.V' { return 'ALTA VERAPAZ' }
        default { return $d }
    }
}

# ---------------------------------------------------------------- historial
$archivos = @(
    'CONTROL DE TONER SEPTIEMBRE 26.xlsx',
    'CONTROL TONER OCTUBRE.xlsx',
    'CONTROL DE TONER NOVIEMBRE 26.xlsx'
)
$maximos = @{}   # clave -> max apariciones en un archivo
$ejemplo = @{}   # clave -> objeto movimiento
foreach ($a in $archivos) {
    $ruta = Join-Path $Origen $a
    if (-not (Test-Path -LiteralPath $ruta)) { throw "Falta el archivo $ruta" }
    $cuenta = @{}
    foreach ($r in (Read-XlsxRows $ruta | Where-Object { $_.Fila -gt 1 })) {
        if (-not $r.V['A']) { continue }
        $cant = [int]$r.V['A']
        $evento = ([string]$r.V['B']).Trim().ToUpper()
        $tipo = switch ($evento) { 'SALIDA' { 'Salida' } 'ENTRADA' { 'Entrada' } default { throw "Evento desconocido '$evento' en $a fila $($r.Fila)" } }
        $fecha = [DateTime]::FromOADate([double]$r.V['D']).ToString('yyyy-MM-dd')
        $destino = Resolve-Destino ([string]$r.V['E'])
        $texto = [string]$r.V['C']

        # Línea agrupada "TONER 230A (COLORES: CYAN, MAGENTA, NEGRO, AMARILLO)" -> 1 de cada color
        $partes = @()
        if ($texto -match 'COLORES') {
            $colores = @('Negro', 'Cian', 'Amarillo', 'Magenta')
            if ($cant -ne $colores.Count) { throw "Línea de colores con cantidad $cant en $a fila $($r.Fila)" }
            foreach ($c in $colores) { $partes += , @($porColor['230A'][$c], 1) }
        } else {
            $partes += , @((Resolve-Codigo $texto), $cant)
        }

        foreach ($p in $partes) {
            $clave = "$fecha|$tipo|$($p[0])|$($p[1])|$destino"
            $cuenta[$clave] = 1 + [int]$cuenta[$clave]
            if (-not $ejemplo.ContainsKey($clave)) {
                $ejemplo[$clave] = [ordered]@{ fecha = $fecha; tipo = $tipo; codigo = $p[0]; cantidad = $p[1]; agencia = $destino
                    referencia = $null; observacion = $null; origen = "$a fila $($r.Fila): $texto" }
            }
        }
    }
    foreach ($k in $cuenta.Keys) { if ($cuenta[$k] -gt [int]$maximos[$k]) { $maximos[$k] = $cuenta[$k] } }
}

# Duplicado confirmado por el usuario (la factura del pedido dice 40, no 80).
$dup = '2026-11-20|Entrada|W1510A|40|CENTRAL'
if ($maximos[$dup] -ne 2) { throw "Se esperaba el duplicado $dup" }
$maximos[$dup] = 1

$movimientos = @()
foreach ($k in ($maximos.Keys | Sort-Object)) {
    for ($i = 0; $i -lt $maximos[$k]; $i++) { $movimientos += $ejemplo[$k] }
}

# Referencia del último pedido (factura de noviembre).
foreach ($m in $movimientos) {
    if ($m.tipo -eq 'Entrada' -and $m.fecha -eq '2026-11-20') { $m.referencia = 'Pedido noviembre 2026' }
}

$agencias = @($movimientos | ForEach-Object { $_.agencia }) + 'CENTRAL' | Sort-Object -Unique |
    ForEach-Object { [ordered]@{ nombre = $_; region = $null } }

# ---------------------------------------------------------------- conteo 25/11
$fechaConteo = '2026-11-25'
$inv = Read-XlsxRows (Join-Path $Origen 'inventario-toners-2026-11-25 (1).xlsx') | Where-Object { $_.Fila -gt 1 -and $_.V['E'] -and $_.V['A'] -ne 'TOTAL' }
$detalles = @()
foreach ($r in $inv) {
    $mod = [string]$r.V['B']
    if ($mod -notmatch '(CF\d{3}A|W\d{4}A|S0\d{5})') { throw "Código no reconocido en el inventario: $mod" }
    $detalles += [ordered]@{ codigo = $Matches[1]; cantidad = [int]$r.V['E']; provisional = $false; pendiente = $false; nota = $null }
}
$totalConteo = 0; foreach ($d in $detalles) { $totalConteo += $d.cantidad }
if ($totalConteo -ne 147) { throw "El total del conteo es $totalConteo y el Excel dice 147" }

# No aparecen en el conteo: stock provisional = entradas − salidas desde el pedido del 20/11 hasta el 25/11
# (se asume que no quedaba nada antes de recibir el pedido). Pendiente de confirmación del usuario.
foreach ($cod in 'W1510A', 'CF258A') {
    $neto = 0
    foreach ($m in $movimientos | Where-Object { $_.codigo -eq $cod -and $_.fecha -ge '2026-11-20' -and $_.fecha -le $fechaConteo }) {
        if ($m.tipo -eq 'Entrada') { $neto += $m.cantidad } else { $neto -= $m.cantidad }
    }
    $detalles += [ordered]@{ codigo = $cod; cantidad = $neto; provisional = $true; pendiente = $false
        nota = 'no está en el conteo; = pedido 20/11 − salidas hasta 25/11' }
}
$detalles += [ordered]@{ codigo = 'KY-MA4500'; cantidad = $null; provisional = $false; pendiente = $true; nota = 'no está en el conteo' }

$seed = [ordered]@{
    generado = (Get-Date).ToString('yyyy-MM-dd HH:mm')
    toners = $toners
    agencias = @($agencias)
    movimientos = @($movimientos | Sort-Object { $_.fecha })
    conteo = [ordered]@{ fecha = $fechaConteo; observacion = 'Conteo físico del 25/11/2026 (stock inicial, importado de inventario-toners-2026-11-25.xlsx)'; detalles = $detalles }
}

New-Item -ItemType Directory -Force (Split-Path $Salida) | Out-Null
$json = $seed | ConvertTo-Json -Depth 6
[IO.File]::WriteAllText((Resolve-Path -LiteralPath (Split-Path $Salida)).Path + '\' + (Split-Path $Salida -Leaf), $json, (New-Object Text.UTF8Encoding $false))

"Tóner: $($toners.Count) | Agencias: $(@($agencias).Count) | Movimientos: $($movimientos.Count) | Conteo: $($detalles.Count) líneas"
"Generado: $Salida"
