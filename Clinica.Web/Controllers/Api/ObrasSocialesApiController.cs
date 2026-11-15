using Clinica.Domain.Constantes;
using Clinica.Domain.Entities;
using Clinica.Infrastructure.Data;
using Clinica.Web.Models.Api;
using Clinica.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace Clinica.Web.Controllers.Api;

public class ObraSocialCreateUpdateDto
{
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(150, ErrorMessage = "El nombre no puede superar los 150 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(20, ErrorMessage = "El código no puede superar los 20 caracteres.")]
    public string? Codigo { get; set; }
}

/// <summary>
/// API REST para la administración de obras sociales.
/// </summary>
[ApiController]
[Authorize]
[Route("api/obras-sociales")]
public class ObrasSocialesApiController : ControllerBase
{
    private readonly ClinicaDbContext _context;
    private readonly IBitacoraService _bitacora;

    public ObrasSocialesApiController(ClinicaDbContext context, IBitacoraService bitacora)
    {
        _context = context;
        _bitacora = bitacora;
    }

    [HttpGet]
    public async Task<IActionResult> GetObrasSociales(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 50)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 50;

        var query = _context.ObrasSociales
            .AsNoTracking()
            .OrderBy(o => o.Nombre);

        var total = await query.CountAsync();
        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return Ok(new PaginacionResultadoDto<ObraSocial>
        {
            Items = items,
            TotalCount = total,
            PageNumber = pageNumber,
            PageSize = pageSize
        });
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var os = await _context.ObrasSociales.FindAsync(id);
        if (os == null) return NotFound(ApiResponseDto.Fail("Obra social no encontrada."));
        return Ok(os);
    }

    [HttpPost]
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public async Task<IActionResult> Create([FromBody] ObraSocialCreateUpdateDto dto)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        var os = new ObraSocial
        {
            Nombre = dto.Nombre.Trim(),
            Codigo = dto.Codigo?.Trim()
        };

        _context.ObrasSociales.Add(os);
        await _context.SaveChangesAsync();

        await _bitacora.RegistrarAccionAsync(
            User.Identity?.Name ?? "Sistema",
            "Creó obra social",
            $"Obra Social: {os.Nombre}");

        return CreatedAtAction(nameof(GetById), new { id = os.ObraSocialId }, os);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public async Task<IActionResult> Update(int id, [FromBody] ObraSocialCreateUpdateDto dto)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        var os = await _context.ObrasSociales.FindAsync(id);
        if (os == null) return NotFound(ApiResponseDto.Fail("Obra social no encontrada."));

        os.Nombre = dto.Nombre.Trim();
        os.Codigo = dto.Codigo?.Trim();

        await _context.SaveChangesAsync();

        await _bitacora.RegistrarAccionAsync(
            User.Identity?.Name ?? "Sistema",
            "Editó obra social",
            $"Obra Social: {os.Nombre} (ID: {id})");

        return Ok(ApiResponseDto.Ok("Obra social actualizada."));
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public async Task<IActionResult> Delete(int id)
    {
        var os = await _context.ObrasSociales
            .Include(o => o.Pacientes)
            .FirstOrDefaultAsync(o => o.ObraSocialId == id);

        if (os == null) return NotFound(ApiResponseDto.Fail("Obra social no encontrada."));

        if (os.Pacientes.Any())
        {
            return BadRequest(ApiResponseDto.Fail("No se puede eliminar una obra social que tiene pacientes asignados."));
        }

        _context.ObrasSociales.Remove(os);
        await _context.SaveChangesAsync();

        await _bitacora.RegistrarAccionAsync(
            User.Identity?.Name ?? "Sistema",
            "Eliminó obra social",
            $"Obra Social: {os.Nombre} (ID: {id})");

        return Ok(ApiResponseDto.Ok("Obra social eliminada con éxito."));
    }
}
