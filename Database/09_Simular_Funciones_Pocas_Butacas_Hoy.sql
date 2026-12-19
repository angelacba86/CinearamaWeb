-- ============================================================================
-- SCRIPT DE SIMULACIÓN + SP WEB: 2 FUNCIONES DE HOY CON POCOS ASIENTOS LIBRES
-- Base de datos: BD_CINERAMA (compatible con SQL Server Local y Azure SQL)
-- 1. Asegura que usp_ObtenerFuncionesPorPelicula devuelva AsientosLibres.
-- 2. Usa un usuario invitado técnico ('simulacion.aforo@cinerama.pe') para no
--    ensuciar el historial ni los puntos de cuentas reales.
-- 3. Ocupa butacas en 2 funciones vigentes de HOY en CINERAMA PACIFICO:
--      - Spider-Man: Un Nuevo Día -> deja solo 8 butacas libres (ocupa E10-E11
--        para probar cómo CineramaBot esquiva ocupadas y sugiere las mejores libres).
--      - Moana 2                  -> deja solo 5 butacas libres.
-- Seguro de re-ejecutar (idempotente).
-- ============================================================================

CREATE OR ALTER PROCEDURE usp_ObtenerFuncionesPorPelicula
    @idPelicula INT,
    @idCine INT = 0,
    @fecha DATE = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        f.idFuncion         AS IdFuncion,
        f.idPelicula        AS IdPelicula,
        f.idSala            AS IdSala,
        s.numeroSala        AS NumeroSala,
        s.aforo             AS Aforo,
        c.idCine            AS IdCine,
        c.nombre            AS NombreCine,
        f.horario           AS FechaHora,
        f.precioUnitario    AS PrecioUnitario,
        (
            (SELECT COUNT(*) FROM Asiento a WHERE a.idSala = s.idSala)
            - (
                SELECT COUNT(*)
                FROM DetalleVentaAsiento dva
                INNER JOIN Venta v ON dva.idVenta = v.idVenta
                WHERE v.idFuncion = f.idFuncion
            )
        )                   AS AsientosLibres
    FROM Funcion f
    INNER JOIN Sala s ON f.idSala = s.idSala
    INNER JOIN Cine c ON s.idCine = c.idCine
    WHERE f.idPelicula = @idPelicula
      AND (@idCine = 0 OR s.idCine = @idCine)
      AND (@fecha IS NULL OR CAST(f.horario AS DATE) = @fecha)
      AND f.horario >= GETDATE()
    ORDER BY f.horario ASC;
END;
GO

SET NOCOUNT ON;

-- 1. Crear o recuperar usuario invitado técnico para la simulación
DECLARE @idUsuarioSim INT;
SELECT @idUsuarioSim = idUsuario FROM Usuario WHERE email = 'simulacion.aforo@cinerama.pe';

IF @idUsuarioSim IS NULL
BEGIN
    INSERT INTO Usuario (nombres, apellidos, email, tipoUsuario)
    VALUES ('Simulacion', 'Aforo Cinerama', 'simulacion.aforo@cinerama.pe', 'INVITADO');

    SET @idUsuarioSim = SCOPE_IDENTITY();

    IF NOT EXISTS (SELECT 1 FROM UsuarioInvitado WHERE idUsuario = @idUsuarioSim)
    BEGIN
        INSERT INTO UsuarioInvitado (idUsuario, fechaRegistro)
        VALUES (@idUsuarioSim, GETDATE());
    END;
END;

-- 2. Elegir las 2 funciones vigentes de HOY (según fecha del servidor) en CINERAMA PACIFICO (idCine = 1)
--    Si por la hora nocturna ya no quedaran funciones en la fecha de hoy, toma la primera función próxima.
DECLARE @hoyServidor DATE = CAST(GETDATE() AS DATE);

DECLARE @idFuncion1 INT;
SELECT TOP 1 @idFuncion1 = f.idFuncion
FROM Funcion f
INNER JOIN Pelicula p ON f.idPelicula = p.idPelicula
INNER JOIN Sala s ON f.idSala = s.idSala
WHERE p.titulo LIKE 'Spider-Man%'
  AND s.idCine = 1
  AND f.horario > GETDATE()
ORDER BY CASE WHEN CAST(f.horario AS DATE) = @hoyServidor THEN 0 ELSE 1 END, f.horario ASC;

DECLARE @idFuncion2 INT;
SELECT TOP 1 @idFuncion2 = f.idFuncion
FROM Funcion f
INNER JOIN Pelicula p ON f.idPelicula = p.idPelicula
INNER JOIN Sala s ON f.idSala = s.idSala
WHERE p.titulo LIKE 'Moana%'
  AND s.idCine = 1
  AND f.horario > GETDATE()
