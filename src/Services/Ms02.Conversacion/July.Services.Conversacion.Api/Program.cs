using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Conversaciones.Shared.Data;
using July.Services.Conversaciones.Shared.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddConversacion();
builder.AddConversacionTemporizadores();

var app = builder.Build();
app.MapConversacionEndpoints();
app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrarAsync<ConversacionDbContext>();
}

await app.RunAsync();
