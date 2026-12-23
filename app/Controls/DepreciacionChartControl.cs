using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using DepreciacionApp.Services;

namespace DepreciacionApp.Controls;

public sealed class DepreciacionChartControl : Control
{
    public static readonly StyledProperty<IReadOnlyList<DepreciacionRegistro>?> ItemsSourceProperty =
        AvaloniaProperty.Register<DepreciacionChartControl, IReadOnlyList<DepreciacionRegistro>?>(nameof(ItemsSource));

    public IReadOnlyList<DepreciacionRegistro>? ItemsSource
    {
        get => GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    static DepreciacionChartControl()
    {
        AffectsRender<DepreciacionChartControl>(ItemsSourceProperty);
    }

    private static readonly IBrush BrushLibros = new SolidColorBrush(Color.Parse("#3B82F6"));
    private static readonly IBrush BrushAcumulada = new SolidColorBrush(Color.Parse("#10B981"));
    private static readonly IBrush BrushTexto = new SolidColorBrush(Color.Parse("#A1A1AA"));
    private static readonly IBrush BrushTextoSuave = new SolidColorBrush(Color.Parse("#71717A"));
    private static readonly Pen PenGrilla = new(new SolidColorBrush(Color.Parse("#27272A")), 1);
    private static readonly Pen PenEje = new(new SolidColorBrush(Color.Parse("#3F3F46")), 1);
    private static readonly Typeface Fuente = new("Inter", FontStyle.Normal, FontWeight.Medium);

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var bounds = Bounds;
        if (bounds.Width < 120 || bounds.Height < 80) return;

        var datos = ItemsSource;
        if (datos is null || datos.Count == 0)
        {
            var vacio = CrearTexto("Calcule o seleccione un activo depreciable para ver la evolución gráfica.", 12, BrushTextoSuave);
            context.DrawText(vacio, new Point((bounds.Width - vacio.Width) / 2, (bounds.Height - vacio.Height) / 2));
            return;
        }

        double padLeft = 74;
        double padRight = 14;
        double padTop = 10;
        double padBottom = 24;

        double plotW = bounds.Width - padLeft - padRight;
        double plotH = bounds.Height - padTop - padBottom;
        if (plotW <= 20 || plotH <= 20) return;

        decimal maxVal = 0m;
        foreach (var d in datos)
        {
            if (d.ValorEnLibros > maxVal) maxVal = d.ValorEnLibros;
            if (d.DepreciacionAcumulada > maxVal) maxVal = d.DepreciacionAcumulada;
        }
        if (maxVal <= 0m) maxVal = 1m;

        // Líneas horizontales de referencia (4 niveles)
        const int pasos = 4;
        for (int i = 0; i <= pasos; i++)
        {
            double ratio = (double)i / pasos;
            double y = padTop + plotH * (1.0 - ratio);
            context.DrawLine(i == 0 ? PenEje : PenGrilla, new Point(padLeft, y), new Point(padLeft + plotW, y));

            decimal valorTick = maxVal * (decimal)ratio;
            var etiquetaY = CrearTexto(FormatearCorto(valorTick), 10.5, BrushTexto);
            context.DrawText(etiquetaY, new Point(Math.Max(0, padLeft - etiquetaY.Width - 8), y - etiquetaY.Height / 2));
        }

        int n = datos.Count;
        double groupW = plotW / n;
        double gap = Math.Min(4, groupW * 0.10);
        double barW = Math.Clamp((groupW * 0.72 - gap) / 2.0, 4, 24);
        double pairW = barW * 2 + gap;

        int saltoEtiqueta = n <= 12 ? 1 : (int)Math.Ceiling(n / 10.0);

        for (int i = 0; i < n; i++)
        {
            var fila = datos[i];
            double centerX = padLeft + groupW * (i + 0.5);
            double startX = centerX - pairW / 2.0;

            double hLibros = plotH * (double)(fila.ValorEnLibros / maxVal);
            double hAcum = plotH * (double)(fila.DepreciacionAcumulada / maxVal);

            if (hLibros > 0.5)
            {
                var rectLibros = new RoundedRect(new Rect(startX, padTop + plotH - hLibros, barW, hLibros), 3, 3, 0, 0);
                context.DrawRectangle(BrushLibros, null, rectLibros);
            }
            if (hAcum > 0.5)
            {
                var rectAcum = new RoundedRect(new Rect(startX + barW + gap, padTop + plotH - hAcum, barW, hAcum), 3, 3, 0, 0);
                context.DrawRectangle(BrushAcumulada, null, rectAcum);
            }

            if (i % saltoEtiqueta == 0 || i == n - 1)
            {
                var labelX = CrearTexto($"Año {fila.Anio}", 10.5, BrushTexto);
                context.DrawText(labelX, new Point(centerX - labelX.Width / 2, padTop + plotH + 5));
            }
        }
    }

    private static FormattedText CrearTexto(string texto, double tamano, IBrush brush) =>
        new(texto, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Fuente, tamano, brush);

    private static string FormatearCorto(decimal valor)
    {
        if (valor >= 1_000_000m) return $"Q {valor / 1_000_000m:0.#}M";
        if (valor >= 1_000m) return $"Q {valor / 1_000m:0.#}k";
        return $"Q {valor:0}";
    }
}
