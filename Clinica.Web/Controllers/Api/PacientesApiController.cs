using Clinica.Domain.Constantes;
using Clinica.Domain.Entities;
using Clinica.Infrastructure.Data;
using Clinica.Infrastructure.Identity;
using Clinica.Web.Models.Api;
using Clinica.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Web.Controllers.Api;

/// <summary>
/// API REST para la gestión de pacientes e historias clínicas.
/// </summary>
[ApiController]
[Authorize]
[Route("api/pacientes")]
public class PacientesApiController : ControllerBase
{
    private readonly ClinicaDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IBitacoraService _bitacora;

    public PacientesApiController(
        ClinicaDbContext context,
        UserManager<ApplicationUser> userManager,
        IBitacoraService bitacora)
    {
        _context = context;
        _userManager = userManager;
        _bitacora = bitacora;
    }

    /// <summary>
    /// Obtiene el listado paginado de pacientes con filtro opcional de búsqueda.
    /// </summary>
    [HttpGet]
    [Authorize(Roles = RolesSistema.Todos)]
    public async Task<IActionResult> GetPacientes(
        [FromQuery] string? searchTerm,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1 || pageSize > 100) pageSize = 20;

        var query = _context.Pacientes
            .Include(p => p.ObraSocial)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();
            query = query.Where(p =>
                p.Apellido.Contains(term)
                || p.Nombre.Contains(term)
                || (p.NumeroDocumento != null && p.NumeroDocumento.Contains(term))
                || (p.Email != null && p.Email.Contains(term)));
        }

        var total = await query.CountAsync();

        var items = await query
            .OrderBy(p => p.Apellido)
            .ThenBy(p => p.Nombre)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new PacienteListDto
            {
                PacienteId = p.PacienteId,
                Nombre = p.Nombre,
                Apellido = p.Apellido,
                TipoDocumento = p.TipoDocumento,
                NumeroDocumento = p.NumeroDocumento,
                FechaNacimiento = p.FechaNacimiento,
                Telefono = p.Telefono,
                Email = p.Email,
                NumeroHistoriaClinica = p.NumeroHistoriaClinica,
                ObraSocialId = p.ObraSocialId,
                ObraSocialNombre = p.ObraSocial != null ? p.ObraSocial.Nombre : null
            })
            .ToListAsync();

        var resultado = new PaginacionResultadoDto<PacienteListDto>
        {
            Items = items,
            TotalCount = total,
            PageNumber = pageNumber,
            PageSize = pageSize
        };

        return Ok(resultado);
    }

    /// <summary>
    /// Obtiene el detalle completo de un paciente por su ID.
    /// </summary>
    [HttpGet("{id:int}")]
    [Authorize(Roles = RolesSistema.Todos)]
    public async Task<IActionResult> GetPacienteById(int id)
    {
        var p = await _context.Pacientes
            .Include(x => x.ObraSocial)
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.PacienteId == id);

        if (p == null)
        {
            return NotFound(ApiResponseDto.Fail("Paciente no encontrado."));
        }

        var detalle = new PacienteDetalleDto
        {
            PacienteId = p.PacienteId,
            Nombre = p.Nombre,
            Apellido = p.Apellido,
            TipoDocumento = p.TipoDocumento,
            NumeroDocumento = p.NumeroDocumento,
            FechaNacimiento = p.FechaNacimiento,
            Telefono = p.Telefono,
            Email = p.Email,
            Direccion = p.Direccion,
            NumeroHistoriaClinica = p.NumeroHistoriaClinica,
            ObraSocialId = p.ObraSocialId,
            ObraSocialNombre = p.ObraSocial?.Nombre
        };

        return Ok(detalle);
    }

    /// <summary>
    /// Registra un nuevo paciente en el sistema.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = RolesSistema.AdministradorYRecepcion)]
    public async Task<IActionResult> CreatePaciente([FromBody] PacienteCreateUpdateDto dto)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        if (!string.IsNullOrWhiteSpace(dto.NumeroDocumento))
        {
            var docExiste = await _context.Pacientes.AnyAsync(p =>
                p.TipoDocumento == dto.TipoDocumento && p.NumeroDocumento == dto.NumeroDocumento.Trim());

            if (docExiste)
            {
                return BadRequest(ApiResponseDto.Fail("Ya existe un paciente registrado con ese tipo y número de documento."));
            }
        }

        var paciente = new Paciente
        {
            Nombre = dto.Nombre.Trim(),
            Apellido = dto.Apellido.Trim(),
            TipoDocumento = dto.TipoDocumento,
            NumeroDocumento = dto.NumeroDocumento?.Trim(),
            FechaNacimiento = dto.FechaNacimiento,
            Telefono = dto.Telefono?.Trim(),
            Email = dto.Email?.Trim(),
            Direccion = dto.Direccion?.Trim(),
            NumeroHistoriaClinica = dto.NumeroHistoriaClinica?.Trim(),
            ObraSocialId = dto.ObraSocialId
        };

        _context.Pacientes.Add(paciente);
        await _context.SaveChangesAsync();

        await _bitacora.RegistrarAccionAsync(
            User.Identity?.Name ?? "Sistema",
            "Creó paciente",
            $"Paciente: {paciente.Apellido} {paciente.Nombre} (ID: {paciente.PacienteId})");

        return CreatedAtAction(nameof(GetPacienteById), new { id = paciente.PacienteId }, paciente);
    }

    /// <summary>
    /// Actualiza los datos de un paciente existente.
    /// </summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = RolesSistema.GestionClinica)]
    public async Task<IActionResult> UpdatePaciente(int id, [FromBody] PacienteCreateUpdateDto dto)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var paciente = await _context.Pacientes.FirstOrDefaultAsync(p => p.PacienteId == id);
        if (paciente == null)
        {
            return NotFound(ApiResponseDto.Fail("Paciente no encontrado."));
        }

        if (!string.IsNullOrWhiteSpace(dto.NumeroDocumento))
        {
            var docExiste = await _context.Pacientes.AnyAsync(p =>
                p.PacienteId != id &&
                p.TipoDocumento == dto.TipoDocumento &&
                p.NumeroDocumento == dto.NumeroDocumento.Trim());

            if (docExiste)
            {
                return BadRequest(ApiResponseDto.Fail("Ya existe otro paciente con ese tipo y número de documento."));
            }
        }

        paciente.Nombre = dto.Nombre.Trim();
        paciente.Apellido = dto.Apellido.Trim();
        paciente.TipoDocumento = dto.TipoDocumento;
        paciente.NumeroDocumento = dto.NumeroDocumento?.Trim();
        paciente.FechaNacimiento = dto.FechaNacimiento;
        paciente.Telefono = dto.Telefono?.Trim();
        paciente.Email = dto.Email?.Trim();
        paciente.Direccion = dto.Direccion?.Trim();
        paciente.NumeroHistoriaClinica = dto.NumeroHistoriaClinica?.Trim();
        paciente.ObraSocialId = dto.ObraSocialId;

        await _context.SaveChangesAsync();

        await _bitacora.RegistrarAccionAsync(
            User.Identity?.Name ?? "Sistema",
            "Editó paciente",
            $"Paciente: {paciente.Apellido} {paciente.Nombre} (ID: {paciente.PacienteId})");

        return Ok(ApiResponseDto.Ok("Paciente actualizado correctamente."));
    }

    /// <summary>
    /// Elimina un paciente si no tiene turnos o consultas activas.
    /// </summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public async Task<IActionResult> DeletePaciente(int id)
    {
        var paciente = await _context.Pacientes
            .Include(p => p.Turnos)
            .Include(p => p.Consultas)
            .FirstOrDefaultAsync(p => p.PacienteId == id);

        if (paciente == null)
        {
            return NotFound(ApiResponseDto.Fail("Paciente no encontrado."));
        }

        if (paciente.Consultas.Any())
        {
            return BadRequest(ApiResponseDto.Fail("No se puede eliminar un paciente que tiene consultas médicas registradas en su historia clínica."));
        }

        if (paciente.Turnos.Any(t => t.Estado != EstadoTurno.Cancelado))
        {
            return BadRequest(ApiResponseDto.Fail("No se puede eliminar un paciente con turnos pendientes o asignados."));
        }

        _context.Pacientes.Remove(paciente);
        await _context.SaveChangesAsync();

        await _bitacora.RegistrarAccionAsync(
            User.Identity?.Name ?? "Sistema",
            "Eliminó paciente",
            $"Paciente: {paciente.Apellido} {paciente.Nombre} (ID: {id})");

        return Ok(ApiResponseDto.Ok("Paciente eliminado con éxito."));
    }

    /// <summary>
    /// Retorna la historia clínica completa del paciente (consultas, diagnósticos y recetas).
    /// </summary>
    [HttpGet("{id:int}/historia-clinica")]
    [Authorize(Roles = RolesSistema.AdministradorYMedico)]
    public async Task<IActionResult> GetHistoriaClinica(
        int id,
        [FromQuery] DateTime? fechaDesde,
        [FromQuery] DateTime? fechaHasta,
        [FromQuery] int? medicoId)
    {
        var paciente = await _context.Pacientes
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.PacienteId == id);

        if (paciente == null)
        {
            return NotFound(ApiResponseDto.Fail("Paciente no encontrado."));
        }

        var query = _context.ConsultasMedicas
            .Include(c => c.Medico)
            .Include(c => c.Diagnosticos)
            .Include(c => c.Recetas)
            .Where(c => c.PacienteId == id)
            .AsNoTracking()
            .AsQueryable();

        if (User.IsInRole(RolesSistema.Medico))
        {
            var user = await _userManager.GetUserAsync(User);
            if (user?.MedicoId != null)
            {
                query = query.Where(c => c.MedicoId == user.MedicoId.Value);
            }
        }

        if (fechaDesde.HasValue)
        {
            query = query.Where(c => c.FechaConsulta.Date >= fechaDesde.Value.Date);
        }

        if (fechaHasta.HasValue)
        {
            query = query.Where(c => c.FechaConsulta.Date <= fechaHasta.Value.Date);
        }

        if (medicoId.HasValue)
        {
            query = query.Where(c => c.MedicoId == medicoId.Value);
        }

        var consultas = await query
            .OrderByDescending(c => c.FechaConsulta)
            .Select(c => new
            {
                c.ConsultaMedicaId,
                c.FechaConsulta,
                c.MotivoConsulta,
                c.Anamnesis,
                c.ExamenFisico,
                c.Indicaciones,
                c.NotasInternas,
                MedicoId = c.MedicoId,
                MedicoNombre = c.Medico != null ? $"{c.Medico.Apellido} {c.Medico.Nombre}" : "Desconocido",
                Diagnosticos = c.Diagnosticos.Select(d => new { d.DiagnosticoId, d.Codigo, d.Descripcion }),
                Recetas = c.Recetas.Select(r => new { r.RecetaId, r.Medicamento, r.Dosis, r.Frecuencia, r.Duracion })
            })
            .ToListAsync();

        return Ok(new
        {
            Paciente = new
            {
                paciente.PacienteId,
                paciente.Nombre,
                paciente.Apellido,
                paciente.TipoDocumento,
                paciente.NumeroDocumento,
                paciente.FechaNacimiento,
                paciente.Telefono,
                paciente.Email,
                paciente.Direccion,
                paciente.NumeroHistoriaClinica
            },
            Consultas = consultas
        });
    }
}
