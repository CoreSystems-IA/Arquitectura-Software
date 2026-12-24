using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Canales.Shared.Data;
using July.Services.Canales.Shared.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddCanales();

var app = builder.Build();
app.UseWebSockets();
app.MapCanalesEndpoints();
app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrarAsync<CanalesDbContext>();
}

await app.RunAsync();
