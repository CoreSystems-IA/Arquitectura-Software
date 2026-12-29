using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Auditoria.Shared.Data;
using July.Services.Auditoria.Shared.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddAuditoria();

var app = builder.Build();
app.MapAuditoriaEndpoints();
app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrarAsync<AuditoriaDbContext>();
}

await app.RunAsync();
