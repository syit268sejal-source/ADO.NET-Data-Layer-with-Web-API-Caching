using System.ComponentModel.DataAnnotations;

namespace DataService.Models;

public record Product(int Id, string Name, decimal Price, int Stock);

public class ProductDto
{
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [Range(0, 1_000_000)] public decimal Price { get; set; }
    [Range(0, int.MaxValue)] public int Stock { get; set; }
}

public class OrderItemDto
{
    [Range(1, int.MaxValue)] public int ProductId { get; set; }
    [Range(1, 10_000)] public int Quantity { get; set; }
}

public class CreateOrderDto
{
    [Required, StringLength(100)] public string CustomerName { get; set; } = "";
    [Required, MinLength(1)] public List<OrderItemDto> Items { get; set; } = new();
}
