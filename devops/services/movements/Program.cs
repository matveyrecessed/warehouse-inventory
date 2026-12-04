var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpClient("inventory", client => client.BaseAddress =
    new Uri(builder.Configuration["InventoryUrl"] ?? "http://inventory:8080"));
var app = builder.Build();
app.MapGet("/movements/health", () => Results.Ok(new { status = "ok" }));
app.MapPost("/movements", async (Movement form, IHttpClientFactory clients, CancellationToken token) =>
{
    if (form.ProductId <= 0 || form.Quantity <= 0 || form.Type is not ("receipt" or "issue"))
        return Results.BadRequest("Expected a product ID, positive quantity and receipt or issue.");
    int delta = form.Type == "receipt" ? form.Quantity : -form.Quantity;
    using var client = clients.CreateClient("inventory");
    using var response = await client.PostAsJsonAsync($"/internal/products/{form.ProductId}/movements", new { delta }, token);
    return Results.Content(await response.Content.ReadAsStringAsync(token),
        response.Content.Headers.ContentType?.MediaType ?? "application/json", statusCode: (int)response.StatusCode);
});
app.Run();
record Movement(int ProductId, string Type, int Quantity);
