using Microsoft.EntityFrameworkCore;

namespace Clinica.Web.Models;

/// <summary>
/// Estructura genérica para manejar colecciones paginadas de datos.
/// </summary>
/// <typeparam name="T">Tipo de elemento en la lista.</typeparam>
public class ListaPaginada<T> : List<T>
{
    public int IndicePagina { get; }
    public int TotalPaginas { get; }
    public int TamanoPagina { get; }
    public int TotalElementos { get; }

    // Compatibilidad y legibilidad bilingüe
    public int PageIndex => IndicePagina;
    public int TotalPages => TotalPaginas;
    public int PageSize => TamanoPagina;
    public int TotalCount => TotalElementos;

    public bool TienePaginaAnterior => IndicePagina > 1;
    public bool TienePaginaSiguiente => IndicePagina < TotalPaginas;
    public bool HasPreviousPage => TienePaginaAnterior;
    public bool HasNextPage => TienePaginaSiguiente;

    public ListaPaginada(List<T> elementos, int totalElementos, int indicePagina, int tamanoPagina)
    {
        TotalElementos = totalElementos;
        TamanoPagina = tamanoPagina;
        IndicePagina = indicePagina;
        TotalPaginas = (int)Math.Ceiling(totalElementos / (double)tamanoPagina);

        AddRange(elementos);
    }

    public static async Task<ListaPaginada<T>> CrearAsync(IQueryable<T> origen, int indicePagina, int tamanoPagina)
    {
        if (indicePagina < 1) indicePagina = 1;
        if (tamanoPagina < 1) tamanoPagina = 1;

        var total = await origen.CountAsync();
        var elementos = await origen
            .Skip((indicePagina - 1) * tamanoPagina)
            .Take(tamanoPagina)
            .ToListAsync();

        return new ListaPaginada<T>(elementos, total, indicePagina, tamanoPagina);
    }

    // Método puente para compatibilidad
    public static Task<ListaPaginada<T>> CreateAsync(IQueryable<T> source, int pageIndex, int pageSize)
        => CrearAsync(source, pageIndex, pageSize);
}

// Alias para preservar compatibilidad con código existente
public class PaginatedList<T> : ListaPaginada<T>
{
    public PaginatedList(List<T> items, int totalCount, int pageIndex, int pageSize)
        : base(items, totalCount, pageIndex, pageSize)
    {
    }
}
