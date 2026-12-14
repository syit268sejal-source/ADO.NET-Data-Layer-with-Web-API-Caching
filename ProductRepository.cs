using System.Data;
using DataService.Models;
using Microsoft.Data.SqlClient;

namespace DataService.Data;

public class ProductRepository : IProductRepository
{
    private readonly string _connectionString;

    public ProductRepository(IConfiguration config) =>
        _connectionString = config.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing connection string 'Default'.");

    // ---------- Connected model: CRUD ----------

    public async Task<Product?> GetByIdAsync(int id)
    {
        const string sql = "SELECT Id, Name, Price, Stock FROM Products WHERE Id = @Id";
        await using var conn = new SqlConnection(_connectionString);
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = id;

        await conn.OpenAsync();
        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? Map(reader) : null;
    }

    public async Task<int> CreateAsync(ProductDto dto)
    {
        const string sql = @"INSERT INTO Products (Name, Price, Stock)
                             OUTPUT INSERTED.Id VALUES (@Name, @Price, @Stock)";
        await using var conn = new SqlConnection(_connectionString);
        await using var cmd = new SqlCommand(sql, conn);
        AddProductParams(cmd, dto);

        await conn.OpenAsync();
        return (int)(await cmd.ExecuteScalarAsync())!;
    }

    public async Task<bool> UpdateAsync(int id, ProductDto dto)
    {
        const string sql = @"UPDATE Products SET Name = @Name, Price = @Price, Stock = @Stock
                             WHERE Id = @Id";
        await using var conn = new SqlConnection(_connectionString);
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = id;
        AddProductParams(cmd, dto);

        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        const string sql = "DELETE FROM Products WHERE Id = @Id";
        await using var conn = new SqlConnection(_connectionString);
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = id;

        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    // ---------- Disconnected model: read-heavy ----------

    public DataSet GetCatalogReport(decimal? minPrice)
    {
        const string sql = @"
            SELECT Id, Name, Price, Stock FROM Products
            WHERE (@MinPrice IS NULL OR Price >= @MinPrice)
            ORDER BY Name;

            SELECT p.Id AS ProductId, p.Name, ISNULL(SUM(oi.Quantity), 0) AS UnitsSold
            FROM Products p LEFT JOIN OrderItems oi ON oi.ProductId = p.Id
            GROUP BY p.Id, p.Name;";

        using var conn = new SqlConnection(_connectionString);
        using var adapter = new SqlDataAdapter(sql, conn);
        adapter.SelectCommand.Parameters.Add("@MinPrice", SqlDbType.Decimal).Value =
            (object?)minPrice ?? DBNull.Value;

        var ds = new DataSet("Catalog");
        adapter.Fill(ds);                       // opens/closes the connection itself
        ds.Tables[0].TableName = "Products";
        ds.Tables[1].TableName = "Sales";
        return ds;
    }

    // ---------- Transaction across Orders, OrderItems and Products ----------

    public async Task<int> PlaceOrderAsync(CreateOrderDto order)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

        try
        {
            int orderId;
            await using (var cmd = new SqlCommand(
                "INSERT INTO Orders (CustomerName) OUTPUT INSERTED.Id VALUES (@Customer)", conn, tx))
            {
                cmd.Parameters.Add("@Customer", SqlDbType.NVarChar, 100).Value = order.CustomerName;
                orderId = (int)(await cmd.ExecuteScalarAsync())!;
            }

            foreach (var item in order.Items)
            {
                // Atomic stock decrement; returns the price only if stock was sufficient.
                decimal? price;
                await using (var cmd = new SqlCommand(@"
                    UPDATE Products SET Stock = Stock - @Qty
                    OUTPUT INSERTED.Price
                    WHERE Id = @ProductId AND Stock >= @Qty", conn, tx))
                {
                    cmd.Parameters.Add("@ProductId", SqlDbType.Int).Value = item.ProductId;
                    cmd.Parameters.Add("@Qty", SqlDbType.Int).Value = item.Quantity;
                    price = await cmd.ExecuteScalarAsync() as decimal?;
                }

                if (price is null)
                    throw new InvalidOperationException(
                        $"Product {item.ProductId} not found or insufficient stock.");

                await using var ins = new SqlCommand(@"
                    INSERT INTO OrderItems (OrderId, ProductId, Quantity, UnitPrice)
                    VALUES (@OrderId, @ProductId, @Qty, @Price)", conn, tx);
                ins.Parameters.Add("@OrderId", SqlDbType.Int).Value = orderId;
                ins.Parameters.Add("@ProductId", SqlDbType.Int).Value = item.ProductId;
                ins.Parameters.Add("@Qty", SqlDbType.Int).Value = item.Quantity;
                ins.Parameters.Add("@Price", SqlDbType.Decimal).Value = price.Value;
                await ins.ExecuteNonQueryAsync();
            }

            await tx.CommitAsync();
            return orderId;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    // ---------- helpers ----------

    private static Product Map(SqlDataReader r) =>
        new(r.GetInt32(0), r.GetString(1), r.GetDecimal(2), r.GetInt32(3));

    private static void AddProductParams(SqlCommand cmd, ProductDto dto)
    {
        cmd.Parameters.Add("@Name", SqlDbType.NVarChar, 100).Value = dto.Name;
        var price = cmd.Parameters.Add("@Price", SqlDbType.Decimal);
        price.Precision = 10; price.Scale = 2; price.Value = dto.Price;
        cmd.Parameters.Add("@Stock", SqlDbType.Int).Value = dto.Stock;
    }
}
