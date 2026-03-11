using Microsoft.AspNetCore.Mvc;
using ChickenPOS.API.Services;

namespace ChickenPOS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class InventoryController(IInventoryService inventoryService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll() =>
        Ok(await inventoryService.GetAllStockAsync());

    [HttpPost("stock-in")]
    public async Task<IActionResult> StockIn([FromBody] StockInRequest request)
    {
        if (request.QuantityKg <= 0)
            return BadRequest("Số lượng phải lớn hơn 0.");

        try
        {
            var result = await inventoryService.StockInAsync(request);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("transactions")]
    public async Task<IActionResult> GetTransactions(
        [FromQuery] int       page      = 1,
        [FromQuery] int       pageSize  = 50,
        [FromQuery] int?      productId = null,
        [FromQuery] DateTime? from      = null,
        [FromQuery] DateTime? to        = null) =>
        Ok(await inventoryService.GetTransactionHistoryAsync(page, pageSize, productId, from, to));

    [HttpPut("transactions/{id}")]
    public async Task<IActionResult> UpdateTransaction(int id, [FromBody] UpdateTransactionRequest request)
    {
        if (request.QuantityKg == 0)
            return BadRequest("Số lượng không được bằng 0.");

        var result = await inventoryService.UpdateTransactionAsync(id, request);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("today-summary")]
    public async Task<IActionResult> GetTodaySummary() =>
        Ok(await inventoryService.GetTodaySummaryAsync());
}
