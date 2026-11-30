# VidrioPC

Personaliza el aspecto de Windows 10/11 desde un solo programa: transparencia, efecto cristal, fondos de imagen y bordes de color para la **barra de tareas**, el **menú Inicio**, el **Explorador de archivos** y **todas las ventanas**.

Se queda en la bandeja del sistema (junto al reloj) y puede arrancar solo al encender el PC. No se inyecta en el Explorador ni en otros procesos: solo usa funciones públicas de Windows.

![Antes y después: el Explorador de archivos con efecto cristal](docs/antes-despues.png)

**[⬇ Descargar VidrioPC.exe](../../releases/latest)** · gratis · código abierto · sin instalación

## Capturas

| Menú Inicio con cristal y borde de color | Ajustes |
|---|---|
| ![Menú Inicio con efecto cristal y borde azul](docs/inicio.png) | ![Ventana de ajustes de VidrioPC](docs/ajustes.png) |

**Barra de tareas** con cristal y borde de color:

![Barra de tareas con efecto cristal y borde azul](docs/barra.png)

## Descarga

1. Ve a [Releases](../../releases) y descarga `VidrioPC.exe`.
2. Ábrelo. La primera vez se configura para iniciarse con Windows (se puede desactivar en *General*).
3. Para abrir los ajustes: doble clic en el icono de la bandeja, o vuelve a abrir `VidrioPC.exe`.

> Windows SmartScreen puede avisar porque el programa no está firmado. Si prefieres, compílalo tú mismo (ver abajo).

## Qué se puede ajustar

| Sección | Opciones |
|---|---|
| **Barra de tareas** | Opacidad, otra opacidad con una ventana maximizada, fondo, borde, efectos de Windows 10 (transparente, blur, acrílico) |
| **Menú Inicio** | Opacidad, fondo, borde |
| **Explorador** | Opacidad (también activo), Mica/Acrílico en el título, fondo, borde |
| **Ventanas** | Opacidad de la ventana activa y de las de fondo, fondo, borde, programas excluidos, opacidad por programa |
| **Estilo de ventanas** | Mica / Acrílico / Mica alternativo, extender el efecto a toda la ventana, título oscuro, esquinas, color del título y de su texto |
| **Sistema (Windows)** | Modo claro/oscuro, color de acento, acento en Inicio/barra/títulos, alineación de la barra, ocultarla, búsqueda, Vista de tareas, segundos en el reloj |
| **General** | Inicio con Windows, atajos de teclado, "solo bordes de color", restablecer |

Cada zona (barra, Inicio, Explorador, ventanas) puede tener de fondo:

- **Color sólido**
- **Imagen** (rellenar, estirar, centrar o mosaico)
- **Fondo de pantalla desenfocado**: efecto cristal, parecido a ExplorerBlurMica

…con una capa de color encima y un **borde de color** de 1 a 12 px.

## Atajos de teclado

| Atajo | Acción |
|---|---|
| `Ctrl + Alt + ↑` / `↓` | Más opaca / más transparente la ventana activa |
| `Ctrl + Alt + 0` | Volver la ventana activa a lo normal |
| `Ctrl + Alt + S` | Guardar la opacidad actual para ese programa |
| `Ctrl + Alt + P` | Pausar / reanudar |

## Limitaciones

- En Windows 11 la transparencia de la barra de tareas se hace con opacidad, así que los iconos también se aclaran un poco. Una barra 100 % transparente con iconos sólidos solo se consigue inyectándose en el Explorador (como hace TranslucentTB).
- El contenido del menú Inicio no se puede rediseñar sin inyección (como hace Windhawk).
- Los colores de borde y título usan funciones de Windows 11; en Windows 10 no tienen efecto.
- "Extender el efecto a toda la ventana" se ve bien en algunas apps y raro en otras.

## Compilar

No hace falta instalar nada: usa el compilador de C# que ya trae Windows (.NET Framework 4).

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Genera `VidrioPC.exe` en la misma carpeta. El código está en `src/`.

La configuración se guarda en `%APPDATA%\VidrioPC\config.ini`.

## Licencia

[MIT](LICENSE)
