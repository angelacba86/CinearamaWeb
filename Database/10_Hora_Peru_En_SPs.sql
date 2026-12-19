-- ============================================================================
-- SCRIPT INCREMENTAL 10: HORA OFICIAL DE PERÚ (UTC-5) EN STORED PROCEDURES
-- Evita el desfase de +5 horas de GETDATE() en Azure SQL (UTC), asegurando
-- que los horarios disponibles de hoy coincidan siempre con la hora de Perú.
-- Seguro de re-ejecutar (idempotente).
-- ============================================================================

-- 1. sp_ListarCarteleraPorCine
CREATE OR ALTER PROCEDURE sp_ListarCarteleraPorCine
    @idCine INT = NULL,
    @ciudad VARCHAR(50) = NULL,
    @fecha DATETIME = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @ahoraPeru DATETIME = CAST(SYSDATETIMEOFFSET() AT TIME ZONE 'SA Pacific Standard Time' AS DATETIME);

    SELECT DISTINCT
        p.idPelicula        AS IdPelicula,
        p.titulo            AS Titulo,
        p.sinopsis          AS Sinopsis,
        p.duracionMinutos   AS DuracionMinutos,
        p.clasificacion     AS Clasificacion,
        p.genero            AS Genero,
        p.posterUrl         AS PosterUrl
    FROM Pelicula p
    INNER JOIN Funcion f ON p.idPelicula = f.idPelicula
    INNER JOIN Sala s ON f.idSala = s.idSala
    INNER JOIN Cine c ON s.idCine = c.idCine
    WHERE p.estado = 1
      AND (@idCine IS NULL OR @idCine = 0 OR s.idCine = @idCine)
      AND (@ciudad IS NULL OR @ciudad = '' OR c.ciudad = @ciudad)
      AND (
            (@fecha IS NULL AND f.horario >= @ahoraPeru)
         OR (@fecha IS NOT NULL AND CAST(f.horario AS DATE) = CAST(@fecha AS DATE))
      );
END;
GO

-- 2. usp_ObtenerFuncionesPorPelicula
CREATE OR ALTER PROCEDURE usp_ObtenerFuncionesPorPelicula
    @idPelicula INT,
    @idCine INT = 0,
    @fecha DATE = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @ahoraPeru DATETIME = CAST(SYSDATETIMEOFFSET() AT TIME ZONE 'SA Pacific Standard Time' AS DATETIME);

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
      AND f.horario >= @ahoraPeru
    ORDER BY f.horario ASC;
END;
GO

-- 3. sp_ObtenerHorariosDisponiblesHoy (TOP 15 para permitir filtrar franja horaria mañana/tarde/noche)
CREATE OR ALTER PROCEDURE sp_ObtenerHorariosDisponiblesHoy
    @tituloFiltro VARCHAR(150) = NULL,
    @idCine INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @ahoraPeru DATETIME = CAST(SYSDATETIMEOFFSET() AT TIME ZONE 'SA Pacific Standard Time' AS DATETIME);

    SELECT TOP 15
        f.idFuncion AS IdFuncion,
        p.idPelicula AS IdPelicula,
        p.titulo AS Titulo,
        c.nombre AS Cine,
        c.ciudad AS Ciudad,
        s.numeroSala AS NumeroSala,
        f.horario AS Horario,
        f.precioUnitario AS PrecioUnitario,
        (
            (SELECT COUNT(*) FROM Asiento a WHERE a.idSala = s.idSala)
            - (SELECT COUNT(*) FROM DetalleVentaAsiento dva INNER JOIN Venta v ON dva.idVenta = v.idVenta WHERE v.idFuncion = f.idFuncion)
        ) AS AsientosLibres
    FROM Funcion f
    INNER JOIN Pelicula p ON f.idPelicula = p.idPelicula
    INNER JOIN Sala s ON f.idSala = s.idSala
    INNER JOIN Cine c ON s.idCine = c.idCine
    WHERE p.estado = 1
      AND f.horario >= @ahoraPeru
      AND (@idCine IS NULL OR @idCine = 0 OR c.idCine = @idCine)
      AND (@tituloFiltro IS NULL OR @tituloFiltro = '' OR p.titulo LIKE '%' + @tituloFiltro + '%')
    ORDER BY f.horario ASC;
END;
GO

