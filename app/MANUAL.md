# Manual de Depreciador GT

## Alcance del modelo

La aplicación proyecta cuotas de depreciación y prepara información contable. El catálogo utiliza tasas de referencia del Decreto 10-2012: edificios 5%, árboles 15%, maquinaria/vehículos/mobiliario 20%, computación 33.33%, herramientas y animales de reproducción 25%, otros bienes muebles 10% y terrenos 0%.

El cálculo usa costo de adquisición neto de IVA acreditable, tasa anual y un límite de salvamento introducido por el usuario. Cuando se indica terreno no desglosado, distribuye el costo neto 70% construcción / 30% terreno. El terreno no se deprecia. Estas son las reglas implementadas, no una certificación de cumplimiento tributario para toda operación. Referencia de la ley: [Decreto 10-2012, Congreso de Guatemala](https://www.congreso.gob.gt/assets/uploads/info_legislativo/decretos/2012/010-2012.pdf).

Los períodos son de doce meses desde la fecha de adquisición; no son necesariamente ejercicios fiscales. No hay prorrateo mensual, bajas, revaluaciones, cambios retroactivos de política ni impuesto diferido. La comparación ISR usa el 25% como impacto estimado para el régimen sobre utilidades; no calcula una declaración ni acredita automáticamente la deducibilidad del gasto.

## Registrar y calcular

Complete:

- Nombre o descripción del activo.
- Número real de factura y proveedor. No se insertan datos ficticios.
- Fecha de adquisición, importe total y tipo de factura.
- Clasificación, salvamento y, opcionalmente, tasa contable propia.

Los importes admiten dos decimales y un máximo de Q 1,000,000,000,000,000. La tasa contable admite cero o valores entre 0.01% y 100%. Tasas que produzcan fechas fuera del rango admitido se rechazan. En terrenos use salvamento cero y tasa cero. El salvamento de un edificio debe ser inferior a la base de la construcción, excluido el terreno.

**Calcular y guardar** crea un cálculo nuevo. Si falla la validación se limpian los resultados y se deshabilita la exportación. Si el cálculo tiene éxito pero falla el guardado, se informa expresamente; aún puede exportarlo. No se confirma un guardado que no ocurrió.

## IVA y bases

- General con IVA acreditable: separa el 12% incluido en el total.
- General con IVA no acreditable: capitaliza ese IVA al costo.
- Pequeño contribuyente u operación exenta: conserva el total como costo, sin crédito de IVA.
- Edificio con terreno no desglosado: calcula construcción redondeada y obtiene terreno por diferencia para que ambos sumen el total exacto.

La interfaz diferencia costo neto total, terreno y base efectiva depreciable. La elección del tratamiento de IVA corresponde a las condiciones reales de la operación.

## Redondeo y conciliación por período

Se usa `decimal` y redondeo a centavos con `MidpointRounding.AwayFromZero`. El acumulado teórico de cada período se redondea y se limita al costo menos salvamento. La cuota es la diferencia entre acumulados consecutivos. Así, cuotas, acumulado y valor en libros siempre concilian.

Ejemplo: edificio de Q100.10 sin salvamento. Las cuotas distribuyen los centavos entre los veinte períodos y suman exactamente Q100.10.

Ejemplo: equipo con base Q10,000, salvamento Q1,000, tasa fiscal 33.33% y contable 50%:

| Período | Cuota fiscal | Cuota contable | Exceso contable | ISR adicional estimado |
|---|---:|---:|---:|---:|
| 1 | Q3,333.00 | Q5,000.00 | Q1,667.00 | Q416.75 |
| 2 | Q3,333.00 | Q4,000.00 | Q667.00 | Q166.75 |
| 3 | Q2,334.00 | Q0.00 | Q0.00 | Q0.00 |

La comparación utiliza cuotas reales, incluida la última cuota limitada por salvamento. Cuando termina una tabla, sus cuotas posteriores son cero. No se compensa ni se arrastra automáticamente el exceso de años anteriores. Sin tasa propia, las tablas coinciden.

La tasa 33.33% es literal, no un tercio exacto: sin salvamento puede quedar un remanente para un cuarto período. El programa no incrementa silenciosamente esa tasa para cerrar en tres años.

La partida de compra usa la fecha y el documento ingresados. La partida de depreciación usa la cuota contable y el cierre del período seleccionado. Los códigos de cuenta son un catálogo básico interno y deben adaptarse si el plan de cuentas de la entidad es diferente.

## Historial y formatos antiguos

La ruta activa aparece en Historial. Por defecto está bajo `Environment.SpecialFolder.LocalApplicationData`, en `DepreciadorGT/datos_depreciacion.json`. Defina `DEPRECIACION_DATA_DIR` para cambiar la carpeta. No depende del directorio desde el que se ejecute el programa.

Formato actual:

```json
{
  "Version": 2,
  "Activos": []
}
```

Cada activo conserva un identificador, fecha de cálculo, compra, desglose, bases, tasas, tabla fiscal y períodos con cuota contable, conciliación y partida. La versión de cálculo es `2`.

Para consultar, pulse Actualizar y seleccione un activo. Las pestañas muestran sus resultados guardados. La selección no rellena ni modifica el formulario de nueva compra. La identificación del resultado visible evita confundirlo con un formulario editado.

Para recuperar el historial anterior guardado en Documentos o los ejemplos de esta carpeta, use **Importar JSON…**. Se aceptan el documento actual, el arreglo antiguo de activos y el arreglo antiguo de filas. Se conserva el origen y una copia `.importacion-<id>.bak` junto al historial. Los activos con identificadores existentes no se vuelven a insertar.

Si el archivo antiguo está directamente en la ruta activa, el guardado queda bloqueado hasta usar **Migrar historial antiguo**, que conserva un respaldo `.migracion-<id>.bak`.

Las filas antiguas no permiten conocer factura, IVA, categoría, tasa, fecha original ni si la tabla estaba completa. Se preservan exactamente y se marcan como datos incompletos. El costo se reconstruye de la primera cuota y saldo, y el saldo final se conserva como referencia; no se certifica que ese saldo fuera el salvamento previsto. No se generan partidas ni conciliaciones con datos inventados. En una tabla sin fecha original, la fecha mostrada corresponde a su importación.

## Recuperación y concurrencia

El repositorio escribe un archivo temporal en la misma carpeta, fuerza su vaciado y lo reemplaza de forma atómica. El archivo `.bak` guarda la versión anterior. Un bloqueo de archivo serializa lecturas y escrituras entre instancias; tras cinco segundos de espera se informa del fallo de acceso. El archivo `.lock` puede permanecer después del cierre y no contiene datos contables.

Ante corrupción o versión desconocida, no se sobrescribe el historial. Para recuperar:

1. Cierre todas las instancias.
2. Conserve una copia del archivo problemático.
3. Copie un respaldo conocido como válido a la ruta activa.
4. Abra la aplicación y revise los registros.

Los respaldos locales no sustituyen una copia externa del directorio de datos. Si el sistema de archivos no admite el reemplazo atómico, el guardado falla y conserva el archivo anterior.

## Exportación

**Exportar a CSV** abre el selector de destino con confirmación de sobrescritura. Exporta el cálculo identificado en pantalla, con filas fiscales y contables por período. Las tablas antiguas dejan vacías las columnas contables desconocidas.

El archivo usa UTF-8, coma como separador y punto decimal independientemente del idioma del sistema. En una hoja de cálculo puede ser necesario seleccionar esos parámetros al importar. Se escapan comillas y saltos de línea y se neutralizan etiquetas que podrían interpretarse como fórmulas. La exportación no sustituye el JSON completo: no incluye todos los metadatos y partidas. Los terrenos no tienen tabla de depreciación para exportar.

## Desarrollo y distribución

Consulte [README.md](README.md) para comandos de pruebas, auditoría, publicación y Docker. Las pruebas usan rutas temporales y servicios inyectados; no escriben en los documentos del usuario. La publicación NativeAOT requiere herramientas nativas adicionales; no se prometen consumo de RAM, tamaño o latencia sin mediciones.
