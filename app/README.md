# Depreciador GT

Aplicación de escritorio C# / .NET 10 y Avalonia para registrar compras de activos, separar IVA y terreno, proyectar depreciación por períodos completos, generar partidas y comparar cuotas contables y fiscales.

## Ejecutar y verificar

Desde la carpeta raíz del proyecto:

```bash
dotnet restore app/app.sln
dotnet run --project app/DepreciacionApp.csproj
dotnet test app/app.sln
dotnet list app/DepreciacionApp.csproj package --vulnerable --include-transitive
```

Se requiere SDK .NET 10 y un escritorio gráfico. La solución incluye el proyecto de pruebas. `global.json` permite versiones posteriores dentro de .NET 10. Los archivos `packages.lock.json` fijan las dependencias resueltas; CI restaura con `--locked-mode`.

## Flujo de uso

1. Complete nombre, factura, proveedor, fecha, importe total y tipo de factura.
2. Seleccione la clasificación y el salvamento. En edificios puede separar el terreno al 30%; el cálculo se aplica sobre la construcción restante.
3. Opcionalmente indique una tasa contable distinta de la fiscal.
4. Pulse **Calcular y guardar**.
5. Revise la tabla fiscal (con período calendario, fila de totales y gráfico comparativo) y seleccione un período en **Partidas** o **Conciliación ISR** para consultar su partida contable, cuota deducible, gasto no deducible y escudo fiscal.
6. Consulte cálculos anteriores desde **Historial** o exporte el resultado seleccionado mediante el diálogo **Exportar a CSV**.

La pantalla identifica el cálculo mostrado; editar el formulario no modifica un resultado guardado. Cada nuevo cálculo crea un registro independiente.

## Datos y respaldo

El historial se guarda en `LocalApplicationData/DepreciadorGT/datos_depreciacion.json`. La ruta exacta aparece en la pestaña Historial. Para usar otra carpeta, defina `DEPRECIACION_DATA_DIR` antes de iniciar.

- Documento JSON con `Version: 2` y `Activos`.
- Guarda entradas, tasas, bases, IVA, terreno, tablas, partidas y conciliaciones por período.
- Escritura temporal y reemplazo atómico, respaldo de la versión anterior en `.bak` y bloqueo entre escritores.
- Si un archivo está dañado, inaccesible o tiene una versión no compatible, se informa del error y se bloquea su sobrescritura.
- **Importar JSON…** permite recuperar los archivos de la versión anterior, incluidos los guardados en Documentos. Mantiene el origen y una copia de respaldo.
- **Migrar historial antiguo** convierte un archivo antiguo situado en la ruta activa y conserva una copia `.migracion-<id>.bak`.
- Las tablas antiguas sin datos de compra se marcan como incompletas; se conservan sin inventar tasas, factura o partidas.

Los dos `datos_depreciacion.json` incluidos en esta carpeta son ejemplos antiguos; no se usan ni modifican automáticamente. Consulte [MANUAL.md](MANUAL.md) para recuperación y alcance del cálculo.

## Publicar

Publicación independiente del runtime, sin requerir compilador nativo:

```bash
dotnet publish app/DepreciacionApp.csproj -c Release -r linux-x64 --self-contained true -p:PublishAot=false -p:PublishTrimmed=false
```

La configuración del proyecto también habilita NativeAOT. Para probarla en Linux se necesita un compilador nativo y las dependencias de desarrollo de la plataforma:

```bash
dotnet publish app/DepreciacionApp.csproj -c Release -r linux-x64 --self-contained true
```

Distribuya **toda** la carpeta `publish`, incluidas bibliotecas nativas. Cambie el identificador de plataforma según el destino y valide allí el resultado. No se garantizan cifras de memoria, arranque o tamaño sin medir el artefacto concreto.

## Docker en Linux con X11

Desde `app/`, para una máquina x64:

```bash
docker build --build-arg RUNTIME_ID=linux-x64 -t depreciador-gt .
mkdir -p .docker-data
docker run --rm \
  --user "$(id -u):$(id -g)" \
  --env DISPLAY="$DISPLAY" \
  --env XAUTHORITY=/tmp/.Xauthority \
  --volume /tmp/.X11-unix:/tmp/.X11-unix:ro \
  --volume "${XAUTHORITY:-$HOME/.Xauthority}:/tmp/.Xauthority:ro" \
  --volume "$PWD/.docker-data:/data" \
  depreciador-gt
```

Requiere una sesión X11 y un archivo de autorización X existente. En Wayland compruebe la configuración de XWayland. Los datos permanecen en `.docker-data` al eliminar el contenedor. No se necesita abrir globalmente el servidor X ni usar red de host. ARM64 requiere una imagen y un entorno de compilación compatibles y `RUNTIME_ID=linux-arm64`.

## Componentes

- `DepreciacionService`: catálogo común y aritmética monetaria.
- `ContabilidadGuatemalaService`: desglose, partidas y comparación de importes.
- `CalculoActivoService`: construcción de un cálculo completo reproducible.
- `HistorialRepository`: validación, migración y almacenamiento.
- `CsvExporter` / `ArchivoDialogs`: exportación y selección de archivos.
- `DepreciacionChartControl`: gráfico nativo de evolución entre valor en libros y depreciación acumulada.
- `MainWindowViewModel`: estado y comandos de la interfaz; dependencias inyectadas.

`Tmds.DBus.Protocol` se fija en `0.21.3`, que incorpora la corrección de [GHSA-xrw6-gwf8-vvr9](https://github.com/advisories/GHSA-xrw6-gwf8-vvr9). Las advertencias de auditoría no se ocultan. Revise compatibilidad y auditoría al actualizar paquetes.
