using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Leads.Shared.Data;
using July.Services.Leads.Shared.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddLeads();

var app = builder.Build();
app.MapLeadsEndpoints();
app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrarAsync<LeadsDbContext>();
}

await app.RunAsync();
