using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Catalogo.Shared.Data;
using July.Services.Catalogo.Shared.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddCatalogo();

var app = builder.Build();
app.MapCatalogoEndpoints();
app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrarAsync<CatalogoDbContext>();
}

await app.RunAsync();
