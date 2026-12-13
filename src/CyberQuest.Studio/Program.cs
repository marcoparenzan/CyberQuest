using CyberQuest.Studio.Components;
using CyberQuest.Studio.Services;
using CyberQuest.UI.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddCyberQuest(builder.Configuration, builder.Environment.ContentRootPath);
builder.Services.AddScoped<StudioSession>();   // one editing session per browser tab

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseAntiforgery();
app.MapStaticAssets();
app.MapStoryAssets();   // the same asset endpoint as the Player: /stories/{story}/assets/{path}
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();
