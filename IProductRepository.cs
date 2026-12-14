using System.Data;
using DataService.Models;

namespace DataService.Data;

public interface IProductRepository
{
    // Connected model (SqlConnection / SqlCommand / SqlDataReader)
    Task<Product?> GetByIdAsync(int id);
    Task<int> CreateAsync(ProductDto dto);
    Task<bool> UpdateAsync(int id, ProductDto dto);
    Task<bool> DeleteAsync(int id);

    // Disconnected model (SqlDataAdapter / DataSet)
    DataSet GetCatalogReport(decimal? minPrice);

    // Multi-table transaction
    Task<int> PlaceOrderAsync(CreateOrderDto order);
}
