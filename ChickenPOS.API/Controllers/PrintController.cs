using Microsoft.AspNetCore.Mvc;
using ChickenPOS.API.Services;

namespace ChickenPOS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PrintController(PrintService printService, ILogger<PrintController> logger) : ControllerBase
{
    [HttpPost("{invoiceId}")]
    public async Task<IActionResult> Print(int invoiceId)
    {
        try
        {
            await printService.PrintInvoiceAsync(invoiceId);
            return Ok(new { message = "In hóa đơn thành công." });
        }
        catch (KeyNotFoundException ex)
        {
            logger.LogWarning(ex, "Invoice {Id} not found for printing.", invoiceId);
            return NotFound(new { message = ex.Message });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to print invoice {Id}.", invoiceId);
            return StatusCode(500, new { message = "Lỗi khi in hóa đơn. Kiểm tra lại máy in." });
        }
    }
}
