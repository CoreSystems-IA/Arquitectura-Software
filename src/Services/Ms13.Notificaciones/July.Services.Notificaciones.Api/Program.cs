using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Notificaciones.Shared.Data;
using July.Services.Notificaciones.Shared.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddNotificaciones();
builder.AddNotificacionesTrabajos();

var app = builder.Build();
app.MapNotificacionesEndpoints();
app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrarAsync<NotificacionesDbContext>();
}

await app.RunAsync();
