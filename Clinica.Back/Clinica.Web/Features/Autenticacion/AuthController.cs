using Clinica.Infrastructure.Data;
using Clinica.Infrastructure.Identity;
using Clinica.Web.Features.Common;
using Clinica.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Web.Features.Autenticacion;

/// <summary>
/// Controlador de autenticación y estado de sesión.
/// </summary>
[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ClinicaDbContext _context;
    private readonly IBitacoraService _bitacora;

    public AuthController(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        ClinicaDbContext context,
        IBitacoraService bitacora)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _context = context;
        _bitacora = bitacora;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginRequestDto request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ApiResponseDto.Fail("Datos de inicio de sesión incompletos o inválidos."));
        }

        var user = await _userManager.FindByEmailAsync(request.Email.Trim());
        if (user == null)
        {
            return BadRequest(ApiResponseDto.Fail("Credenciales incorrectas. Verifique correo y contraseña."));
        }

        var result = await _signInManager.PasswordSignInAsync(
            user.UserName ?? request.Email,
            request.Password,
            request.RememberMe,
            lockoutOnFailure: false);

        if (!result.Succeeded)
        {
            return BadRequest(ApiResponseDto.Fail("Credenciales incorrectas. Verifique correo y contraseña."));
        }

        var roles = await _userManager.GetRolesAsync(user);

        string? medicoNombre = null;
        if (user.MedicoId.HasValue)
        {
            var medico = await _context.Medicos
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.MedicoId == user.MedicoId.Value);

            if (medico != null)
            {
                medicoNombre = $"{medico.Apellido} {medico.Nombre}";
            }
        }

        await _bitacora.RegistrarAccionAsync(
            user.Email ?? request.Email,
            "Inicio de sesión en API",
            $"IP: {HttpContext.Connection.RemoteIpAddress}");

        var perfil = new UserProfileDto
        {
            Id = user.Id,
            Email = user.Email ?? string.Empty,
            Roles = roles,
            MedicoId = user.MedicoId,
            MedicoNombre = medicoNombre
        };

        return Ok(ApiResponseDto.Ok("Inicio de sesión exitoso.", perfil));
    }

    [HttpGet("me")]
    [HttpGet("user")]
    public async Task<IActionResult> GetCurrentUser()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
        {
            return Unauthorized(ApiResponseDto.Fail("No hay una sesión activa."));
        }

        var roles = await _userManager.GetRolesAsync(user);

        string? medicoNombre = null;
        if (user.MedicoId.HasValue)
        {
            var medico = await _context.Medicos
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.MedicoId == user.MedicoId.Value);

            if (medico != null)
            {
                medicoNombre = $"{medico.Apellido} {medico.Nombre}";
            }
        }

        var perfil = new UserProfileDto
        {
            Id = user.Id,
            Email = user.Email ?? string.Empty,
            Roles = roles,
            MedicoId = user.MedicoId,
            MedicoNombre = medicoNombre
        };

        return Ok(ApiResponseDto.Ok("Usuario autenticado.", perfil));
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        var userEmail = User.Identity?.Name ?? "Usuario";
        await _signInManager.SignOutAsync();

        await _bitacora.RegistrarAccionAsync(
            userEmail,
            "Cierre de sesión en API",
            "Sesión cerrada voluntariamente");

        return Ok(ApiResponseDto.Ok("Sesión finalizada con éxito."));
    }
}
