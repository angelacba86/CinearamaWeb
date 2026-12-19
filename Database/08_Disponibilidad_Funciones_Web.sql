-- ============================================================================
-- SCRIPT INCREMENTAL: DISPONIBILIDAD REAL DE ASIENTOS EN HORARIOS WEB
-- Actualiza usp_ObtenerFuncionesPorPelicula para devolver AsientosLibres
-- y permitir mostrar avisos de "¡Quedan pocas!" y "Agotado" en la web.
-- Compatible con SQL Server Local y Azure SQL (idempotente).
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
