using Clinica.Domain.Constantes;
using Clinica.Domain.Entities;
using Clinica.Infrastructure.Data;
using Clinica.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Web.Features.Calendario;

/// <summary>
/// API REST para alimentar el calendario mensual interactivo de turnos.
/// </summary>
[ApiController]
[Authorize(Roles = RolesSistema.CalendarioAcceso)]
[Route("api/calendario")]
public class CalendarioApiController : ControllerBase
{
    private readonly ClinicaDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public CalendarioApiController(
        ClinicaDbContext context,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> GetCalendario(
        [FromQuery] DateTime? fecha,
        [FromQuery] int? medicoId,
        [FromQuery] int? pacienteId)
    {
        var baseDate = (fecha ?? DateTime.Today).Date;
        var primerDiaMes = new DateTime(baseDate.Year, baseDate.Month, 1);
        var ultimoDiaMes = primerDiaMes.AddMonths(1).AddDays(-1);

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
                .Select(t => new CalendarioTurnoItemDto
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

    /// <summary>
    /// Retorna los turnos formateados para consumo del calendario visual interactivo.
    /// </summary>
    [HttpGet("eventos")]
    public async Task<IActionResult> GetEventos(
        [FromQuery] DateTime? start,
        [FromQuery] DateTime? end,
        [FromQuery] int? medicoId)
    {
        var desde = start ?? DateTime.Today.AddDays(-15);
        var hasta = end ?? DateTime.Today.AddDays(30);

        var query = _context.Turnos
            .Include(t => t.Paciente)
            .Include(t => t.Medico).ThenInclude(m => m.Especialidad)
            .Include(t => t.Consultorio)
            .AsNoTracking()
            .Where(t => t.FechaHoraInicio >= desde && t.FechaHoraInicio <= hasta);

        if (User.IsInRole(RolesSistema.Medico))
        {
            var user = await _userManager.GetUserAsync(User);
            if (user?.MedicoId != null)
            {
                medicoId = user.MedicoId.Value;
            }
        }

        if (medicoId.HasValue)
        {
            query = query.Where(t => t.MedicoId == medicoId.Value);
        }

        var turnos = await query.ToListAsync();

        var eventos = turnos.Select(t =>
        {
            var color = t.Estado switch
            {
                EstadoTurno.Disponible => "#28a745",
                EstadoTurno.Reservado => "#ffc107",
                EstadoTurno.Confirmado => "#0d6efd",
                EstadoTurno.Atendido => "#20c997",
                EstadoTurno.Cancelado => "#dc3545",
                EstadoTurno.Ausente => "#6c757d",
                _ => "#6c757d"
            };

            var textColor = (t.Estado == EstadoTurno.Reservado) ? "#000000" : "#ffffff";
            var pacienteNombre = t.Paciente != null ? $"{t.Paciente.Apellido} {t.Paciente.Nombre}" : "Disponible";
            var medicoNombre = t.Medico != null ? $"{t.Medico.Apellido} {t.Medico.Nombre}" : "Sin asignar";
            var espNombre = t.Medico?.Especialidad != null ? t.Medico.Especialidad.Nombre : "General";

            return new
            {
                id = t.TurnoId,
                title = $"{t.FechaHoraInicio:HH:mm} - {pacienteNombre} ({t.Estado})",
                start = t.FechaHoraInicio.ToString("yyyy-MM-ddTHH:mm:ss"),
                end = t.FechaHoraFin.ToString("yyyy-MM-ddTHH:mm:ss"),
                color = color,
                textColor = textColor,
                extendedProps = new
                {
                    estado = t.Estado.ToString(),
                    paciente = pacienteNombre,
                    medico = medicoNombre,
                    especialidad = espNombre,
                    motivo = t.MotivoConsulta ?? string.Empty
                }
            };
        });

        return Ok(eventos);
    }
}
