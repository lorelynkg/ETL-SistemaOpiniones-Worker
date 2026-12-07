using ETL.SistemaOpiniones.Worker.Configuration;
using ETL.SistemaOpiniones.Worker.Interfaces;
using ETL.SistemaOpiniones.Worker.Models;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using System.Text.Json;
using ETL.SistemaOpiniones.Worker.Services;

namespace ETL.SistemaOpiniones.Worker
{
    public class Worker : BackgroundService
    {
        private readonly IEnumerable<IExtractor> _extractores;
        private readonly ILogger<Worker> _logger;
        private readonly ExtractionOptions _options;
        private readonly TransformationService _transformationService;
        private readonly TransactionalLoadService _transactionalLoadService;
        private readonly DataWarehouseLoadService _dataWarehouseLoadService;

        public Worker(
            IEnumerable<IExtractor> extractores,
            ILogger<Worker> logger,
            IOptions<ExtractionOptions> options,
            TransformationService transformationService,
            TransactionalLoadService transactionalLoadService,
            DataWarehouseLoadService dataWarehouseLoadService)
        {
            _extractores = extractores;
            _logger = logger;
            _options = options.Value;
            _transformationService = transformationService;
            _transactionalLoadService = transactionalLoadService;
            _dataWarehouseLoadService = dataWarehouseLoadService;
        }

        protected override async Task ExecuteAsync(
            CancellationToken stoppingToken)
        {
            _logger.LogInformation(
                "Iniciando proceso de extracción ETL.");

            Directory.CreateDirectory(_options.OutputDirectory);

            try
            {
                // Ejecutar los extractores en paralelo.
                var tareas = _extractores
                    .Where(extractor =>
                        extractor.NombreFuente != "Opiniones SQL Server")
                    .Select(extractor =>
                        EjecutarExtractorAsync(extractor, stoppingToken));

                await Task.WhenAll(tareas);

                _logger.LogInformation(
                    "Todas las extracciones y cargas transaccionales finalizaron correctamente.");

                // Cargar el Data Warehouse solamente si todos los
                // procesos anteriores terminaron correctamente.
                _logger.LogInformation(
                    "Iniciando sincronización del Data Warehouse.");

                int hechosInsertados =
                    await _dataWarehouseLoadService.CargarAsync(stoppingToken);

                _logger.LogInformation(
                    "Carga del Data Warehouse completada. Hechos insertados: {Total}.",
                    hechosInsertados);

                _logger.LogInformation(
                    "Proceso ETL finalizado correctamente.");
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning(
                    "El proceso ETL fue cancelado.");
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "El proceso ETL finalizó con errores. No se continuará con las operaciones pendientes.");

                throw;
            }
        }

        private async Task EjecutarExtractorAsync(
            IExtractor extractor,
            CancellationToken cancellationToken)
        {
            var cronometro = Stopwatch.StartNew();

            try
            {
                _logger.LogInformation(
                    "Iniciando extracción: {Fuente}",
                    extractor.NombreFuente);

                List<OpinionExtraida> datos =
                    await extractor.ExtractAsync(cancellationToken);

                List<OpinionExtraida> datosTransformados =
                    _transformationService.Transformar(datos);

                // Carga de encuestas.
                if (extractor.NombreFuente == "Encuestas internas CSV")
                {
                    await _transactionalLoadService.ValidarReferenciasAsync(
                        datosTransformados,
                        cancellationToken);

                    int encuestasInsertadas =
                        await _transactionalLoadService.CargarEncuestasAsync(
                            datosTransformados,
                            cancellationToken);

                    _logger.LogInformation(
                        "Carga de encuestas completada. Registros insertados: {Total}.",
                        encuestasInsertadas);
                }

                // Carga de reseñas web.
                if (extractor.NombreFuente == "Reseñas web CSV")
                {
                    int resenasInsertadas =
                        await _transactionalLoadService.CargarResenasWebAsync(
                            datosTransformados,
                            cancellationToken);

                    _logger.LogInformation(
                        "Carga de reseñas web completada. Registros insertados: {Total}.",
                        resenasInsertadas);
                }

                // Carga de comentarios sociales.
                if (extractor.NombreFuente ==
                    "Comentarios de redes sociales CSV")
                {
                    int comentariosInsertados =
                        await _transactionalLoadService.CargarComentariosSocialesAsync(
                            datosTransformados,
                            cancellationToken);

                    _logger.LogInformation(
                        "Carga de comentarios sociales completada. Registros insertados: {Total}.",
                        comentariosInsertados);
                }

                // Guardar los datos transformados en staging.
                string nombreArchivo =
                    $"{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.json";

                string ruta = Path.Combine(
                    _options.OutputDirectory,
                    nombreArchivo);

                string contenido = JsonSerializer.Serialize(
                    datosTransformados,
                    new JsonSerializerOptions
                    {
                        WriteIndented = true
                    });

                await File.WriteAllTextAsync(
                    ruta,
                    contenido,
                    cancellationToken);

                cronometro.Stop();

                _logger.LogInformation(
                    "Extracción completada: {Fuente}. Registros: {Cantidad}. Tiempo: {Tiempo} ms.",
                    extractor.NombreFuente,
                    datosTransformados.Count,
                    cronometro.ElapsedMilliseconds);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error durante la extracción o carga de {Fuente}.",
                    extractor.NombreFuente);

                throw;
            }
        }
    }
}