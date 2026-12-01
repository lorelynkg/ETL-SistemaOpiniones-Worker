USE SistemaOpinionesDW;
GO

-- CARGA DE CLIENTES
INSERT INTO DimClientes (IdCliente, Nombre, Email)
SELECT IdCliente, Nombre, Email
FROM SistemaOpiniones.dbo.Clientes;
GO

-- CARGA DE PRODUCTOS
INSERT INTO DimProductos (IdProducto, Nombre, Categoria)
SELECT IdProducto, Nombre, Categoria
FROM SistemaOpiniones.dbo.Productos;
GO

-- CARGA DE FUENTES
INSERT INTO DimFuentes (IdFuente, TipoFuente)
SELECT IdFuente, TipoFuente
FROM SistemaOpiniones.dbo.FuenteDatos;
GO

-- CARGA DE FECHAS
INSERT INTO DimFecha (IdFecha, Fecha, Dia, Mes, Trimestre, Anio)
SELECT DISTINCT
    CONVERT(INT, CONVERT(CHAR(8), Fecha, 112)),
    CAST(Fecha AS DATE),
    DAY(Fecha),
    MONTH(Fecha),
    DATEPART(QUARTER, Fecha),
    YEAR(Fecha)
FROM SistemaOpiniones.dbo.Opiniones;
GO

-- CARGA DE OPINIONES
INSERT INTO FactOpiniones (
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
    CONVERT(INT, CONVERT(CHAR(8), O.Fecha, 112)),
    O.Comentario,
    O.Clasificacion,
    O.PuntajeSatisfaccion
FROM SistemaOpiniones.dbo.Opiniones O;
GO