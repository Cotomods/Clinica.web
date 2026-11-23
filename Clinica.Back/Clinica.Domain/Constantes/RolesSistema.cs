namespace Clinica.Domain.Constantes;

/// <summary>
/// Roles oficiales utilizados para la autorización y control de acceso del sistema.
/// Centraliza todos los nombres para evitar magic strings hardcodeados.
/// </summary>
public static class RolesSistema
{
    public const string Administrador = "Admin";
    public const string Medico = "Medico";
    public const string RecursosHumanos = "RecursosHumanos";
    public const string Recepcionista = "Recepcionista";

    // Combinaciones frecuentes para atributos [Authorize(Roles = ...)]
    public const string AdministradorYRRHH = Administrador + "," + RecursosHumanos;
    public const string AdministradorYRecepcion = Administrador + "," + Recepcionista;
    public const string AdministradorYMedico = Administrador + "," + Medico;
    public const string CalendarioAcceso = Administrador + "," + Medico + "," + Recepcionista;
    public const string GestionClinica = Administrador + "," + Recepcionista + "," + RecursosHumanos;
    public const string Todos = Administrador + "," + Recepcionista + "," + RecursosHumanos + "," + Medico;

    public static readonly string[] ListaRoles = { Administrador, Medico, RecursosHumanos, Recepcionista };
}
