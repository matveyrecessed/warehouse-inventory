using Npgsql;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("Warehouse")
    ?? throw new InvalidOperationException("Set ConnectionStrings__Warehouse.");
builder.Services.AddSingleton(NpgsqlDataSource.Create(connection));
var app = builder.Build();
app.MapGet("/health", async (NpgsqlDataSource db) => {
    await using var cmd = db.CreateCommand("SELECT 1");
    await cmd.ExecuteScalarAsync();
    return Results.Ok(new { status = "ok" });
});
app.MapGet("/products", Products.All);
app.MapGet("/products/{id:int}", Products.One);
app.MapPost("/products", Products.Create);
app.MapPut("/products/{id:int}", Products.Update);
app.MapDelete("/products/{id:int}", Products.Delete);
app.MapPost("/internal/products/{id:int}/movements", Products.Move);
app.Run();

record Product(int Id, string Name, int Quantity, string Unit);
record ProductForm(string? Name, int Quantity, string? Unit)
{
    public bool Valid => !string.IsNullOrWhiteSpace(Name) && Name.Length <= 120
        && !string.IsNullOrWhiteSpace(Unit) && Unit.Length <= 20 && Quantity >= 0;
}
record Movement(int Delta);

static class Products
{
    static Product Read(NpgsqlDataReader r) => new(r.GetInt32(0), r.GetString(1), r.GetInt32(2), r.GetString(3));
    const string Fields = "id, name, quantity, unit";
    public static async Task<IResult> All(NpgsqlDataSource db)
    {
        await using var cmd = db.CreateCommand($"SELECT {Fields} FROM products ORDER BY id");
        await using var r = await cmd.ExecuteReaderAsync();
        var rows = new List<Product>();
        while (await r.ReadAsync()) rows.Add(Read(r));
        return Results.Ok(rows);
    }
    public static async Task<IResult> One(int id, NpgsqlDataSource db)
    {
        await using var cmd = db.CreateCommand($"SELECT {Fields} FROM products WHERE id=@id");
        cmd.Parameters.AddWithValue("id", id);
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? Results.Ok(Read(r)) : Results.NotFound();
    }
    static void Bind(NpgsqlCommand cmd, ProductForm form)
    {
        cmd.Parameters.AddWithValue("name", form.Name!.Trim());
        cmd.Parameters.AddWithValue("quantity", form.Quantity);
        cmd.Parameters.AddWithValue("unit", form.Unit!.Trim());
    }
    public static async Task<IResult> Create(ProductForm form, NpgsqlDataSource db)
    {
        if (!form.Valid) return Results.BadRequest("Check name, unit and quantity.");
        await using var cmd = db.CreateCommand($"INSERT INTO products(name,quantity,unit) VALUES (@name,@quantity,@unit) RETURNING {Fields}");
        Bind(cmd, form);
        await using var r = await cmd.ExecuteReaderAsync();
        await r.ReadAsync();
        var row = Read(r);
        return Results.Created($"/products/{row.Id}", row);
    }
    public static async Task<IResult> Update(int id, ProductForm form, NpgsqlDataSource db)
    {
        if (!form.Valid) return Results.BadRequest("Check name, unit and quantity.");
        await using var cmd = db.CreateCommand($"UPDATE products SET name=@name,quantity=@quantity,unit=@unit WHERE id=@id RETURNING {Fields}");
        Bind(cmd, form);
        cmd.Parameters.AddWithValue("id", id);
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? Results.Ok(Read(r)) : Results.NotFound();
    }
    public static async Task<IResult> Delete(int id, NpgsqlDataSource db)
    {
        await using var cmd = db.CreateCommand("DELETE FROM products WHERE id=@id");
        cmd.Parameters.AddWithValue("id", id);
        return await cmd.ExecuteNonQueryAsync() == 1 ? Results.NoContent() : Results.NotFound();
    }
    public static async Task<IResult> Move(int id, Movement move, NpgsqlDataSource db)
    {
        if (move.Delta == 0) return Results.BadRequest();
        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();
        await using var read = new NpgsqlCommand("SELECT quantity FROM products WHERE id=@id FOR UPDATE", conn, tx);
        read.Parameters.AddWithValue("id", id);
        if (await read.ExecuteScalarAsync() is not int before) return Results.NotFound();
        long after = (long)before + move.Delta;
        if (after < 0 || after > int.MaxValue) return Results.Conflict("Quantity outside the allowed range.");
        await using var write = new NpgsqlCommand("UPDATE products SET quantity=@after WHERE id=@id", conn, tx);
        write.Parameters.AddWithValue("after", (int)after);
        write.Parameters.AddWithValue("id", id);
        await write.ExecuteNonQueryAsync();
        await tx.CommitAsync();
        return Results.Ok(new { productId = id, delta = move.Delta, before, after });
    }
}
