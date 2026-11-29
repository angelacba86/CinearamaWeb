-- ============================================================================
-- SCRIPT COMPLEMENTARIO 01 (SPRINT 2 - HU10 / HU06 / HU07)
-- Módulo de Fidelización, Canje de Puntos, Método de Pago y Detalle de Boleto
-- Base de Datos: BD_CINERAMA (Complementario e idempotente - NO borra datos)
-- ============================================================================

USE BD_CINERAMA;
GO

-- ----------------------------------------------------------------------------
-- 1. NUEVAS COLUMNAS EN TABLA Venta (Idempotente)
-- ----------------------------------------------------------------------------
IF COL_LENGTH('Venta', 'puntosCanjeados') IS NULL
BEGIN
    ALTER TABLE Venta ADD puntosCanjeados INT NOT NULL CONSTRAINT DF_Venta_PuntosCanjeados DEFAULT 0;
END
GO

IF COL_LENGTH('Venta', 'montoDescuento') IS NULL
BEGIN
    ALTER TABLE Venta ADD montoDescuento DECIMAL(10,2) NOT NULL CONSTRAINT DF_Venta_MontoDescuento DEFAULT 0.00;
END
GO

IF COL_LENGTH('Venta', 'metodoPago') IS NULL
BEGIN
    ALTER TABLE Venta ADD metodoPago VARCHAR(30) NOT NULL CONSTRAINT DF_Venta_MetodoPago DEFAULT 'TARJETA';
END
GO

-- ----------------------------------------------------------------------------
-- 2. TABLA BeneficioFidelizacion (Catálogo de reglas de canje)
-- ----------------------------------------------------------------------------
IF OBJECT_ID('BeneficioFidelizacion', 'U') IS NULL
BEGIN
    CREATE TABLE BeneficioFidelizacion (
        idBeneficio INT IDENTITY(1,1) PRIMARY KEY,
        descripcion VARCHAR(150) NOT NULL,
        puntosRequeridos INT NOT NULL CHECK (puntosRequeridos > 0),
        tipoBeneficio VARCHAR(30) NOT NULL CHECK (tipoBeneficio IN ('ENTRADA_GRATIS', 'DESCUENTO_MONTO')),
        valorDescuento DECIMAL(10,2) NOT NULL DEFAULT 0.00,
        estadoActivo BIT NOT NULL DEFAULT 1
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM BeneficioFidelizacion WHERE tipoBeneficio = 'ENTRADA_GRATIS')
BEGIN
    INSERT INTO BeneficioFidelizacion (descripcion, puntosRequeridos, tipoBeneficio, valorDescuento, estadoActivo)
    VALUES ('1 Entrada 2D General Gratis (100 puntos)', 100, 'ENTRADA_GRATIS', 0.00, 1);
END
GO

IF NOT EXISTS (SELECT 1 FROM BeneficioFidelizacion WHERE tipoBeneficio = 'DESCUENTO_MONTO')
BEGIN
    INSERT INTO BeneficioFidelizacion (descripcion, puntosRequeridos, tipoBeneficio, valorDescuento, estadoActivo)
    VALUES ('Descuento de S/ 1.00 por cada 10 puntos canjeados', 10, 'DESCUENTO_MONTO', 1.00, 1);
END
GO

-- ----------------------------------------------------------------------------
-- 3. TABLA TransaccionPuntos (Libro contable / auditoría de puntos)
-- ----------------------------------------------------------------------------
IF OBJECT_ID('TransaccionPuntos', 'U') IS NULL
BEGIN
    CREATE TABLE TransaccionPuntos (
        idTransaccion INT IDENTITY(1,1) PRIMARY KEY,
        idUsuario INT NOT NULL,
        idVenta INT NULL,
        tipoMovimiento VARCHAR(30) NOT NULL CHECK (tipoMovimiento IN ('ACUMULACION', 'CANJE_ENTRADA', 'CANJE_DESCUENTO', 'REVERSION')),
        puntos INT NOT NULL,
        saldoResultante INT NOT NULL CHECK (saldoResultante >= 0),
        descripcion VARCHAR(200) NULL,
        fechaHora DATETIME NOT NULL DEFAULT GETDATE(),
        FOREIGN KEY (idUsuario) REFERENCES UsuarioRegistrado(idUsuario),
        FOREIGN KEY (idVenta) REFERENCES Venta(idVenta)
    );
