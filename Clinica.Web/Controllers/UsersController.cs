using Microsoft.AspNetCore.Mvc;

namespace Clinica.Web.Controllers;

/// <summary>
/// Controlador de compatibilidad que redirige las peticiones heredadas de /Users a /Usuarios.
/// </summary>
[Route("Users")]
public class UsersController : Controller
{
    [HttpGet("")]
    [HttpGet("Index")]
    public IActionResult Index(string? searchTerm, int pageNumber = 1)
    {
        return RedirectToAction("Index", "Usuarios", new { searchTerm, pageNumber });
    }

    [HttpGet("Create")]
    public IActionResult Create()
    {
        return RedirectToAction("Create", "Usuarios");
    }

    [HttpGet("Edit/{id}")]
    public IActionResult Edit(string id)
    {
        return RedirectToAction("Edit", "Usuarios", new { id });
    }

    [HttpGet("Delete/{id}")]
    public IActionResult Delete(string id)
    {
        return RedirectToAction("Delete", "Usuarios", new { id });
    }
}
