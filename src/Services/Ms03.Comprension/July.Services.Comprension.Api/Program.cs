using July.Services.Comprension.Shared.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddComprension();

var app = builder.Build();
app.MapComprensionEndpoints();
app.MapDefaultEndpoints();

await app.RunAsync();
