using CSProlog.Site;
using CSProlog.Site.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Toolbelt.Blazor.Extensions.DependencyInjection;
using Toolbelt.Blazor.Prismizor;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

ConfigureServices(builder.Services);

await builder.Build().RunAsync();

// BlazorWasmPreRendering.Build calls this function by its name when it prerenders the app at publish time.
static void ConfigureServices(IServiceCollection services)
{
    services.AddScoped<ColorModeService>();

    // The code blocks in the pages are highlighted only with the languages registered here.
    services.AddPrismizorLanguageRegistry(registry =>
    {
        registry.Register(PrismizorLanguages.CSharp, "cs");
        registry.Register(PrismizorLanguages.JavaScript, "js");
        registry.Register(PrismizorLanguages.Prolog, "pl");
        registry.Register(PrismizorLanguages.Bash, "shell", "sh");
        registry.Register(PrismizorLanguages.Markup, "xml", "html");
    });
}
