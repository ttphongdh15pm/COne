using COne.Web.Authentication;
using COne.Web.Components;
using COne.Web.Localization;
using Radzen;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddJsonConsole();

builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddRadzenComponents();
builder.Services.AddScoped<Translator>();
builder.Services.AddHealthChecks();
builder.Services.AddConeWebAuthentication(builder.Configuration);

var app = builder.Build();

// Language: cookie set by /culture/set first, then the browser's Accept-Language, then Vietnamese (TS-22).
app.UseRequestLocalization(CultureSelection.CreateOptions());

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets().AllowAnonymous();
app.MapHealthChecks("/health/live").AllowAnonymous();
app.MapCultureEndpoint();
app.MapAccountEndpoints();

app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();

/// <summary>Exposed for WebApplicationFactory in tests.</summary>
public partial class Program
{
}