END
GO

-- ----------------------------------------------------------------------------
-- 4. PROCEDIMIENTOS ALMACENADOS DE FIDELIZACIÓN Y CANJE (HU10)
-- ----------------------------------------------------------------------------

-- 4.1 Obtener catálogo de beneficios activos
CREATE OR ALTER PROCEDURE sp_ObtenerCatalogoBeneficios
AS
BEGIN
    SET NOCOUNT ON;
    SELECT
        idBeneficio      AS IdBeneficio,
        descripcion      AS Descripcion,
        puntosRequeridos AS PuntosRequeridos,
        tipoBeneficio    AS TipoBeneficio,
        valorDescuento   AS ValorDescuento,
        estadoActivo     AS EstadoActivo
    FROM BeneficioFidelizacion
    WHERE estadoActivo = 1
    ORDER BY puntosRequeridos DESC;
END;
GO

-- 4.2 Validar puntos disponibles del usuario
CREATE OR ALTER PROCEDURE sp_ValidarPuntosDisponibles
    @idUsuario INT,
    @puntosRequeridos INT,
    @esValido BIT OUTPUT,
    @saldoActual INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT @saldoActual = ISNULL(puntosFidelizacion, 0)
    FROM UsuarioRegistrado
    WHERE idUsuario = @idUsuario;

    IF @saldoActual IS NULL
        SET @saldoActual = 0;

    IF @puntosRequeridos >= 0 AND @saldoActual >= @puntosRequeridos
        SET @esValido = 1;
    ELSE
        SET @esValido = 0;
END;
GO

-- 4.3 Canjear puntos de forma atómica con bloqueo pesimista (UPDLOCK, HOLDLOCK)
CREATE OR ALTER PROCEDURE sp_CanjearPuntosFidelizacion
    @idUsuario INT,
    @idVenta INT = NULL,
    @tipoMovimiento VARCHAR(30), -- 'CANJE_ENTRADA' | 'CANJE_DESCUENTO'
    @puntosDebitar INT,
    @descripcion VARCHAR(200) = NULL,
    @saldoResultante INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    IF @puntosDebitar <= 0
    BEGIN
        THROW 50010, 'Elige una cantidad válida de puntos para canjear.', 1;
    END

    DECLARE @saldoActual INT;
    SELECT @saldoActual = puntosFidelizacion
    FROM UsuarioRegistrado WITH (UPDLOCK, HOLDLOCK)
    WHERE idUsuario = @idUsuario;

    IF @saldoActual IS NULL
    BEGIN
        THROW 50011, 'Inicia sesión o regístrate para acumular y canjear Puntos Cinerama.', 1;
    END

    IF @saldoActual < @puntosDebitar
    BEGIN
        THROW 50012, 'Aún no tienes suficientes puntos disponibles para este canje.', 1;
    END

    SET @saldoResultante = @saldoActual - @puntosDebitar;

    UPDATE UsuarioRegistrado
    SET puntosFidelizacion = @saldoResultante
    WHERE idUsuario = @idUsuario;

    INSERT INTO TransaccionPuntos (idUsuario, idVenta, tipoMovimiento, puntos, saldoResultante, descripcion)
    VALUES (@idUsuario, @idVenta, @tipoMovimiento, -@puntosDebitar, @saldoResultante, ISNULL(@descripcion, 'Canje de puntos en compra'));
END;
GO

-- 4.4 Revertir canje de puntos ante cancelación o error posterior
CREATE OR ALTER PROCEDURE sp_RevertirCanjePuntos
    @idUsuario INT,
    @idVenta INT,
    @puntosRevertir INT
