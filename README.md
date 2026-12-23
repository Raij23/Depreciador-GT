# Depreciador GT

Aplicación de escritorio en **C# / .NET 10** y **Avalonia UI** para el registro de compras de activos fijos, desglose de IVA y terreno, proyección de depreciación por períodos completos, generación de partidas contables de diario y conciliación fiscal de ISR bajo la legislación de Guatemala (Decretos 27-92, 10-2012 y 2-70).

## Características principales

- **Cálculo tributario y contable (Guatemala)**: separación de IVA (Régimen General 12%, Pequeño Contribuyente, Exento), regla 70/30 para edificios con terreno no desglosado y tasas legales del Art. 28 del Decreto 10-2012.
- **Tabla fiscal y evolución visual**: proyección anual con período calendario, fila fija de totales y gráfico nativo comparando *Valor en Libros* vs. *Depreciación Acumulada*.
- **Partidas de diario y conciliación ISR**: generación automática de partida de compra y depreciación contable por período, junto con gasto no deducible, impacto ISR (25%) y escudo fiscal.
- **Historial seguro**: persistencia en JSON v2 con escritura atómica, respaldo `.bak`, bloqueo entre instancias, importación/migración de formatos antiguos y exportación a CSV.
- **Pruebas y CI**: 53 pruebas unitarias y de regresión en xUnit y flujo de GitHub Actions en [`.github/workflows/build.yml`](.github/workflows/build.yml).

## Inicio rápido

Desde la raíz del repositorio:

```bash
dotnet restore app/app.sln
dotnet test app/app.sln -c Release
dotnet run --project app/DepreciacionApp.csproj
```

## Estructura del repositorio

- `app/` — Aplicación de escritorio Avalonia (`Services`, `ViewModels`, `Views`, `Controls`, `Dockerfile`).
- `DepreciacionApp.Tests/` — Suite de pruebas unitarias y de regresión (`xUnit`).
- `.github/workflows/build.yml` — Integración continua (restauración bloqueada, pruebas y auditoría de paquetes).

## Documentación

- Guía técnica, publicación y Docker: [app/README.md](app/README.md)
- Manual de usuario y alcance contable: [app/MANUAL.md](app/MANUAL.md)
