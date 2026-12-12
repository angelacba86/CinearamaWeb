-- ============================================================================
-- SCRIPT CONSOLIDADO PARA AZURE SQL DATABASE: BD_CINERAMA
-- Ejecutar conectado directamente a la base de datos BD_CINERAMA en Azure SQL
-- ============================================================================

-- 1. TABLAS PRINCIPALES
IF OBJECT_ID('Cine','U') IS NULL
CREATE TABLE Cine (
    idCine INT IDENTITY(1,1) PRIMARY KEY,
    nombre VARCHAR(100) NOT NULL,
    ciudad VARCHAR(100) NOT NULL,
    direccion VARCHAR(200) NOT NULL
);
IF OBJECT_ID('Sala','U') IS NULL
CREATE TABLE Sala (
    idSala INT IDENTITY(1,1) PRIMARY KEY,
    idCine INT NOT NULL FOREIGN KEY REFERENCES Cine(idCine),
    numeroSala INT NOT NULL,
    aforo INT NOT NULL
);
IF OBJECT_ID('Asiento','U') IS NULL
CREATE TABLE Asiento (
    idAsiento INT IDENTITY(1,1) PRIMARY KEY,
    idSala INT NOT NULL FOREIGN KEY REFERENCES Sala(idSala),
    codigo VARCHAR(10) NOT NULL
);
IF OBJECT_ID('Pelicula','U') IS NULL
CREATE TABLE Pelicula (
    idPelicula INT IDENTITY(1,1) PRIMARY KEY,
    titulo VARCHAR(150) NOT NULL,
    duracionMinutos INT NOT NULL,
    clasificacion VARCHAR(10) NOT NULL,
    genero VARCHAR(50) NOT NULL,
    sinopsis VARCHAR(MAX) NULL,
    posterUrl VARCHAR(500) NULL,
    estado BIT NOT NULL DEFAULT 1
);
IF OBJECT_ID('Funcion','U') IS NULL
CREATE TABLE Funcion (
    idFuncion INT IDENTITY(1,1) PRIMARY KEY,
    idPelicula INT NOT NULL FOREIGN KEY REFERENCES Pelicula(idPelicula),
    idSala INT NOT NULL FOREIGN KEY REFERENCES Sala(idSala),
    horario DATETIME NOT NULL,
    precioUnitario DECIMAL(10,2) NOT NULL DEFAULT 20.00
);
IF OBJECT_ID('Usuario','U') IS NULL
CREATE TABLE Usuario (
    idUsuario INT IDENTITY(1,1) PRIMARY KEY,
    nombres VARCHAR(100) NOT NULL,
    apellidos VARCHAR(100) NOT NULL,
    email VARCHAR(150) NOT NULL UNIQUE,
    tipoUsuario VARCHAR(20) NOT NULL CHECK (tipoUsuario IN ('REGISTRADO', 'INVITADO'))
);
IF OBJECT_ID('UsuarioRegistrado','U') IS NULL
CREATE TABLE UsuarioRegistrado (
    idUsuario INT PRIMARY KEY FOREIGN KEY REFERENCES Usuario(idUsuario) ON DELETE CASCADE,
    celular VARCHAR(20) NOT NULL,
    fechaNacimiento DATE NOT NULL,
    passwordHash VARCHAR(255) NOT NULL,
    puntosFidelizacion INT NOT NULL DEFAULT 0
);
IF OBJECT_ID('UsuarioInvitado','U') IS NULL
CREATE TABLE UsuarioInvitado (
    idUsuario INT PRIMARY KEY FOREIGN KEY REFERENCES Usuario(idUsuario) ON DELETE CASCADE,
    fechaRegistro DATETIME NOT NULL DEFAULT GETDATE()
);
IF OBJECT_ID('Venta','U') IS NULL
CREATE TABLE Venta (
    idVenta INT IDENTITY(1,1) PRIMARY KEY,
    idUsuario INT NOT NULL FOREIGN KEY REFERENCES Usuario(idUsuario),
    idFuncion INT NOT NULL FOREIGN KEY REFERENCES Funcion(idFuncion),
    monto DECIMAL(10,2) NOT NULL,
    fecha DATETIME NOT NULL DEFAULT GETDATE(),
    puntosCanjeados INT NOT NULL DEFAULT 0,
    montoDescuento DECIMAL(10,2) NOT NULL DEFAULT 0.00,
    metodoPago VARCHAR(30) NOT NULL DEFAULT 'TARJETA'
);
IF OBJECT_ID('DetalleVentaAsiento','U') IS NULL
CREATE TABLE DetalleVentaAsiento (
    idDetalle INT IDENTITY(1,1) PRIMARY KEY,
    idVenta INT NOT NULL FOREIGN KEY REFERENCES Venta(idVenta),
    idAsiento INT NOT NULL FOREIGN KEY REFERENCES Asiento(idAsiento)
);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Funcion_Asiento')
CREATE UNIQUE INDEX UX_Funcion_Asiento ON DetalleVentaAsiento (idAsiento, idVenta);
IF OBJECT_ID('Boleto','U') IS NULL
CREATE TABLE Boleto (
    idBoleto INT IDENTITY(1,1) PRIMARY KEY,
    idVenta INT NOT NULL FOREIGN KEY REFERENCES Venta(idVenta),
    codigoQR VARCHAR(255) NOT NULL,
    urlPDF VARCHAR(500) NOT NULL
);
IF OBJECT_ID('BeneficioFidelizacion','U') IS NULL
CREATE TABLE BeneficioFidelizacion (
    idBeneficio INT IDENTITY(1,1) PRIMARY KEY,
    descripcion VARCHAR(150) NOT NULL,
    puntosRequeridos INT NOT NULL CHECK (puntosRequeridos > 0),
    tipoBeneficio VARCHAR(30) NOT NULL CHECK (tipoBeneficio IN ('ENTRADA_GRATIS', 'DESCUENTO_MONTO')),
    valorDescuento DECIMAL(10,2) NOT NULL DEFAULT 0.00,
    estadoActivo BIT NOT NULL DEFAULT 1
);
IF OBJECT_ID('TransaccionPuntos','U') IS NULL
CREATE TABLE TransaccionPuntos (
    idTransaccion INT IDENTITY(1,1) PRIMARY KEY,
    idUsuario INT NOT NULL FOREIGN KEY REFERENCES UsuarioRegistrado(idUsuario),
    idVenta INT NULL FOREIGN KEY REFERENCES Venta(idVenta),
    tipoMovimiento VARCHAR(30) NOT NULL CHECK (tipoMovimiento IN ('ACUMULACION', 'CANJE_ENTRADA', 'CANJE_DESCUENTO', 'REVERSION')),
    puntos INT NOT NULL,
    saldoResultante INT NOT NULL CHECK (saldoResultante >= 0),
    descripcion VARCHAR(200) NULL,
    fechaHora DATETIME NOT NULL DEFAULT GETDATE()
);
IF OBJECT_ID('Genero','U') IS NULL
CREATE TABLE Genero (
    idGenero INT IDENTITY(1,1) PRIMARY KEY,
    nombreGenero VARCHAR(50) NOT NULL UNIQUE
);
IF OBJECT_ID('PreferenciaUsuario','U') IS NULL
CREATE TABLE PreferenciaUsuario (
    idPreferencia INT IDENTITY(1,1) PRIMARY KEY,
    idUsuario INT NOT NULL FOREIGN KEY REFERENCES Usuario(idUsuario) ON DELETE CASCADE,
    idGenero INT NOT NULL FOREIGN KEY REFERENCES Genero(idGenero),
    formatoPreferido VARCHAR(30) NOT NULL DEFAULT '2D - Subtitulada',
    sedeHabitual INT NULL FOREIGN KEY REFERENCES Cine(idCine),
    fechaRegistro DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT UQ_PreferenciaUsuario_Genero UNIQUE (idUsuario, idGenero)
);
GO
-- 2. DATOS SEMILLA (Cine, Sala, Pelicula, Usuario, Genero, Beneficio)
IF NOT EXISTS (SELECT 1 FROM Cine) BEGIN SET IDENTITY_INSERT Cine ON;
INSERT INTO Cine (idCine, nombre, ciudad, direccion) VALUES (1, 'CINERAMA PACIFICO', 'Lima', 'Av. José Pardo 121, Miraflores');
INSERT INTO Cine (idCine, nombre, ciudad, direccion) VALUES (2, 'CINERAMA MINKA', 'Callao', 'Av. Argentina 3093, Callao');
INSERT INTO Cine (idCine, nombre, ciudad, direccion) VALUES (3, 'CINERAMA CHIMBOTE', 'Chimbote', 'AV. V. RAUL H. DE LA TORRE MEGA PLAZA CHIMBOTE');
INSERT INTO Cine (idCine, nombre, ciudad, direccion) VALUES (4, 'CINERAMA PIURA', 'Piura', 'AV GRAU 1460 CC. PLAZA DEL SOL');
INSERT INTO Cine (idCine, nombre, ciudad, direccion) VALUES (5, 'CINERAMA TARAPOTO', 'Tarapoto', 'AV ALFONSO UGARTE 1360 TARAPOTO');
INSERT INTO Cine (idCine, nombre, ciudad, direccion) VALUES (6, 'CINERAMA CAJAMARCA MEGAPLAZA', 'Cajamarca', 'JR SOR MANUELA GIL 151 CC MEGAPLAZA CAJAMARCA');
INSERT INTO Cine (idCine, nombre, ciudad, direccion) VALUES (7, 'CINERAMA HUACHO', 'Huacho', 'COLON 601 CC PLAZA DEL SOL 2DO NIVEL');
INSERT INTO Cine (idCine, nombre, ciudad, direccion) VALUES (8, 'CINERAMA MOYOBAMBA', 'Moyobamba', 'JR MANUEL DEL AGUILA 542 MOYOBAMBA');
INSERT INTO Cine (idCine, nombre, ciudad, direccion) VALUES (9, 'CINERAMA CUSCO', 'Cusco', 'CALLE CRUZ VERDE 347 CC IMPERIAL PLAZA CUSCO');
INSERT INTO Cine (idCine, nombre, ciudad, direccion) VALUES (10, 'CINERAMA ICA MEGAPLAZA', 'Ica', 'AV LOS MAESTROS S/N CC MEGA PLAZA ICA');
INSERT INTO Cine (idCine, nombre, ciudad, direccion) VALUES (11, 'CINERAMA SOL', 'Ica', 'AV SAN MARTIN 727 CC PLAZA DEL SOL ICA - ICA - ICA');
SET IDENTITY_INSERT Cine OFF; END;
GO
IF NOT EXISTS (SELECT 1 FROM Sala) BEGIN SET IDENTITY_INSERT Sala ON;
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (1, 1, 1, 160);
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (2, 1, 2, 160);
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (3, 2, 1, 160);
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (4, 2, 2, 160);
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (5, 3, 1, 160);
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (6, 3, 2, 160);
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (7, 4, 1, 160);
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (8, 4, 2, 160);
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (9, 5, 1, 160);
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (10, 5, 2, 160);
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (11, 6, 1, 160);
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (12, 6, 2, 160);
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (13, 7, 1, 160);
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (14, 7, 2, 160);
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (15, 8, 1, 160);
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (16, 8, 2, 160);
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (17, 9, 1, 160);
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (18, 9, 2, 160);
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (19, 10, 1, 160);
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (20, 10, 2, 160);
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (21, 11, 1, 160);
INSERT INTO Sala (idSala, idCine, numeroSala, aforo) VALUES (22, 11, 2, 160);
SET IDENTITY_INSERT Sala OFF; END;
GO
IF NOT EXISTS (SELECT 1 FROM Pelicula) BEGIN SET IDENTITY_INSERT Pelicula ON;
INSERT INTO Pelicula (idPelicula, titulo, duracionMinutos, clasificacion, genero, sinopsis, posterUrl, estado) VALUES (1, 'Spider-Man: Un Nuevo Día', 145, '14+', 'Acción / Ciencia Ficción', 'Peter Parker intenta rehacer su vida de forma anónima mientras enfrenta nuevas amenazas en la ciudad de Nueva York.', 'https://res.cloudinary.com/cyeypvzh/image/upload/v1786499866/spiderman.jpg', 1);
INSERT INTO Pelicula (idPelicula, titulo, duracionMinutos, clasificacion, genero, sinopsis, posterUrl, estado) VALUES (2, 'Toy Story 5', 100, 'Apta', 'Animación / Aventura', 'Woody, Buzz y sus amigos se enfrentan a una era en la que la tecnología y los dispositivos electrónicos desafían el valor de los juguetes tradicionales.', 'https://res.cloudinary.com/cyeypvzh/image/upload/v1786499867/Toy-Story-5-poster.jpg', 1);
INSERT INTO Pelicula (idPelicula, titulo, duracionMinutos, clasificacion, genero, sinopsis, posterUrl, estado) VALUES (3, 'Minions & Monsters', 92, 'Apta', 'Animación / Comedia', 'Los traviesos Minions se embarcan en una divertida aventura al tropezar con misteriosas criaturas del mundo antiguo.', 'https://res.cloudinary.com/cyeypvzh/image/upload/v1786499866/minions.jpg', 1);
INSERT INTO Pelicula (idPelicula, titulo, duracionMinutos, clasificacion, genero, sinopsis, posterUrl, estado) VALUES (4, 'Moana 2', 100, 'Apta', 'Animación / Aventura', 'Moana recibe un llamado inesperado de sus ancestros navegantes y debe emprender un viaje hacia los mares lejanos de Oceanía.', 'https://res.cloudinary.com/cyeypvzh/image/upload/v1786499866/moana.jpg', 1);
INSERT INTO Pelicula (idPelicula, titulo, duracionMinutos, clasificacion, genero, sinopsis, posterUrl, estado) VALUES (5, 'Demon Slayer: To the Hashira Training', 104, '14+', 'Animación / Acción', 'Tanjiro y sus compañeros se someten a un riguroso entrenamiento con los pilares en preparación para la batalla definitiva contra Muzan Kibutsuji.', 'https://res.cloudinary.com/cyeypvzh/image/upload/v1786499866/demonslayer.webp', 1);
INSERT INTO Pelicula (idPelicula, titulo, duracionMinutos, clasificacion, genero, sinopsis, posterUrl, estado) VALUES (6, 'Dune: Parte Dos', 166, '14+', 'Ciencia Ficción / Drama', 'Paul Atreides se une a Chani y a los Fremen mientras busca venganza contra los conspiradores que destruyeron a su familia.', 'https://res.cloudinary.com/cyeypvzh/image/upload/v1786499866/dune2.webp', 1);
INSERT INTO Pelicula (idPelicula, titulo, duracionMinutos, clasificacion, genero, sinopsis, posterUrl, estado) VALUES (7, 'Noche Sin Paz 2', 110, '14+', 'Acción', 'Tras perder sus poderes mágicos, Papá Noel queda atrapado en un centro comercial controlado por un despiadado gánster y sus secuaces. Sin su magia y con el tiempo en contra, deberá proteger a los presentes y llamar a su mejor refuerzo: la Sra. Claus.', 'https://res.cloudinary.com/cyeypvzh/image/upload/HO00010030', 1);
INSERT INTO Pelicula (idPelicula, titulo, duracionMinutos, clasificacion, genero, sinopsis, posterUrl, estado) VALUES (8, 'La Caja del Demonio', 105, '14+', 'Terror', 'Tras la muerte de su madre, Ellen se muda a una zona rural y acoge en su casa a su primo Winthrop, un veterano con un oscuro pasado. Pronto comienzan a manifestarse aterradores fenómenos sobrenaturales ligados a una entidad mortal que lo persigue.', 'https://res.cloudinary.com/cyeypvzh/image/upload/lockbox', 1);
INSERT INTO Pelicula (idPelicula, titulo, duracionMinutos, clasificacion, genero, sinopsis, posterUrl, estado) VALUES (9, 'Los Juegos del Hambre: Amanecer en la Cosecha', 159, '14+', 'Acción / Ciencia Ficción', 'Ambientada 24 años antes de la saga original, sigue a un joven Haymitch Abernathy del Distrito 12 durante los 50° Juegos del Hambre, donde cada distrito debe enviar el doble de tributos y deberá usar toda su astucia para sobrevivir en una arena implacable.', 'https://res.cloudinary.com/cyeypvzh/image/upload/huger', 1);
SET IDENTITY_INSERT Pelicula OFF; END;
GO
IF NOT EXISTS (SELECT 1 FROM Usuario) BEGIN SET IDENTITY_INSERT Usuario ON;
INSERT INTO Usuario (idUsuario, nombres, apellidos, email, tipoUsuario) VALUES (1, 'Angela', 'Barrenechea', 'angela@mail.com', 'REGISTRADO');
INSERT INTO Usuario (idUsuario, nombres, apellidos, email, tipoUsuario) VALUES (2, 'Juan', 'Perez', 'juan@mail.com', 'REGISTRADO');
INSERT INTO Usuario (idUsuario, nombres, apellidos, email, tipoUsuario) VALUES (3, 'Usuario', 'Prueba Sprint2', 'sprint2.test.20261128.9003@cinerama.pe', 'REGISTRADO');
INSERT INTO Usuario (idUsuario, nombres, apellidos, email, tipoUsuario) VALUES (4, 'Angela', 'Barrenechea', 'angelaba18@gmail.com', 'REGISTRADO');
INSERT INTO Usuario (idUsuario, nombres, apellidos, email, tipoUsuario) VALUES (6, 'juan', 'perez', 'juan2@mail.com', 'REGISTRADO');
INSERT INTO Usuario (idUsuario, nombres, apellidos, email, tipoUsuario) VALUES (7, 'juana', 'garcia', 'jauana@mail.com', 'REGISTRADO');
SET IDENTITY_INSERT Usuario OFF;
INSERT INTO UsuarioRegistrado (idUsuario, celular, fechaNacimiento, passwordHash, puntosFidelizacion) VALUES (1, '985275884', '1998-04-12', 'clave123', 230);
INSERT INTO UsuarioRegistrado (idUsuario, celular, fechaNacimiento, passwordHash, puntosFidelizacion) VALUES (2, '985275884', '1998-05-15', 'clave123', 80);
INSERT INTO UsuarioRegistrado (idUsuario, celular, fechaNacimiento, passwordHash, puntosFidelizacion) VALUES (3, '999888777', '1998-05-15', 'Password123', 10);
INSERT INTO UsuarioRegistrado (idUsuario, celular, fechaNacimiento, passwordHash, puntosFidelizacion) VALUES (4, '985275884', '1986-09-19', 'prueba123', 80);
INSERT INTO UsuarioRegistrado (idUsuario, celular, fechaNacimiento, passwordHash, puntosFidelizacion) VALUES (6, '985275775', '1999-09-19', 'prueba123', 20);
INSERT INTO UsuarioRegistrado (idUsuario, celular, fechaNacimiento, passwordHash, puntosFidelizacion) VALUES (7, '999887765', '2000-01-19', 'clave123', 0);
END;
GO
IF NOT EXISTS (SELECT 1 FROM Genero) BEGIN
INSERT INTO Genero (nombreGenero) VALUES ('Acción');
INSERT INTO Genero (nombreGenero) VALUES ('Aventura');
INSERT INTO Genero (nombreGenero) VALUES ('Animación');
INSERT INTO Genero (nombreGenero) VALUES ('Ciencia Ficción');
INSERT INTO Genero (nombreGenero) VALUES ('Comedia');
INSERT INTO Genero (nombreGenero) VALUES ('Drama');
INSERT INTO Genero (nombreGenero) VALUES ('Fantasía');
INSERT INTO Genero (nombreGenero) VALUES ('Suspenso');
INSERT INTO Genero (nombreGenero) VALUES ('Terror');
INSERT INTO Genero (nombreGenero) VALUES ('Romance');
INSERT INTO Genero (nombreGenero) VALUES ('Acción / Ciencia Ficción');
INSERT INTO Genero (nombreGenero) VALUES ('Animación / Acción');
INSERT INTO Genero (nombreGenero) VALUES ('Animación / Aventura');
INSERT INTO Genero (nombreGenero) VALUES ('Animación / Comedia');
INSERT INTO Genero (nombreGenero) VALUES ('Ciencia Ficción / Drama');
END;
GO
IF NOT EXISTS (SELECT 1 FROM BeneficioFidelizacion) BEGIN
INSERT INTO BeneficioFidelizacion (descripcion, puntosRequeridos, tipoBeneficio, valorDescuento, estadoActivo) VALUES ('1 Entrada 2D General Gratis (100 puntos)', 100, 'ENTRADA_GRATIS', 0.00, 1);
INSERT INTO BeneficioFidelizacion (descripcion, puntosRequeridos, tipoBeneficio, valorDescuento, estadoActivo) VALUES ('Descuento de S/ 1.00 por cada 10 puntos canjeados', 10, 'DESCUENTO_MONTO', 1.00, 1);
END;
GO
-- 3. GENERACIÓN DE ASIENTOS Y FUNCIONES (PRÓXIMOS 14 DÍAS)
IF NOT EXISTS (SELECT 1 FROM Asiento)
BEGIN
    DECLARE @idSala INT;
    DECLARE curSala CURSOR FOR SELECT idSala FROM Sala;
    OPEN curSala;
    FETCH NEXT FROM curSala INTO @idSala;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        DECLARE @f INT = 0;
        WHILE @f < 8
        BEGIN
            DECLARE @n INT = 1;
            WHILE @n <= 12
            BEGIN
                INSERT INTO Asiento (idSala, codigo) VALUES (@idSala, CHAR(65 + @f) + CAST(@n AS VARCHAR));
                SET @n += 1;
            END
            SET @f += 1;
        END
        FETCH NEXT FROM curSala INTO @idSala;
    END
    CLOSE curSala;
    DEALLOCATE curSala;
