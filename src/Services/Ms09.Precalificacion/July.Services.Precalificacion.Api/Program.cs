using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Precalificaciones.Shared.Data;
using July.Services.Precalificaciones.Shared.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddPrecalificacion();

var app = builder.Build();
app.MapPrecalificacionEndpoints();
app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrarAsync<PrecalificacionDbContext>();
}

await app.RunAsync();