-- 4. sp_RecomendarPeliculasPorHistorial
CREATE OR ALTER PROCEDURE sp_RecomendarPeliculasPorHistorial
    @idUsuario INT = NULL,
    @idCine INT = NULL,
    @generoFiltro VARCHAR(50) = NULL,
    @clasificacionFiltro VARCHAR(20) = NULL,
    @duracionMax INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @ahoraPeru DATETIME = CAST(SYSDATETIMEOFFSET() AT TIME ZONE 'SA Pacific Standard Time' AS DATETIME);

    ;WITH PeliculasVistas AS (
        SELECT DISTINCT f.idPelicula
        FROM Venta v
        INNER JOIN Funcion f ON v.idFuncion = f.idFuncion
        WHERE @idUsuario IS NOT NULL AND v.idUsuario = @idUsuario
    ),
    GenerosHistorial AS (
        SELECT
            LTRIM(RTRIM(sp.value)) AS genero,
            COUNT(*) AS TotalCompras,
            CASE WHEN COUNT(*) >= 2 THEN 4 ELSE 2 END AS PesoHistorial
        FROM Venta v
        INNER JOIN Funcion f ON v.idFuncion = f.idFuncion
        INNER JOIN Pelicula p ON f.idPelicula = p.idPelicula
        CROSS APPLY STRING_SPLIT(p.genero, '/') sp
        WHERE @idUsuario IS NOT NULL
          AND v.idUsuario = @idUsuario
          AND LTRIM(RTRIM(sp.value)) <> ''
        GROUP BY LTRIM(RTRIM(sp.value))
    ),
    GenerosPreferidos AS (
        SELECT DISTINCT
            LTRIM(RTRIM(sp.value)) AS genero,
            5 AS PesoPreferencia
        FROM PreferenciaUsuario pu
        INNER JOIN Genero g ON pu.idGenero = g.idGenero
        CROSS APPLY STRING_SPLIT(g.nombreGenero, '/') sp
        WHERE @idUsuario IS NOT NULL
          AND pu.idUsuario = @idUsuario
          AND LTRIM(RTRIM(sp.value)) <> ''
    ),
    GenerosDescubiertos AS (
        SELECT gh.genero
        FROM GenerosHistorial gh
        WHERE gh.TotalCompras >= 2
          AND NOT EXISTS (
              SELECT 1 FROM GenerosPreferidos gp
              WHERE LOWER(gp.genero) = LOWER(gh.genero)
          )
    ),
    PopularidadPeliculas AS (
        SELECT
            f.idPelicula,
            COUNT(dva.idDetalle) AS TotalEntradasVendidas
        FROM Venta v
        INNER JOIN Funcion f ON v.idFuncion = f.idFuncion
        INNER JOIN DetalleVentaAsiento dva ON dva.idVenta = v.idVenta
        GROUP BY f.idPelicula
    ),
    FuncionesConDisponibilidad AS (
        SELECT
            f.idFuncion,
            f.idPelicula,
            f.horario,
            f.precioUnitario,
            ci.nombre AS NombreCine,
            (
                (SELECT COUNT(*) FROM Asiento a WHERE a.idSala = s.idSala)
                - (
                    SELECT COUNT(*)
                    FROM DetalleVentaAsiento dva
                    INNER JOIN Venta v ON dva.idVenta = v.idVenta
                    WHERE v.idFuncion = f.idFuncion
                )
            ) AS AsientosLibres
        FROM Funcion f
        INNER JOIN Sala s ON f.idSala = s.idSala
        INNER JOIN Cine ci ON s.idCine = ci.idCine
        WHERE f.horario >= @ahoraPeru
          AND (@idCine IS NULL OR @idCine = 0 OR s.idCine = @idCine)
    ),
    FuncionesDisponibles AS (
        SELECT
            fd.*,
            ROW_NUMBER() OVER (PARTITION BY fd.idPelicula ORDER BY fd.horario ASC, fd.AsientosLibres DESC) AS RnProxima
        FROM FuncionesConDisponibilidad fd
        WHERE fd.AsientosLibres > 0
    ),
    ResumenDisponibilidad AS (
        SELECT
            idPelicula,
            MIN(precioUnitario) AS PrecioMinimo
        FROM FuncionesDisponibles
        GROUP BY idPelicula
    ),
    Candidatas AS (
        SELECT
            p.idPelicula AS IdPelicula,
            p.titulo AS Titulo,
            p.genero AS Genero,
            p.duracionMinutos AS DuracionMinutos,
            p.clasificacion AS Clasificacion,
            p.sinopsis AS Sinopsis,
            p.posterUrl AS PosterUrl,
            (
                ISNULL((SELECT MAX(gh.PesoHistorial) FROM GenerosHistorial gh WHERE p.genero LIKE '%' + gh.genero + '%'), 0)
                + ISNULL((SELECT SUM(gp.PesoPreferencia) FROM GenerosPreferidos gp WHERE p.genero LIKE '%' + gp.genero + '%'), 0)
                + CASE WHEN @generoFiltro IS NOT NULL AND @generoFiltro <> '' AND p.genero LIKE '%' + @generoFiltro + '%' THEN 5 ELSE 0 END
                + CASE WHEN pv.idPelicula IS NULL THEN 1 ELSE -5 END
            ) AS PuntajeAfinidad,
            ISNULL(pop.TotalEntradasVendidas, 0) AS TotalEntradasVendidas,
            CASE WHEN pv.idPelicula IS NOT NULL THEN 1 ELSE 0 END AS YaVista,
            CASE
                WHEN EXISTS (SELECT 1 FROM GenerosPreferidos gp WHERE p.genero LIKE '%' + gp.genero + '%')
                  OR EXISTS (SELECT 1 FROM GenerosDescubiertos gd WHERE p.genero LIKE '%' + gd.genero + '%')
                THEN 1 ELSE 0
            END AS CoincidePreferido,
            prox.horario AS ProximoHorario,
            res.PrecioMinimo,
            prox.idFuncion AS IdProximaFuncion,
            prox.NombreCine,
            prox.AsientosLibres AS AsientosLibresProximaFuncion
        FROM Pelicula p
        INNER JOIN FuncionesDisponibles prox ON prox.idPelicula = p.idPelicula AND prox.RnProxima = 1
        INNER JOIN ResumenDisponibilidad res ON res.idPelicula = p.idPelicula
        LEFT JOIN PeliculasVistas pv ON p.idPelicula = pv.idPelicula
        LEFT JOIN PopularidadPeliculas pop ON pop.idPelicula = p.idPelicula
        WHERE p.estado = 1
          AND (@generoFiltro IS NULL OR @generoFiltro = '' OR p.genero LIKE '%' + @generoFiltro + '%')
          AND (
              @clasificacionFiltro IS NULL OR @clasificacionFiltro = ''
              OR UPPER(LTRIM(RTRIM(p.clasificacion))) = UPPER(LTRIM(RTRIM(@clasificacionFiltro)))
              OR (
                  UPPER(LTRIM(RTRIM(@clasificacionFiltro))) IN ('APT', 'APTA')
                  AND UPPER(LTRIM(RTRIM(p.clasificacion))) IN ('APT', 'APTA', 'APTA PARA TODOS')
              )
          )
          AND (@duracionMax IS NULL OR p.duracionMinutos <= @duracionMax)
    )
    SELECT TOP 3
        c.IdPelicula,
        c.Titulo,
        c.Genero,
        c.DuracionMinutos,
        c.Clasificacion,
        c.Sinopsis,
        c.PosterUrl,
        c.PuntajeAfinidad,
        c.ProximoHorario,
        c.PrecioMinimo,
        c.IdProximaFuncion,
        c.NombreCine,
        c.AsientosLibresProximaFuncion,
        c.TotalEntradasVendidas
    FROM Candidatas c
    WHERE
        @idUsuario IS NULL
        OR (@generoFiltro IS NOT NULL AND @generoFiltro <> '')
        OR (@clasificacionFiltro IS NOT NULL AND @clasificacionFiltro <> '')
        OR @duracionMax IS NOT NULL
        OR (NOT EXISTS (SELECT 1 FROM GenerosPreferidos) AND NOT EXISTS (SELECT 1 FROM GenerosDescubiertos))
        OR c.CoincidePreferido = 1
    ORDER BY
        c.YaVista ASC,
        c.PuntajeAfinidad DESC,
        c.TotalEntradasVendidas DESC,
        c.ProximoHorario ASC;
END;
GO