ORDER BY CASE WHEN CAST(f.horario AS DATE) = @hoyServidor THEN 0 ELSE 1 END, f.horario ASC;

-- 3. Simular Función 1 (Spider-Man): dejar solo 8 asientos libres (E8, E9, E12, E13, F9, F10, F11, G10)
--    E10 y E11 quedan ocupados a propósito para ver a CineramaBot elegir los siguientes mejores contiguos.
IF @idFuncion1 IS NOT NULL
BEGIN
    DECLARE @idSala1 INT, @precio1 DECIMAL(10,2), @libresActuales1 INT;
    SELECT @idSala1 = idSala, @precio1 = precioUnitario FROM Funcion WHERE idFuncion = @idFuncion1;

    SELECT @libresActuales1 = (SELECT COUNT(*) FROM Asiento WHERE idSala = @idSala1)
        - (SELECT COUNT(*) FROM DetalleVentaAsiento dva INNER JOIN Venta v ON dva.idVenta = v.idVenta WHERE v.idFuncion = @idFuncion1);

    IF @libresActuales1 > 15
    BEGIN
        DECLARE @idVentaSim1 INT;
        INSERT INTO Venta (idUsuario, idFuncion, monto, fecha, puntosCanjeados, montoDescuento, metodoPago)
        VALUES (@idUsuarioSim, @idFuncion1, @precio1 * 152, GETDATE(), 0, 0.00, 'TARJETA');
        SET @idVentaSim1 = SCOPE_IDENTITY();

        INSERT INTO DetalleVentaAsiento (idVenta, idAsiento)
        SELECT @idVentaSim1, a.idAsiento
        FROM Asiento a
        WHERE a.idSala = @idSala1
          AND a.codigo NOT IN ('E8', 'E9', 'E12', 'E13', 'F9', 'F10', 'F11', 'G10')
          AND NOT EXISTS (
              SELECT 1
              FROM DetalleVentaAsiento dva
              INNER JOIN Venta v ON dva.idVenta = v.idVenta
              WHERE v.idFuncion = @idFuncion1 AND dva.idAsiento = a.idAsiento
          );
    END;
END;

-- 4. Simular Función 2 (Moana 2): dejar solo 5 asientos libres (E9, E10, E11, D10, F10)
IF @idFuncion2 IS NOT NULL
BEGIN
    DECLARE @idSala2 INT, @precio2 DECIMAL(10,2), @libresActuales2 INT;
    SELECT @idSala2 = idSala, @precio2 = precioUnitario FROM Funcion WHERE idFuncion = @idFuncion2;

    SELECT @libresActuales2 = (SELECT COUNT(*) FROM Asiento WHERE idSala = @idSala2)
        - (SELECT COUNT(*) FROM DetalleVentaAsiento dva INNER JOIN Venta v ON dva.idVenta = v.idVenta WHERE v.idFuncion = @idFuncion2);

    IF @libresActuales2 > 15
    BEGIN
        DECLARE @idVentaSim2 INT;
        INSERT INTO Venta (idUsuario, idFuncion, monto, fecha, puntosCanjeados, montoDescuento, metodoPago)
        VALUES (@idUsuarioSim, @idFuncion2, @precio2 * 155, GETDATE(), 0, 0.00, 'TARJETA');
        SET @idVentaSim2 = SCOPE_IDENTITY();

        INSERT INTO DetalleVentaAsiento (idVenta, idAsiento)
        SELECT @idVentaSim2, a.idAsiento
        FROM Asiento a
        WHERE a.idSala = @idSala2
          AND a.codigo NOT IN ('E9', 'E10', 'E11', 'D10', 'F10')
          AND NOT EXISTS (
              SELECT 1
              FROM DetalleVentaAsiento dva
              INNER JOIN Venta v ON dva.idVenta = v.idVenta
              WHERE v.idFuncion = @idFuncion2 AND dva.idAsiento = a.idAsiento
          );
    END;
END;

-- 5. Verificar las 2 funciones simuladas
SELECT
    f.idFuncion,
    p.titulo AS Pelicula,
    c.nombre AS Cine,
    s.numeroSala AS Sala,
    f.horario AS Horario,
    (
        (SELECT COUNT(*) FROM Asiento a WHERE a.idSala = s.idSala)
        - (SELECT COUNT(*) FROM DetalleVentaAsiento dva INNER JOIN Venta v ON dva.idVenta = v.idVenta WHERE v.idFuncion = f.idFuncion)
    ) AS AsientosLibres
FROM Funcion f
INNER JOIN Pelicula p ON f.idPelicula = p.idPelicula
INNER JOIN Sala s ON f.idSala = s.idSala
INNER JOIN Cine c ON s.idCine = c.idCine
WHERE f.idFuncion IN (@idFuncion1, @idFuncion2)
ORDER BY f.horario ASC;
GO
