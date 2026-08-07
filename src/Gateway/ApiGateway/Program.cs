var builder = WebApplication.CreateBuilder(args);

// YARP : charge routes + clusters depuis appsettings.json
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

var app = builder.Build();

// Toutes les requêtes passent par le proxy inverse
app.MapReverseProxy();

app.Run();
