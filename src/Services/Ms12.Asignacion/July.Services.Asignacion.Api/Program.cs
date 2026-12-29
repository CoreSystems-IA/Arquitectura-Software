using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Asignacion.Shared.Data;
using July.Services.Asignacion.Shared.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddAsignacion();
builder.AddAsignacionTrabajos();

var app = builder.Build();
app.MapAsignacionEndpoints();
app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrarAsync<AsignacionDbContext>();
}

await app.RunAsync();
