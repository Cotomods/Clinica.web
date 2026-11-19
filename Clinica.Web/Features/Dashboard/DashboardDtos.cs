using Clinica.Domain.Entities;

namespace Clinica.Web.Features.Dashboard;

public class TurnoResumenDashboardDto
{
    public int TurnoId { get; set; }
    public DateTime FechaHoraInicio { get; set; }
    public DateTime FechaHoraFin { get; set; }
    public string HoraInicio => FechaHoraInicio.ToString("HH:mm");
    public string HoraFin => FechaHoraFin.ToString("HH:mm");
    public EstadoTurno Estado { get; set; }
    public string EstadoNombre => Estado.ToString();
    public string? MotivoConsulta { get; set; }

    public int? PacienteId { get; set; }
    public string? PacienteNombre { get; set; }

    public int MedicoId { get; set; }
    public string MedicoNombre { get; set; } = string.Empty;
    public string? ConsultorioNombre { get; set; }
}

public class DashboardResponseDto
{
    public int TotalPacientes { get; set; }
    public int TotalMedicos { get; set; }
    public int TotalObrasSociales { get; set; }
    public int TurnosHoyTotal { get; set; }
    public int TurnosHoyAsignados { get; set; }
    public int TurnosHoyLibres { get; set; }
    public int TurnosHoyAtendidos { get; set; }
    public int TurnosHoyCancelados { get; set; }
    public int TurnosHoyAusentes { get; set; }
    public int PorcentajeOcupacion { get; set; }
    public DateTime FechaHoy { get; set; }

    public List<TurnoResumenDashboardDto> TurnosHoy { get; set; } = new();
    public List<TurnoResumenDashboardDto> ProximosTurnos { get; set; } = new();
}
