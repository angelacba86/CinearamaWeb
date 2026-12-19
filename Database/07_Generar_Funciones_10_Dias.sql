-- ============================================================================
-- SCRIPT INCREMENTAL: GENERAR HORARIOS NUEVOS POR 10 DÍAS PARA TODAS LAS PELÍCULAS
-- Base de datos: BD_CINERAMA (compatible con SQL Server Local y Azure SQL)
-- Genera 4 funciones diarias (14:30, 17:30, 20:15, 23:15) para todas las
-- películas activas en todas las sedes (11 cines) desde hoy hasta +10 días.
-- Seguro de re-ejecutar (idempotente).
-- ============================================================================

SET NOCOUNT ON;

-- Fecha actual en hora de Perú (UTC-5) para consistencia entre Local y Azure SQL
DECLARE @hoyPeru DATE = CAST(SYSDATETIMEOFFSET() AT TIME ZONE 'SA Pacific Standard Time' AS DATE);
DECLARE @ahoraServidor DATETIME = GETDATE();
DECLARE @dia INT = 0;

WHILE @dia <= 10
BEGIN
    DECLARE @fechaBase DATE = DATEADD(DAY, @dia, @hoyPeru);

    INSERT INTO Funcion (idPelicula, idSala, horario, precioUnitario)
    SELECT
        p.idPelicula,
        s.idSala,
        DATEADD(MINUTE, h.mins, CAST(@fechaBase AS DATETIME)) AS horario,
        CAST(h.precioBase + CASE WHEN s.numeroSala % 2 = 0 THEN 3.00 ELSE 0.00 END AS DECIMAL(10, 2)) AS precioUnitario
    FROM Pelicula p
    INNER JOIN Sala s ON (p.idPelicula % 2) = (s.numeroSala % 2)
    CROSS JOIN (
        VALUES
            (870,  18.00), -- 14:30
            (1050, 20.50), -- 17:30
            (1215, 23.00), -- 20:15
            (1395, 21.00)  -- 23:15
    ) AS h(mins, precioBase)
    WHERE p.estado = 1
      AND DATEADD(MINUTE, h.mins, CAST(@fechaBase AS DATETIME)) > @ahoraServidor
      AND NOT EXISTS (
          SELECT 1
          FROM Funcion f
          WHERE f.idPelicula = p.idPelicula
            AND f.idSala = s.idSala
            AND f.horario = DATEADD(MINUTE, h.mins, CAST(@fechaBase AS DATETIME))
      );

    SET @dia += 1;
END;

-- Resumen de verificación
SELECT
    p.idPelicula,
    p.titulo,
    COUNT(f.idFuncion) AS FuncionesFuturas,
    MIN(f.horario) AS PrimeraFuncion,
    MAX(f.horario) AS UltimaFuncion
FROM Pelicula p
LEFT JOIN Funcion f ON p.idPelicula = f.idPelicula AND f.horario >= GETDATE()
WHERE p.estado = 1
GROUP BY p.idPelicula, p.titulo
ORDER BY p.idPelicula;
GO
