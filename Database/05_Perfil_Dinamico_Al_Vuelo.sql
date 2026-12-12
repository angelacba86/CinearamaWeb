-- ============================================================================
-- SCRIPT COMPLEMENTARIO 05 - PERFIL CINÉFILO DINÁMICO AL VUELO
-- Actualiza los 3 SPs para calcular al vuelo:
--   1) Géneros descubiertos por historial (>= 2 compras, no elegidos manualmente)
--   2) Sede habitual dinámica (>= 2 compras posteriores a la última edición manual)
--   3) Inclusión de géneros descubiertos en el motor de recomendación (Peso 4)
-- Idempotente: NO modifica tablas ni borra datos existentes.
-- ============================================================================

-- ----------------------------------------------------------------------------
-- 1. sp_ObtenerPreferenciasUsuario (Explicitos + Descubiertos + Sede dinámica)
-- ----------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE sp_ObtenerPreferenciasUsuario
    @idUsuario INT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @ultimaEdicionManual DATETIME = (
        SELECT MAX(fechaRegistro) FROM PreferenciaUsuario WHERE idUsuario = @idUsuario
    );
    DECLARE @sedeManual INT = (
        SELECT TOP 1 sedeHabitual FROM PreferenciaUsuario WHERE idUsuario = @idUsuario
    );
    DECLARE @formatoManual VARCHAR(30) = ISNULL((
        SELECT TOP 1 formatoPreferido FROM PreferenciaUsuario WHERE idUsuario = @idUsuario
    ), '2D - Subtitulada');

    -- Sede dinámica al vuelo: >= 2 compras posteriores a la última edición manual (o totales si no editó)
    DECLARE @sedeHistorial INT = (
        SELECT TOP 1 s.idCine
        FROM Venta v
        INNER JOIN Funcion f ON v.idFuncion = f.idFuncion
        INNER JOIN Sala s ON f.idSala = s.idSala
        WHERE v.idUsuario = @idUsuario
          AND (@ultimaEdicionManual IS NULL OR v.fecha > @ultimaEdicionManual)
        GROUP BY s.idCine
        HAVING COUNT(*) >= 2
        ORDER BY COUNT(*) DESC, MAX(v.fecha) DESC
    );

    DECLARE @sedeEfectiva INT = ISNULL(@sedeHistorial, @sedeManual);
    DECLARE @sedePorHistorial BIT = CASE
        WHEN @sedeHistorial IS NOT NULL AND (@sedeManual IS NULL OR @sedeHistorial <> @sedeManual) THEN 1
        ELSE 0
    END;
    DECLARE @nombreSedeEfectiva VARCHAR(100) = (
        SELECT nombre FROM Cine WHERE idCine = @sedeEfectiva
    );

    ;WITH GenerosExplicitosTokens AS (
        SELECT DISTINCT LTRIM(RTRIM(sp.value)) AS token
        FROM PreferenciaUsuario pu
        INNER JOIN Genero g ON pu.idGenero = g.idGenero
        CROSS APPLY STRING_SPLIT(g.nombreGenero, '/') sp
        WHERE pu.idUsuario = @idUsuario
          AND LTRIM(RTRIM(sp.value)) <> ''
    ),
    GenerosHistorial AS (
        SELECT
            LTRIM(RTRIM(sp.value)) AS NombreGenero,
            COUNT(*) AS CantidadCompras
        FROM Venta v
        INNER JOIN Funcion f ON v.idFuncion = f.idFuncion
        INNER JOIN Pelicula p ON f.idPelicula = p.idPelicula
        CROSS APPLY STRING_SPLIT(p.genero, '/') sp
        WHERE v.idUsuario = @idUsuario
          AND LTRIM(RTRIM(sp.value)) <> ''
        GROUP BY LTRIM(RTRIM(sp.value))
    ),
    Resultado AS (
        -- 1. Géneros elegidos explícitamente por el usuario
        SELECT
            pu.idPreferencia     AS IdPreferencia,
            pu.idUsuario         AS IdUsuario,
            pu.idGenero          AS IdGenero,
            g.nombreGenero       AS NombreGenero,
            @formatoManual       AS FormatoPreferido,
            @sedeEfectiva        AS SedeHabitual,
            @nombreSedeEfectiva  AS NombreSedeHabitual,
            'EXPLICITO'          AS Origen,
            ISNULL((
                SELECT MAX(gh.CantidadCompras)
                FROM GenerosHistorial gh
                WHERE g.nombreGenero LIKE '%' + gh.NombreGenero + '%'
            ), 0)                AS CantidadCompras,
            @sedePorHistorial    AS SedeActualizadaPorHistorial,
            0                    AS OrdenOrigen
        FROM PreferenciaUsuario pu
        INNER JOIN Genero g ON pu.idGenero = g.idGenero
        WHERE pu.idUsuario = @idUsuario

        UNION ALL

        -- 2. Géneros descubiertos al vuelo (>= 2 compras y no marcados explícitamente)
        SELECT
            0                            AS IdPreferencia,
            @idUsuario                   AS IdUsuario,
            ISNULL(g.idGenero, 0)        AS IdGenero,
            ISNULL(g.nombreGenero, gh.NombreGenero) AS NombreGenero,
            @formatoManual               AS FormatoPreferido,
            @sedeEfectiva                AS SedeHabitual,
            @nombreSedeEfectiva          AS NombreSedeHabitual,
            'HISTORIAL'                  AS Origen,
            gh.CantidadCompras           AS CantidadCompras,
            @sedePorHistorial            AS SedeActualizadaPorHistorial,
            1                            AS OrdenOrigen
        FROM GenerosHistorial gh
        LEFT JOIN Genero g ON LOWER(LTRIM(RTRIM(g.nombreGenero))) = LOWER(gh.NombreGenero)
        WHERE gh.CantidadCompras >= 2
          AND NOT EXISTS (
              SELECT 1
              FROM GenerosExplicitosTokens et
              WHERE LOWER(et.token) = LOWER(gh.NombreGenero)
          )
    )
    SELECT
        IdPreferencia,
        IdUsuario,
        IdGenero,
        NombreGenero,
        FormatoPreferido,
        SedeHabitual,
        NombreSedeHabitual,
        Origen,
        CantidadCompras,
        SedeActualizadaPorHistorial
    FROM Resultado
    ORDER BY OrdenOrigen ASC, CantidadCompras DESC, NombreGenero ASC;
