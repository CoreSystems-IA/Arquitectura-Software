using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Entrega.Shared.Data;
using July.Services.Entrega.Shared.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddEntrega();
builder.AddEntregaTrabajos();

var app = builder.Build();
app.MapEntregaEndpoints();
app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrarAsync<EntregaDbContext>();
}

await app.RunAsync();