END
GO

IF NOT EXISTS (SELECT 1 FROM Funcion)
BEGIN
    DECLARE @dia INT = 0;
    WHILE @dia < 14
    BEGIN
        DECLARE @fechaBase DATE = DATEADD(DAY, @dia, CAST(GETDATE() AS DATE));
        INSERT INTO Funcion (idPelicula, idSala, horario, precioUnitario)
        SELECT
            p.idPelicula,
            s.idSala,
            DATEADD(MINUTE, h.mins, CAST(@fechaBase AS DATETIME)),
            CASE WHEN s.numeroSala % 2 = 0 THEN 25.00 ELSE 18.00 END
        FROM Pelicula p
        INNER JOIN Sala s ON (p.idPelicula % 2) = (s.numeroSala % 2)
        CROSS JOIN (VALUES (870), (1065), (1230)) AS h(mins) -- 14:30, 17:45, 20:30
        WHERE p.estado = 1;
        SET @dia += 1;
    END
END
GO
-- 4. TODOS LOS PROCEDIMIENTOS ALMACENADOS
-- SP: sp_ActualizarUrlPdfBoleto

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
-- SP: sp_AcumularPuntos

-- ----------------------------------------------------------------------------
-- 4. PROCEDIMIENTOS ALMACENADOS
-- ----------------------------------------------------------------------------

