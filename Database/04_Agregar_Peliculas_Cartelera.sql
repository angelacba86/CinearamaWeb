-- ============================================================================
-- SCRIPT INCREMENTAL: AGREGAR 3 PELICULAS NUEVAS A LA CARTELERA + FUNCIONES
-- Peliculas:
--   1. Noche Sin Paz 2 (Acción)
--   2. La Caja del Demonio (Terror)
--   3. Los Juegos del Hambre: Amanecer en la Cosecha (Acción / Ciencia Ficción)
-- Seguro de re-ejecutar (idempotente).
-- ============================================================================

SET NOCOUNT ON;

-- 1. Insertar peliculas si no existen
IF NOT EXISTS (SELECT 1 FROM Pelicula WHERE titulo = 'Noche Sin Paz 2')
BEGIN
    INSERT INTO Pelicula (titulo, duracionMinutos, clasificacion, genero, sinopsis, posterUrl, estado)
    VALUES (
        'Noche Sin Paz 2',
        110,
        '14+',
        'Acción',
        'Tras perder sus poderes mágicos, Papá Noel queda atrapado en un centro comercial controlado por un despiadado gánster y sus secuaces. Sin su magia y con el tiempo en contra, deberá proteger a los presentes y llamar a su mejor refuerzo: la Sra. Claus.',
        'https://res.cloudinary.com/cyeypvzh/image/upload/HO00010030',
        1
    );
END;

IF NOT EXISTS (SELECT 1 FROM Pelicula WHERE titulo = 'La Caja del Demonio')
BEGIN
    INSERT INTO Pelicula (titulo, duracionMinutos, clasificacion, genero, sinopsis, posterUrl, estado)
    VALUES (
        'La Caja del Demonio',
        105,
        '14+',
        'Terror',
        'Tras la muerte de su madre, Ellen se muda a una zona rural y acoge en su casa a su primo Winthrop, un veterano con un oscuro pasado. Pronto comienzan a manifestarse aterradores fenómenos sobrenaturales ligados a una entidad mortal que lo persigue.',
        'https://res.cloudinary.com/cyeypvzh/image/upload/lockbox',
        1
    );
END;

IF NOT EXISTS (SELECT 1 FROM Pelicula WHERE titulo = 'Los Juegos del Hambre: Amanecer en la Cosecha')
BEGIN
    INSERT INTO Pelicula (titulo, duracionMinutos, clasificacion, genero, sinopsis, posterUrl, estado)
    VALUES (
        'Los Juegos del Hambre: Amanecer en la Cosecha',
        159,
        '14+',
        'Acción / Ciencia Ficción',
        'Ambientada 24 años antes de la saga original, sigue a un joven Haymitch Abernathy del Distrito 12 durante los 50° Juegos del Hambre, donde cada distrito debe enviar el doble de tributos y deberá usar toda su astucia para sobrevivir en una arena implacable.',
        'https://res.cloudinary.com/cyeypvzh/image/upload/huger',
        1
    );
END;
GO

-- 2. Generar funciones para los proximos 14 dias solo para las peliculas nuevas que aun no tengan funciones futuras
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
    WHERE p.titulo IN (
            'Noche Sin Paz 2',
            'La Caja del Demonio',
            'Los Juegos del Hambre: Amanecer en la Cosecha'
          )
      AND p.estado = 1
      AND NOT EXISTS (
          SELECT 1
          FROM Funcion f
          WHERE f.idPelicula = p.idPelicula
            AND f.idSala = s.idSala
            AND f.horario = DATEADD(MINUTE, h.mins, CAST(@fechaBase AS DATETIME))
      );

    SET @dia += 1;
END;
GO
