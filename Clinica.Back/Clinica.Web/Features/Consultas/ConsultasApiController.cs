using Clinica.Domain.Constantes;
using Clinica.Domain.Entities;
using Clinica.Infrastructure.Data;
using Clinica.Web.Features.Common;
using Clinica.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Web.Features.Consultas;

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

    [HttpGet("por-turno/{turnoId:int}")]
    public async Task<IActionResult> GetConsultaPorTurno(int turnoId)
    {
        var turno = await _context.Turnos
            .Include(t => t.Paciente)
            .Include(t => t.Medico)
            .Include(t => t.ConsultaMedica)
                .ThenInclude(c => c!.Diagnosticos)
            .Include(t => t.ConsultaMedica)
                .ThenInclude(c => c!.Recetas)
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.TurnoId == turnoId);

        if (turno == null)
        {
            return NotFound(ApiResponseDto.Fail("Turno no encontrado."));
        }

        if (turno.ConsultaMedica == null)
        {
            return NotFound(ApiResponseDto.Fail("El turno no tiene consulta médica registrada."));
        }

        var c = turno.ConsultaMedica;
        return Ok(new
        {
            c.ConsultaMedicaId,
            c.FechaConsulta,
            MotivoConsulta = c.MotivoConsulta,
            Sintomas = c.Anamnesis,
            DiagnosticoGeneral = c.ExamenFisico,
            Tratamiento = c.Indicaciones,
            Observaciones = c.NotasInternas,
            Diagnosticos = c.Diagnosticos.Select(d => new { d.DiagnosticoId, d.Codigo, d.Descripcion }),
            Recetas = c.Recetas.Select(r => new { r.RecetaId, r.Medicamento, r.Dosis, r.Frecuencia, r.Duracion })
        });
    }

    [HttpPost]
    public async Task<IActionResult> GuardarConsulta([FromBody] GuardarConsultaRequestDto dto)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var turno = await _context.Turnos
            .Include(t => t.ConsultaMedica)
                .ThenInclude(c => c!.Diagnosticos)
            .Include(t => t.ConsultaMedica)
                .ThenInclude(c => c!.Recetas)
            .FirstOrDefaultAsync(t => t.TurnoId == dto.TurnoId);

        if (turno == null)
        {
            return NotFound(ApiResponseDto.Fail("Turno no encontrado."));
        }

        if (turno.PacienteId == null)
        {
            return BadRequest(ApiResponseDto.Fail("El turno no tiene paciente asignado."));
        }

        ConsultaMedica consulta;
        if (turno.ConsultaMedica != null)
        {
            consulta = turno.ConsultaMedica;
            consulta.MotivoConsulta = dto.MotivoConsulta.Trim();
            consulta.Anamnesis = dto.Sintomas?.Trim();
            consulta.ExamenFisico = dto.DiagnosticoGeneral?.Trim();
            consulta.Indicaciones = dto.Tratamiento?.Trim();
            consulta.NotasInternas = dto.Observaciones?.Trim();

            _context.Diagnosticos.RemoveRange(consulta.Diagnosticos);
            _context.Recetas.RemoveRange(consulta.Recetas);
        }
        else
        {
            consulta = new ConsultaMedica
            {
                PacienteId = turno.PacienteId.Value,
                MedicoId = turno.MedicoId,
                FechaConsulta = DateTime.Now,
                MotivoConsulta = dto.MotivoConsulta.Trim(),
                Anamnesis = dto.Sintomas?.Trim(),
                ExamenFisico = dto.DiagnosticoGeneral?.Trim(),
                Indicaciones = dto.Tratamiento?.Trim(),
                NotasInternas = dto.Observaciones?.Trim()
            };
            _context.ConsultasMedicas.Add(consulta);
        }

        foreach (var d in dto.Diagnosticos)
        {
            if (!string.IsNullOrWhiteSpace(d.Descripcion))
            {
                consulta.Diagnosticos.Add(new Diagnostico
                {
                    Codigo = d.Codigo?.Trim(),
                    Descripcion = d.Descripcion.Trim()
                });
            }
        }

        foreach (var r in dto.Recetas)
        {
            if (!string.IsNullOrWhiteSpace(r.Medicamento))
            {
                consulta.Recetas.Add(new Receta
                {
                    Medicamento = r.Medicamento.Trim(),
                    Dosis = r.Dosis?.Trim(),
                    Frecuencia = r.Frecuencia?.Trim(),
                    Duracion = r.Duracion?.Trim()
                });
            }
        }

        await _context.SaveChangesAsync();

        turno.ConsultaMedicaId = consulta.ConsultaMedicaId;
        turno.Estado = EstadoTurno.Atendido;
        await _context.SaveChangesAsync();

        await _bitacora.RegistrarAccionAsync(
            User.Identity?.Name ?? "Sistema",
            "Atención médica registrada",
            $"Consulta ID: {consulta.ConsultaMedicaId} para Turno ID: {turno.TurnoId}");

        return Ok(ApiResponseDto.Ok("Consulta médica guardada exitosamente.", new { consultaId = consulta.ConsultaMedicaId }));
    }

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

    [HttpDelete("diagnosticos/{diagnosticoId:int}")]
    public async Task<IActionResult> DeleteDiagnostico(int diagnosticoId)
    {
        var diag = await _context.Diagnosticos.FindAsync(diagnosticoId);
        if (diag == null) return NotFound(ApiResponseDto.Fail("Diagnóstico no encontrado."));

        _context.Diagnosticos.Remove(diag);
        await _context.SaveChangesAsync();

        return Ok(ApiResponseDto.Ok("Diagnóstico eliminado."));
    }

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