END;
GO

-- ----------------------------------------------------------------------------
-- 2. sp_ObtenerPerfilCinefiloUsuario (Preferencias + Descubiertos + Sede dinámica)
-- ----------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE sp_ObtenerPerfilCinefiloUsuario
    @idUsuario INT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @ultimaEdicionManual DATETIME = (
        SELECT MAX(fechaRegistro) FROM PreferenciaUsuario WHERE idUsuario = @idUsuario
    );
    DECLARE @sedeManual INT = (
        SELECT TOP 1 sedeHabitual FROM PreferenciaUsuario WHERE idUsuario = @idUsuario
    );
    DECLARE @sedeHistorial INT = (
        SELECT TOP 1 s.idCine
        FROM Venta v
        INNER JOIN Funcion f ON v.idFuncion = f.idFuncion
        INNER JOIN Sala s ON f.idSala = s.idSala
        WHERE v.idUsuario = @idUsuario
          AND (@ultimaEdicionManual IS NULL OR v.fecha > @ultimaEdicionManual)
        GROUP BY s.idCine
        HAVING COUNT(*) >= 2
        ORDER BY COUNT(*) DESC, MAX(v.fecha) DESC
    );

    ;WITH GenerosExplicitosTokens AS (
        SELECT DISTINCT LTRIM(RTRIM(sp.value)) AS token
        FROM PreferenciaUsuario pu
        INNER JOIN Genero g ON pu.idGenero = g.idGenero
        CROSS APPLY STRING_SPLIT(g.nombreGenero, '/') sp
        WHERE pu.idUsuario = @idUsuario
          AND LTRIM(RTRIM(sp.value)) <> ''
    ),
    GenerosDescubiertos AS (
        SELECT
            LTRIM(RTRIM(sp.value)) AS genero,
            COUNT(*) AS totalCompras
        FROM Venta v
        INNER JOIN Funcion f ON v.idFuncion = f.idFuncion
        INNER JOIN Pelicula p ON f.idPelicula = p.idPelicula
        CROSS APPLY STRING_SPLIT(p.genero, '/') sp
        WHERE v.idUsuario = @idUsuario
          AND LTRIM(RTRIM(sp.value)) <> ''
        GROUP BY LTRIM(RTRIM(sp.value))
        HAVING COUNT(*) >= 2
    )
    SELECT
        u.idUsuario AS IdUsuario,
        LTRIM(RTRIM(u.nombres)) AS PrimerNombre,
        ISNULL(ur.puntosFidelizacion, 0) AS PuntosFidelizacion,
        (
            SELECT TOP 1 pu.formatoPreferido
            FROM PreferenciaUsuario pu
            WHERE pu.idUsuario = u.idUsuario
        ) AS FormatoPreferido,
        ISNULL(@sedeHistorial, @sedeManual) AS SedeHabitual,
        STUFF((
            SELECT ', ' + g.nombreGenero
            FROM PreferenciaUsuario pu2
            INNER JOIN Genero g ON pu2.idGenero = g.idGenero
            WHERE pu2.idUsuario = u.idUsuario
            ORDER BY g.nombreGenero
            FOR XML PATH(''), TYPE
        ).value('.', 'NVARCHAR(MAX)'), 1, 2, '') AS GenerosPreferidos,
        STUFF((
            SELECT ', ' + gd.genero
            FROM GenerosDescubiertos gd
            WHERE NOT EXISTS (
                SELECT 1 FROM GenerosExplicitosTokens et
                WHERE LOWER(et.token) = LOWER(gd.genero)
            )
            ORDER BY gd.totalCompras DESC, gd.genero ASC
            FOR XML PATH(''), TYPE
        ).value('.', 'NVARCHAR(MAX)'), 1, 2, '') AS GenerosDescubiertos,
        STUFF((
            SELECT DISTINCT ', ' + p.genero
            FROM Venta v
            INNER JOIN Funcion f ON v.idFuncion = f.idFuncion
            INNER JOIN Pelicula p ON f.idPelicula = p.idPelicula
            WHERE v.idUsuario = u.idUsuario
            FOR XML PATH(''), TYPE
        ).value('.', 'NVARCHAR(MAX)'), 1, 2, '') AS GenerosComprados
    FROM Usuario u
    LEFT JOIN UsuarioRegistrado ur ON u.idUsuario = ur.idUsuario
    WHERE u.idUsuario = @idUsuario;
