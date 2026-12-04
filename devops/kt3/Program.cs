var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Учебные данные для демонстрации API учёта складских товаров.
var products = new List<Product>
{
    new(1, "Клавиатура", 15, "шт."),
    new(2, "Мышь", 24, "шт."),
    new(3, "Монитор", 7, "шт.")
};

app.MapGet("/", () => Results.Ok(new
{
    service = "Warehouse Inventory API",
    project = "Учёт складских товаров",
    endpoints = new[] { "GET /health", "GET /products" }
}));

app.MapGet("/health", () => Results.Ok(new
{
    status = "ok",
    service = "warehouse-inventory-api"
}));

app.MapGet("/products", () => Results.Ok(products));

app.Run();

record Product(int Id, string Name, int Quantity, string Unit);
