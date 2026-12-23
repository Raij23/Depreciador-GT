namespace DepreciacionApp.Services;

// Los valores originales se conservan para poder migrar archivos anteriores.
public enum TipoActivo
{
    Edificios, ArbolesArbustivos, InstalacionesMaquinariaVehiculosMobiliario,
    EquipoComputacion, Herramientas, AnimalesReproduccion, OtrosBienesMuebles, Terrenos
}

public record CategoriaActivoInfo(TipoActivo Tipo, TipoActivoGuatemala TipoContable, string Nombre, decimal Tasa)
{
    public override string ToString() => Nombre;
}

public static class CatalogoActivos
{
    public static IReadOnlyList<CategoriaActivoInfo> Categorias { get; } = Array.AsReadOnly(new[]
    {
        new CategoriaActivoInfo(TipoActivo.Edificios, TipoActivoGuatemala.Edificios, "Edificios (5%)", .05m),
        new CategoriaActivoInfo(TipoActivo.ArbolesArbustivos, TipoActivoGuatemala.ArbolesArbustivos, "Árboles y arbustos (15%)", .15m),
        new CategoriaActivoInfo(TipoActivo.InstalacionesMaquinariaVehiculosMobiliario, TipoActivoGuatemala.MaquinariaVehiculosHerramientas, "Maquinaria, vehículos y mobiliario (20%)", .20m),
        new CategoriaActivoInfo(TipoActivo.EquipoComputacion, TipoActivoGuatemala.EquipoComputacion, "Equipo de computación (33.33%)", .3333m),
        new CategoriaActivoInfo(TipoActivo.Herramientas, TipoActivoGuatemala.HerramientasManteleriaCristaleria, "Herramientas y cristalería (25%)", .25m),
        new CategoriaActivoInfo(TipoActivo.AnimalesReproduccion, TipoActivoGuatemala.AnimalesReproduccion, "Animales de reproducción (25%)", .25m),
        new CategoriaActivoInfo(TipoActivo.OtrosBienesMuebles, TipoActivoGuatemala.OtrosBienesMuebles, "Otros bienes muebles (10%)", .10m),
        new CategoriaActivoInfo(TipoActivo.Terrenos, TipoActivoGuatemala.Terrenos, "Terrenos (no depreciables)", 0m)
    });

    public static CategoriaActivoInfo Obtener(TipoActivo tipo) =>
        Categorias.FirstOrDefault(c => c.Tipo == tipo) ?? throw new ArgumentException("Tipo de activo no reconocido.");

    public static decimal ObtenerTasa(TipoActivoGuatemala tipo) => tipo == TipoActivoGuatemala.MobiliarioEquipoOficina
        ? Obtener(TipoActivo.InstalacionesMaquinariaVehiculosMobiliario).Tasa
        : (Categorias.FirstOrDefault(c => c.TipoContable == tipo) ?? throw new ArgumentException("Tipo de activo no reconocido.")).Tasa;
}

public static class Moneda
{
    public static decimal Redondear(decimal valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);
    public static void Validar(decimal valor, string campo, bool permitirCero = true)
    {
        if (valor < 0 || (!permitirCero && valor == 0) || valor > 1_000_000_000_000_000m || Redondear(valor) != valor)
            throw new ArgumentException($"{campo}: ingrese un importe {(permitirCero ? "no negativo" : "mayor que cero")} con hasta dos decimales (máximo Q 1,000,000,000,000,000).");
    }
}

public interface IDepreciacionService
{
    List<DepreciacionRegistro> CalcularConTasa(decimal costo, decimal valorSalvamento, decimal tasa);
}

public class DepreciacionService : IDepreciacionService
{
    public decimal ObtenerPorcentajeLey(TipoActivo tipo) => CatalogoActivos.Obtener(tipo).Tasa;
    public IEnumerable<DepreciacionRegistro> CalcularLineaRecta(decimal costo, decimal valorSalvamento, TipoActivo tipo) =>
        CalcularConTasa(costo, valorSalvamento, ObtenerPorcentajeLey(tipo));

    public List<DepreciacionRegistro> CalcularConTasa(decimal costo, decimal valorSalvamento, decimal tasa)
    {
        Moneda.Validar(costo, "Costo", false);
        Moneda.Validar(valorSalvamento, "Salvamento");
        if (valorSalvamento >= costo) throw new ArgumentException("El salvamento debe ser menor que la base efectiva del activo.");
        if (tasa < 0 || tasa > 1 || (tasa > 0 && tasa < .0001m))
            throw new ArgumentException("La tasa debe ser cero o estar entre 0.01% y 100%.");
        var tabla = new List<DepreciacionRegistro>();
        if (tasa == 0) return tabla;
        decimal acumulada = 0;
        decimal limite = costo - valorSalvamento;
        int periodos = (int)Math.Ceiling(1m / tasa);
        for (int anio = 1; anio <= periodos && acumulada < limite; anio++)
        {
            // Distribuye los centavos entre períodos a partir del acumulado teórico.
            // Cada cuota es la diferencia entre saldos monetarios ya redondeados.
            decimal siguiente = Math.Min(limite, Moneda.Redondear(costo * Math.Min(1m, tasa * anio)));
            tabla.Add(new DepreciacionRegistro
            {
                Anio = anio, CuotaAnual = siguiente - acumulada,
                DepreciacionAcumulada = siguiente, ValorEnLibros = costo - siguiente
            });
            acumulada = siguiente;
        }
        return tabla;
    }
}
