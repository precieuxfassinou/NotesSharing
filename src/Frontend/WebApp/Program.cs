using WebApp.Components;
using WebApp.Services;

var builder = WebApplication.CreateBuilder(args);

// Composants Razor + interactivité serveur
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// HttpClient vers l'API Gateway + service d'appel (scoped = un état de session par circuit)
var gatewayUrl = builder.Configuration["Gateway:BaseUrl"] ?? "http://localhost:5110";
builder.Services.AddHttpClient("gateway", c => c.BaseAddress = new Uri(gatewayUrl));
builder.Services.AddScoped<ApiClient>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
