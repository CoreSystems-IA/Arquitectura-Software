using July.BuildingBlocks.Security.Jwt;
using July.Panel.Bff.Shared;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddPanel();
builder.Services.AddJulyJwtInterno(builder.Configuration);
builder.AddPanelEventos();

var app = builder.Build();
app.MapPanelEndpoints();
app.MapDefaultEndpoints();

await app.RunAsync();
