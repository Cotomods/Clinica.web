using Clinica.Domain.Constantes;
using Clinica.Domain.Entities;
using Clinica.Infrastructure.Data;
using Clinica.Web.Models.Api;
using Clinica.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Web.Controllers.Api;

/// <summary>
/// API REST para la administración de médicos, especialidades y consultorios.
/// </summary>
[ApiController]
[Authorize]
[Route("api/medicos")]
public class MedicosApiController : ControllerBase
{
    private readonly ClinicaDbContext _context;
    private readonly IBitacoraService _bitacora;

    public MedicosApiController(ClinicaDbContext context, IBitacoraService bitacora)
    {
        _context = context;
        _bitacora = bitacora;
    }

    /// <summary>
    /// Retorna el listado de médicos con paginación y búsqueda opcional.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetMedicos(
        [FromQuery] string? searchTerm,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 50)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 50;

        var query = _context.Medicos
            .Include(m => m.Especialidad)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();
            query = query.Where(m =>
                m.Apellido.Contains(term)
                || m.Nombre.Contains(term)
                || m.Matricula.Contains(term)
                || (m.Especialidad != null && m.Especialidad.Nombre.Contains(term)));
        }

        var total = await query.CountAsync();

        var items = await query
            .OrderBy(m => m.Apellido)
            .ThenBy(m => m.Nombre)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(m => new MedicoListDto
            {
                MedicoId = m.MedicoId,
                Nombre = m.Nombre,
                Apellido = m.Apellido,
                Matricula = m.Matricula,
                EspecialidadId = m.EspecialidadId,
                EspecialidadNombre = m.Especialidad != null ? m.Especialidad.Nombre : null
            })
            .ToListAsync();

        return Ok(new PaginacionResultadoDto<MedicoListDto>
        {
            Items = items,
            TotalCount = total,
            PageNumber = pageNumber,
            PageSize = pageSize
        });
    }

    /// <summary>
    /// Detalle de un médico por su ID.
    /// </summary>
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetMedicoById(int id)
    {
        var m = await _context.Medicos
            .Include(x => x.Especialidad)
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.MedicoId == id);

        if (m == null)
        {
            return NotFound(ApiResponseDto.Fail("Médico no encontrado."));
        }

        return Ok(new MedicoListDto
        {
            MedicoId = m.MedicoId,
            Nombre = m.Nombre,
            Apellido = m.Apellido,
            Matricula = m.Matricula,
            EspecialidadId = m.EspecialidadId,
            EspecialidadNombre = m.Especialidad?.Nombre
        });
    }

    /// <summary>
    /// Crea un nuevo profesional médico.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public async Task<IActionResult> CreateMedico([FromBody] MedicoCreateUpdateDto dto)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var existeMatricula = await _context.Medicos
            .AnyAsync(m => m.Matricula == dto.Matricula.Trim());

        if (existeMatricula)
        {
            return BadRequest(ApiResponseDto.Fail("Ya existe un médico registrado con esa misma matrícula."));
        }

        var medico = new Medico
        {
            Nombre = dto.Nombre.Trim(),
            Apellido = dto.Apellido.Trim(),
            Matricula = dto.Matricula.Trim(),
            EspecialidadId = dto.EspecialidadId
        };

        _context.Medicos.Add(medico);
        await _context.SaveChangesAsync();

        await _bitacora.RegistrarAccionAsync(
            User.Identity?.Name ?? "Sistema",
            "Creó médico",
            $"Médico: {medico.Apellido} {medico.Nombre} - Matrícula: {medico.Matricula}");

        return CreatedAtAction(nameof(GetMedicoById), new { id = medico.MedicoId }, medico);
    }

    /// <summary>
    /// Actualiza los datos de un médico.
    /// </summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public async Task<IActionResult> UpdateMedico(int id, [FromBody] MedicoCreateUpdateDto dto)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var medico = await _context.Medicos.FirstOrDefaultAsync(m => m.MedicoId == id);
        if (medico == null)
        {
            return NotFound(ApiResponseDto.Fail("Médico no encontrado."));
        }

        var existeMatricula = await _context.Medicos
            .AnyAsync(m => m.MedicoId != id && m.Matricula == dto.Matricula.Trim());

        if (existeMatricula)
        {
            return BadRequest(ApiResponseDto.Fail("Ya existe otro médico registrado con esa matrícula."));
        }

        medico.Nombre = dto.Nombre.Trim();
        medico.Apellido = dto.Apellido.Trim();
        medico.Matricula = dto.Matricula.Trim();
        medico.EspecialidadId = dto.EspecialidadId;

        await _context.SaveChangesAsync();

        await _bitacora.RegistrarAccionAsync(
            User.Identity?.Name ?? "Sistema",
            "Editó médico",
            $"Médico: {medico.Apellido} {medico.Nombre} (ID: {id})");

        return Ok(ApiResponseDto.Ok("Médico actualizado exitosamente."));
    }

    /// <summary>
    /// Elimina un médico si no tiene turnos o consultas asignadas.
    /// </summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public async Task<IActionResult> DeleteMedico(int id)
    {
        var medico = await _context.Medicos
            .Include(m => m.Turnos)
            .Include(m => m.Consultas)
            .FirstOrDefaultAsync(m => m.MedicoId == id);

        if (medico == null)
        {
            return NotFound(ApiResponseDto.Fail("Médico no encontrado."));
        }

        if (medico.Turnos.Any() || medico.Consultas.Any())
        {
            return BadRequest(ApiResponseDto.Fail("No se puede eliminar un médico con turnos o consultas médicas registradas."));
        }

        _context.Medicos.Remove(medico);
        await _context.SaveChangesAsync();

        await _bitacora.RegistrarAccionAsync(
            User.Identity?.Name ?? "Sistema",
            "Eliminó médico",
            $"Médico: {medico.Apellido} {medico.Nombre} (ID: {id})");

        return Ok(ApiResponseDto.Ok("Médico eliminado correctamente."));
    }
}

