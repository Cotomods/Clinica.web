using Clinica.Domain.Constantes;
using Clinica.Domain.Entities;
using Clinica.Infrastructure.Data;
using Clinica.Web.Features.Common;
using Clinica.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Web.Features.Medicos;

/// <summary>
/// API REST para la gestión de profesionales médicos.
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

        return CreatedAtAction(nameof(GetMedicoById), new { id = medico.MedicoId }, ApiResponseDto.Ok("Médico registrado exitosamente.", new { medico.MedicoId, medico.Nombre, medico.Apellido }));
    }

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
