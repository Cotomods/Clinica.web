namespace Clinica.Web.Features.Common;

/// <summary>
/// Respuesta estándar de la API para operaciones exitosas o fallidas.
/// </summary>
public class ApiResponseDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public object? Data { get; set; }

    public static ApiResponseDto Ok(string message, object? data = null)
        => new() { Success = true, Message = message, Data = data };

    public static ApiResponseDto Fail(string message)
        => new() { Success = false, Message = message };
}
