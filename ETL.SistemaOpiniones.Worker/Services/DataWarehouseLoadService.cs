using ETL.SistemaOpiniones.Worker.Configuration;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using System.Data;

namespace ETL.SistemaOpiniones.Worker.Services
{
    public class DataWarehouseLoadService
    {
        private readonly string _sourceConnectionString;
        private readonly string _warehouseConnectionString;
        private readonly ILogger<DataWarehouseLoadService> _logger;

        public DataWarehouseLoadService(
            IOptions<ExtractionOptions> options,
            ILogger<DataWarehouseLoadService> logger)
        {
            _sourceConnectionString = options.Value.Database.ConnectionString;
            _warehouseConnectionString = options.Value.DataWarehouse.ConnectionString;
            _logger = logger;
        }

        public async Task<bool> ProbarConexionAsync(
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(_sourceConnectionString))
                throw new InvalidOperationException(
                    "La conexión de la base transaccional no está configurada.");

            if (string.IsNullOrWhiteSpace(_warehouseConnectionString))
                throw new InvalidOperationException(
                    "La conexión del Data Warehouse no está configurada.");

            await using var sourceConnection =
                new SqlConnection(_sourceConnectionString);

            await sourceConnection.OpenAsync(cancellationToken);

            await using var warehouseConnection =
                new SqlConnection(_warehouseConnectionString);

            await warehouseConnection.OpenAsync(cancellationToken);

            _logger.LogInformation(
                "Conexiones con SistemaOpiniones y SistemaOpinionesDW establecidas correctamente.");

            return sourceConnection.State == ConnectionState.Open &&
                   warehouseConnection.State == ConnectionState.Open;
        }

        public async Task<int> CargarAsync(
            CancellationToken cancellationToken = default)
        {
            await using var sourceConnection =
                new SqlConnection(_sourceConnectionString);

            await sourceConnection.OpenAsync(cancellationToken);

            await using var warehouseConnection =
                new SqlConnection(_warehouseConnectionString);

            await warehouseConnection.OpenAsync(cancellationToken);

            // Leer los datos de la base transaccional.
            var clientes = await ObtenerClientesAsync(
                sourceConnection, cancellationToken);

            var productos = await ObtenerProductosAsync(
                sourceConnection, cancellationToken);

            var fuentes = await ObtenerFuentesAsync(
                sourceConnection, cancellationToken);

            var canales = await ObtenerCanalesAsync(
                sourceConnection, cancellationToken);

            var opiniones = await ObtenerOpinionesAsync(
                sourceConnection, cancellationToken);

            _logger.LogInformation(
                "Datos obtenidos del origen. Clientes: {Clientes}, Productos: {Productos}, Fuentes: {Fuentes}, Canales: {Canales}, Opiniones: {Opiniones}.",
                clientes.Count,
                productos.Count,
                fuentes.Count,
                canales.Count,
                opiniones.Count);

            int hechosInsertados = 0;

            await using var transaction =
                (SqlTransaction)await warehouseConnection.BeginTransactionAsync(
                    cancellationToken);

            try
            {
                // 1. Sincronizar dimensiones.
                foreach (var cliente in clientes)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    await InsertarClienteAsync(
                        warehouseConnection,
                        transaction,
                        cliente,
                        cancellationToken);
                }

                foreach (var producto in productos)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    await InsertarProductoAsync(
                        warehouseConnection,
                        transaction,
                        producto,
                        cancellationToken);
                }

