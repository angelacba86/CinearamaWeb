-- ============================================================================
-- SCRIPT COMPLEMENTARIO 02 (SPRINT 2 - HU08)
-- Módulo de Onboarding y Preferencias Cinéfilas (Base para Watson Assistant)
-- Base de Datos: BD_CINERAMA (Complementario e idempotente - NO borra datos)
-- ============================================================================

USE BD_CINERAMA;
GO

-- ----------------------------------------------------------------------------
-- 1. TABLA Genero
-- ----------------------------------------------------------------------------
IF OBJECT_ID('Genero', 'U') IS NULL
BEGIN
    CREATE TABLE Genero (
        idGenero INT IDENTITY(1,1) PRIMARY KEY,
        nombreGenero VARCHAR(50) NOT NULL UNIQUE
    );
END
GO

-- Datos semilla de géneros cinematográficos (alineados a cartelera actual + estándar)
INSERT INTO Genero (nombreGenero)
SELECT g.nombreGenero
FROM (VALUES
    ('Acción'),
    ('Aventura'),
    ('Animación'),
    ('Ciencia Ficción'),
    ('Comedia'),
    ('Drama'),
    ('Fantasía'),
    ('Suspenso'),
    ('Terror'),
    ('Romance')
) AS g(nombreGenero)
WHERE NOT EXISTS (
    SELECT 1 FROM Genero existing WHERE existing.nombreGenero = g.nombreGenero
);
GO

-- También incorporar cualquier género distinto que ya exista en la tabla Pelicula
INSERT INTO Genero (nombreGenero)
SELECT DISTINCT LTRIM(RTRIM(p.genero))
FROM Pelicula p
WHERE p.genero IS NOT NULL
  AND LTRIM(RTRIM(p.genero)) <> ''
  AND NOT EXISTS (
      SELECT 1 FROM Genero existing WHERE existing.nombreGenero = LTRIM(RTRIM(p.genero))
  );
GO

-- ----------------------------------------------------------------------------
-- 2. TABLA PreferenciaUsuario
-- ----------------------------------------------------------------------------
IF OBJECT_ID('PreferenciaUsuario', 'U') IS NULL
BEGIN
    CREATE TABLE PreferenciaUsuario (
        idPreferencia INT IDENTITY(1,1) PRIMARY KEY,
        idUsuario INT NOT NULL,
        idGenero INT NOT NULL,
        formatoPreferido VARCHAR(30) NOT NULL DEFAULT '2D - Subtitulada',
        sedeHabitual INT NULL,
        fechaRegistro DATETIME NOT NULL DEFAULT GETDATE(),
        FOREIGN KEY (idUsuario) REFERENCES Usuario(idUsuario) ON DELETE CASCADE,
        FOREIGN KEY (idGenero) REFERENCES Genero(idGenero),
        FOREIGN KEY (sedeHabitual) REFERENCES Cine(idCine),
        CONSTRAINT UQ_PreferenciaUsuario_Genero UNIQUE (idUsuario, idGenero)
    );
END
GO

-- ----------------------------------------------------------------------------
-- 3. PROCEDIMIENTOS ALMACENADOS DE PREFERENCIAS CINÉFILAS (HU08)
-- ----------------------------------------------------------------------------

-- 3.1 Listar géneros disponibles
CREATE OR ALTER PROCEDURE sp_ListarGeneros
AS
BEGIN
    SET NOCOUNT ON;
    SELECT
        idGenero     AS IdGenero,
        nombreGenero AS NombreGenero
    FROM Genero
    ORDER BY nombreGenero ASC;
END;
GO

-- 3.2 Registrar o actualizar preferencias cinéfilas de un usuario
CREATE OR ALTER PROCEDURE sp_RegistrarPreferenciasUsuario
    @idUsuario INT,
    @generosIdsJson NVARCHAR(MAX), -- Ej: '[1, 4, 9]'
    @formatoPreferido VARCHAR(30) = '2D - Subtitulada',
    @sedeHabitual INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRANSACTION;
    BEGIN TRY
        IF NOT EXISTS (SELECT 1 FROM Usuario WHERE idUsuario = @idUsuario)
        BEGIN
            THROW 50020, 'No encontramos tu cuenta. Inicia sesión nuevamente e inténtalo otra vez.', 1;
        END

        DECLARE @GenerosTabla TABLE (idGenero INT);
        INSERT INTO @GenerosTabla (idGenero)
        SELECT DISTINCT CAST(value AS INT) FROM OPENJSON(@generosIdsJson);

        IF (SELECT COUNT(*) FROM @GenerosTabla) < 1
        BEGIN
            THROW 50021, 'Elige al menos 3 géneros que te gusten para darte mejores recomendaciones.', 1;
        END

        -- Reemplazar preferencias anteriores del usuario
        DELETE FROM PreferenciaUsuario WHERE idUsuario = @idUsuario;

        INSERT INTO PreferenciaUsuario (idUsuario, idGenero, formatoPreferido, sedeHabitual, fechaRegistro)
        SELECT @idUsuario, g.idGenero, ISNULL(@formatoPreferido, '2D - Subtitulada'), @sedeHabitual, GETDATE()
        FROM @GenerosTabla g
        INNER JOIN Genero cat ON cat.idGenero = g.idGenero;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- 3.3 Obtener preferencias cinéfilas guardadas del usuario
CREATE OR ALTER PROCEDURE sp_ObtenerPreferenciasUsuario
    @idUsuario INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT
        pu.idPreferencia     AS IdPreferencia,
        pu.idUsuario         AS IdUsuario,
        pu.idGenero          AS IdGenero,
        g.nombreGenero       AS NombreGenero,
        pu.formatoPreferido  AS FormatoPreferido,
        pu.sedeHabitual      AS SedeHabitual,
        c.nombre             AS NombreSedeHabitual
    FROM PreferenciaUsuario pu
    INNER JOIN Genero g ON pu.idGenero = g.idGenero
    LEFT JOIN Cine c ON pu.sedeHabitual = c.idCine
    WHERE pu.idUsuario = @idUsuario
    ORDER BY g.nombreGenero ASC;
END;
GO
