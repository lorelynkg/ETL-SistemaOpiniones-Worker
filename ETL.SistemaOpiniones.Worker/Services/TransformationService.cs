using ETL.SistemaOpiniones.Worker.Models;

namespace ETL.SistemaOpiniones.Worker.Services
{
    public class TransformationService
    {
        private readonly ILogger<TransformationService> _logger;

        public TransformationService(
            ILogger<TransformationService> logger)
        {
            _logger = logger;
        }

        public List<OpinionExtraida> Transformar(
            List<OpinionExtraida> opiniones)
        {
            var validas = new List<OpinionExtraida>();

            foreach (var opinion in opiniones)
            {
                if (opinion == null)
                    continue;

                if (string.IsNullOrWhiteSpace(opinion.Comentario))
                {
                    _logger.LogWarning(
                        "Se rechazó una opinión sin comentario.");
                    continue;
                }

                if (opinion.Fecha == DateTime.MinValue)
                {
                    _logger.LogWarning(
                        "Se rechazó una opinión con fecha inválida.");
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(opinion.Clasificacion) &&
    !new[] { "Positiva", "Negativa", "Neutra" }
        .Contains(opinion.Clasificacion.Trim()))
                {
                    _logger.LogWarning(
                        "Se rechazó una opinión con clasificación inválida.");
                    continue;
                }

                if (opinion.PuntajeSatisfaccion.HasValue &&
                    (opinion.PuntajeSatisfaccion < 0 ||
                     opinion.PuntajeSatisfaccion > 5))
                {
                    _logger.LogWarning(
                        "Se rechazó una opinión con puntuación fuera del rango permitido.");
                    continue;
                }

                opinion.Comentario = opinion.Comentario.Trim();

                opinion.TipoFuente =
                    opinion.TipoFuente.Trim();

                opinion.Canal =
                    string.IsNullOrWhiteSpace(opinion.Canal)
                    ? null
                    : opinion.Canal.Trim();

                opinion.IdCliente =
                    string.IsNullOrWhiteSpace(opinion.IdCliente)
                    ? null
                    : opinion.IdCliente.Trim();

                opinion.IdProducto =
                    string.IsNullOrWhiteSpace(opinion.IdProducto)
                    ? null
                    : opinion.IdProducto.Trim();

                validas.Add(opinion);
            }

            _logger.LogInformation(
                "Transformación completada. Registros recibidos: {Total}. Registros válidos: {Validos}. Registros rechazados: {Rechazados}.",
                opiniones.Count,
                validas.Count,
                opiniones.Count - validas.Count);

            return validas;
        }
    }
}