/// <summary>
/// Endpoints auxiliares para selectores de especialidades y consultorios.
/// </summary>
[ApiController]
[Authorize]
[Route("api")]
public class CatalogosApiController : ControllerBase
{
    private readonly ClinicaDbContext _context;

    public CatalogosApiController(ClinicaDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Listado de todas las especialidades médicas.
    /// </summary>
    [HttpGet("especialidades")]
    public async Task<IActionResult> GetEspecialidades()
    {
        var especialidades = await _context.Especialidades
            .AsNoTracking()
            .OrderBy(e => e.Nombre)
            .Select(e => new EspecialidadDto
            {
                EspecialidadId = e.EspecialidadId,
                Nombre = e.Nombre
            })
            .ToListAsync();

        return Ok(especialidades);
    }

    /// <summary>
    /// Listado de todos los consultorios físicos disponibles.
    /// </summary>
    [HttpGet("consultorios")]
    public async Task<IActionResult> GetConsultorios()
    {
        var consultorios = await _context.Consultorios
            .AsNoTracking()
            .OrderBy(c => c.Nombre)
            .Select(c => new ConsultorioDto
            {
                ConsultorioId = c.ConsultorioId,
                Nombre = c.Nombre
            })
            .ToListAsync();

        return Ok(consultorios);
    }

    /// <summary>
    /// Listado de obras sociales para selectores.
    /// </summary>
    [HttpGet("obras-sociales/catalogo")]
    public async Task<IActionResult> GetObrasSocialesCatalogo()
    {
        var obras = await _context.ObrasSociales
            .AsNoTracking()
            .OrderBy(o => o.Nombre)
            .Select(o => new { o.ObraSocialId, o.Nombre, o.Codigo })
            .ToListAsync();

        return Ok(obras);
    }
}