-- A. Procedimiento para Acumular Puntos de Fidelización (OBJ 2)
CREATE OR ALTER PROCEDURE sp_AcumularPuntos
    @idUsuario INT,
    @puntosGanados INT
AS
BEGIN
    SET NOCOUNT ON;
    
    IF EXISTS (SELECT 1 FROM UsuarioRegistrado WHERE idUsuario = @idUsuario)
    BEGIN
        UPDATE UsuarioRegistrado
        SET puntosFidelizacion = puntosFidelizacion + @puntosGanados
        WHERE idUsuario = @idUsuario;
    END
END;
GO
-- SP: sp_AutenticarUsuario

-- ----------------------------------------------------------------------------
-- 2. SPs DE AUTENTICACIÓN Y USUARIOS
-- ----------------------------------------------------------------------------

-- Autenticación de usuarios (solo usuarios REGISTRADOS tienen password)
CREATE OR ALTER PROCEDURE sp_AutenticarUsuario
    @email VARCHAR(150),
    @passwordHash VARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT 
        u.idUsuario,
        u.nombres              AS Nombre,
        u.apellidos             AS Apellido,
        u.email,
        u.tipoUsuario,
        ur.puntosFidelizacion  AS PuntosAcumulados
    FROM Usuario u
    INNER JOIN UsuarioRegistrado ur ON u.idUsuario = ur.idUsuario
    WHERE u.email = @email 
      AND ur.passwordHash = @passwordHash;
