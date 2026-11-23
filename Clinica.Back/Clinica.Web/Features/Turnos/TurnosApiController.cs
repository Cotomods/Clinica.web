using Clinica.Domain.Constantes;
using Clinica.Domain.Entities;
using Clinica.Infrastructure.Data;
using Clinica.Infrastructure.Identity;
using Clinica.Web.Features.Common;
using Clinica.Web.Models;
using Clinica.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Web.Features.Turnos;

/// <summary>
/// API REST para la gestión de turnos (listado, asignación, estados, generación).
/// </summary>
[ApiController]
[Authorize]
[Route("api/turnos")]
public class TurnosApiController : ControllerBase
{
    private readonly ClinicaDbContext _context;
    private readonly ITurnosService _turnosService;
    private readonly IBitacoraService _bitacora;
    private readonly UserManager<ApplicationUser> _userManager;

    public TurnosApiController(
        ClinicaDbContext context,
        ITurnosService turnosService,
        IBitacoraService bitacora,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _turnosService = turnosService;
        _bitacora = bitacora;
        _userManager = userManager;
    }

    [HttpGet]
    [Authorize(Roles = RolesSistema.Todos)]
    public async Task<IActionResult> GetTurnos(
        [FromQuery] DateTime? fechaDesde,
        [FromQuery] DateTime? fechaHasta,
        [FromQuery] int? medicoId,
        [FromQuery] int? pacienteId,
        [FromQuery] EstadoTurno? estado,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 20;

        if (User.IsInRole(RolesSistema.Medico))
        {
            var user = await _userManager.GetUserAsync(User);
            if (user?.MedicoId != null)
            {
                medicoId = user.MedicoId.Value;
            }
        }

        var query = _context.Turnos
            .Include(t => t.Medico)
            .Include(t => t.Paciente)
            .Include(t => t.Consultorio)
            .AsNoTracking()
            .AsQueryable();

        if (fechaDesde.HasValue)
        {
            var desde = fechaDesde.Value.Date;
            query = query.Where(t => t.FechaHoraInicio >= desde);
        }

        if (fechaHasta.HasValue)
        {
            var hastaExclusivo = fechaHasta.Value.Date.AddDays(1);
            query = query.Where(t => t.FechaHoraInicio < hastaExclusivo);
        }

        if (medicoId.HasValue)
        {
            query = query.Where(t => t.MedicoId == medicoId.Value);
        }

        if (pacienteId.HasValue)
        {
            query = query.Where(t => t.PacienteId == pacienteId.Value);
        }

        if (estado.HasValue)
        {
            query = query.Where(t => t.Estado == estado.Value);
        }

        var total = await query.CountAsync();

        var items = await query
            .OrderBy(t => t.FechaHoraInicio)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new TurnoListDto
            {
                TurnoId = t.TurnoId,
                FechaHoraInicio = t.FechaHoraInicio,
                FechaHoraFin = t.FechaHoraFin,
                Estado = t.Estado,
                MotivoConsulta = t.MotivoConsulta,
                PacienteId = t.PacienteId,
                PacienteNombre = t.Paciente != null ? $"{t.Paciente.Apellido} {t.Paciente.Nombre}" : null,
                MedicoId = t.MedicoId,
                MedicoNombre = t.Medico != null ? $"{t.Medico.Apellido} {t.Medico.Nombre}" : "Sin médico",
                ConsultorioId = t.ConsultorioId,
                ConsultorioNombre = t.Consultorio != null ? t.Consultorio.Nombre : null,
                ConsultaMedicaId = t.ConsultaMedicaId
            })
            .ToListAsync();

