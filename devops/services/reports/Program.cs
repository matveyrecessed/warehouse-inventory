using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpClient("inventory", client => client.BaseAddress =
    new Uri(builder.Configuration["InventoryUrl"] ?? "http://inventory:8080"));
var app = builder.Build();
var directory = builder.Configuration["ReportsDirectory"] ?? "/data/reports";
Directory.CreateDirectory(directory);
app.MapGet("/reports/health", () => Results.Ok(new { status = "ok" }));
app.MapPost("/reports", async (IHttpClientFactory clients, CancellationToken token) =>
{
    using var client = clients.CreateClient("inventory");
    var products = await client.GetFromJsonAsync<JsonElement>("/products", token);
    var id = Guid.NewGuid();
    var snapshot = new { id, createdAt = DateTimeOffset.UtcNow, productCount = products.GetArrayLength(), products };
    var path = Path.Combine(directory, $"{id}.json");
    var temp = path + ".tmp";
    try
    {
        await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(snapshot), token);
        File.Move(temp, path);
    }
    finally { File.Delete(temp); }
    return Results.Created($"/reports/{id}", snapshot);
});
app.MapGet("/reports/{id:guid}", (Guid id) =>
{
    var file = Path.Combine(directory, $"{id}.json");
    return File.Exists(file) ? Results.File(file, "application/json") : Results.NotFound();
});
app.Run();
