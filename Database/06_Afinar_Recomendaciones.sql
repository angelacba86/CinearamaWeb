-- ============================================================================
-- SCRIPT INCREMENTAL 06: AFINACIÓN DE MOTOR DE RECOMENDACIONES
--   1. Filtra únicamente funciones futuras con disponibilidad real (AsientosLibres > 0)
--   2. Incorpora popularidad real (TotalEntradasVendidas) para ranking en frío y desempates
--   3. Corrige filtros por plan (Apta/APT, @clasificacionFiltro, @duracionMax) para
--      usuarios logueados con preferencias definidas
--   4. Devuelve AsientosLibresProximaFuncion y TotalEntradasVendidas al backend
-- Seguro de re-ejecutar (idempotente).
-- ============================================================================

CREATE OR ALTER PROCEDURE sp_RecomendarPeliculasPorHistorial
    @idUsuario INT = NULL,
    @idCine INT = NULL,
    @generoFiltro VARCHAR(50) = NULL,
    @clasificacionFiltro VARCHAR(20) = NULL,
    @duracionMax INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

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
        WHERE f.horario >= GETDATE()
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
