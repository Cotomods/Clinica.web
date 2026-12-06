using Clinica.Domain.Constantes;
using Clinica.Infrastructure.Data;
using Clinica.Infrastructure.Identity;
using Clinica.Web.Features.Common;
using Clinica.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Web.Features.Usuarios;

/// <summary>
/// API REST para la administración de usuarios del sistema.
/// </summary>
[ApiController]
[Authorize(Roles = RolesSistema.AdministradorYRRHH)]
[Route("api/usuarios")]
public class UsuariosApiController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly ClinicaDbContext _context;
    private readonly IBitacoraService _bitacora;

    public UsuariosApiController(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        ClinicaDbContext context,
        IBitacoraService bitacora)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _context = context;
        _bitacora = bitacora;
    }

    /// <summary>
    /// Retorna el listado paginado de usuarios con sus roles y médico asociado.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetUsuarios(
        [FromQuery] string? searchTerm,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 20;

        IQueryable<ApplicationUser> query = _context.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();
            query = query.Where(u => u.Email != null && u.Email.Contains(term));
        }

        if (!User.IsInRole(RolesSistema.Administrador))
        {
            var adminRoleId = await _context.Roles
                .Where(r => r.Name == RolesSistema.Administrador)
                .Select(r => r.Id)
                .FirstOrDefaultAsync();

            if (!string.IsNullOrEmpty(adminRoleId))
            {
                query = query.Where(u =>
                    !_context.UserRoles.Any(ur => ur.UserId == u.Id && ur.RoleId == adminRoleId));
            }
        }

        query = query.OrderBy(u => u.Email);
        var total = await query.CountAsync();

        var pagina = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var idsMedicos = pagina
            .Where(u => u.MedicoId.HasValue)
            .Select(u => u.MedicoId!.Value)
            .Distinct()
            .ToList();

        var medicosDict = await _context.Medicos
            .AsNoTracking()
            .Where(m => idsMedicos.Contains(m.MedicoId))
            .ToDictionaryAsync(m => m.MedicoId, m => $"{m.Apellido} {m.Nombre}");

        var items = new List<UsuarioItemDto>();
        foreach (var u in pagina)
        {
            var roles = await _userManager.GetRolesAsync(u);
            medicosDict.TryGetValue(u.MedicoId ?? 0, out var medicoNombre);

            items.Add(new UsuarioItemDto
            {
                Id = u.Id,
                Email = u.Email ?? string.Empty,
                MedicoId = u.MedicoId,
                MedicoNombre = medicoNombre,
                Roles = roles.ToList()
            });
        }

        return Ok(new PaginacionResultadoDto<UsuarioItemDto>
        {
            Items = items,
            TotalCount = total,
            PageNumber = pageNumber,
            PageSize = pageSize
        });
    }

    /// <summary>
    /// Retorna los datos de un usuario por su ID.
    /// </summary>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null)
        {
            return NotFound(ApiResponseDto.Fail("Usuario no encontrado."));
        }

        var roles = await _userManager.GetRolesAsync(user);
        if (!User.IsInRole(RolesSistema.Administrador) && roles.Contains(RolesSistema.Administrador))
        {
            return Forbid();
        }

        string? medicoNombre = null;
        if (user.MedicoId.HasValue)
        {
            var med = await _context.Medicos.FindAsync(user.MedicoId.Value);
            if (med != null) medicoNombre = $"{med.Apellido} {med.Nombre}";
        }

        return Ok(new UsuarioItemDto
        {
            Id = user.Id,
            Email = user.Email ?? string.Empty,
            MedicoId = user.MedicoId,
            MedicoNombre = medicoNombre,
            Roles = roles.ToList()
        });
    }

    /// <summary>
    /// Crea un nuevo usuario y le asigna su rol.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> CreateUsuario([FromBody] UsuarioRegistroDto model)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var usuario = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            MedicoId = model.MedicoId
        };

        var resultado = await _userManager.CreateAsync(usuario, model.Password);
        if (!resultado.Succeeded)
        {
            var errores = resultado.Errors.Select(e => e.Description);
            return BadRequest(ApiResponseDto.Fail(string.Join(" ", errores)));
        }

        if (model.SelectedRoles != null && model.SelectedRoles.Any())
        {
            var rol = model.SelectedRoles.First();
            if (!User.IsInRole(RolesSistema.Administrador) && rol == RolesSistema.Administrador)
            {
                rol = null;
            }

            if (!string.IsNullOrWhiteSpace(rol))
            {
                await _userManager.AddToRoleAsync(usuario, rol);
            }
        }

        await _bitacora.RegistrarAccionAsync(
            User.Identity?.Name ?? "Sistema",
            "Creó usuario",
            $"Email: {model.Email}");

        return Ok(ApiResponseDto.Ok("Usuario creado con éxito."));
    }

    /// <summary>
    /// Actualiza email, médico o roles de un usuario existente.
    /// </summary>
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateUsuario(string id, [FromBody] UsuarioEditarDto model)
    {
        if (id != model.Id)
        {
            return BadRequest(ApiResponseDto.Fail("El ID no coincide."));
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user == null)
        {
            return NotFound(ApiResponseDto.Fail("Usuario no encontrado."));
        }

        var rolesActuales = await _userManager.GetRolesAsync(user);
        if (!User.IsInRole(RolesSistema.Administrador) && rolesActuales.Contains(RolesSistema.Administrador))
        {
            return Forbid();
        }

        user.Email = model.Email.Trim();
        user.UserName = model.Email.Trim();
        user.MedicoId = model.MedicoId;

        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            var errores = result.Errors.Select(e => e.Description);
            return BadRequest(ApiResponseDto.Fail(string.Join(" ", errores)));
        }

        string? rolElegido = model.SelectedRoles?.FirstOrDefault();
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
            await _userManager.AddToRolesAsync(user, rolesAAgregar);
        }
        if (rolesAEliminar.Any())
        {
            await _userManager.RemoveFromRolesAsync(user, rolesAEliminar);
        }

        await _bitacora.RegistrarAccionAsync(
            User.Identity?.Name ?? "Sistema",
            "Actualizó usuario",
            $"Email: {model.Email}");

        return Ok(ApiResponseDto.Ok("Usuario actualizado correctamente."));
    }

    /// <summary>
    /// Elimina una cuenta de usuario.
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteUsuario(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null)
        {
            return NotFound(ApiResponseDto.Fail("Usuario no encontrado."));
        }

        var roles = await _userManager.GetRolesAsync(user);
        if (!User.IsInRole(RolesSistema.Administrador) && roles.Contains(RolesSistema.Administrador))
        {
            return Forbid();
        }

        var emailEliminado = user.Email;
        var result = await _userManager.DeleteAsync(user);
        if (!result.Succeeded)
        {
            return BadRequest(ApiResponseDto.Fail("No se pudo eliminar el usuario."));
        }

        await _bitacora.RegistrarAccionAsync(
            User.Identity?.Name ?? "Sistema",
            "Eliminó usuario",
            $"Email: {emailEliminado}");

        return Ok(ApiResponseDto.Ok("Usuario eliminado correctamente."));
    }
}
