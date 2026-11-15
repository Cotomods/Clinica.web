using Clinica.Domain.Entities;
using System.ComponentModel.DataAnnotations;

namespace Clinica.Web.Models.Api;

public class TurnoListDto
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

    public int? ConsultorioId { get; set; }
    public string? ConsultorioNombre { get; set; }

    public int? ConsultaMedicaId { get; set; }
}

public class AsignarTurnoDto
{
    [Required]
    public int TurnoId { get; set; }

    [Required]
    public int PacienteId { get; set; }

    [StringLength(200, ErrorMessage = "El motivo no puede superar los 200 caracteres.")]
    public string? MotivoConsulta { get; set; }
}

public class CambiarEstadoDto
{
    [Required]
    public EstadoTurno NuevoEstado { get; set; }

    public string? MotivoConsulta { get; set; }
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
    public List<TurnoResumenDto> Turnos { get; set; } = new();
}

public class CalendarioResponseDto
{
    public DateTime Mes { get; set; }
    public string MesNombre { get; set; } = string.Empty;
    public int Anio => Mes.Year;
    public int? MedicoIdSeleccionado { get; set; }
    public List<CalendarioDiaDto> Dias { get; set; } = new();
}
