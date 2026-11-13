using Clinica.Domain.Constantes;
using Clinica.Domain.Entities;
using Clinica.Infrastructure.Data;
using Clinica.Web.Models;
using Clinica.Web.Services;
using Clinica.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Web.Controllers;

[Authorize]
public class MedicosController : Controller
{
    private readonly ClinicaDbContext _context;
    private readonly IBitacoraService _bitacora;

    public MedicosController(ClinicaDbContext context, IBitacoraService bitacora)
    {
        _context = context;
        _bitacora = bitacora;
    }

    // GET: /Medicos
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public async Task<IActionResult> Index(string? searchTerm, int pageNumber = 1)
    {
        const int pageSize = ConfiguracionPaginacion.TamanoPaginaPredeterminado;
        ViewData["CurrentFilter"] = searchTerm;

        var query = _context.Medicos
            .Include(m => m.Especialidad)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            searchTerm = searchTerm.Trim();
            query = query.Where(m => m.Apellido.Contains(searchTerm) || (m.Especialidad != null && m.Especialidad.Nombre.Contains(searchTerm)));
        }

        query = query
            .OrderBy(m => m.Apellido)
            .ThenBy(m => m.Nombre);

        var medicos = await ListaPaginada<Medico>.CrearAsync(query, pageNumber, pageSize);
        return View(medicos);
    }

    // GET: /Medicos/Create
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public IActionResult Create()
    {
        return View(new MedicoCreateViewModel());
    }

    // POST: /Medicos/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public async Task<IActionResult> Create(MedicoCreateViewModel model)
    {
        // Limpieza de datos
        model.Nombre = model.Nombre?.Trim() ?? string.Empty;
        model.Apellido = model.Apellido?.Trim() ?? string.Empty;
        model.Matricula = model.Matricula?.Trim() ?? string.Empty;
        model.EspecialidadNombre = model.EspecialidadNombre?.Trim();

        // Control de duplicados
        if (!string.IsNullOrWhiteSpace(model.Matricula))
        {
            var existeMatricula = await _context.Medicos.AnyAsync(m => m.Matricula == model.Matricula);
            if (existeMatricula)
            {
                ModelState.AddModelError("Matricula", "Ya existe un médico registrado con esta matrícula.");
            }
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        Especialidad? especialidad = null;
        if (!string.IsNullOrWhiteSpace(model.EspecialidadNombre))
        {
            especialidad = await _context.Especialidades
                .FirstOrDefaultAsync(e => e.Nombre == model.EspecialidadNombre);

            if (especialidad == null)
            {
                especialidad = new Especialidad { Nombre = model.EspecialidadNombre };
                _context.Especialidades.Add(especialidad);
            }
        }

        var medico = new Medico
        {
            Nombre = model.Nombre,
            Apellido = model.Apellido,
            Matricula = model.Matricula
        };

        if (especialidad != null)
        {
            medico.Especialidad = especialidad;
        }

        try
        {
            _context.Medicos.Add(medico);
            await _context.SaveChangesAsync();
            await _bitacora.RegistrarAccionAsync(User.Identity?.Name ?? "Sistema", "Creó un médico", $"MedicoId: {medico.MedicoId} - {medico.Apellido} {medico.Nombre}");
            return RedirectToAction(nameof(Index));
        }
        catch (Exception)
        {
            ModelState.AddModelError(string.Empty, "Ocurrió un error inesperado al guardar el médico. Por favor, intente nuevamente.");
            return View(model);
        }
    }

    // GET: /Medicos/Edit/5
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public async Task<IActionResult> Edit(int id)
    {
        var medico = await _context.Medicos
            .Include(m => m.Especialidad)
            .FirstOrDefaultAsync(m => m.MedicoId == id);
            
        if (medico == null)
        {
            return NotFound();
        }

        var vm = new MedicoEditViewModel
        {
            MedicoId = medico.MedicoId,
            Nombre = medico.Nombre,
            Apellido = medico.Apellido,
            Matricula = medico.Matricula,
            EspecialidadNombre = medico.Especialidad?.Nombre
        };
        
        return View(vm);
    }

    // POST: /Medicos/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public async Task<IActionResult> Edit(int id, MedicoEditViewModel model)
    {
        if (id != model.MedicoId)
        {
            return BadRequest();
        }

        // Limpieza de datos
        model.Nombre = model.Nombre?.Trim() ?? string.Empty;
        model.Apellido = model.Apellido?.Trim() ?? string.Empty;
        model.Matricula = model.Matricula?.Trim() ?? string.Empty;
        model.EspecialidadNombre = model.EspecialidadNombre?.Trim();

        // Control de duplicados
        if (!string.IsNullOrWhiteSpace(model.Matricula))
        {
            var existeMatricula = await _context.Medicos.AnyAsync(m => m.Matricula == model.Matricula && m.MedicoId != id);
            if (existeMatricula)
            {
                ModelState.AddModelError("Matricula", "Ya existe otro médico registrado con esta matrícula.");
            }
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var medico = await _context.Medicos
            .Include(m => m.Especialidad)
            .FirstOrDefaultAsync(m => m.MedicoId == id);

        if (medico == null)
        {
            return NotFound();
        }

        Especialidad? especialidad = medico.Especialidad;
        if (medico.Especialidad?.Nombre != model.EspecialidadNombre)
        {
            if (string.IsNullOrWhiteSpace(model.EspecialidadNombre))
            {
                especialidad = null;
            }
            else
            {
                especialidad = await _context.Especialidades
                    .FirstOrDefaultAsync(e => e.Nombre == model.EspecialidadNombre);

                if (especialidad == null)
                {
                    especialidad = new Especialidad { Nombre = model.EspecialidadNombre };
                    _context.Especialidades.Add(especialidad);
                }
            }
        }

        medico.Nombre = model.Nombre;
        medico.Apellido = model.Apellido;
        medico.Matricula = model.Matricula;
        medico.Especialidad = especialidad;

        try
        {
            _context.Update(medico);
            await _context.SaveChangesAsync();
            await _bitacora.RegistrarAccionAsync(User.Identity?.Name ?? "Sistema", "Editó un médico", $"MedicoId: {medico.MedicoId} - {medico.Apellido} {medico.Nombre}");
            return RedirectToAction(nameof(Index));
        }
        catch (Exception)
        {
            ModelState.AddModelError(string.Empty, "Ocurrió un error inesperado al guardar los cambios del médico.");
            return View(model);
        }
    }

    // GET: /Medicos/Delete/5
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public async Task<IActionResult> Delete(int id)
    {
        var medico = await _context.Medicos
            .Include(m => m.Especialidad)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.MedicoId == id);
            
        if (medico == null)
        {
            return NotFound();
        }

        return View(medico);
    }

    // POST: /Medicos/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var medico = await _context.Medicos.FindAsync(id);
        if (medico != null)
        {
            try
            {
                var detalle = $"MedicoId: {medico.MedicoId} - {medico.Apellido} {medico.Nombre}";
                _context.Medicos.Remove(medico);
                await _context.SaveChangesAsync();
                await _bitacora.RegistrarAccionAsync(User.Identity?.Name ?? "Sistema", "Eliminó un médico", detalle);
                TempData["SuccessMessage"] = "Médico eliminado correctamente.";
            }
            catch (DbUpdateException)
            {
                TempData["ErrorMessage"] = "No se puede eliminar el médico porque tiene turnos o pacientes asociados.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception)
            {
                TempData["ErrorMessage"] = "Ocurrió un error inesperado al eliminar el médico.";
                return RedirectToAction(nameof(Index));
            }
        }
        
        return RedirectToAction(nameof(Index));
    }

    // POST: /Medicos/DeleteMultiple
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public async Task<IActionResult> DeleteMultiple(int[] ids)
    {
        if (ids == null || ids.Length == 0)
        {
            TempData["ErrorMessage"] = "No se seleccionó ningún médico para eliminar.";
            return RedirectToAction(nameof(Index));
        }

        var medicos = await _context.Medicos
            .Where(m => ids.Contains(m.MedicoId))
            .ToListAsync();

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            _context.Medicos.RemoveRange(medicos);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            TempData["SuccessMessage"] = $"Se eliminaron {medicos.Count} médico(s) correctamente.";
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "No se pudieron eliminar los médicos seleccionados porque al menos uno tiene dependencias (ej. turnos asociados). Ningún registro fue eliminado.";
        }
        catch (Exception)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "Ocurrió un error inesperado al intentar eliminar los médicos seleccionados.";
        }

        return RedirectToAction(nameof(Index));
    }

    // GET: /Medicos/GenerarTurnos/5
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public async Task<IActionResult> GenerarTurnos(int id)
    {
        var medico = await _context.Medicos.FindAsync(id);
        if (medico == null)
        {
            return NotFound();
        }

        var vm = new GenerarTurnosViewModel
        {
            MedicoId = medico.MedicoId,
            MedicoNombre = $"{medico.Apellido} {medico.Nombre}",
            FechaDesde = DateTime.Today,
            FechaHasta = DateTime.Today.AddDays(14),
            DuracionMinutos = 30,
            HorariosPorDia = BuildDefaultHorariosPorDia()
        };

        return View(vm);
    }

    // POST: /Medicos/GenerarTurnos
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public async Task<IActionResult> GenerarTurnos(GenerarTurnosViewModel model)
    {
        var medico = await _context.Medicos.FindAsync(model.MedicoId);
        if (medico == null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            model.MedicoNombre = $"{medico.Apellido} {medico.Nombre}";
            model.HorariosPorDia = NormalizeHorariosPorDia(model.HorariosPorDia);
            return View(model);
        }

        // Seguridad extra: no permitir generar en fechas pasadas (además de la validación del ViewModel)
        if (model.FechaDesde.Date < DateTime.Today)
        {
            ModelState.AddModelError(nameof(model.FechaDesde), "No se pueden generar turnos en fechas pasadas.");
            model.MedicoNombre = $"{medico.Apellido} {medico.Nombre}";
            model.HorariosPorDia = NormalizeHorariosPorDia(model.HorariosPorDia);
            return View(model);
        }

        var desde = model.FechaDesde.Date;
        var hasta = model.FechaHasta.Date;
        var endExclusive = hasta.AddDays(1);

        var horariosPorDia = NormalizeHorariosPorDia(model.HorariosPorDia)
            .Where(h => h.Atiende)
            .ToDictionary(h => h.Dia, h => h);

        // Obtenemos los horarios ya existentes para ese médico en el rango completo
        var existentes = await _context.Turnos
            .Where(t => t.MedicoId == medico.MedicoId && t.FechaHoraInicio >= desde && t.FechaHoraInicio < endExclusive)
            .Select(t => t.FechaHoraInicio)
            .ToListAsync();

        var existentesSet = existentes.ToHashSet();

        var turnos = new List<Turno>();
        var now = DateTime.Now;

        for (var fecha = desde; fecha <= hasta; fecha = fecha.AddDays(1))
        {
            if (!horariosPorDia.TryGetValue(fecha.DayOfWeek, out var h))
            {
                continue;
            }

            // Si el día está marcado como atención, pero faltan horas (por seguridad)
            if (!h.HoraInicio.HasValue || !h.HoraFin.HasValue)
            {
                continue;
            }

            var inicioDia = fecha.Date + h.HoraInicio.Value;
            var finDia = fecha.Date + h.HoraFin.Value;

            for (var actual = inicioDia; actual < finDia; actual = actual.AddMinutes(model.DuracionMinutos))
            {
                // No crear turnos en el pasado
                if (actual < now)
                {
                    continue;
                }

                // Si ya existe un turno con este horario, lo saltamos
                if (existentesSet.Contains(actual))
                {
                    continue;
                }

                var turno = new Turno
                {
                    MedicoId = medico.MedicoId,
                    PacienteId = null,
                    FechaHoraInicio = actual,
                    FechaHoraFin = actual.AddMinutes(model.DuracionMinutos),
                    Estado = EstadoTurno.Disponible,
                    MotivoConsulta = "Disponible"
                };

                turnos.Add(turno);
                existentesSet.Add(actual); // evita duplicados dentro de la misma corrida
            }
        }

        if (turnos.Count == 0)
        {
            ModelState.AddModelError(string.Empty,
                "No hay turnos para generar en el rango seleccionado (todos están en el pasado, no coinciden con los días configurados o ya existen)."
            );
            model.MedicoNombre = $"{medico.Apellido} {medico.Nombre}";
            model.HorariosPorDia = NormalizeHorariosPorDia(model.HorariosPorDia);
            return View(model);
        }

        try 
        {
            _context.Turnos.AddRange(turnos);
            await _context.SaveChangesAsync();
            await _bitacora.RegistrarAccionAsync(User.Identity?.Name ?? "Sistema", "Generó turnos", $"MedicoId: {medico.MedicoId} - {medico.Apellido} {medico.Nombre} - {turnos.Count} turno(s)");

            // Redirigir al calendario de turnos luego de generar la agenda
            return RedirectToAction("Index", "Calendario");
        }
        catch (Exception)
        {
            ModelState.AddModelError(string.Empty, "Ocurrió un error inesperado al intentar generar los turnos en la base de datos.");
            model.MedicoNombre = $"{medico.Apellido} {medico.Nombre}";
            model.HorariosPorDia = NormalizeHorariosPorDia(model.HorariosPorDia);
            return View(model);
        }
    }

    private static List<DiaAtencionHorarioViewModel> BuildDefaultHorariosPorDia()
    {
        return new List<DiaAtencionHorarioViewModel>
        {
            new() { Dia = DayOfWeek.Monday, Atiende = true, HoraInicio = new TimeSpan(9, 0, 0), HoraFin = new TimeSpan(12, 0, 0) },
            new() { Dia = DayOfWeek.Tuesday, Atiende = true, HoraInicio = new TimeSpan(9, 0, 0), HoraFin = new TimeSpan(12, 0, 0) },
            new() { Dia = DayOfWeek.Wednesday, Atiende = true, HoraInicio = new TimeSpan(9, 0, 0), HoraFin = new TimeSpan(12, 0, 0) },
            new() { Dia = DayOfWeek.Thursday, Atiende = true, HoraInicio = new TimeSpan(9, 0, 0), HoraFin = new TimeSpan(12, 0, 0) },
            new() { Dia = DayOfWeek.Friday, Atiende = true, HoraInicio = new TimeSpan(9, 0, 0), HoraFin = new TimeSpan(12, 0, 0) },
            new() { Dia = DayOfWeek.Saturday, Atiende = false, HoraInicio = new TimeSpan(9, 0, 0), HoraFin = new TimeSpan(12, 0, 0) },
            new() { Dia = DayOfWeek.Sunday, Atiende = false, HoraInicio = new TimeSpan(9, 0, 0), HoraFin = new TimeSpan(12, 0, 0) },
        };
    }

    private static List<DiaAtencionHorarioViewModel> NormalizeHorariosPorDia(List<DiaAtencionHorarioViewModel>? items)
    {
        // Garantiza que existan los 7 días, en orden fijo, para que la vista siempre renderice igual.
        var baseList = items ?? new List<DiaAtencionHorarioViewModel>();
        var dict = baseList
            .GroupBy(i => i.Dia)
            .ToDictionary(g => g.Key, g => g.First());

        var ordered = new[]
        {
            DayOfWeek.Monday,
            DayOfWeek.Tuesday,
            DayOfWeek.Wednesday,
            DayOfWeek.Thursday,
            DayOfWeek.Friday,
            DayOfWeek.Saturday,
            DayOfWeek.Sunday
        };

        var result = new List<DiaAtencionHorarioViewModel>();
        foreach (var d in ordered)
        {
            if (dict.TryGetValue(d, out var item))
            {
                result.Add(item);
            }
            else
            {
                result.Add(new DiaAtencionHorarioViewModel
                {
                    Dia = d,
                    Atiende = d is >= DayOfWeek.Monday and <= DayOfWeek.Friday,
                    HoraInicio = new TimeSpan(9, 0, 0),
                    HoraFin = new TimeSpan(12, 0, 0)
                });
            }
        }

        return result;
    }
}