END;
GO
-- SP: sp_CanjearPuntosFidelizacion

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
-- SP: sp_ListarCarteleraPorCine
CREATE OR ALTER PROCEDURE sp_ListarCarteleraPorCine
    @idCine INT = NULL,
    @ciudad VARCHAR(50) = NULL,
    @fecha DATETIME = NULL
AS
BEGIN
    SET NOCOUNT ON;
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
            (@fecha IS NULL AND f.horario >= GETDATE())
         OR (@fecha IS NOT NULL AND CAST(f.horario AS DATE) = CAST(@fecha AS DATE))
      );
END;
GO
-- SP: sp_ListarCines
CREATE OR ALTER PROCEDURE sp_ListarCines
    @ciudad VARCHAR(50) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT 
        idCine    AS IdCine, 
        nombre    AS Nombre, 
        direccion AS Direccion, 
        ciudad    AS Ciudad
    FROM Cine
    WHERE (@ciudad IS NULL OR @ciudad = '' OR ciudad = @ciudad)
    ORDER BY nombre ASC;
END;
GO
-- SP: sp_ListarCiudades
CREATE OR ALTER PROCEDURE sp_ListarCiudades
AS
BEGIN
    SET NOCOUNT ON;

    SELECT DISTINCT ciudad
    FROM Cine
    WHERE ciudad IS NOT NULL AND ciudad <> ''
    ORDER BY ciudad ASC;
