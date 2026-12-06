using Clinica.Domain.Entities;
using System.ComponentModel.DataAnnotations;

namespace Clinica.Web.Features.Turnos;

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
    public bool TieneConsulta => ConsultaMedicaId.HasValue;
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

public class AsignarPacienteRequestDto
{
    [Required]
    public int PacienteId { get; set; }

    [StringLength(200, ErrorMessage = "El motivo no puede superar los 200 caracteres.")]
    public string? MotivoConsulta { get; set; }
}

public class TurnoCrearDto
{
    [Required]
    public int MedicoId { get; set; }

    public int? PacienteId { get; set; }

    [Required]
    public DateTime FechaHoraInicio { get; set; }

    [Required]
    public DateTime FechaHoraFin { get; set; }

    [StringLength(200)]
    public string? MotivoConsulta { get; set; }

    public EstadoTurno? Estado { get; set; }

    public int? ConsultorioId { get; set; }
}
