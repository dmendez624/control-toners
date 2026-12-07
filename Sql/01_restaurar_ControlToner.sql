/* ============================================================================
   01 · Restaurar la base ControlToner desde el respaldo de la PC
   Dónde:  servidor de base de datos 172.16.8.20, SSMS conectado como administrador (sysadmin).
   Antes:  copiar ControlToner.bak a C:\Respaldos\toner\ en ese servidor.

   - Si ControlToner YA existe, primero la respalda en C:\Respaldos\toner\ControlToner_previo_AAAAMMDD_HHMM.bak
     y después la reemplaza.
   - Los archivos .mdf/.ldf van a las carpetas de datos y de log por defecto de la instancia.
   - NO usar la importación --importar de la app: los datos reales viven en este .bak.
   ============================================================================ */
SET NOCOUNT ON;

DECLARE @bak    nvarchar(400) = N'C:\Respaldos\toner\ControlToner.bak';
DECLARE @datos  nvarchar(400) = CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS nvarchar(400));
DECLARE @logs   nvarchar(400) = CAST(SERVERPROPERTY('InstanceDefaultLogPath') AS nvarchar(400));
DECLARE @mdf    nvarchar(400) = @datos + N'ControlToner.mdf';
DECLARE @ldf    nvarchar(400) = @logs + N'ControlToner_log.ldf';

PRINT N'Respaldo a restaurar: ' + @bak;
PRINT N'Datos -> ' + @mdf;
PRINT N'Log   -> ' + @ldf;

-- 1) El .bak se puede leer y está sano (si falla aquí: revisar ruta y permisos de la cuenta del servicio de SQL).
RESTORE VERIFYONLY FROM DISK = @bak;

-- 2) Si la base ya existe, respaldarla antes de reemplazarla.
IF DB_ID(N'ControlToner') IS NOT NULL
BEGIN
    DECLARE @previo nvarchar(400) = N'C:\Respaldos\toner\ControlToner_previo_'
        + FORMAT(SYSDATETIME(), 'yyyyMMdd_HHmm') + N'.bak';
    PRINT N'ControlToner ya existe: respaldando en ' + @previo;
    BACKUP DATABASE ControlToner TO DISK = @previo WITH COPY_ONLY, INIT, CHECKSUM;
    ALTER DATABASE ControlToner SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
END

-- 3) Restaurar (nombres lógicos de los archivos en el .bak: ControlToner y ControlToner_log).
RESTORE DATABASE ControlToner FROM DISK = @bak
    WITH MOVE N'ControlToner' TO @mdf,
         MOVE N'ControlToner_log' TO @ldf,
         REPLACE, RECOVERY, STATS = 25;

ALTER DATABASE ControlToner SET MULTI_USER;

-- 4) El dueño original era un usuario de Windows de la PC (no existe aquí): se asigna a sa.
ALTER AUTHORIZATION ON DATABASE::ControlToner TO sa;

-- 5) Comprobación rápida.
SELECT
    (SELECT COUNT(*) FROM ControlToner.dbo.Toner WHERE Activo = 1)         AS TonerActivos,
    (SELECT COUNT(*) FROM ControlToner.dbo.Agencia WHERE Activa = 1)       AS AgenciasActivas,
    (SELECT COUNT(*) FROM ControlToner.dbo.Movimiento)                     AS Movimientos,
    (SELECT MAX(Fecha) FROM ControlToner.dbo.Movimiento)                   AS UltimoMovimiento,
    (SELECT COUNT(*) FROM ControlToner.dbo.__EFMigrationsHistory)          AS Migraciones;
