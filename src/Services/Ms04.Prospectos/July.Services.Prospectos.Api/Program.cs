using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Prospectos.Shared.Data;
using July.Services.Prospectos.Shared.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddProspectos();

var app = builder.Build();
app.MapProspectosEndpoints();
app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrarAsync<ProspectosDbContext>();
}

await app.RunAsync();