AS
BEGIN
    SET NOCOUNT ON;
    IF @puntosRevertir <= 0 RETURN;

    BEGIN TRANSACTION;
    BEGIN TRY
        DECLARE @saldoActual INT;
        SELECT @saldoActual = puntosFidelizacion
        FROM UsuarioRegistrado WITH (UPDLOCK, HOLDLOCK)
        WHERE idUsuario = @idUsuario;

        IF @saldoActual IS NOT NULL
        BEGIN
            DECLARE @nuevoSaldo INT = @saldoActual + @puntosRevertir;

            UPDATE UsuarioRegistrado
            SET puntosFidelizacion = @nuevoSaldo
            WHERE idUsuario = @idUsuario;

            INSERT INTO TransaccionPuntos (idUsuario, idVenta, tipoMovimiento, puntos, saldoResultante, descripcion)
            VALUES (@idUsuario, @idVenta, 'REVERSION', @puntosRevertir, @nuevoSaldo, 'Reversión de puntos por cancelación de orden');
        END

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- 4.5 Aplicar descuento de puntos a una venta
CREATE OR ALTER PROCEDURE usp_AplicarDescuentoPuntosVenta
    @idVenta INT,
    @puntosCanjeados INT,
    @montoDescuento DECIMAL(10,2),
    @metodoPago VARCHAR(30) = 'TARJETA'
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE Venta
    SET puntosCanjeados = @puntosCanjeados,
        montoDescuento  = @montoDescuento,
        metodoPago      = @metodoPago,
        monto           = CASE WHEN monto - @montoDescuento < 0 THEN 0.00 ELSE monto - @montoDescuento END
    WHERE idVenta = @idVenta;
END;
GO

-- 4.6 Actualizar URL final del PDF generado en Boleto
CREATE OR ALTER PROCEDURE sp_ActualizarUrlPdfBoleto
    @idVenta INT,
    @urlPDF VARCHAR(500)
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE Boleto
    SET urlPDF = @urlPDF
    WHERE idVenta = @idVenta;
END;
GO

-- 4.7 Obtener datos completos del boleto para renderizado PDF con datos reales (HU07)
CREATE OR ALTER PROCEDURE sp_ObtenerDetalleBoleto
    @idVenta INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT
        v.idVenta,
        ISNULL(b.codigoQR, 'QR-CINERAMA-' + CAST(v.idVenta AS VARCHAR)) AS codigoTicket,
        ISNULL(b.urlPDF, '') AS urlPDF,
        LTRIM(RTRIM(u.nombres + ' ' + u.apellidos)) AS cliente,
        u.email AS emailCliente,
        p.titulo AS pelicula,
        c.nombre AS cine,
        'Sala ' + CAST(s.numeroSala AS VARCHAR) AS sala,
        f.horario AS fechaHora,
        f.precioUnitario AS precioUnitario,
        v.monto AS montoFinal,
        v.montoDescuento AS montoDescuento,
        v.puntosCanjeados AS puntosCanjeados,
        v.metodoPago AS metodoPago,
        STUFF((
            SELECT ', ' + a.codigo
            FROM DetalleVentaAsiento dva2
            INNER JOIN Asiento a ON dva2.idAsiento = a.idAsiento
            WHERE dva2.idVenta = v.idVenta
            ORDER BY a.codigo
            FOR XML PATH(''), TYPE
        ).value('.', 'NVARCHAR(MAX)'), 1, 2, '') AS asientosTexto
    FROM Venta v
    INNER JOIN Usuario u ON v.idUsuario = u.idUsuario
    INNER JOIN Funcion f ON v.idFuncion = f.idFuncion
    INNER JOIN Pelicula p ON f.idPelicula = p.idPelicula
    INNER JOIN Sala s ON f.idSala = s.idSala
    INNER JOIN Cine c ON s.idCine = c.idCine
    LEFT JOIN Boleto b ON b.idVenta = v.idVenta
    WHERE v.idVenta = @idVenta;
END;
GO

