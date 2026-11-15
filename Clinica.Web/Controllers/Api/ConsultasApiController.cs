using Clinica.Domain.Constantes;
using Clinica.Domain.Entities;
using Clinica.Infrastructure.Data;
using Clinica.Web.Models.Api;
using Clinica.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace Clinica.Web.Controllers.Api;

public class ConsultaUpdateDto
{
    [Required(ErrorMessage = "El motivo de la consulta es obligatorio.")]
    public string MotivoConsulta { get; set; } = string.Empty;

    public string? Anamnesis { get; set; }
    public string? ExamenFisico { get; set; }
    public string? Indicaciones { get; set; }
    public string? NotasInternas { get; set; }
}

public class DiagnosticoCreateDto
{
    public string? Codigo { get; set; }

    [Required(ErrorMessage = "La descripción del diagnóstico es obligatoria.")]
    public string Descripcion { get; set; } = string.Empty;
}

public class RecetaCreateDto
{
    [Required(ErrorMessage = "El medicamento es obligatorio.")]
    public string Medicamento { get; set; } = string.Empty;

    public string? Dosis { get; set; }
    public string? Frecuencia { get; set; }
    public string? Duracion { get; set; }
}

/// <summary>
/// API REST para la atención de consultas médicas, diagnósticos y recetas.
/// </summary>
[ApiController]
[Authorize(Roles = RolesSistema.AdministradorYMedico)]
[Route("api/consultas")]
public class ConsultasApiController : ControllerBase
{
    private readonly ClinicaDbContext _context;
    private readonly IBitacoraService _bitacora;

    public ConsultasApiController(ClinicaDbContext context, IBitacoraService bitacora)
    {
        _context = context;
        _bitacora = bitacora;
    }

    /// <summary>
    /// Detalle de una consulta médica con paciente, médico, diagnósticos y recetas.
    /// </summary>
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetConsulta(int id)
    {
        var consulta = await _context.ConsultasMedicas
            .Include(c => c.Paciente)
            .Include(c => c.Medico)
            .Include(c => c.Diagnosticos)
            .Include(c => c.Recetas)
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.ConsultaMedicaId == id);

        if (consulta == null)
        {
            return NotFound(ApiResponseDto.Fail("Consulta médica no encontrada."));
        }

        return Ok(new
        {
            consulta.ConsultaMedicaId,
            consulta.FechaConsulta,
            consulta.MotivoConsulta,
            consulta.Anamnesis,
            consulta.ExamenFisico,
            consulta.Indicaciones,
            consulta.NotasInternas,
            Paciente = new
            {
                consulta.Paciente.PacienteId,
                consulta.Paciente.Nombre,
                consulta.Paciente.Apellido,
                consulta.Paciente.NumeroDocumento
            },
            Medico = new
            {
                consulta.Medico.MedicoId,
                consulta.Medico.Nombre,
                consulta.Medico.Apellido,
                consulta.Medico.Matricula
            },
            Diagnosticos = consulta.Diagnosticos.OrderBy(d => d.DiagnosticoId).Select(d => new
            {
                d.DiagnosticoId,
                d.Codigo,
                d.Descripcion
            }),
            Recetas = consulta.Recetas.OrderBy(r => r.RecetaId).Select(r => new
            {
                r.RecetaId,
                r.Medicamento,
                r.Dosis,
                r.Frecuencia,
                r.Duracion
            })
        });
    }

    /// <summary>
    /// Actualiza la información clínica y evolución de la consulta médica.
    /// </summary>
    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateConsulta(int id, [FromBody] ConsultaUpdateDto dto)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var consulta = await _context.ConsultasMedicas.FirstOrDefaultAsync(c => c.ConsultaMedicaId == id);
        if (consulta == null)
        {
            return NotFound(ApiResponseDto.Fail("Consulta médica no encontrada."));
        }

        consulta.MotivoConsulta = dto.MotivoConsulta.Trim();
        consulta.Anamnesis = dto.Anamnesis?.Trim();
        consulta.ExamenFisico = dto.ExamenFisico?.Trim();
        consulta.Indicaciones = dto.Indicaciones?.Trim();
        consulta.NotasInternas = dto.NotasInternas?.Trim();

        await _context.SaveChangesAsync();

        await _bitacora.RegistrarAccionAsync(
            User.Identity?.Name ?? "Sistema",
            "Actualizó consulta médica",
            $"Consulta ID: {id}");

        return Ok(ApiResponseDto.Ok("Consulta médica actualizada exitosamente."));
    }

    /// <summary>
    /// Agrega un diagnóstico a la consulta.
    /// </summary>
    [HttpPost("{id:int}/diagnosticos")]
    public async Task<IActionResult> AddDiagnostico(int id, [FromBody] DiagnosticoCreateDto dto)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        var consulta = await _context.ConsultasMedicas.FindAsync(id);
        if (consulta == null) return NotFound(ApiResponseDto.Fail("Consulta no encontrada."));

        var diag = new Diagnostico
        {
            ConsultaMedicaId = id,
            Codigo = dto.Codigo?.Trim(),
            Descripcion = dto.Descripcion.Trim()
        };

        _context.Diagnosticos.Add(diag);
        await _context.SaveChangesAsync();

        return Ok(ApiResponseDto.Ok("Diagnóstico agregado.", diag));
    }

    /// <summary>
    /// Elimina un diagnóstico de la consulta.
    /// </summary>
    [HttpDelete("diagnosticos/{diagnosticoId:int}")]
    public async Task<IActionResult> DeleteDiagnostico(int diagnosticoId)
    {
        var diag = await _context.Diagnosticos.FindAsync(diagnosticoId);
        if (diag == null) return NotFound(ApiResponseDto.Fail("Diagnóstico no encontrado."));

        _context.Diagnosticos.Remove(diag);
        await _context.SaveChangesAsync();

        return Ok(ApiResponseDto.Ok("Diagnóstico eliminado."));
    }

    /// <summary>
    /// Agrega una receta o prescripción farmacológica a la consulta.
    /// </summary>
    [HttpPost("{id:int}/recetas")]
    public async Task<IActionResult> AddReceta(int id, [FromBody] RecetaCreateDto dto)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        var consulta = await _context.ConsultasMedicas.FindAsync(id);
        if (consulta == null) return NotFound(ApiResponseDto.Fail("Consulta no encontrada."));

        var receta = new Receta
        {
            ConsultaMedicaId = id,
            Medicamento = dto.Medicamento.Trim(),
            Dosis = dto.Dosis?.Trim(),
            Frecuencia = dto.Frecuencia?.Trim(),
            Duracion = dto.Duracion?.Trim()
        };

        _context.Recetas.Add(receta);
        await _context.SaveChangesAsync();

        return Ok(ApiResponseDto.Ok("Receta agregada.", receta));
    }

    /// <summary>
    /// Elimina una receta de la consulta.
    /// </summary>
    [HttpDelete("recetas/{recetaId:int}")]
    public async Task<IActionResult> DeleteReceta(int recetaId)
    {
        var receta = await _context.Recetas.FindAsync(recetaId);
        if (receta == null) return NotFound(ApiResponseDto.Fail("Receta no encontrada."));

        _context.Recetas.Remove(receta);
        await _context.SaveChangesAsync();

        return Ok(ApiResponseDto.Ok("Receta eliminada."));
    }
}