END;
GO

-- ----------------------------------------------------------------------------
-- 3. sp_RecomendarPeliculasPorHistorial (Incluye Géneros Descubiertos al vuelo)
-- ----------------------------------------------------------------------------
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
            CASE WHEN pv.idPelicula IS NOT NULL THEN 1 ELSE 0 END AS YaVista,
            CASE
                WHEN EXISTS (SELECT 1 FROM GenerosPreferidos gp WHERE p.genero LIKE '%' + gp.genero + '%')
                  OR EXISTS (SELECT 1 FROM GenerosDescubiertos gd WHERE p.genero LIKE '%' + gd.genero + '%')
                THEN 1 ELSE 0
            END AS CoincidePreferido,
            MIN(f.horario) AS ProximoHorario,
            MIN(f.precioUnitario) AS PrecioMinimo
        FROM Pelicula p
        INNER JOIN Funcion f ON p.idPelicula = f.idPelicula
        INNER JOIN Sala s ON f.idSala = s.idSala
        LEFT JOIN PeliculasVistas pv ON p.idPelicula = pv.idPelicula
        WHERE p.estado = 1
          AND f.horario >= GETDATE()
          AND (@idCine IS NULL OR @idCine = 0 OR s.idCine = @idCine)
          AND (@generoFiltro IS NULL OR @generoFiltro = '' OR p.genero LIKE '%' + @generoFiltro + '%')
          AND (@clasificacionFiltro IS NULL OR @clasificacionFiltro = '' OR p.clasificacion = @clasificacionFiltro)
          AND (@duracionMax IS NULL OR p.duracionMinutos <= @duracionMax)
        GROUP BY p.idPelicula, p.titulo, p.genero, p.duracionMinutos, p.clasificacion, p.sinopsis, p.posterUrl, pv.idPelicula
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
        (
            SELECT TOP 1 f2.idFuncion
            FROM Funcion f2
            INNER JOIN Sala s2 ON f2.idSala = s2.idSala
            WHERE f2.idPelicula = c.IdPelicula
              AND f2.horario >= GETDATE()
              AND (@idCine IS NULL OR @idCine = 0 OR s2.idCine = @idCine)
            ORDER BY f2.horario ASC
        ) AS IdProximaFuncion,
        (
            SELECT TOP 1 ci.nombre
            FROM Funcion f2
            INNER JOIN Sala s2 ON f2.idSala = s2.idSala
            INNER JOIN Cine ci ON s2.idCine = ci.idCine
            WHERE f2.idPelicula = c.IdPelicula
              AND f2.horario >= GETDATE()
              AND (@idCine IS NULL OR @idCine = 0 OR s2.idCine = @idCine)
            ORDER BY f2.horario ASC
        ) AS NombreCine
    FROM Candidatas c
    WHERE
        @idUsuario IS NULL
        OR (@generoFiltro IS NOT NULL AND @generoFiltro <> '')
        OR (NOT EXISTS (SELECT 1 FROM GenerosPreferidos) AND NOT EXISTS (SELECT 1 FROM GenerosDescubiertos))
        OR c.CoincidePreferido = 1
    ORDER BY c.YaVista ASC, c.PuntajeAfinidad DESC, c.ProximoHorario ASC;
END;
GO
