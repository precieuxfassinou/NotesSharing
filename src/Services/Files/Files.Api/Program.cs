using Files.Application.Interfaces;
using Files.Application.Services;
using Files.Infrastructure.Storage;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Minio;

var builder = WebApplication.CreateBuilder(args);

// --- Services (injection de dépendances) ---

builder.Services.AddControllers();

// OpenAPI intégré à .NET 10
builder.Services.AddOpenApi();

// MinIO : options + client S3
var minioOptions = builder.Configuration.GetSection("Minio").Get<MinioOptions>()!;
builder.Services.AddSingleton(minioOptions);
builder.Services.AddSingleton<IMinioClient>(_ =>
    new MinioClient()
        .WithEndpoint(minioOptions.Endpoint)
        .WithCredentials(minioOptions.AccessKey, minioOptions.SecretKey)
        .WithSSL(minioOptions.UseSSL)
        .Build());

// Composition root
builder.Services.AddScoped<IFileStorage, MinioFileStorage>();
builder.Services.AddScoped<IFileService, FileService>();

// --- Authentification JWT via Keycloak ---
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = builder.Configuration["Keycloak:Authority"];
        options.RequireHttpsMetadata = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Keycloak:Authority"],
            ValidateAudience = false
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

// --- Pipeline HTTP ---

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
