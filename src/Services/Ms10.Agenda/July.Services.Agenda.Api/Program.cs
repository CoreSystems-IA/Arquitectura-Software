using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Agenda.Shared.Data;
using July.Services.Agenda.Shared.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddAgenda();

var app = builder.Build();
app.MapAgendaEndpoints();
app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrarAsync<AgendaDbContext>();
}

await app.RunAsync();
