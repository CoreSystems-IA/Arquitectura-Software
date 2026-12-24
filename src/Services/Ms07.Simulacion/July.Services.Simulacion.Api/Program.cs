using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Simulaciones.Shared.Data;
using July.Services.Simulaciones.Shared.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddSimulacion();

var app = builder.Build();
app.MapSimulacionEndpoints();
app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrarAsync<SimulacionDbContext>();
}

await app.RunAsync();
