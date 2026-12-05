USE SistemaOpinionesDW;
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @TotalHechos INT;
DECLARE @FilasInsertadas INT = 0;
DECLARE @RegistrosPendientes INT = 0;

BEGIN TRY

    BEGIN TRANSACTION;

    -- 1. Verificar correspondencia con las dimensiones.

    SELECT @RegistrosPendientes = COUNT(*)
    FROM SistemaOpiniones.dbo.Opiniones O

    LEFT JOIN dbo.DimClientes C
        ON O.IdCliente = C.IdCliente

    LEFT JOIN dbo.DimProductos P
        ON O.IdProducto = P.IdProducto

    LEFT JOIN dbo.DimFuentes F
        ON O.IdFuente = F.IdFuente

    LEFT JOIN dbo.DimFecha D
        ON D.Fecha = CAST(O.Fecha AS DATE)

    WHERE NOT EXISTS (
        SELECT 1
        FROM dbo.FactOpiniones H
        WHERE H.IdOpinion = O.IdOpinion
    )
    AND (
        (O.IdCliente IS NOT NULL AND C.IdCliente IS NULL)
        OR P.IdProducto IS NULL
        OR F.IdFuente IS NULL
        OR D.IdFecha IS NULL
    );

    IF @RegistrosPendientes > 0
    BEGIN
        THROW 50001,
        'Existen opiniones pendientes sin correspondencia dimensional.',
        1;
    END;

    -- 2. Insertar únicamente opiniones nuevas.

    INSERT INTO dbo.FactOpiniones
    (
        IdOpinion,
        IdCliente,
        IdProducto,
        IdFuente,
        IdFecha,
        Comentario,
        Clasificacion,
        PuntajeSatisfaccion
    )

    SELECT
        O.IdOpinion,
        O.IdCliente,
        O.IdProducto,
        O.IdFuente,
        D.IdFecha,
        O.Comentario,
        O.Clasificacion,
        O.PuntajeSatisfaccion

    FROM SistemaOpiniones.dbo.Opiniones O

    INNER JOIN dbo.DimProductos P
        ON O.IdProducto = P.IdProducto

    INNER JOIN dbo.DimFuentes F
        ON O.IdFuente = F.IdFuente

    INNER JOIN dbo.DimFecha D
        ON D.Fecha = CAST(O.Fecha AS DATE)

    WHERE NOT EXISTS (
        SELECT 1
        FROM dbo.FactOpiniones H
        WHERE H.IdOpinion = O.IdOpinion
    );

    SET @FilasInsertadas = @@ROWCOUNT;

    -- 3. Confirmar la transacción.

    COMMIT TRANSACTION;

    -- 4. Obtener el total actualizado.

    SELECT @TotalHechos = COUNT(*)
    FROM dbo.FactOpiniones;

    PRINT 'Proceso de carga finalizado correctamente.';
    PRINT 'Registros insertados: '
        + CAST(@FilasInsertadas AS VARCHAR(10));

    PRINT 'Total de hechos actuales: '
        + CAST(@TotalHechos AS VARCHAR(10));

END TRY

BEGIN CATCH

    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    PRINT 'Error durante la carga: '
        + ERROR_MESSAGE();

    THROW;

END CATCH;
GO