                foreach (var fuente in fuentes)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    await InsertarFuenteAsync(
                        warehouseConnection,
                        transaction,
                        fuente,
                        cancellationToken);
                }

                foreach (var canal in canales)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    await InsertarCanalAsync(
                        warehouseConnection,
                        transaction,
                        canal,
                        cancellationToken);
                }

                // 2. Sincronizar dimensión de fechas.
                var fechas = opiniones
                    .Select(o => o.Fecha.Date)
                    .Distinct()
                    .OrderBy(f => f)
                    .ToList();

                foreach (var fecha in fechas)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    await InsertarFechaAsync(
                        warehouseConnection,
                        transaction,
                        fecha,
                        cancellationToken);
                }

                // 3. Insertar hechos nuevos.
                foreach (var opinion in opiniones)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    bool insertada = await InsertarHechoAsync(
                        warehouseConnection,
                        transaction,
                        opinion,
                        cancellationToken);

                    if (insertada)
                        hechosInsertados++;
                }

                // 4. Confirmar todas las operaciones.
                await transaction.CommitAsync(cancellationToken);

                int hechosOmitidos = opiniones.Count - hechosInsertados;

                _logger.LogInformation(
                    "Carga del Data Warehouse finalizada correctamente.");

                _logger.LogInformation(
                    "Dimensiones procesadas: Clientes {Clientes}, Productos {Productos}, Fuentes {Fuentes}, Canales {Canales}, Fechas {Fechas}.",
                    clientes.Count,
                    productos.Count,
                    fuentes.Count,
                    canales.Count,
                    fechas.Count);

                _logger.LogInformation(
                    "Hechos insertados: {Insertados}. Hechos omitidos: {Omitidos}.",
                    hechosInsertados,
                    hechosOmitidos);

                return hechosInsertados;
            }
            catch
            {
                try
                {
                    await transaction.RollbackAsync(
                        CancellationToken.None);
                }
                catch (Exception rollbackException)
                {
                    _logger.LogError(
                        rollbackException,
                        "No se pudo revertir la transacción del Data Warehouse.");
                }

                throw;
            }
        }

        // =====================================================
        // EXTRACCIÓN DE DIMENSIONES Y HECHOS
        // =====================================================

        private static async Task<List<Cliente>> ObtenerClientesAsync(
            SqlConnection connection,
            CancellationToken cancellationToken)
        {
            const string sql = @"
                SELECT IdCliente, Nombre, Email
                FROM dbo.Clientes;";

            var resultado = new List<Cliente>();

            await using var command = new SqlCommand(sql, connection);

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                resultado.Add(new Cliente(
                    reader.GetInt32(0),
                    reader.GetString(1),
                    reader.IsDBNull(2) ? null : reader.GetString(2)));
            }

            return resultado;
        }

        private static async Task<List<Producto>> ObtenerProductosAsync(
            SqlConnection connection,
            CancellationToken cancellationToken)
        {
            const string sql = @"
                SELECT
                    p.IdProducto,
                    p.Nombre,
                    c.Nombre AS Categoria
                FROM dbo.Productos p
                LEFT JOIN dbo.Categoria c
                    ON p.IdCategoria = c.IdCategoria;";

            var resultado = new List<Producto>();

            await using var command = new SqlCommand(sql, connection);

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                resultado.Add(new Producto(
                    reader.GetInt32(0),
                    reader.GetString(1),
                    reader.IsDBNull(2) ? null : reader.GetString(2)));
            }

            return resultado;
        }

        private static async Task<List<Fuente>> ObtenerFuentesAsync(
            SqlConnection connection,
            CancellationToken cancellationToken)
        {
            const string sql = @"
                SELECT IdFuente, TipoFuente
                FROM dbo.FuenteDatos;";

            var resultado = new List<Fuente>();

            await using var command = new SqlCommand(sql, connection);

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                resultado.Add(new Fuente(
                    reader.GetInt32(0),
                    reader.GetString(1)));
            }

            return resultado;
        }

        private static async Task<List<Canal>> ObtenerCanalesAsync(
            SqlConnection connection,
            CancellationToken cancellationToken)
        {
            const string sql = @"
                SELECT IdCanalSocial, Nombre
                FROM dbo.CanalSocial;";

            var resultado = new List<Canal>();

            await using var command = new SqlCommand(sql, connection);

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                resultado.Add(new Canal(
                    reader.GetInt32(0),
                    reader.GetString(1)));
            }

            return resultado;
        }

        private static async Task<List<Opinion>> ObtenerOpinionesAsync(
            SqlConnection connection,
            CancellationToken cancellationToken)
        {
            const string sql = @"
                SELECT
                    IdOpinion,
                    IdCliente,
                    IdProducto,
                    IdFuente,
                    Fecha,
                    Comentario,
                    Clasificacion,
                    PuntajeSatisfaccion,
                    IdCanalSocial
                FROM dbo.Opiniones
                ORDER BY IdOpinion;";

            var resultado = new List<Opinion>();

            await using var command = new SqlCommand(sql, connection);

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                resultado.Add(new Opinion(
                    reader.GetInt32(0),
                    reader.IsDBNull(1) ? null : reader.GetInt32(1),
                    reader.GetInt32(2),
                    reader.GetInt32(3),
                    reader.GetDateTime(4),
                    reader.GetString(5),
                    reader.IsDBNull(6) ? null : reader.GetString(6),
                    reader.IsDBNull(7) ? null : reader.GetDecimal(7),
                    reader.IsDBNull(8) ? null : reader.GetInt32(8)));
            }

            return resultado;
        }

        // =====================================================
        // CARGA DE DIMENSIONES
        // =====================================================

        private static async Task InsertarClienteAsync(
            SqlConnection connection,
            SqlTransaction transaction,
            Cliente cliente,
            CancellationToken cancellationToken)
        {
            const string sql = @"
                IF NOT EXISTS (
                    SELECT 1
                    FROM dbo.DimClientes WITH (UPDLOCK, HOLDLOCK)
                    WHERE IdCliente = @IdCliente
                )
                BEGIN
                    INSERT INTO dbo.DimClientes
                        (IdCliente, Nombre, Email)
                    VALUES
                        (@IdCliente, @Nombre, @Email);
                END;";

            await using var command =
                new SqlCommand(sql, connection, transaction);

            command.Parameters.Add("@IdCliente", SqlDbType.Int).Value =
                cliente.IdCliente;

            command.Parameters.Add("@Nombre", SqlDbType.VarChar, 100).Value =
                cliente.Nombre;

            command.Parameters.Add("@Email", SqlDbType.VarChar, 150).Value =
                (object?)cliente.Email ?? DBNull.Value;

            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        private static async Task InsertarProductoAsync(
            SqlConnection connection,
            SqlTransaction transaction,
            Producto producto,
            CancellationToken cancellationToken)
        {
            const string sql = @"
                IF NOT EXISTS (
                    SELECT 1
                    FROM dbo.DimProductos WITH (UPDLOCK, HOLDLOCK)
                    WHERE IdProducto = @IdProducto
                )
                BEGIN
                    INSERT INTO dbo.DimProductos
                        (IdProducto, Nombre, Categoria)
                    VALUES
                        (@IdProducto, @Nombre, @Categoria);
                END;";

            await using var command =
                new SqlCommand(sql, connection, transaction);

            command.Parameters.Add("@IdProducto", SqlDbType.Int).Value =
                producto.IdProducto;

            command.Parameters.Add("@Nombre", SqlDbType.VarChar, 150).Value =
                producto.Nombre;

            command.Parameters.Add("@Categoria", SqlDbType.VarChar, 100).Value =
                (object?)producto.Categoria ?? DBNull.Value;

            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        private static async Task InsertarFuenteAsync(
            SqlConnection connection,
            SqlTransaction transaction,
            Fuente fuente,
            CancellationToken cancellationToken)
        {
            const string sql = @"
                IF NOT EXISTS (
                    SELECT 1
                    FROM dbo.DimFuentes WITH (UPDLOCK, HOLDLOCK)
                    WHERE IdFuente = @IdFuente
                )
                BEGIN
                    INSERT INTO dbo.DimFuentes
                        (IdFuente, TipoFuente)
                    VALUES
                        (@IdFuente, @TipoFuente);
                END;";

            await using var command =
                new SqlCommand(sql, connection, transaction);

            command.Parameters.Add("@IdFuente", SqlDbType.Int).Value =
                fuente.IdFuente;

            command.Parameters.Add("@TipoFuente", SqlDbType.VarChar, 50).Value =
                fuente.TipoFuente;

            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        private static async Task InsertarCanalAsync(
            SqlConnection connection,
            SqlTransaction transaction,
            Canal canal,
            CancellationToken cancellationToken)
        {
            const string sql = @"
                IF NOT EXISTS (
                    SELECT 1
                    FROM dbo.DimCanalSocial WITH (UPDLOCK, HOLDLOCK)
                    WHERE IdCanalSocial = @IdCanalSocial
                )
                BEGIN
                    INSERT INTO dbo.DimCanalSocial
                        (IdCanalSocial, Nombre)
                    VALUES
                        (@IdCanalSocial, @Nombre);
                END;";

            await using var command =
                new SqlCommand(sql, connection, transaction);

            command.Parameters.Add("@IdCanalSocial", SqlDbType.Int).Value =
                canal.IdCanalSocial;

            command.Parameters.Add("@Nombre", SqlDbType.VarChar, 50).Value =
                canal.Nombre;

            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        private static async Task InsertarFechaAsync(
            SqlConnection connection,
            SqlTransaction transaction,
            DateTime fecha,
            CancellationToken cancellationToken)
        {
            int idFecha = int.Parse(fecha.ToString("yyyyMMdd"));

            const string sql = @"
                IF NOT EXISTS (
                    SELECT 1
                    FROM dbo.DimFecha WITH (UPDLOCK, HOLDLOCK)
                    WHERE IdFecha = @IdFecha
                )
                BEGIN
                    INSERT INTO dbo.DimFecha
                        (IdFecha, Fecha, Dia, Mes, Trimestre, Anio)
                    VALUES
                        (@IdFecha, @Fecha, @Dia, @Mes, @Trimestre, @Anio);
                END;";

            await using var command =
                new SqlCommand(sql, connection, transaction);

            command.Parameters.Add("@IdFecha", SqlDbType.Int).Value =
                idFecha;

            command.Parameters.Add("@Fecha", SqlDbType.Date).Value =
                fecha.Date;

            command.Parameters.Add("@Dia", SqlDbType.Int).Value =
                fecha.Day;

            command.Parameters.Add("@Mes", SqlDbType.Int).Value =
                fecha.Month;

            command.Parameters.Add("@Trimestre", SqlDbType.Int).Value =
                ((fecha.Month - 1) / 3) + 1;

            command.Parameters.Add("@Anio", SqlDbType.Int).Value =
                fecha.Year;

            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        // =====================================================
        // CARGA DE HECHOS
        // =====================================================

        private static async Task<bool> InsertarHechoAsync(
            SqlConnection connection,
            SqlTransaction transaction,
            Opinion opinion,
            CancellationToken cancellationToken)
        {
            int idFecha = int.Parse(opinion.Fecha.ToString("yyyyMMdd"));

            const string sql = @"
                IF NOT EXISTS (
                    SELECT 1
                    FROM dbo.FactOpiniones WITH (UPDLOCK, HOLDLOCK)
                    WHERE IdOpinion = @IdOpinion
                )
                BEGIN
                    INSERT INTO dbo.FactOpiniones
                    (
                        IdOpinion,
                        IdCliente,
                        IdProducto,
                        IdFuente,
                        IdFecha,
                        Comentario,
                        Clasificacion,
                        PuntajeSatisfaccion,
                        IdCanalSocial
                    )
                    VALUES
                    (
                        @IdOpinion,
                        @IdCliente,
                        @IdProducto,
                        @IdFuente,
                        @IdFecha,
                        @Comentario,
                        @Clasificacion,
                        @PuntajeSatisfaccion,
                        @IdCanalSocial
                    );

                    SELECT 1;
                END
                ELSE
                BEGIN
                    SELECT 0;
                END;";

            await using var command =
                new SqlCommand(sql, connection, transaction);

            command.Parameters.Add("@IdOpinion", SqlDbType.Int).Value =
                opinion.IdOpinion;

            command.Parameters.Add("@IdCliente", SqlDbType.Int).Value =
                (object?)opinion.IdCliente ?? DBNull.Value;

            command.Parameters.Add("@IdProducto", SqlDbType.Int).Value =
                opinion.IdProducto;

            command.Parameters.Add("@IdFuente", SqlDbType.Int).Value =
                opinion.IdFuente;

            command.Parameters.Add("@IdFecha", SqlDbType.Int).Value =
                idFecha;

            command.Parameters.Add("@Comentario", SqlDbType.VarChar, -1).Value =
                opinion.Comentario;

            command.Parameters.Add("@Clasificacion", SqlDbType.VarChar, 20).Value =
                (object?)opinion.Clasificacion ?? DBNull.Value;

            var puntajeParameter = command.Parameters.Add(
                "@PuntajeSatisfaccion",
                SqlDbType.Decimal);

            puntajeParameter.Precision = 5;
            puntajeParameter.Scale = 2;
            puntajeParameter.Value =
                (object?)opinion.PuntajeSatisfaccion ?? DBNull.Value;

            command.Parameters.Add("@IdCanalSocial", SqlDbType.Int).Value =
                (object?)opinion.IdCanalSocial ?? DBNull.Value;

            int resultado = Convert.ToInt32(
                await command.ExecuteScalarAsync(cancellationToken));

            return resultado == 1;
        }

        // =====================================================
        // MODELOS INTERNOS
        // =====================================================

        private sealed record Cliente(
            int IdCliente,
            string Nombre,
            string? Email);

        private sealed record Producto(
            int IdProducto,
            string Nombre,
            string? Categoria);

        private sealed record Fuente(
            int IdFuente,
            string TipoFuente);

        private sealed record Canal(
            int IdCanalSocial,
            string Nombre);

        private sealed record Opinion(
            int IdOpinion,
            int? IdCliente,
            int IdProducto,
            int IdFuente,
            DateTime Fecha,
            string Comentario,
            string? Clasificacion,
            decimal? PuntajeSatisfaccion,
            int? IdCanalSocial);
    }
}