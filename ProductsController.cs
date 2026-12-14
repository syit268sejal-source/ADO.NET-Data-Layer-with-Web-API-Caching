using DataService.Data;
using DataService.Models;
using Microsoft.AspNetCore.Mvc;

namespace DataService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController : ControllerBase
{
    private readonly IProductRepository _repo;
    private readonly CachedCatalog _catalog;

    public ProductsController(IProductRepository repo, CachedCatalog catalog)
    {
        _repo = repo;
        _catalog = catalog;
    }

    // GET api/products?minPrice=20   (disconnected DataSet + cache)
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] decimal? minPrice)
    {
        var table = await _catalog.GetReportAsync(minPrice, "Products");
        var rows = table!.AsEnumerable().Select(r => new Product(
            r.Field<int>("Id"), r.Field<string>("Name")!,
            r.Field<decimal>("Price"), r.Field<int>("Stock")));
        return Ok(rows);
    }

    // GET api/products/sales   (second DataTable of the same DataSet)
    [HttpGet("sales")]
    public async Task<IActionResult> Sales()
    {
        var table = await _catalog.GetReportAsync(null, "Sales");
        return Ok(table!.AsEnumerable().Select(r => new
        {
            ProductId = r.Field<int>("ProductId"),
            Name = r.Field<string>("Name"),
            UnitsSold = r.Field<int>("UnitsSold")
        }));
    }

    // GET api/products/5   (connected + cache)
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var product = await _catalog.GetProductAsync(id);
        return product is null ? NotFound() : Ok(product);
    }

    [HttpPost]
    public async Task<IActionResult> Create(ProductDto dto)
    {
        var id = await _repo.CreateAsync(dto);
        _catalog.Invalidate();
        return CreatedAtAction(nameof(GetById), new { id }, new Product(id, dto.Name, dto.Price, dto.Stock));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, ProductDto dto)
    {
        if (!await _repo.UpdateAsync(id, dto)) return NotFound();
        _catalog.Invalidate(id);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        if (!await _repo.DeleteAsync(id)) return NotFound();
        _catalog.Invalidate(id);
        return NoContent();
    }

    // POST api/products/orders   (transaction across 3 tables)
    [HttpPost("orders")]
    public async Task<IActionResult> PlaceOrder(CreateOrderDto order)
    {
        try
        {
            var orderId = await _repo.PlaceOrderAsync(order);
            _catalog.Invalidate();                 // stock changed
            foreach (var i in order.Items) _catalog.Invalidate(i.ProductId);
            return Created($"api/orders/{orderId}", new { orderId });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });   // rolled back
        }
    }
}