END;
GO
-- SP: sp_ListarGeneros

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
-- SP: sp_ObtenerCatalogoBeneficios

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
-- SP: sp_ObtenerCinesPorPelicula
CREATE OR ALTER PROCEDURE sp_ObtenerCinesPorPelicula
    @idPelicula INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT DISTINCT 
        c.idCine    AS IdCine,
        c.nombre    AS Nombre,
        c.direccion AS Direccion,
        c.ciudad    AS Ciudad
    FROM Cine c
    INNER JOIN Sala s ON c.idCine = s.idCine
    INNER JOIN Funcion f ON s.idSala = f.idSala
    WHERE f.idPelicula = @idPelicula
      AND f.horario >= GETDATE()
    ORDER BY c.ciudad, c.nombre;
END;
GO
-- SP: sp_ObtenerDetalleBoleto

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
-- SP: sp_ObtenerDetallePelicula
CREATE OR ALTER PROCEDURE sp_ObtenerDetallePelicula
    @idPelicula INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT 
        idPelicula, 
        titulo, 
        sinopsis, 
        duracionMinutos, 
        clasificacion, 
        genero, 
        posterUrl
    FROM Pelicula
    WHERE idPelicula = @idPelicula AND estado = 1;
END;
GO
-- SP: sp_ObtenerHistorialCompras

