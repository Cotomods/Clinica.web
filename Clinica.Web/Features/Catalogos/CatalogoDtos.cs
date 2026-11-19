namespace Clinica.Web.Features.Catalogos;

public class CatalogoItemDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Extra { get; set; }
}

public class MedicoCatalogoDto
{
    public int MedicoId { get; set; }
    public string NombreCompleto { get; set; } = string.Empty;
    public string? Matricula { get; set; }
    public string? EspecialidadNombre { get; set; }
}

public class ObraSocialCatalogoDto
{
    public int ObraSocialId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Codigo { get; set; }
}
