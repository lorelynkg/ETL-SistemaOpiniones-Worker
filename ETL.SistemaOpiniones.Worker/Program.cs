using ETL.SistemaOpiniones.Worker;
using ETL.SistemaOpiniones.Worker.Configuration;
using ETL.SistemaOpiniones.Worker.Extractors;
using ETL.SistemaOpiniones.Worker.Interfaces;
using ETL.SistemaOpiniones.Worker.Services;

var builder = Host.CreateApplicationBuilder(args);

// Configuración general
builder.Services.Configure<ExtractionOptions>(
    builder.Configuration.GetSection("Extraction"));

// Extractores
builder.Services.AddTransient<IExtractor, CsvExtractor>();
builder.Services.AddTransient<IExtractor, DatabaseExtractor>();
builder.Services.AddTransient<IExtractor, SocialCommentsExtractor>();
builder.Services.AddTransient<IExtractor, WebReviewsExtractor>();

// Extractor API REST
builder.Services.AddHttpClient<ApiExtractor>();

builder.Services.AddTransient<IExtractor>(serviceProvider =>
    serviceProvider.GetRequiredService<ApiExtractor>());

// Servicios ETL
builder.Services.AddTransient<TransformationService>();
builder.Services.AddTransient<TransactionalLoadService>();

// IMPORTANTE: registrar el servicio del Data Warehouse
builder.Services.AddTransient<DataWarehouseLoadService>();

// Servicio principal
builder.Services.AddHostedService<Worker>();

var host = builder.Build();

// Verificar conexiones
using (var scope = host.Services.CreateScope())
{
    var transactionalLoader = scope.ServiceProvider
        .GetRequiredService<TransactionalLoadService>();

    var warehouseLoader = scope.ServiceProvider
        .GetRequiredService<DataWarehouseLoadService>();

    await transactionalLoader.ProbarConexionAsync();
    await warehouseLoader.ProbarConexionAsync();
}

await host.RunAsync();