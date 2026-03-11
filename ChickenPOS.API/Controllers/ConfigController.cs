using Microsoft.AspNetCore.Mvc;

namespace ChickenPOS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ConfigController(IConfiguration config) : ControllerBase
{
    [HttpGet("scale")]
    public IActionResult GetScale()
    {
        return Ok(new
        {
            PortName = config["Scale:PortName"] ?? "COM3",
            BaudRate = int.TryParse(config["Scale:BaudRate"], out var baud) ? baud : 9600
        });
    }
}
