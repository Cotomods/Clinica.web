using Clinica.Domain.Constantes;
using Clinica.Domain.Entities;
using Clinica.Infrastructure.Data;
using Clinica.Infrastructure.Identity;
using Clinica.Web.Models.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Web.Controllers.Api;

/// <summary>
/// Endpoint para alimentar el panel principal con KPIs y turnos del día en React.
/// </summary>
[ApiController]
[Authorize]
[Route("api/dashboard")]
public class DashboardController : ControllerBase
{
    private readonly ClinicaDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public DashboardController(ClinicaDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    /// <summary>
    /// Retorna las métricas y turnos del día para el dashboard.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetDashboard()
    {
        var hoy = DateTime.Today;

        var totalPacientes = await _context.Pacientes.CountAsync();
        var totalMedicos = await _context.Medicos.CountAsync();
        var totalObrasSociales = await _context.ObrasSociales.CountAsync();

        var turnosHoyQuery = _context.Turnos
            .Include(t => t.Paciente)
            .Include(t => t.Medico)
            .Include(t => t.Consultorio)
            .AsNoTracking()
            .Where(t => t.FechaHoraInicio.Date == hoy);

        // Si el usuario logueado es médico, filtrar únicamente sus turnos
        if (User.IsInRole(RolesSistema.Medico))
        {
            var user = await _userManager.GetUserAsync(User);
            if (user?.MedicoId != null)
            {
                var mid = user.MedicoId.Value;
                turnosHoyQuery = turnosHoyQuery.Where(t => t.MedicoId == mid);
            }
            else
            {
                turnosHoyQuery = turnosHoyQuery.Where(t => false);
            }
        }

        var listaTurnosHoy = await turnosHoyQuery
            .OrderBy(t => t.FechaHoraInicio)
            .ToListAsync();

        var turnosHoyDto = listaTurnosHoy.Select(t => new TurnoResumenDto
        {
            TurnoId = t.TurnoId,
            FechaHoraInicio = t.FechaHoraInicio,
            FechaHoraFin = t.FechaHoraFin,
            Estado = t.Estado,
            MotivoConsulta = t.MotivoConsulta,
            PacienteId = t.PacienteId,
            PacienteNombre = t.Paciente != null ? $"{t.Paciente.Apellido} {t.Paciente.Nombre}" : null,
            MedicoId = t.MedicoId,
            MedicoNombre = t.Medico != null ? $"{t.Medico.Apellido} {t.Medico.Nombre}" : "Sin asignar",
            ConsultorioNombre = t.Consultorio?.Nombre
        }).ToList();

        var turnosHoyTotal = listaTurnosHoy.Count;
        var turnosHoyLibres = listaTurnosHoy.Count(t => t.PacienteId == null);
        var turnosAsignados = turnosHoyTotal - turnosHoyLibres;
        var turnosHoyAtendidos = listaTurnosHoy.Count(t => t.Estado == EstadoTurno.Atendido);
        var turnosHoyCancelados = listaTurnosHoy.Count(t => t.Estado == EstadoTurno.Cancelado);
        var turnosHoyAusentes = listaTurnosHoy.Count(t => t.Estado == EstadoTurno.Ausente);

        var porcentajeOcupacion = turnosHoyTotal > 0
            ? (int)Math.Round(turnosAsignados * 100.0 / turnosHoyTotal)
            : 0;

        var ahora = DateTime.Now;
        var proximosTurnosDto = turnosHoyDto
            .Where(t => t.PacienteId != null
                        && t.FechaHoraInicio >= ahora
                        && t.Estado != EstadoTurno.Cancelado
                        && t.Estado != EstadoTurno.Atendido)
            .OrderBy(t => t.FechaHoraInicio)
            .Take(5)
            .ToList();

        var resultado = new DashboardResponseDto
        {
            TotalPacientes = totalPacientes,
            TotalMedicos = totalMedicos,
            TotalObrasSociales = totalObrasSociales,
            TurnosHoyTotal = turnosHoyTotal,
            TurnosHoyAsignados = turnosAsignados,
            TurnosHoyLibres = turnosHoyLibres,
            TurnosHoyAtendidos = turnosHoyAtendidos,
            TurnosHoyCancelados = turnosHoyCancelados,
            TurnosHoyAusentes = turnosHoyAusentes,
            PorcentajeOcupacion = porcentajeOcupacion,
            FechaHoy = hoy,
            TurnosHoy = turnosHoyDto,
            ProximosTurnos = proximosTurnosDto
        };

        return Ok(resultado);
    }
}
