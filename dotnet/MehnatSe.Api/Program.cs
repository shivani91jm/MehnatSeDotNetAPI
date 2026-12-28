using Microsoft.Data.SqlClient;
using Microsoft.OpenApi.Models;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options => options.AddPolicy("MehnatSe", policy =>
{
    var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
        ?? ["https://mehnatse.com", "https://www.mehnatse.com"];
    policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod();
}));

builder.Services.AddHttpClient();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Mehnat Se Academy API",
        Version = "v1",
        Description = "Mehnat Se Academy .NET 10 API. Existing .php route names are retained for Flutter compatibility."
    });
});

builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.PropertyNamingPolicy = null;
    o.SerializerOptions.DictionaryKeyPolicy = null;
});

var app = builder.Build();

app.UseCors("MehnatSe");
app.UseDefaultFiles();
app.UseStaticFiles();
// The Flutter API base URL includes /api, so keep media paths available under /api/uploads as well.
app.UseStaticFiles(new StaticFileOptions { RequestPath = "/api" });

// Swagger is enabled for API testing. Set Swagger:Enabled=false in host configuration to disable it.
if (builder.Configuration.GetValue("Swagger:Enabled", true))
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Mehnat Se Academy API v1");
        options.RoutePrefix = "swagger";
        options.DocumentTitle = "Mehnat Se Academy API - Swagger";
    });
}

var configured = builder.Configuration.GetConnectionString("MehnatSe");
if (string.IsNullOrWhiteSpace(configured))
    configured = Environment.GetEnvironmentVariable("ConnectionStrings__MehnatSe");
if (string.IsNullOrWhiteSpace(configured))
    throw new InvalidOperationException("ConnectionStrings:MehnatSe is not configured.");

Db.ConnectionString = configured;
Db.Logger = app.Logger;

app.MapGet("/api/health", async () =>
{
    try
    {
        await using var db = Db.Open();
        await using var cmd = new SqlCommand("SELECT 1", db);
        await cmd.ExecuteScalarAsync();
        return Results.Ok(new { success = true, service = "MehnatSe API", runtime = ".NET 10", database = "connected" });
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Health/database check failed");
        return Results.Json(new { success = false, service = "MehnatSe API", database = "unavailable" }, statusCode: 503);
    }
});

AuthEndpoints.Map(app, builder.Configuration);
CourseEndpoints.Map(app, builder.Configuration);
ContentEndpoints.Map(app);
IntegrationEndpoints.Map(app, builder.Configuration, app.Services.GetRequiredService<IHttpClientFactory>());

app.Run();