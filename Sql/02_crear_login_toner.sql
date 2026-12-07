/* ============================================================================
   02 · Login login_toner y su usuario en ControlToner (permisos mínimos)
   Dónde:  servidor de base de datos 172.16.8.20, SSMS conectado como administrador (sysadmin),
           DESPUÉS de 01_restaurar_ControlToner.sql.
   Antes:  cambiar __CONTRASEÑA__ (abajo) por una clave fuerte. Es la misma que va en
           appsettings.Production.json del servidor de aplicaciones. No la guardes en este archivo después.
           Evitá los caracteres ; ' " en la clave (rompen la cadena de conexión).

   Permisos y por qué:
     db_datareader  → leer catálogos, movimientos y conteos.
     db_datawriter  → registrar salidas, entradas, conteos y editar catálogos.
     db_ddladmin    → la app aplica sola las migraciones de EF Core al iniciar (CREATE/ALTER TABLE, índices).
   No es dueño de la base, no es sysadmin y no tiene acceso a otras bases.
   Se puede correr varias veces: si el login ya existe, solo actualiza la clave y vuelve a asignar permisos.
   ============================================================================ */
SET NOCOUNT ON;

DECLARE @clave nvarchar(128) = N'__CONTRASEÑA__';   -- <<< CAMBIAR AQUÍ

IF @clave = N'__CONTRASEÑA__' OR LEN(@clave) < 12
BEGIN
    RAISERROR(N'Primero cambiá __CONTRASEÑA__ por una clave de al menos 12 caracteres. No se hizo ningún cambio.', 16, 1);
    SET NOEXEC ON;   -- detiene los lotes siguientes (después de cada GO)
END
ELSE IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'login_toner')
BEGIN
    DECLARE @crear nvarchar(max) = N'CREATE LOGIN login_toner WITH PASSWORD = N''' + REPLACE(@clave, N'''', N'''''')
        + N''', DEFAULT_DATABASE = ControlToner, CHECK_POLICY = ON, CHECK_EXPIRATION = OFF;';
    EXEC (@crear);
    PRINT N'Login login_toner creado.';
END
ELSE
BEGIN
    DECLARE @cambiar nvarchar(max) = N'ALTER LOGIN login_toner WITH PASSWORD = N''' + REPLACE(@clave, N'''', N'''''')
        + N''', CHECK_POLICY = ON, CHECK_EXPIRATION = OFF;';
    EXEC (@cambiar);
    PRINT N'Login login_toner ya existía: clave actualizada.';
END
GO

USE ControlToner;
GO

IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'login_toner')
    CREATE USER login_toner FOR LOGIN login_toner WITH DEFAULT_SCHEMA = dbo;
ELSE
    ALTER USER login_toner WITH LOGIN = login_toner, DEFAULT_SCHEMA = dbo;   -- re-vincula si quedó huérfano

ALTER ROLE db_datareader ADD MEMBER login_toner;
ALTER ROLE db_datawriter ADD MEMBER login_toner;
ALTER ROLE db_ddladmin   ADD MEMBER login_toner;

PRINT N'Usuario login_toner listo en ControlToner (lectura, escritura y migraciones).';
GO

SET NOEXEC OFF;
GO