-- ----------------------------------------------------------------------------
-- 5. ACTUALIZACIÓN COMPATIBLE DE usp_FinalizarCompra (Concurrencia + Canje + Pago)
-- ----------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE usp_FinalizarCompra
    @idFuncion INT,
    @idUsuario INT,
    @asientosJson NVARCHAR(MAX), -- Cadena JSON simple: '[1, 2, 3]'
    @urlPDF VARCHAR(500),
    @idVentaResultado INT OUTPUT,
    @puntosCanjeados INT = 0,
    @tipoCanje VARCHAR(30) = 'NINGUNO', -- 'NINGUNO' | 'ENTRADA_GRATIS' | 'DESCUENTO_MONTO'
    @metodoPago VARCHAR(30) = 'TARJETA'
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRANSACTION;

    BEGIN TRY
        -- 1. Parsear los IDs de asientos solicitados desde el JSON
        DECLARE @AsientosTabla TABLE (idAsiento INT);
        INSERT INTO @AsientosTabla (idAsiento)
        SELECT DISTINCT CAST(value AS INT) FROM OPENJSON(@asientosJson);

        -- 2. VALIDACIÓN ANTI-DUPLICIDAD EN CONCURRENCIA
        IF EXISTS (
            SELECT 1
            FROM DetalleVentaAsiento dva WITH (UPDLOCK, SERIALIZABLE)
            INNER JOIN Venta v ON dva.idVenta = v.idVenta
            WHERE v.idFuncion = @idFuncion
              AND dva.idAsiento IN (SELECT idAsiento FROM @AsientosTabla)
        )
        BEGIN
            THROW 50001, '¡Uy! Alguien acaba de reservar una de tus butacas. Por favor, elige otros asientos disponibles.', 1;
        END

        -- 3. Validar cantidad de asientos elegidos y calcular monto bruto
        DECLARE @cantidad INT;
        SELECT @cantidad = COUNT(*) FROM @AsientosTabla;

        IF @cantidad = 0
        BEGIN
            THROW 50002, 'Elige al menos una butaca en el mapa para continuar con tu compra.', 1;
        END

        DECLARE @precioUnitario DECIMAL(10,2);
        SELECT @precioUnitario = precioUnitario FROM Funcion WHERE idFuncion = @idFuncion;

        IF @precioUnitario IS NULL
        BEGIN
            THROW 50003, 'Esta función ya no está disponible. Vuelve a la cartelera para elegir otro horario.', 1;
        END

        DECLARE @montoBruto DECIMAL(10,2) = @cantidad * @precioUnitario;
        DECLARE @montoDescuento DECIMAL(10,2) = 0.00;
        DECLARE @puntosEfectivos INT = 0;
        DECLARE @tipoMovCanje VARCHAR(30) = NULL;
        DECLARE @descCanje VARCHAR(200) = NULL;

        -- 4. Evaluar Canje de Puntos (HU10)
        IF ISNULL(@puntosCanjeados, 0) > 0 AND ISNULL(@tipoCanje, 'NINGUNO') <> 'NINGUNO'
        BEGIN
            IF NOT EXISTS (SELECT 1 FROM UsuarioRegistrado WHERE idUsuario = @idUsuario)
            BEGIN
                THROW 50011, 'Inicia sesión o regístrate para acumular y canjear Puntos Cinerama.', 1;
            END

            IF @tipoCanje = 'ENTRADA_GRATIS'
            BEGIN
                IF @puntosCanjeados < 100
                BEGIN
                    THROW 50013, 'Aún te faltan puntos para una entrada gratis (necesitas 100 pts).', 1;
                END
                SET @puntosEfectivos = 100;
                SET @montoDescuento = @precioUnitario;
                SET @tipoMovCanje = 'CANJE_ENTRADA';
                SET @descCanje = 'Canje de 100 puntos por 1 entrada 2D gratuita';
            END
            ELSE IF @tipoCanje = 'DESCUENTO_MONTO'
            BEGIN
                IF @puntosCanjeados < 10 OR (@puntosCanjeados % 10) <> 0
                BEGIN
                    THROW 50014, 'Puedes canjear tus puntos de 10 en 10 (cada 10 pts equivalen a S/ 1.00 de descuento).', 1;
                END
                SET @puntosEfectivos = @puntosCanjeados;
                SET @montoDescuento = CAST(@puntosEfectivos / 10 AS DECIMAL(10,2));
                IF @montoDescuento > @montoBruto
                BEGIN
                    SET @montoDescuento = @montoBruto;
                    SET @puntosEfectivos = CAST(FLOOR(@montoBruto) * 10 AS INT);
                END
                SET @tipoMovCanje = 'CANJE_DESCUENTO';
                SET @descCanje = 'Canje de ' + CAST(@puntosEfectivos AS VARCHAR) + ' puntos por S/ ' + CAST(@montoDescuento AS VARCHAR) + ' de descuento';
            END
        END

        DECLARE @montoFinal DECIMAL(10,2) = @montoBruto - @montoDescuento;
        IF @montoFinal < 0 SET @montoFinal = 0.00;

        -- 5. Registrar la venta
        EXEC sp_RegistrarVenta
            @idUsuario = @idUsuario,
            @idFuncion = @idFuncion,
            @monto = @montoBruto,
            @idVentaGenerado = @idVentaResultado OUTPUT;

        -- Actualizar columnas de descuento/canje/método de pago en Venta
        EXEC usp_AplicarDescuentoPuntosVenta
            @idVenta = @idVentaResultado,
            @puntosCanjeados = @puntosEfectivos,
            @montoDescuento = @montoDescuento,
            @metodoPago = @metodoPago;

        -- 6. Debitar puntos canjeados de forma atómica (si aplica)
        DECLARE @saldoTrasCanje INT = 0;
        IF @puntosEfectivos > 0
        BEGIN
            EXEC sp_CanjearPuntosFidelizacion
                @idUsuario = @idUsuario,
                @idVenta = @idVentaResultado,
                @tipoMovimiento = @tipoMovCanje,
                @puntosDebitar = @puntosEfectivos,
                @descripcion = @descCanje,
                @saldoResultante = @saldoTrasCanje OUTPUT;
        END

        -- 7. Ocupar asientos en la tabla intermedia para esta función
        INSERT INTO DetalleVentaAsiento (idVenta, idAsiento)
        SELECT @idVentaResultado, idAsiento FROM @AsientosTabla;

        -- 8. Generar registro del Boleto
        DECLARE @codigoQR VARCHAR(255) = 'QR-CINERAMA-' + CAST(@idVentaResultado AS VARCHAR);
        INSERT INTO Boleto (idVenta, codigoQR, urlPDF)
        VALUES (@idVentaResultado, @codigoQR, @urlPDF);

        -- 9. Acumular puntos si el usuario es registrado (10 puntos por boleto pagado)
        DECLARE @puntosGanados INT = 0;
        DECLARE @saldoFinal INT = 0;
        IF EXISTS (SELECT 1 FROM UsuarioRegistrado WHERE idUsuario = @idUsuario)
        BEGIN
            DECLARE @boletosPagados INT = CASE WHEN @tipoCanje = 'ENTRADA_GRATIS' AND @puntosEfectivos >= 100 THEN @cantidad - 1 ELSE @cantidad END;
            IF @boletosPagados > 0
            BEGIN
                SET @puntosGanados = @boletosPagados * 10;
                EXEC sp_AcumularPuntos @idUsuario = @idUsuario, @puntosGanados = @puntosGanados;

                SELECT @saldoFinal = puntosFidelizacion FROM UsuarioRegistrado WHERE idUsuario = @idUsuario;

                INSERT INTO TransaccionPuntos (idUsuario, idVenta, tipoMovimiento, puntos, saldoResultante, descripcion)
                VALUES (@idUsuario, @idVentaResultado, 'ACUMULACION', @puntosGanados, @saldoFinal,
                        'Acumulación de ' + CAST(@puntosGanados AS VARCHAR) + ' puntos por compra #' + CAST(@idVentaResultado AS VARCHAR));
            END
            ELSE
            BEGIN
                SELECT @saldoFinal = puntosFidelizacion FROM UsuarioRegistrado WHERE idUsuario = @idUsuario;
            END
        END

        -- 10. Devolver resumen completo de la venta
        SELECT
            @idVentaResultado AS idVenta,
            @codigoQR         AS codigoTicket,
            @urlPDF           AS urlPDF,
            @montoFinal       AS monto,
            @montoBruto       AS montoBruto,
            @montoDescuento   AS montoDescuento,
            @puntosEfectivos  AS puntosCanjeados,
            @puntosGanados    AS puntosGanados,
            @saldoFinal       AS saldoPuntosActual,
            @metodoPago       AS metodoPago;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- ----------------------------------------------------------------------------
-- 6. HISTORIAL DE MOVIMIENTOS DE PUNTOS (Para MiCuenta)
-- ----------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE sp_ObtenerMovimientosPuntos
    @idUsuario INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP 20
        idTransaccion,
        idVenta,
        tipoMovimiento,
        puntos,
        saldoResultante,
        descripcion,
        fechaHora
    FROM TransaccionPuntos
    WHERE idUsuario = @idUsuario
    ORDER BY fechaHora DESC, idTransaccion DESC;
END;
GO
