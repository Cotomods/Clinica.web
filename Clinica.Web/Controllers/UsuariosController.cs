using Clinica.Domain.Constantes;
using Clinica.Infrastructure.Data;
using Clinica.Infrastructure.Identity;
using Clinica.Web.Models;
using Clinica.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Web.Controllers;

/// <summary>
/// Controlador para la gestión y administración de usuarios del sistema.
/// </summary>
[Authorize(Roles = RolesSistema.AdministradorYRRHH)]
[Route("Usuarios")]
[Route("Users")]
public class UsuariosController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly ClinicaDbContext _contextoClinica;
    private readonly IBitacoraService _bitacora;

    public UsuariosController(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        ClinicaDbContext contextoClinica,
        IBitacoraService bitacora)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _contextoClinica = contextoClinica;
        _bitacora = bitacora;
    }

    // GET: /Usuarios
    [HttpGet("")]
    [HttpGet("Index")]
    public async Task<IActionResult> Index(string? searchTerm, int pageNumber = 1)
    {
        const int tamanoPagina = ConfiguracionPaginacion.TamanoPaginaPredeterminado;
        ViewData["CurrentFilter"] = searchTerm;

        IQueryable<ApplicationUser> consultaUsuarios = _contextoClinica.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            searchTerm = searchTerm.Trim();
            consultaUsuarios = consultaUsuarios.Where(u => u.Email != null && u.Email.Contains(searchTerm));
        }

        // Si el usuario actual no es Admin (ej: Recursos Humanos), no debe ver administradores
        if (!User.IsInRole(RolesSistema.Administrador))
        {
            var adminRoleId = await _contextoClinica.Roles
                .Where(r => r.Name == RolesSistema.Administrador)
                .Select(r => r.Id)
                .FirstOrDefaultAsync();

            if (!string.IsNullOrEmpty(adminRoleId))
            {
                consultaUsuarios = consultaUsuarios.Where(u =>
                    !_contextoClinica.UserRoles.Any(ur => ur.UserId == u.Id && ur.RoleId == adminRoleId));
            }
        }

        consultaUsuarios = consultaUsuarios.OrderBy(u => u.Email);

        var totalRegistros = await consultaUsuarios.CountAsync();
        if (pageNumber < 1) pageNumber = 1;

        var paginaUsuarios = await consultaUsuarios
            .Skip((pageNumber - 1) * tamanoPagina)
            .Take(tamanoPagina)
            .ToListAsync();

        var idsMedicos = paginaUsuarios
            .Where(u => u.MedicoId.HasValue)
            .Select(u => u.MedicoId!.Value)
            .Distinct()
            .ToList();

        var diccionarioMedicos = await _contextoClinica.Medicos
            .AsNoTracking()
            .Where(m => idsMedicos.Contains(m.MedicoId))
            .ToDictionaryAsync(m => m.MedicoId, m => $"{m.Apellido} {m.Nombre}");

        var listaUsuarios = new List<UsuarioListaViewModel>();

        foreach (var usuario in paginaUsuarios)
        {
            var roles = await _userManager.GetRolesAsync(usuario);
            diccionarioMedicos.TryGetValue(usuario.MedicoId ?? 0, out var medicoNombre);

            listaUsuarios.Add(new UsuarioListaViewModel
            {
                Id = usuario.Id,
                Email = usuario.Email ?? string.Empty,
                MedicoId = usuario.MedicoId,
                MedicoNombre = medicoNombre,
                Roles = roles.ToList()
            });
        }

        var modeloPaginado = new ListaPaginada<UsuarioListaViewModel>(listaUsuarios, totalRegistros, pageNumber, tamanoPagina);
        return View("Index", modeloPaginado);
    }

    // GET: /Usuarios/Create
    [HttpGet("Create")]
    public async Task<IActionResult> Create()
    {
        await CargarRolesYMedicosAsync();
        return View("Create", new UsuarioCrearViewModel());
    }

    // POST: /Usuarios/Create
    [HttpPost("Create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(UsuarioCrearViewModel model)
    {
        model.Email = model.Email?.Trim() ?? string.Empty;

        if (!ModelState.IsValid)
        {
            await CargarRolesYMedicosAsync();
            return View("Create", model);
        }

        var usuario = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            MedicoId = model.MedicoId
        };

        try
        {
            var resultado = await _userManager.CreateAsync(usuario, model.Password);
            if (!resultado.Succeeded)
            {
                foreach (var error in resultado.Errors)
                {
                    if (error.Code.StartsWith("Password", StringComparison.OrdinalIgnoreCase))
                    {
                        ModelState.AddModelError(nameof(model.Password), error.Description);
                    }
                    else if (string.Equals(error.Code, "DuplicateEmail", StringComparison.OrdinalIgnoreCase)
                             || string.Equals(error.Code, "DuplicateUserName", StringComparison.OrdinalIgnoreCase))
                    {
                        ModelState.AddModelError(nameof(model.Email), "Ya existe un usuario con este correo electrónico.");
                    }
                    else
                    {
                        ModelState.AddModelError(string.Empty, error.Description);
                    }
                }

                await CargarRolesYMedicosAsync();
                return View("Create", model);
            }

            if (model.SelectedRoles != null && model.SelectedRoles.Any())
            {
                var rolSeleccionado = model.SelectedRoles.FirstOrDefault();

                if (!string.IsNullOrWhiteSpace(rolSeleccionado))
                {
                    if (!User.IsInRole(RolesSistema.Administrador) && rolSeleccionado == RolesSistema.Administrador)
                    {
                        rolSeleccionado = null;
                    }

                    if (!string.IsNullOrWhiteSpace(rolSeleccionado))
                    {
                        var rolValido = await _roleManager.Roles
                            .Where(r => r.Name == rolSeleccionado)
                            .Select(r => r.Name!)
                            .FirstOrDefaultAsync();

                        if (!string.IsNullOrEmpty(rolValido))
                        {
                            await _userManager.AddToRoleAsync(usuario, rolValido);
                        }
                    }
                }
            }

            await _bitacora.RegistrarAccionAsync(User.Identity?.Name ?? "Sistema", "Creó un usuario", $"Email: {model.Email}");
            return RedirectToAction(nameof(Index));
        }
        catch (Exception)
        {
            ModelState.AddModelError(string.Empty, "Ocurrió un error inesperado al intentar crear el usuario. Por favor, intente nuevamente.");
            await CargarRolesYMedicosAsync();
            return View("Create", model);
        }
    }

    // GET: /Usuarios/Edit/5
    [HttpGet("Edit/{id}")]
    public async Task<IActionResult> Edit(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return NotFound();
        }

        var usuario = await _userManager.FindByIdAsync(id);
        if (usuario == null)
        {
            return NotFound();
        }

        var rolesUsuario = await _userManager.GetRolesAsync(usuario);

        if (!User.IsInRole(RolesSistema.Administrador) && rolesUsuario.Contains(RolesSistema.Administrador))
        {
            return Forbid();
        }

        var model = new UsuarioEditarViewModel
        {
            Id = usuario.Id,
            Email = usuario.Email ?? string.Empty,
            MedicoId = usuario.MedicoId,
            SelectedRoles = rolesUsuario.ToList()
        };

        await CargarRolesYMedicosAsync(usuario.MedicoId, rolesUsuario.ToList());
        return View("Edit", model);
    }

    // POST: /Usuarios/Edit/5
    [HttpPost("Edit/{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(UsuarioEditarViewModel model)
    {
        model.Email = model.Email?.Trim() ?? string.Empty;

        if (!ModelState.IsValid)
        {
            await CargarRolesYMedicosAsync(model.MedicoId, model.SelectedRoles);
            return View("Edit", model);
        }

        var usuario = await _userManager.FindByIdAsync(model.Id);
        if (usuario == null)
        {
            return NotFound();
        }

        var rolesUsuario = await _userManager.GetRolesAsync(usuario);
        if (!User.IsInRole(RolesSistema.Administrador) && rolesUsuario.Contains(RolesSistema.Administrador))
        {
            return Forbid();
        }

        usuario.Email = model.Email;
        usuario.UserName = model.Email;
        usuario.MedicoId = model.MedicoId;

        try
        {
            var resultado = await _userManager.UpdateAsync(usuario);
            if (!resultado.Succeeded)
            {
                foreach (var error in resultado.Errors)
                {
                    if (string.Equals(error.Code, "DuplicateEmail", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(error.Code, "DuplicateUserName", StringComparison.OrdinalIgnoreCase))
                    {
                        ModelState.AddModelError(nameof(model.Email), "Ya existe otro usuario con este correo electrónico.");
                    }
                    else
                    {
                        ModelState.AddModelError(string.Empty, error.Description);
                    }
                }

                await CargarRolesYMedicosAsync(model.MedicoId, model.SelectedRoles);
                return View("Edit", model);
            }

            var rolesActuales = await _userManager.GetRolesAsync(usuario);
            var rolesSeleccionados = model.SelectedRoles ?? new List<string>();
            string? rolElegido = rolesSeleccionados.FirstOrDefault();

            if (!User.IsInRole(RolesSistema.Administrador))
            {
                if (rolElegido == RolesSistema.Administrador)
                {
                    rolElegido = null;
                }

                if (rolesActuales.Contains(RolesSistema.Administrador))
                {
                    rolElegido = RolesSistema.Administrador;
                }
            }

            var nuevosRoles = new List<string>();
            if (!string.IsNullOrWhiteSpace(rolElegido))
            {
                nuevosRoles.Add(rolElegido);
            }

            var rolesAAgregar = nuevosRoles.Except(rolesActuales).ToList();
            var rolesAEliminar = rolesActuales.Except(nuevosRoles).ToList();

            if (rolesAAgregar.Any())
            {
                await _userManager.AddToRolesAsync(usuario, rolesAAgregar);
            }

            if (rolesAEliminar.Any())
            {
                await _userManager.RemoveFromRolesAsync(usuario, rolesAEliminar);
            }

            await _bitacora.RegistrarAccionAsync(User.Identity?.Name ?? "Sistema", "Editó un usuario", $"Email: {model.Email}");
            return RedirectToAction(nameof(Index));
        }
        catch (Exception)
        {
            ModelState.AddModelError(string.Empty, "Ocurrió un error inesperado al actualizar el usuario. Por favor, intente nuevamente.");
            await CargarRolesYMedicosAsync(model.MedicoId, model.SelectedRoles);
            return View("Edit", model);
        }
    }

    // GET: /Usuarios/Delete/5
    [HttpGet("Delete/{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return NotFound();
        }

        var usuario = await _userManager.FindByIdAsync(id);
        if (usuario == null)
        {
            return NotFound();
        }

        var roles = await _userManager.GetRolesAsync(usuario);

        if (!User.IsInRole(RolesSistema.Administrador) && roles.Contains(RolesSistema.Administrador))
        {
            return Forbid();
        }

        var vm = new UsuarioListaViewModel
        {
            Id = usuario.Id,
            Email = usuario.Email ?? string.Empty,
            MedicoId = usuario.MedicoId,
            Roles = roles.ToList()
        };

        return View("Delete", vm);
    }

    // POST: /Usuarios/Delete/5
    [HttpPost("Delete/{id}"), ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        var usuario = await _userManager.FindByIdAsync(id);
        if (usuario == null)
        {
            return NotFound();
        }

        var roles = await _userManager.GetRolesAsync(usuario);
        if (!User.IsInRole(RolesSistema.Administrador) && roles.Contains(RolesSistema.Administrador))
        {
            return Forbid();
        }

        var emailEliminado = usuario.Email;

        try
        {
            var resultado = await _userManager.DeleteAsync(usuario);
            if (!resultado.Succeeded)
            {
                foreach (var error in resultado.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }

                var vm = new UsuarioListaViewModel
                {
                    Id = usuario.Id,
                    Email = usuario.Email ?? string.Empty,
                    MedicoId = usuario.MedicoId,
                    Roles = roles.ToList()
                };
                return View("Delete", vm);
            }

            await _bitacora.RegistrarAccionAsync(User.Identity?.Name ?? "Sistema", "Eliminó un usuario", $"Email: {emailEliminado}");
            return RedirectToAction(nameof(Index));
        }
        catch (Exception)
        {
            TempData["ErrorMessage"] = "Ocurrió un error inesperado al intentar eliminar el usuario.";
            return RedirectToAction(nameof(Index));
        }
    }

    private async Task CargarRolesYMedicosAsync(int? medicoIdSeleccionado = null, IList<string>? rolesSeleccionados = null)
    {
        var todosLosRoles = await _roleManager.Roles
            .OrderBy(r => r.Name)
            .Select(r => r.Name!)
            .ToListAsync();

        if (!User.IsInRole(RolesSistema.Administrador))
        {
            todosLosRoles = todosLosRoles.Where(r => r != RolesSistema.Administrador).ToList();
        }

        ViewBag.AllRoles = todosLosRoles;
        ViewBag.SelectedRoles = rolesSeleccionados ?? new List<string>();

        var medicos = await _contextoClinica.Medicos
            .AsNoTracking()
            .OrderBy(m => m.Apellido)
            .ThenBy(m => m.Nombre)
            .Select(m => new
            {
                m.MedicoId,
                Nombre = $"{m.Apellido} {m.Nombre}"
            })
            .ToListAsync();

        ViewBag.MedicoId = new SelectList(medicos, "MedicoId", "Nombre", medicoIdSeleccionado);
    }
}
