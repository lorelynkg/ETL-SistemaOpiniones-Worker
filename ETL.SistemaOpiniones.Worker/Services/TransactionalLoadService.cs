using ETL.SistemaOpiniones.Worker.Configuration;
using ETL.SistemaOpiniones.Worker.Models;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace ETL.SistemaOpiniones.Worker.Services
{
    public class TransactionalLoadService
    {
        private readonly string _connectionString;
        private readonly ILogger<TransactionalLoadService> _logger;

        public TransactionalLoadService(
            IOptions<ExtractionOptions> options,
            ILogger<TransactionalLoadService> logger)
        {
            _connectionString = options.Value.Database.ConnectionString;
            _logger = logger;
        }

        public async Task<bool> ProbarConexionAsync(
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(_connectionString))
            {
                throw new InvalidOperationException(
                    "La cadena de conexión no está configurada.");
            }

            await using var connection =
                new SqlConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            _logger.LogInformation(
                "Conexión con SistemaOpiniones establecida correctamente.");

            return connection.State ==
                System.Data.ConnectionState.Open;
        }

        public async Task ValidarReferenciasAsync(
            List<OpinionExtraida> opiniones,
            CancellationToken cancellationToken = default)
        {
            await using var connection =
                new SqlConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            var clientes = opiniones
                .Where(o => int.TryParse(o.IdCliente, out _))
                .Select(o => int.Parse(o.IdCliente!))
                .Distinct()
                .ToList();

            var productos = opiniones
                .Where(o => int.TryParse(o.IdProducto, out _))
                .Select(o => int.Parse(o.IdProducto!))
                .Distinct()
                .ToList();

            var clientesEncontrados = await ContarExistentesAsync(
                connection, "Clientes", "IdCliente",
                clientes, cancellationToken);

            var productosEncontrados = await ContarExistentesAsync(
                connection, "Productos", "IdProducto",
                productos, cancellationToken);

            _logger.LogInformation(
                "Validación de clientes: {Encontrados} de {Total}.",
                clientesEncontrados, clientes.Count);

            _logger.LogInformation(
                "Validación de productos: {Encontrados} de {Total}.",
                productosEncontrados, productos.Count);
        }

        public async Task<int> ContarComentariosSocialesAsync(
            CancellationToken cancellationToken = default)
        {
            await using var connection =
                new SqlConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            const string consulta = @"
                SELECT COUNT(*)
                FROM dbo.ComentariosSociales;";

            await using var command =
                new SqlCommand(consulta, connection);

            int total = Convert.ToInt32(
                await command.ExecuteScalarAsync(cancellationToken));

            _logger.LogInformation(
                "Comentarios sociales registrados: {Total}.",
                total);

            return total;
        }

        public async Task<int> CargarEncuestasAsync(
            List<OpinionExtraida> opiniones,
            CancellationToken cancellationToken = default)
        {
            int insertadas = 0;
            int omitidas = 0;

            await using var connection =
                new SqlConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var transaction =
                (SqlTransaction)await connection.BeginTransactionAsync(
                    cancellationToken);

            try
            {
                foreach (var opinion in opiniones)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (!int.TryParse(
                        opinion.IdOpinionOrigen,
                        out int idOpinionOrigen))
                    {
                        _logger.LogWarning(
                            "Encuesta rechazada: IdOpinionOrigen inválido.");
                        omitidas++;
                        continue;
                    }

                    if (!int.TryParse(
                        opinion.IdProducto,
                        out int idProducto))
                    {
                        _logger.LogWarning(
                            "Encuesta {Id} rechazada: producto inválido.",
                            idOpinionOrigen);
                        omitidas++;
                        continue;
                    }

                    int? idCliente = null;

                    if (!string.IsNullOrWhiteSpace(opinion.IdCliente))
                    {
                        if (!int.TryParse(
                            opinion.IdCliente,
                            out int cliente))
                        {
                            _logger.LogWarning(
                                "Encuesta {Id} rechazada: cliente inválido.",
                                idOpinionOrigen);
                            omitidas++;
                            continue;
                        }

                        idCliente = cliente;
                    }

                    const string consultaDuplicado = @"
                        SELECT COUNT(*)
                        FROM dbo.Encuestas
                        WHERE IdOpinionOrigen = @IdOpinionOrigen;";

                    await using var comandoDuplicado =
                        new SqlCommand(
                            consultaDuplicado,
                            connection,
                            transaction);

                    comandoDuplicado.Parameters.AddWithValue(
                        "@IdOpinionOrigen",
                        idOpinionOrigen);

                    int existe = Convert.ToInt32(
                        await comandoDuplicado.ExecuteScalarAsync(
                            cancellationToken));

                    if (existe > 0)
                    {
                        omitidas++;
                        continue;
                    }

                    const string consultaProducto = @"
                        SELECT COUNT(*)
                        FROM dbo.Productos
                        WHERE IdProducto = @IdProducto;";

                    await using var comandoProducto =
                        new SqlCommand(
                            consultaProducto,
                            connection,
                            transaction);

                    comandoProducto.Parameters.AddWithValue(
                        "@IdProducto",
                        idProducto);

                    int productoExiste = Convert.ToInt32(
                        await comandoProducto.ExecuteScalarAsync(
                            cancellationToken));

                    if (productoExiste == 0)
                    {
                        _logger.LogWarning(
                            "Encuesta {Id} rechazada: producto inexistente.",
                            idOpinionOrigen);
                        omitidas++;
                        continue;
                    }

                    if (idCliente.HasValue)
                    {
                        const string consultaCliente = @"
                            SELECT COUNT(*)
                            FROM dbo.Clientes
                            WHERE IdCliente = @IdCliente;";

                        await using var comandoCliente =
                            new SqlCommand(
                                consultaCliente,
                                connection,
                                transaction);

                        comandoCliente.Parameters.AddWithValue(
                            "@IdCliente",
                            idCliente.Value);

                        int clienteExiste = Convert.ToInt32(
                            await comandoCliente.ExecuteScalarAsync(
                                cancellationToken));

                        if (clienteExiste == 0)
                        {
                            _logger.LogWarning(
                                "Encuesta {Id} rechazada: cliente inexistente.",
                                idOpinionOrigen);
                            omitidas++;
                            continue;
                        }
                    }

                    const string insertarOpinion = @"
                        INSERT INTO dbo.Opiniones
                        (
                            IdOpinion,
                            IdCliente,
                            IdProducto,
                            IdFuente,
                            Fecha,
                            Comentario,
                            Clasificacion,
                            PuntajeSatisfaccion
                        )
                        OUTPUT INSERTED.IdOpinion
                        VALUES
                        (
                            NEXT VALUE FOR dbo.Seq_IdOpinion,
                            @IdCliente,
                            @IdProducto,
                            1001,
                            @Fecha,
                            @Comentario,
                            @Clasificacion,
                            @PuntajeSatisfaccion
                        );";

                    await using var comandoOpinion =
                        new SqlCommand(
                            insertarOpinion,
                            connection,
                            transaction);

                    comandoOpinion.Parameters.AddWithValue(
                        "@IdCliente",
                        (object?)idCliente ?? DBNull.Value);

                    comandoOpinion.Parameters.AddWithValue(
                        "@IdProducto",
                        idProducto);

                    comandoOpinion.Parameters.AddWithValue(
                        "@Fecha",
                        opinion.Fecha);

                    comandoOpinion.Parameters.AddWithValue(
                        "@Comentario",
                        opinion.Comentario);

                    comandoOpinion.Parameters.AddWithValue(
                        "@Clasificacion",
                        (object?)opinion.Clasificacion ?? DBNull.Value);

                    comandoOpinion.Parameters.AddWithValue(
                        "@PuntajeSatisfaccion",
                        (object?)opinion.PuntajeSatisfaccion ?? DBNull.Value);

                    int nuevoIdOpinion = Convert.ToInt32(
                        await comandoOpinion.ExecuteScalarAsync(
                            cancellationToken));

                    const string insertarEncuesta = @"
                        INSERT INTO dbo.Encuestas
                        (
                            IdOpinion,
                            IdOpinionOrigen
                        )
                        VALUES
                        (
                            @IdOpinion,
                            @IdOpinionOrigen
                        );";

                    await using var comandoEncuesta =
                        new SqlCommand(
                            insertarEncuesta,
                            connection,
                            transaction);

                    comandoEncuesta.Parameters.AddWithValue(
                        "@IdOpinion",
                        nuevoIdOpinion);

                    comandoEncuesta.Parameters.AddWithValue(
                        "@IdOpinionOrigen",
                        idOpinionOrigen);

                    await comandoEncuesta.ExecuteNonQueryAsync(
                        cancellationToken);

                    insertadas++;
                }

                await transaction.CommitAsync(cancellationToken);

                _logger.LogInformation(
                    "Carga de encuestas finalizada. Insertadas: {Insertadas}. Omitidas: {Omitidas}.",
                    insertadas,
                    omitidas);

                return insertadas;
            }
            catch
            {
                try
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                }
                catch (Exception rollbackException)
                {
                    _logger.LogError(
                        rollbackException,
                        "No se pudo revertir la transacción de carga de encuestas.");
                }

                throw;
            }
        }

        public async Task<int> CargarResenasWebAsync(
            List<OpinionExtraida> opiniones,
            CancellationToken cancellationToken = default)
        {
            int insertadas = 0;
            int omitidas = 0;

            await using var connection =
                new SqlConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var transaction =
                (SqlTransaction)await connection.BeginTransactionAsync(
                    cancellationToken);

            try
            {
                foreach (var opinion in opiniones)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    string idReview =
                        opinion.IdOpinionOrigen?.Trim() ?? "";

                    if (string.IsNullOrWhiteSpace(idReview))
                    {
                        omitidas++;
                        continue;
                    }

                    string clienteTexto =
                        opinion.IdCliente?.Trim() ?? "";

                    string productoTexto =
                        opinion.IdProducto?.Trim() ?? "";

                    if (clienteTexto.StartsWith(
                        "C", StringComparison.OrdinalIgnoreCase))
                    {
                        clienteTexto = clienteTexto.Substring(1);
                    }

                    if (productoTexto.StartsWith(
                        "P", StringComparison.OrdinalIgnoreCase))
                    {
                        productoTexto = productoTexto.Substring(1);
                    }

                    if (!int.TryParse(productoTexto, out int idProducto))
                    {
                        omitidas++;
                        continue;
                    }

                    int? idCliente = null;

                    if (!string.IsNullOrWhiteSpace(clienteTexto))
                    {
                        if (!int.TryParse(clienteTexto, out int cliente))
                        {
                            omitidas++;
                            continue;
                        }

                        idCliente = cliente;
                    }

                    if (!opinion.PuntajeSatisfaccion.HasValue ||
                        opinion.PuntajeSatisfaccion.Value < 1 ||
                        opinion.PuntajeSatisfaccion.Value > 5 ||
                        opinion.PuntajeSatisfaccion.Value !=
                        decimal.Truncate(opinion.PuntajeSatisfaccion.Value))
                    {
                        omitidas++;
                        continue;
                    }

                    int rating = decimal.ToInt32(
                        opinion.PuntajeSatisfaccion.Value);

                    const string consultaDuplicado = @"
                        SELECT COUNT(*)
                        FROM dbo.ResenaWeb
                        WHERE IdReview = @IdReview;";

                    await using var comandoDuplicado =
                        new SqlCommand(
                            consultaDuplicado,
                            connection,
                            transaction);

                    comandoDuplicado.Parameters.AddWithValue(
                        "@IdReview",
                        idReview);

                    int existe = Convert.ToInt32(
                        await comandoDuplicado.ExecuteScalarAsync(
                            cancellationToken));

                    if (existe > 0)
                    {
                        omitidas++;
                        continue;
                    }

                    const string consultaProducto = @"
                        SELECT COUNT(*)
                        FROM dbo.Productos
                        WHERE IdProducto = @IdProducto;";

                    await using var comandoProducto =
                        new SqlCommand(
                            consultaProducto,
                            connection,
                            transaction);

                    comandoProducto.Parameters.AddWithValue(
                        "@IdProducto",
                        idProducto);

                    int productoExiste = Convert.ToInt32(
                        await comandoProducto.ExecuteScalarAsync(
                            cancellationToken));

                    if (productoExiste == 0)
                    {
                        omitidas++;
                        continue;
                    }

                    if (idCliente.HasValue)
                    {
                        const string consultaCliente = @"
                            SELECT COUNT(*)
                            FROM dbo.Clientes
                            WHERE IdCliente = @IdCliente;";

                        await using var comandoCliente =
                            new SqlCommand(
                                consultaCliente,
                                connection,
                                transaction);

                        comandoCliente.Parameters.AddWithValue(
                            "@IdCliente",
                            idCliente.Value);

                        int clienteExiste = Convert.ToInt32(
                            await comandoCliente.ExecuteScalarAsync(
                                cancellationToken));

                        if (clienteExiste == 0)
                        {
                            omitidas++;
                            continue;
                        }
                    }

                    const string insertarOpinion = @"
                        INSERT INTO dbo.Opiniones
                        (
                            IdOpinion,
                            IdCliente,
                            IdProducto,
                            IdFuente,
                            Fecha,
                            Comentario,
                            Clasificacion,
                            PuntajeSatisfaccion
                        )
                        OUTPUT INSERTED.IdOpinion
                        VALUES
                        (
                            NEXT VALUE FOR dbo.Seq_IdOpinion,
                            @IdCliente,
                            @IdProducto,
                            100,
                            @Fecha,
                            @Comentario,
                            NULL,
                            @Rating
                        );";

                    await using var comandoOpinion =
                        new SqlCommand(
                            insertarOpinion,
                            connection,
                            transaction);

                    comandoOpinion.Parameters.AddWithValue(
                        "@IdCliente",
                        (object?)idCliente ?? DBNull.Value);

                    comandoOpinion.Parameters.AddWithValue(
                        "@IdProducto",
                        idProducto);

                    comandoOpinion.Parameters.AddWithValue(
                        "@Fecha",
                        opinion.Fecha);

                    comandoOpinion.Parameters.AddWithValue(
                        "@Comentario",
                        opinion.Comentario);

                    comandoOpinion.Parameters.AddWithValue(
                        "@Rating",
                        rating);

                    int nuevoIdOpinion = Convert.ToInt32(
                        await comandoOpinion.ExecuteScalarAsync(
                            cancellationToken));

                    const string insertarResena = @"
                        INSERT INTO dbo.ResenaWeb
                        (
                            IdOpinion,
                            IdReview,
                            Rating
                        )
                        VALUES
                        (
                            @IdOpinion,
                            @IdReview,
                            @Rating
                        );";

                    await using var comandoResena =
                        new SqlCommand(
                            insertarResena,
                            connection,
                            transaction);

                    comandoResena.Parameters.AddWithValue(
                        "@IdOpinion",
                        nuevoIdOpinion);

                    comandoResena.Parameters.AddWithValue(
                        "@IdReview",
                        idReview);

                    comandoResena.Parameters.AddWithValue(
                        "@Rating",
                        rating);

                    await comandoResena.ExecuteNonQueryAsync(
                        cancellationToken);

                    insertadas++;
                }

                await transaction.CommitAsync(cancellationToken);

                _logger.LogInformation(
                    "Carga de reseñas web finalizada. Insertadas: {Insertadas}. Omitidas: {Omitidas}.",
                    insertadas,
                    omitidas);

                return insertadas;
            }
            catch
            {
                try
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                }
                catch (Exception rollbackException)
                {
                    _logger.LogError(
                        rollbackException,
                        "No se pudo revertir la transacción de carga de reseñas web.");
                }

                throw;
            }
        }

        public async Task<int> CargarComentariosSocialesAsync(
            List<OpinionExtraida> opiniones,
            CancellationToken cancellationToken = default)
        {
            int insertadas = 0;
            int omitidas = 0;

            await using var connection =
                new SqlConnection(_connectionString);

            await connection.OpenAsync(cancellationToken);

            await using var transaction =
                (SqlTransaction)await connection.BeginTransactionAsync(
                    cancellationToken);

            try
            {
                foreach (var opinion in opiniones)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    string idComment =
                        opinion.IdOpinionOrigen?.Trim() ?? "";

                    string canal = opinion.Canal?.Trim() ?? "";

                    if (string.IsNullOrWhiteSpace(idComment))
                    {
                        omitidas++;
                        continue;
                    }

                    string clienteTexto =
                        opinion.IdCliente?.Trim() ?? "";

                    string productoTexto =
                        opinion.IdProducto?.Trim() ?? "";

                    if (clienteTexto.StartsWith(
                        "C", StringComparison.OrdinalIgnoreCase))
                    {
                        clienteTexto = clienteTexto.Substring(1);
                    }

                    if (productoTexto.StartsWith(
                        "P", StringComparison.OrdinalIgnoreCase))
                    {
                        productoTexto = productoTexto.Substring(1);
                    }

                    if (!int.TryParse(productoTexto, out int idProducto))
                    {
                        omitidas++;
                        continue;
                    }

                    int? idCliente = null;

                    if (!string.IsNullOrWhiteSpace(clienteTexto))
                    {
                        if (!int.TryParse(clienteTexto, out int cliente))
                        {
                            omitidas++;
                            continue;
                        }

                        idCliente = cliente;
                    }

                    int idFuente;
                    int idCanalSocial;

                    switch (canal.ToLowerInvariant())
                    {
                        case "facebook":
                            idFuente = 1005;
                            idCanalSocial = 1;
                            break;

                        case "instagram":
                            idFuente = 1003;
                            idCanalSocial = 2;
                            break;

                        case "twitter":
                            idFuente = 1004;
                            idCanalSocial = 3;
                            break;

                        default:
                            _logger.LogWarning(
                                "Comentario {Id} rechazado: canal desconocido {Canal}.",
                                idComment,
                                canal);

                            omitidas++;
                            continue;
                    }

                    const string consultaDuplicado = @"
                        SELECT COUNT(*)
                        FROM dbo.ComentariosSociales
                        WHERE IdComment = @IdComment;";

                    await using var comandoDuplicado =
                        new SqlCommand(
                            consultaDuplicado,
                            connection,
                            transaction);

                    comandoDuplicado.Parameters.AddWithValue(
                        "@IdComment",
                        idComment);

                    int existe = Convert.ToInt32(
                        await comandoDuplicado.ExecuteScalarAsync(
                            cancellationToken));

                    if (existe > 0)
                    {
                        omitidas++;
                        continue;
                    }

                    const string consultaProducto = @"
                        SELECT COUNT(*)
                        FROM dbo.Productos
                        WHERE IdProducto = @IdProducto;";

                    await using var comandoProducto =
                        new SqlCommand(
                            consultaProducto,
                            connection,
                            transaction);

                    comandoProducto.Parameters.AddWithValue(
                        "@IdProducto",
                        idProducto);

                    int productoExiste = Convert.ToInt32(
                        await comandoProducto.ExecuteScalarAsync(
                            cancellationToken));

                    if (productoExiste == 0)
                    {
                        omitidas++;
                        continue;
                    }

                    if (idCliente.HasValue)
                    {
                        const string consultaCliente = @"
                            SELECT COUNT(*)
                            FROM dbo.Clientes
                            WHERE IdCliente = @IdCliente;";

                        await using var comandoCliente =
                            new SqlCommand(
                                consultaCliente,
                                connection,
                                transaction);

                        comandoCliente.Parameters.AddWithValue(
                            "@IdCliente",
                            idCliente.Value);

                        int clienteExiste = Convert.ToInt32(
                            await comandoCliente.ExecuteScalarAsync(
                                cancellationToken));

                        if (clienteExiste == 0)
                        {
                            omitidas++;
                            continue;
                        }
                    }

                    const string insertarOpinion = @"
                        INSERT INTO dbo.Opiniones
                        (
                            IdOpinion,
                            IdCliente,
                            IdProducto,
                            IdFuente,
                            Fecha,
                            Comentario,
                            Clasificacion,
                            PuntajeSatisfaccion,
                            IdCanalSocial
                        )
                        OUTPUT INSERTED.IdOpinion
                        VALUES
                        (
                            NEXT VALUE FOR dbo.Seq_IdOpinion,
                            @IdCliente,
                            @IdProducto,
                            @IdFuente,
                            @Fecha,
                            @Comentario,
                            NULL,
                            NULL,
                            @IdCanalSocial
                        );";

                    await using var comandoOpinion =
                        new SqlCommand(
                            insertarOpinion,
                            connection,
                            transaction);

                    comandoOpinion.Parameters.AddWithValue(
                        "@IdCliente",
                        (object?)idCliente ?? DBNull.Value);

                    comandoOpinion.Parameters.AddWithValue(
                        "@IdProducto",
                        idProducto);

                    comandoOpinion.Parameters.AddWithValue(
                        "@IdFuente",
                        idFuente);

                    comandoOpinion.Parameters.AddWithValue(
                        "@Fecha",
                        opinion.Fecha);

                    comandoOpinion.Parameters.AddWithValue(
                        "@Comentario",
                        opinion.Comentario);

                    comandoOpinion.Parameters.AddWithValue(
                        "@IdCanalSocial",
                        idCanalSocial);

                    int nuevoIdOpinion = Convert.ToInt32(
                        await comandoOpinion.ExecuteScalarAsync(
                            cancellationToken));

                    const string insertarComentario = @"
                        INSERT INTO dbo.ComentariosSociales
                        (
                            IdOpinion,
                            IdComment
                        )
                        VALUES
                        (
                            @IdOpinion,
                            @IdComment
                        );";

                    await using var comandoComentario =
                        new SqlCommand(
                            insertarComentario,
                            connection,
                            transaction);

                    comandoComentario.Parameters.AddWithValue(
                        "@IdOpinion",
                        nuevoIdOpinion);

                    comandoComentario.Parameters.AddWithValue(
                        "@IdComment",
                        idComment);

                    await comandoComentario.ExecuteNonQueryAsync(
                        cancellationToken);

                    insertadas++;
                }

                await transaction.CommitAsync(cancellationToken);

                _logger.LogInformation(
                    "Carga de comentarios sociales finalizada. Insertados: {Insertadas}. Omitidos: {Omitidas}.",
                    insertadas,
                    omitidas);

                return insertadas;
            }
            catch
            {
                try
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                }
                catch (Exception rollbackException)
                {
                    _logger.LogError(
                        rollbackException,
                        "No se pudo revertir la transacción de carga de comentarios sociales.");
                }

                throw;
            }
        }

        private static async Task<int> ContarExistentesAsync(
            SqlConnection connection,
            string tabla,
            string columna,
            List<int> identificadores,
            CancellationToken cancellationToken)
        {
            if (identificadores.Count == 0)
                return 0;

            var parametros = identificadores
                .Select((id, i) => $"@id{i}")
                .ToArray();

            string consulta = $@"
                SELECT COUNT(*)
                FROM dbo.{tabla}
                WHERE {columna} IN ({string.Join(",", parametros)});";

            await using var command =
                new SqlCommand(consulta, connection);

            for (int i = 0; i < identificadores.Count; i++)
            {
                command.Parameters.AddWithValue(
                    parametros[i], identificadores[i]);
            }

            return Convert.ToInt32(
                await command.ExecuteScalarAsync(cancellationToken));
        }
    }
}