using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Solicitudes.Shared.Data;
using July.Services.Solicitudes.Shared.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddSolicitud();

var app = builder.Build();
app.MapSolicitudEndpoints();
app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrarAsync<SolicitudDbContext>();
}

await app.RunAsync();
