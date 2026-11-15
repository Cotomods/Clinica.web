using Clinica.Domain.Constantes;
using Clinica.Domain.Entities;
using Clinica.Infrastructure.Data;
using Clinica.Web.Models.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Web.Controllers.Api;

/// <summary>
/// API REST para la consulta de la bitácora de auditoría del sistema.
/// </summary>
[ApiController]
[Authorize(Roles = RolesSistema.Administrador)]
[Route("api/bitacora")]
public class BitacoraApiController : ControllerBase
{
    private readonly ClinicaDbContext _context;

    public BitacoraApiController(ClinicaDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Retorna los eventos auditados en la bitácora con paginación y búsqueda.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetBitacora(
        [FromQuery] string? searchTerm,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 20;

        var query = _context.Bitacoras.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();
            query = query.Where(b =>
                b.Usuario.Contains(term) ||
                b.Accion.Contains(term) ||
                (b.Detalle != null && b.Detalle.Contains(term)));
        }

        query = query.OrderByDescending(b => b.Fecha);

        var total = await query.CountAsync();
        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return Ok(new PaginacionResultadoDto<Bitacora>
        {
            Items = items,
            TotalCount = total,
            PageNumber = pageNumber,
            PageSize = pageSize
        });
    }
}