        return Ok(new PaginacionResultadoDto<TurnoListDto>
        {
            Items = items,
            TotalCount = total,
            PageNumber = pageNumber,
            PageSize = pageSize
        });
    }

    [HttpGet("{id:int}")]
    [Authorize(Roles = RolesSistema.Todos)]
    public async Task<IActionResult> GetTurno(int id)
    {
        var t = await _context.Turnos
            .Include(t => t.Medico)
            .Include(t => t.Paciente)
            .Include(t => t.Consultorio)
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.TurnoId == id);

        if (t == null)
        {
            return NotFound(ApiResponseDto.Fail("Turno no encontrado."));
        }

        var dto = new TurnoListDto
        {
            TurnoId = t.TurnoId,
            FechaHoraInicio = t.FechaHoraInicio,
            FechaHoraFin = t.FechaHoraFin,
            Estado = t.Estado,
            MotivoConsulta = t.MotivoConsulta,
            PacienteId = t.PacienteId,
            PacienteNombre = t.Paciente != null ? $"{t.Paciente.Apellido} {t.Paciente.Nombre}" : null,
            MedicoId = t.MedicoId,
            MedicoNombre = t.Medico != null ? $"{t.Medico.Apellido} {t.Medico.Nombre}" : "Sin médico",
            ConsultorioId = t.ConsultorioId,
            ConsultorioNombre = t.Consultorio != null ? t.Consultorio.Nombre : null,
            ConsultaMedicaId = t.ConsultaMedicaId
        };

        return Ok(dto);
    }

    [HttpPost]
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public async Task<IActionResult> CrearTurno([FromBody] TurnoCrearDto dto)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var turno = new Turno
        {
            MedicoId = dto.MedicoId,
            PacienteId = dto.PacienteId,
            FechaHoraInicio = dto.FechaHoraInicio,
            FechaHoraFin = dto.FechaHoraFin,
            MotivoConsulta = dto.MotivoConsulta,
            Estado = dto.Estado ?? EstadoTurno.Disponible,
            ConsultorioId = dto.ConsultorioId
        };

        _context.Turnos.Add(turno);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetTurno), new { id = turno.TurnoId }, ApiResponseDto.Ok("Turno creado con éxito.", turno));
    }

    [HttpPatch("{id:int}/asignar")]
    [HttpPost("{id:int}/asignar")]
    [Authorize(Roles = RolesSistema.AdministradorYRecepcion)]
    public async Task<IActionResult> AsignarTurnoPorId(int id, [FromBody] AsignarPacienteRequestDto dto)
    {
        var model = new AsignarTurnoDto
        {
            TurnoId = id,
            PacienteId = dto.PacienteId,
            MotivoConsulta = dto.MotivoConsulta
        };
        return await AsignarTurno(model);
    }

    [HttpPost("asignar")]
    [Authorize(Roles = RolesSistema.AdministradorYRecepcion)]
    public async Task<IActionResult> AsignarTurno([FromBody] AsignarTurnoDto dto)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var turno = await _context.Turnos
            .Include(t => t.Medico)
            .FirstOrDefaultAsync(t => t.TurnoId == dto.TurnoId);

        if (turno == null)
        {
            return NotFound(ApiResponseDto.Fail("Turno no encontrado."));
        }

        if (turno.Estado != EstadoTurno.Disponible && turno.PacienteId != null)
        {
            return BadRequest(ApiResponseDto.Fail("El turno ya no está disponible para asignación."));
        }

        var paciente = await _context.Pacientes.FindAsync(dto.PacienteId);
        if (paciente == null)
        {
            return BadRequest(ApiResponseDto.Fail("Paciente no encontrado."));
        }

        turno.PacienteId = dto.PacienteId;
        turno.MotivoConsulta = dto.MotivoConsulta?.Trim();
        turno.Estado = EstadoTurno.Reservado;

        await _context.SaveChangesAsync();

        await _bitacora.RegistrarAccionAsync(
            User.Identity?.Name ?? "Sistema",
            "Asignó turno",
            $"Turno ID: {turno.TurnoId} al paciente {paciente.Apellido} {paciente.Nombre} para el {turno.FechaHoraInicio:dd/MM/yyyy HH:mm}");

        return Ok(ApiResponseDto.Ok("Turno asignado exitosamente al paciente."));
    }

    [HttpPut("{id:int}/estado")]
    [HttpPatch("{id:int}/estado")]
    [Authorize(Roles = RolesSistema.CalendarioAcceso)]
    public async Task<IActionResult> CambiarEstadoTurno(int id, [FromBody] CambiarEstadoDto dto)
    {
        var consultaId = await _turnosService.CambiarEstadoAsync(id, dto.NuevoEstado, dto.MotivoConsulta);

        if (consultaId == null && dto.NuevoEstado != EstadoTurno.Disponible)
        {
            var turno = await _context.Turnos.FindAsync(id);
            if (turno == null)
            {
                return NotFound(ApiResponseDto.Fail("Turno no encontrado."));
            }
        }

        await _bitacora.RegistrarAccionAsync(
            User.Identity?.Name ?? "Sistema",
            "Cambió estado de turno",
            $"Turno ID: {id} -> Nuevo Estado: {dto.NuevoEstado}");

        return Ok(ApiResponseDto.Ok("Estado de turno actualizado.", new { ConsultaMedicaId = consultaId }));
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = RolesSistema.AdministradorYRecepcion)]
    public async Task<IActionResult> CancelarTurno(int id)
    {
        var turno = await _context.Turnos.FindAsync(id);
        if (turno == null)
        {
            return NotFound(ApiResponseDto.Fail("Turno no encontrado."));
        }

        turno.Estado = EstadoTurno.Cancelado;
        await _context.SaveChangesAsync();

        await _bitacora.RegistrarAccionAsync(
            User.Identity?.Name ?? "Sistema",
            "Canceló turno",
            $"Turno ID: {id} fue cancelado.");

        return Ok(ApiResponseDto.Ok("Turno cancelado exitosamente."));
    }

    [HttpPost("generar")]
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public async Task<IActionResult> GenerarTurnos([FromBody] GenerarTurnosViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var turnosCreados = await _turnosService.GenerarTurnosAsync(model);

        await _bitacora.RegistrarAccionAsync(
            User.Identity?.Name ?? "Sistema",
            "Generación masiva de turnos",
            $"Generó {turnosCreados.Count} turnos para el médico ID: {model.MedicoId}");

        return Ok(ApiResponseDto.Ok($"Se generaron {turnosCreados.Count} turnos exitosamente.", new { Cantidad = turnosCreados.Count }));
    }
}
