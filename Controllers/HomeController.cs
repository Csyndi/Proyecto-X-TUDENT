using Microsoft.AspNetCore.Mvc;

namespace XTudent.Controllers;

public sealed class HomeController : Controller
{
    [HttpGet("/")]
    public IActionResult Index() => View();

    [Route("error")]
    public IActionResult Error() => StatusCode(500, "No se pudo completar la solicitud. Vuelve a intentarlo.");
}
