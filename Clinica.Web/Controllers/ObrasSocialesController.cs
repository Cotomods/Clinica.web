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

[Authorize(Roles = RolesSistema.GestionClinica)]
public class ObrasSocialesController : Controller
{
    private readonly ClinicaDbContext _context;
    private readonly IBitacoraService _bitacora;

    public ObrasSocialesController(ClinicaDbContext context, IBitacoraService bitacora)
    {
        _context = context;
        _bitacora = bitacora;
    }

    // GET: /ObrasSociales
    public async Task<IActionResult> Index(int pageNumber = 1)
    {
        const int pageSize = 10;
        var query = _context.ObrasSociales.AsNoTracking().OrderBy(o => o.Nombre);
        
        var list = await ListaPaginada<ObraSocial>.CrearAsync(query, pageNumber, pageSize);
        return View(list);
    }

    // GET: /ObrasSociales/Create
    public IActionResult Create()
    {
        return View();
    }

    // POST: /ObrasSociales/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ObraSocial obraSocial)
    {
        // Limpieza de datos
        obraSocial.Nombre = obraSocial.Nombre?.Trim() ?? string.Empty;
        obraSocial.Codigo = obraSocial.Codigo?.Trim();

        // Control de duplicados
        if (!string.IsNullOrWhiteSpace(obraSocial.Nombre))
        {
            var existeNombre = await _context.ObrasSociales.AnyAsync(o => o.Nombre == obraSocial.Nombre);
            if (existeNombre)
            {
                ModelState.AddModelError("Nombre", "Ya existe una obra social con este nombre.");
            }
        }

        if (!string.IsNullOrWhiteSpace(obraSocial.Codigo))
        {
            var existeCodigo = await _context.ObrasSociales.AnyAsync(o => o.Codigo == obraSocial.Codigo);
            if (existeCodigo)
            {
                ModelState.AddModelError("Codigo", "Ya existe una obra social con este código.");
            }
        }

        if (ModelState.IsValid)
        {
            try
            {
                _context.ObrasSociales.Add(obraSocial);
                await _context.SaveChangesAsync();
                await _bitacora.RegistrarAccionAsync(User.Identity?.Name ?? "Sistema", "Creó una obra social", $"ObraSocialId: {obraSocial.ObraSocialId} - {obraSocial.Nombre}");
                return RedirectToAction(nameof(Index));
            }
            catch (Exception)
            {
                ModelState.AddModelError(string.Empty, "Ocurrió un error inesperado al guardar la obra social en la base de datos.");
            }
        }
        return View(obraSocial);
    }

    // GET: /ObrasSociales/Edit/5
    public async Task<IActionResult> Edit(int id)
    {
        var obraSocial = await _context.ObrasSociales.FindAsync(id);
        if (obraSocial == null)
        {
            return NotFound();
        }
        return View(obraSocial);
    }

    // POST: /ObrasSociales/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ObraSocial obraSocial)
    {
        if (id != obraSocial.ObraSocialId)
        {
            return BadRequest();
        }

        // Limpieza de datos
        obraSocial.Nombre = obraSocial.Nombre?.Trim() ?? string.Empty;
        obraSocial.Codigo = obraSocial.Codigo?.Trim();

        // Control de duplicados
        if (!string.IsNullOrWhiteSpace(obraSocial.Nombre))
        {
            var existeNombre = await _context.ObrasSociales.AnyAsync(o => o.Nombre == obraSocial.Nombre && o.ObraSocialId != id);
            if (existeNombre)
            {
                ModelState.AddModelError("Nombre", "Ya existe otra obra social con este nombre.");
            }
        }

        if (!string.IsNullOrWhiteSpace(obraSocial.Codigo))
        {
            var existeCodigo = await _context.ObrasSociales.AnyAsync(o => o.Codigo == obraSocial.Codigo && o.ObraSocialId != id);
            if (existeCodigo)
            {
                ModelState.AddModelError("Codigo", "Ya existe otra obra social con este código.");
            }
        }

        if (ModelState.IsValid)
        {
            try
            {
                _context.Update(obraSocial);
                await _context.SaveChangesAsync();
                await _bitacora.RegistrarAccionAsync(User.Identity?.Name ?? "Sistema", "Editó una obra social", $"ObraSocialId: {obraSocial.ObraSocialId} - {obraSocial.Nombre}");
                return RedirectToAction(nameof(Index));
            }
            catch (Exception)
            {
                ModelState.AddModelError(string.Empty, "Ocurrió un error inesperado al guardar los cambios en la base de datos.");
            }
        }
        return View(obraSocial);
    }

    // GET: /ObrasSociales/Delete/5
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public async Task<IActionResult> Delete(int id)
    {
        var obraSocial = await _context.ObrasSociales
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.ObraSocialId == id);
        
        if (obraSocial == null)
        {
            return NotFound();
        }

        return View(obraSocial);
    }

    // POST: /ObrasSociales/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var obraSocial = await _context.ObrasSociales.FindAsync(id);
        if (obraSocial == null)
        {
            return NotFound();
        }

        try 
        {
            var detalle = $"ObraSocialId: {obraSocial.ObraSocialId} - {obraSocial.Nombre}";
            _context.ObrasSociales.Remove(obraSocial);
            await _context.SaveChangesAsync();
            await _bitacora.RegistrarAccionAsync(User.Identity?.Name ?? "Sistema", "Eliminó una obra social", detalle);
            TempData["SuccessMessage"] = "Obra social eliminada correctamente.";
        }
        catch (DbUpdateException)
        {
            TempData["ErrorMessage"] = "No se puede eliminar la obra social porque tiene pacientes asociados.";
        }
        catch (Exception)
        {
            TempData["ErrorMessage"] = "Ocurrió un error inesperado al intentar eliminar la obra social.";
        }
        
        return RedirectToAction(nameof(Index));
    }

    // POST: /ObrasSociales/DeleteMultiple
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = RolesSistema.AdministradorYRRHH)]
    public async Task<IActionResult> DeleteMultiple(int[] ids)
    {
        if (ids == null || ids.Length == 0)
        {
            TempData["ErrorMessage"] = "No se seleccionó ninguna obra social para eliminar.";
            return RedirectToAction(nameof(Index));
        }

        var obrasSociales = await _context.ObrasSociales
            .Where(o => ids.Contains(o.ObraSocialId))
            .ToListAsync();

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            _context.ObrasSociales.RemoveRange(obrasSociales);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            TempData["SuccessMessage"] = $"Se eliminaron {obrasSociales.Count} obra(s) social(es) correctamente.";
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "No se pudieron eliminar las obras sociales seleccionadas porque al menos una tiene dependencias (ej. pacientes asociados). Ningún registro fue eliminado.";
        }
        catch (Exception)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "Ocurrió un error inesperado al intentar eliminar las obras sociales.";
        }

        return RedirectToAction(nameof(Index));
    }
}
