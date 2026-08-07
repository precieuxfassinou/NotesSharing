using Auth.Application.Interfaces;
using Auth.Application.Services;
using Auth.Infrastructure.Keycloak;

var builder = WebApplication.CreateBuilder(args);

// --- Services (injection de dépendances) ---

builder.Services.AddControllers();

// OpenAPI intégré à .NET 10
builder.Services.AddOpenApi();

// Options Keycloak liées depuis appsettings.json
var keycloakOptions = builder.Configuration.GetSection("Keycloak").Get<KeycloakOptions>()!;
builder.Services.AddSingleton(keycloakOptions);

// Client HTTP typé pour appeler Keycloak
builder.Services.AddHttpClient<IKeycloakClient, KeycloakClient>();

// Composition root
builder.Services.AddScoped<IAuthService, AuthService>();

var app = builder.Build();

// --- Pipeline HTTP ---

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.MapControllers();

app.Run();