-- Historial de compras por usuario
CREATE OR ALTER PROCEDURE sp_ObtenerHistorialCompras
    @idUsuario INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT 
        v.idVenta,
        b.codigoQR,
        v.fecha,
        v.monto,
        p.titulo AS pelicula,
        c.nombre AS cine,
        f.horario AS funcion
    FROM Venta v
    INNER JOIN Funcion f ON v.idFuncion = f.idFuncion
    INNER JOIN Pelicula p ON f.idPelicula = p.idPelicula
    INNER JOIN Sala s ON f.idSala = s.idSala
    INNER JOIN Cine c ON s.idCine = c.idCine
    LEFT JOIN Boleto b ON b.idVenta = v.idVenta
    WHERE v.idUsuario = @idUsuario
    ORDER BY v.fecha DESC;
END;
GO
-- SP: sp_ObtenerHorariosDisponiblesHoy

-- ----------------------------------------------------------------------------
-- 3. HORARIOS PRÓXIMOS CON DISPONIBILIDAD REAL DE ASIENTOS LIBRES
-- ----------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE sp_ObtenerHorariosDisponiblesHoy
    @tituloFiltro VARCHAR(150) = NULL,
    @idCine INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP 5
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
      AND f.horario >= GETDATE()
      AND (@idCine IS NULL OR @idCine = 0 OR c.idCine = @idCine)
      AND (@tituloFiltro IS NULL OR @tituloFiltro = '' OR p.titulo LIKE '%' + @tituloFiltro + '%')
    ORDER BY f.horario ASC;
