using Clinica.Domain.Constantes;
using Clinica.Domain.Entities;
using Clinica.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Web.Features.Catalogos;

/// <summary>
/// API REST para obtener catálogos y listas desplegables transversales del sistema.
/// </summary>
[ApiController]
[Authorize]
[Route("api/catalogos")]
public class CatalogosApiController : ControllerBase
{
    private readonly ClinicaDbContext _context;
    private readonly RoleManager<IdentityRole> _roleManager;

    public CatalogosApiController(ClinicaDbContext context, RoleManager<IdentityRole> roleManager)
    {
        _context = context;
        _roleManager = roleManager;
    }

    /// <summary>
    /// Retorna el catálogo de especialidades médicas.
    /// </summary>
    [HttpGet("especialidades")]
    public async Task<IActionResult> GetEspecialidades()
    {
        var list = await _context.Especialidades
            .AsNoTracking()
            .OrderBy(e => e.Nombre)
            .Select(e => new CatalogoItemDto
            {
                Id = e.EspecialidadId,
                Nombre = e.Nombre
            })
            .ToListAsync();

        return Ok(list);
    }

    /// <summary>
    /// Retorna el catálogo simplificado de médicos para selectores.
    /// </summary>
    [HttpGet("medicos")]
    public async Task<IActionResult> GetMedicos()
    {
        var list = await _context.Medicos
            .AsNoTracking()
            .Include(m => m.Especialidad)
            .OrderBy(m => m.Apellido)
            .ThenBy(m => m.Nombre)
            .Select(m => new MedicoCatalogoDto
            {
                MedicoId = m.MedicoId,
                NombreCompleto = $"{m.Apellido} {m.Nombre}",
                Matricula = m.Matricula,
                EspecialidadNombre = m.Especialidad != null ? m.Especialidad.Nombre : null
            })
            .ToListAsync();

        return Ok(list);
    }

    /// <summary>
    /// Retorna el catálogo simplificado de obras sociales para selectores.
    /// </summary>
    [HttpGet("obras-sociales")]
    public async Task<IActionResult> GetObrasSociales()
    {
        var list = await _context.ObrasSociales
            .AsNoTracking()
            .OrderBy(o => o.Nombre)
            .Select(o => new ObraSocialCatalogoDto
            {
                ObraSocialId = o.ObraSocialId,
                Nombre = o.Nombre,
                Codigo = o.Codigo
            })
            .ToListAsync();

        return Ok(list);
    }

    /// <summary>
    /// Retorna los roles del sistema disponibles para asignación según los permisos del usuario actual.
    /// </summary>
    [HttpGet("roles")]
    public async Task<IActionResult> GetRoles()
    {
        var roles = await _roleManager.Roles
            .OrderBy(r => r.Name)
            .Select(r => r.Name!)
            .ToListAsync();

        if (!User.IsInRole(RolesSistema.Administrador))
        {
            roles = roles.Where(r => r != RolesSistema.Administrador).ToList();
        }

        return Ok(roles);
    }

    /// <summary>
    /// Retorna los estados válidos de un turno.
    /// </summary>
    [HttpGet("estados-turno")]
    public IActionResult GetEstadosTurno()
    {
        var estados = Enum.GetNames<EstadoTurno>();
        return Ok(estados);
    }
}
