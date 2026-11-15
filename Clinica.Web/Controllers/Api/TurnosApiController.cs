using Clinica.Domain.Constantes;
using Clinica.Domain.Entities;
using Clinica.Infrastructure.Data;
using Clinica.Infrastructure.Identity;
using Clinica.Web.Models;
using Clinica.Web.Models.Api;
using Clinica.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Web.Controllers.Api;

/// <summary>
/// API REST para la gestión de turnos y grilla de calendario.
/// </summary>
[ApiController]
[Authorize]
[Route("api")]
public class TurnosApiController : ControllerBase
{
    private readonly ClinicaDbContext _context;
    private readonly ITurnosService _turnosService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IBitacoraService _bitacora;

    public TurnosApiController(
        ClinicaDbContext context,
        ITurnosService turnosService,
        UserManager<ApplicationUser> userManager,
        IBitacoraService bitacora)
    {
        _context = context;
        _turnosService = turnosService;
        _userManager = userManager;
        _bitacora = bitacora;
    }

    /// <summary>
    /// Listado paginado de turnos con múltiples filtros.
    /// </summary>
    [HttpGet("turnos")]
    [Authorize(Roles = RolesSistema.GestionClinica)]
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

    /// <summary>
    /// Asigna un paciente a un turno que esté disponible.
    /// </summary>
    [HttpPost("turnos/asignar")]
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

    /// <summary>
    /// Cambia el estado de un turno (Atendido, Cancelado, Ausente, etc.).
    /// Si pasa a Atendido, genera automáticamente la consulta médica.
    /// </summary>
    [HttpPut("turnos/{id:int}/estado")]
    [Authorize(Roles = RolesSistema.CalendarioAcceso)]
    public async Task<IActionResult> CambiarEstadoTurno(int id, [FromBody] CambiarEstadoDto dto)
    {
        var consultaId = await _turnosService.CambiarEstadoAsync(id, dto.NuevoEstado, dto.MotivoConsulta);

        if (consultaId == null && dto.NuevoEstado != EstadoTurno.Disponible)
        {
            // Validar si el turno existe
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

    /// <summary>
    /// Genera turnos masivos por rango de fechas y horarios para un médico.
    /// </summary>
    [HttpPost("turnos/generar")]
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

    /// <summary>
    /// Retorna los turnos de todo un mes agrupados por día para la grilla visual de React.
    /// </summary>
    [HttpGet("calendario")]
    [Authorize(Roles = RolesSistema.CalendarioAcceso)]
    public async Task<IActionResult> GetCalendario(
        [FromQuery] DateTime? fecha,
        [FromQuery] int? medicoId,
        [FromQuery] int? pacienteId)
    {
        var baseDate = (fecha ?? DateTime.Today).Date;
        var primerDiaMes = new DateTime(baseDate.Year, baseDate.Month, 1);
        var ultimoDiaMes = primerDiaMes.AddMonths(1).AddDays(-1);

        // Si es médico, filtrar obligatoriamente por su propio ID
        if (User.IsInRole(RolesSistema.Medico))
        {
            var user = await _userManager.GetUserAsync(User);
            if (user?.MedicoId != null)
            {
                medicoId = user.MedicoId.Value;
            }
            else
            {
                return Ok(new CalendarioResponseDto
                {
                    Mes = primerDiaMes,
                    MesNombre = primerDiaMes.ToString("MMMM yyyy"),
                    MedicoIdSeleccionado = null,
                    Dias = new List<CalendarioDiaDto>()
                });
            }
        }

        var query = _context.Turnos
            .Include(t => t.Paciente)
            .Include(t => t.Medico)
            .Include(t => t.Consultorio)
            .AsNoTracking()
            .Where(t => t.FechaHoraInicio >= primerDiaMes && t.FechaHoraInicio < ultimoDiaMes.AddDays(1));

        if (medicoId.HasValue)
        {
            query = query.Where(t => t.MedicoId == medicoId.Value);
        }

        if (pacienteId.HasValue)
        {
            query = query.Where(t => t.PacienteId == pacienteId.Value);
        }

        var turnosMes = await query.ToListAsync();

        var dias = new List<CalendarioDiaDto>();
        for (var dia = primerDiaMes; dia <= ultimoDiaMes; dia = dia.AddDays(1))
        {
            var turnosDelDia = turnosMes
                .Where(t => t.FechaHoraInicio.Date == dia.Date)
                .OrderBy(t => t.FechaHoraInicio)
                .Select(t => new TurnoResumenDto
                {
                    TurnoId = t.TurnoId,
                    FechaHoraInicio = t.FechaHoraInicio,
                    FechaHoraFin = t.FechaHoraFin,
                    Estado = t.Estado,
                    MotivoConsulta = t.MotivoConsulta,
                    PacienteId = t.PacienteId,
                    PacienteNombre = t.Paciente != null ? $"{t.Paciente.Apellido} {t.Paciente.Nombre}" : null,
                    MedicoId = t.MedicoId,
                    MedicoNombre = t.Medico != null ? $"{t.Medico.Apellido} {t.Medico.Nombre}" : string.Empty,
                    ConsultorioNombre = t.Consultorio?.Nombre
                })
                .ToList();

            dias.Add(new CalendarioDiaDto
            {
                Fecha = dia,
                EsMesActual = true,
                TotalTurnos = turnosDelDia.Count,
                TurnosLibres = turnosDelDia.Count(t => t.PacienteId == null),
                Turnos = turnosDelDia
            });
        }

        var resultado = new CalendarioResponseDto
        {
            Mes = primerDiaMes,
            MesNombre = primerDiaMes.ToString("MMMM yyyy"),
            MedicoIdSeleccionado = medicoId,
            Dias = dias
        };

        return Ok(resultado);
    }
}