END;
GO
-- SP: sp_ObtenerMapaAsientos

-- Consulta mapa de asientos (1 = Ocupado / 0 = Libre)
CREATE OR ALTER PROCEDURE sp_ObtenerMapaAsientos
    @idFuncion INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT 
        a.idAsiento, 
        a.codigo,
        CASE 
            WHEN dva.idDetalle IS NOT NULL THEN 1 
            ELSE 0 
        END AS ocupado
    FROM Funcion f
    INNER JOIN Sala s ON f.idSala = s.idSala
    INNER JOIN Asiento a ON s.idSala = a.idSala
    LEFT JOIN DetalleVentaAsiento dva ON a.idAsiento = dva.idAsiento 
        AND dva.idVenta IN (SELECT idVenta FROM Venta WHERE idFuncion = @idFuncion)
    WHERE f.idFuncion = @idFuncion
    ORDER BY a.codigo ASC;
END;
GO
-- SP: sp_ObtenerMovimientosPuntos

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
-- SP: sp_ObtenerPerfilCinefiloUsuario

-- ----------------------------------------------------------------------------
-- 1. PERFIL CINÉFILO CONSOLIDADO DEL USUARIO (Preferencias + Historial)
-- ----------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE sp_ObtenerPerfilCinefiloUsuario
    @idUsuario INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        u.idUsuario AS IdUsuario,
        LTRIM(RTRIM(u.nombres)) AS PrimerNombre,
        ISNULL(ur.puntosFidelizacion, 0) AS PuntosFidelizacion,
        (
            SELECT TOP 1 pu.formatoPreferido
            FROM PreferenciaUsuario pu
            WHERE pu.idUsuario = u.idUsuario
        ) AS FormatoPreferido,
        (
            SELECT TOP 1 pu.sedeHabitual
            FROM PreferenciaUsuario pu
            WHERE pu.idUsuario = u.idUsuario
        ) AS SedeHabitual,
        STUFF((
            SELECT ', ' + g.nombreGenero
            FROM PreferenciaUsuario pu2
            INNER JOIN Genero g ON pu2.idGenero = g.idGenero
            WHERE pu2.idUsuario = u.idUsuario
            ORDER BY g.nombreGenero
            FOR XML PATH(''), TYPE
        ).value('.', 'NVARCHAR(MAX)'), 1, 2, '') AS GenerosPreferidos,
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
-- SP: sp_ObtenerPreferenciasUsuario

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
-- SP: sp_ObtenerUltimoBoletoUsuario

-- ----------------------------------------------------------------------------
-- 4. OBTENER ÚLTIMO BOLETO DIGITAL DEL USUARIO (PARA DESCARGA RÁPIDA EN CHAT)
-- ----------------------------------------------------------------------------
CREATE OR ALTER PROCEDURE sp_ObtenerUltimoBoletoUsuario
    @idUsuario INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP 1
        v.idVenta AS IdVenta,
        ISNULL(b.codigoQR, 'QR-CINERAMA-' + CAST(v.idVenta AS VARCHAR)) AS CodigoTicket,
        ISNULL(b.urlPDF, '') AS UrlPDF,
        p.titulo AS Pelicula,
        c.nombre AS Cine,
        'Sala ' + CAST(s.numeroSala AS VARCHAR) AS Sala,
        f.horario AS Horario,
        v.monto AS MontoFinal,
        v.fecha AS FechaCompra
    FROM Venta v
    INNER JOIN Funcion f ON v.idFuncion = f.idFuncion
    INNER JOIN Pelicula p ON f.idPelicula = p.idPelicula
    INNER JOIN Sala s ON f.idSala = s.idSala
    INNER JOIN Cine c ON s.idCine = c.idCine
    LEFT JOIN Boleto b ON b.idVenta = v.idVenta
    WHERE v.idUsuario = @idUsuario
    ORDER BY v.fecha DESC, v.idVenta DESC;
