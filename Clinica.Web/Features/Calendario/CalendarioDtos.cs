using Clinica.Domain.Entities;

namespace Clinica.Web.Features.Calendario;

public class CalendarioTurnoItemDto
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

public class CalendarioDiaDto
{
    public DateTime Fecha { get; set; }
    public int DiaNumero => Fecha.Day;
    public bool EsMesActual { get; set; }
    public bool EsHoy => Fecha.Date == DateTime.Today;
    public int TotalTurnos { get; set; }
    public int TurnosLibres { get; set; }
    public int TurnosAsignados => TotalTurnos - TurnosLibres;
    public List<CalendarioTurnoItemDto> Turnos { get; set; } = new();
}

public class CalendarioResponseDto
{
    public DateTime Mes { get; set; }
    public string MesNombre { get; set; } = string.Empty;
    public int Anio => Mes.Year;
    public int? MedicoIdSeleccionado { get; set; }
    public List<CalendarioDiaDto> Dias { get; set; } = new();
}
