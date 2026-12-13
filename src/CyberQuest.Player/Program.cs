using CyberQuest.Player.Components;
using CyberQuest.UI.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents().AddInteractiveServerComponents();
// catalog of stories, parser (Microsoft-Decision-1 through RalfAI, local rules as fallback), session factory
builder.Services.AddCyberQuest(builder.Configuration, builder.Environment.ContentRootPath);

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();
app.MapStaticAssets();
app.MapStoryAssets();   // GET /stories/{story}/assets/{path}: the images of the story
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();