END;
GO
-- SP: sp_RecomendarPeliculasPorHistorial

-- ----------------------------------------------------------------------------
-- 2. MOTOR DE SCORING DE RECOMENDACIÓN DE PELÍCULAS (TOP 3)
--    Peso 5: Género coincide con preferencias cinéfilas declaradas (HU08 - prioridad principal)
--    Peso 2..4: Género coincide con historial de compras del usuario (tope 4 para no opacar favoritos)
--    Peso 5: Coincidencia directa con género solicitado explícitamente
--    Soporta géneros compuestos ("Acción / Ciencia Ficción") mediante STRING_SPLIT
--    Excluye películas que el usuario ya compró (cuando existen otras opciones)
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
-- SP: sp_RegistrarPreferenciasUsuario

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
-- SP: sp_RegistrarUsuarioCliente

-- Registro de nuevo cliente (inserta en Usuario + UsuarioRegistrado)
CREATE OR ALTER PROCEDURE sp_RegistrarUsuarioCliente
    @nombres VARCHAR(100),
    @apellidos VARCHAR(100),
    @email VARCHAR(150),
    @passwordHash VARCHAR(255),
    @celular VARCHAR(20),
    @fechaNacimiento DATE
AS
BEGIN
    SET NOCOUNT ON;
    BEGIN TRANSACTION;
    BEGIN TRY
        DECLARE @NuevoId INT;

        INSERT INTO Usuario (nombres, apellidos, email, tipoUsuario)
        VALUES (@nombres, @apellidos, @email, 'REGISTRADO');

        SET @NuevoId = SCOPE_IDENTITY();

        INSERT INTO UsuarioRegistrado (idUsuario, celular, fechaNacimiento, passwordHash, puntosFidelizacion)
        VALUES (@NuevoId, @celular, @fechaNacimiento, @passwordHash, 0);

        COMMIT TRANSACTION;
        SELECT @NuevoId AS idUsuario;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO
-- SP: sp_RegistrarVenta

-- B. Procedimiento para Registrar Venta (Trazabilidad)
CREATE OR ALTER PROCEDURE sp_RegistrarVenta
    @idUsuario INT,
    @idFuncion INT,
    @monto DECIMAL(10,2),
    @idVentaGenerado INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    
    INSERT INTO Venta (idUsuario, idFuncion, monto, fecha)
    VALUES (@idUsuario, @idFuncion, @monto, GETDATE());
    
    SET @idVentaGenerado = SCOPE_IDENTITY();
END;
GO
-- SP: sp_RevertirCanjePuntos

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
-- SP: sp_ValidarPuntosDisponibles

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
-- SP: usp_AplicarDescuentoPuntosVenta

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
-- SP: usp_FinalizarCompra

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
-- SP: usp_ListarCines

-- ============================================================================
-- PROCEDIMIENTOS ALMACENADOS ADAPTADOS AL ESQUEMA REAL DE bd_cineramav2.sql
-- ============================================================================
-- Cambios respecto a la versión original:
--  - Nombres de tablas/columnas ajustados (Cine.idCine, Pelicula.duracionMinutos,
--    Funcion.horario, Funcion.precioUnitario, Asiento.codigo, DetalleVentaAsiento, etc.)
--  - Se quitaron filtros por columnas "estado" que no existen en Cine/Pelicula.
--  - password_hash y puntosFidelizacion viven en UsuarioRegistrado, no en Usuario.
--  - Venta no tiene estado_venta ni codigo_ticket; se usa Boleto.codigoQR como referencia.
-- ============================================================================

-- ----------------------------------------------------------------------------
-- 1. SPs DE CONSULTA Y FILTROS
-- ----------------------------------------------------------------------------

-- Lista cines para el combo único (Cine - Ciudad)
CREATE OR ALTER PROCEDURE usp_ListarCines
AS
BEGIN
    SET NOCOUNT ON;
    SELECT 
        idCine, 
        (nombre + ' - ' + ciudad) AS nombreMostrar,
        ciudad,
        direccion 
    FROM Cine;
END;
GO
-- SP: usp_ObtenerFuncionesPorPelicula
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
        f.precioUnitario    AS PrecioUnitario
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
