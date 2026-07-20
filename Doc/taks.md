# Tareas - Servidor Spotify Casero (C# / HttpListener / Consola)

Version adaptada del proyecto original en Python a C#, usando `HttpListener` como servidor HTTP dentro de una aplicacion de consola, con arquitectura MVC.

## Sustitucion de dependencias (Python -> C#)

| Original (Python) | Uso | Reemplazo en C# (NuGet) |
|---|---|---|
| mutagen | Leer metadata y duracion de MP3 | TagLibSharp |
| ffmpeg (CLI) | Conversion de audio, extraccion de portadas | Xabe.FFmpeg (wrapper sobre el binario ffmpeg) |
| yt-dlp (CLI) | Descargar audio desde YouTube | YoutubeExplode (libreria pura, no requiere binario externo) |
| json nativo de Python | Serializar/deserializar JSON | System.Text.Json (incluido en .NET, no requiere paquete) |
| ThreadingHTTPServer | Servidor HTTP multi-cliente | HttpListener + Task.Run por cada request |

Nota: Xabe.FFmpeg sigue necesitando el binario `ffmpeg` instalado en el sistema (`pacman -S ffmpeg`), a menos que uses el paquete adicional `Xabe.FFmpeg.Downloader` para descargarlo automaticamente en tiempo de ejecucion.

## Arquitectura MVC del proyecto

```
ServidorSpotifyCasero/
├── Program.cs                  # Punto de entrada, arranca HttpListener y el Router
├── Config/
│   └── AppConfig.cs            # Constantes: rutas, host, puerto, extensiones permitidas
├── Controllers/
│   ├── Router.cs                # Dispatcher: decide que controller atiende cada ruta
│   ├── SongsController.cs      # GET / , GET /metadata/{cancion}
│   ├── StreamController.cs     # GET /play/{cancion}
│   ├── ThumbController.cs      # GET /thumb/{cancion}
│   └── DownloadController.cs   # POST /descargar , GET /estado-descarga/{id}
├── Services/
│   ├── SecurityService.cs      # Validacion de rutas seguras (equivalente a SafeMediaPath)
│   ├── MediaService.cs         # Listado de canciones y lectura de metadata (TagLibSharp)
│   ├── ThumbService.cs         # Generacion/lectura de miniaturas
│   └── DownloadService.cs      # Descarga con YoutubeExplode + conversion con Xabe.FFmpeg
├── Models/
│   ├── Song.cs                 # Representa una cancion (nombre, duracion, artista, etc.)
│   └── DownloadStatus.cs       # Estado de una tarea de descarga (id, porcentaje, estado)
├── Views/
│   ├── IndexView.html          # Plantilla de la galeria
│   ├── style.css
│   └── app.js
├── media/
│   └── .thumbs/
└── downloads/
```

Correspondencia con el patron MVC:
- Model: `Models/` (datos), tambien parte de `Services/` actua como capa de acceso a datos/logica de negocio
- View: `Views/` (HTML, CSS, JS servidos al cliente)
- Controller: `Controllers/` (reciben el `HttpListenerContext`, llaman a un Service, arman la respuesta)

Convencion de prioridad usada abajo: ALTA, MEDIA, BAJA.

---

## Fase 1 - Fundamentos (ALTA)

### Tarea 1: Inicializacion del proyecto

Objetivo: dejar el proyecto de consola creado, con dependencias instaladas y estructura de carpetas lista.

Archivos afectados: `ServidorSpotifyCasero.csproj`, estructura completa de carpetas (sin codigo funcional aun)

Pasos:
1. Crear el proyecto de consola:
   ```
   dotnet new console -n ServidorSpotifyCasero
   cd ServidorSpotifyCasero
   ```
2. Instalar los paquetes NuGet necesarios:
   ```
   dotnet add package TagLibSharp
   dotnet add package Xabe.FFmpeg
   dotnet add package YoutubeExplode
   ```
3. Verificar que `ffmpeg` este instalado a nivel de sistema (Xabe.FFmpeg lo necesita):
   ```
   pacman -S ffmpeg
   ffmpeg -version
   ```
4. Crear la estructura de carpetas:
   ```
   mkdir Config Controllers Services Models Views media downloads
   mkdir media/.thumbs
   ```
5. Confirmar que compila sin errores:
   ```
   dotnet build
   ```

Depende de: nada

Criterio de aceptacion: `dotnet build` termina sin errores y todas las carpetas listadas existen.

---

### Tarea 2: Configuracion global (AppConfig)

Objetivo: centralizar constantes del proyecto en una sola clase estatica.

Archivos afectados: `Config/AppConfig.cs`

Funcion/clase principal: `AppConfig` (clase estatica, sin metodos, solo propiedades)

Ejemplo corto:
```csharp
public static class AppConfig
{
    public static readonly string MediaFolder = Path.Combine(AppContext.BaseDirectory, "media");
    public static readonly string ThumbsFolder = Path.Combine(MediaFolder, ".thumbs");
    public static readonly string DownloadsFolder = Path.Combine(AppContext.BaseDirectory, "downloads");

    public const string Prefix = "http://localhost:8000/";

    public static readonly HashSet<string> AllowedExtensions = new() { ".mp3", ".wav", ".m4a" };

    public const int ChunkSize = 64 * 1024;
}
```

Depende de: Tarea 1

Criterio de aceptacion: desde `Program.cs` puedes hacer `Console.WriteLine(AppConfig.MediaFolder)` y ver la ruta impresa correctamente.

---

### Tarea 3: Servicio de seguridad (SecurityService)

Objetivo: evitar path traversal antes de tocar cualquier endpoint que lea archivos del disco.

Archivos afectados: `Services/SecurityService.cs`

Funcion principal: `SecurityService.GetSafePath(string fileName)`

Pasos:
1. Decodificar el nombre recibido con `Uri.UnescapeDataString`.
2. Resolver la ruta completa contra `AppConfig.MediaFolder` con `Path.GetFullPath`.
3. Confirmar que la ruta resuelta siga empezando por `MediaFolder` (evita `../../`).
4. Validar que la extension este en `AppConfig.AllowedExtensions`.
5. Lanzar `UnauthorizedAccessException` si algo falla.

Ejemplo corto:
```csharp
public static class SecurityService
{
    public static string GetSafePath(string fileName)
    {
        var decoded = Uri.UnescapeDataString(fileName);
        var fullPath = Path.GetFullPath(Path.Combine(AppConfig.MediaFolder, decoded));
        var baseFolder = Path.GetFullPath(AppConfig.MediaFolder);

        if (!fullPath.StartsWith(baseFolder, StringComparison.Ordinal))
            throw new UnauthorizedAccessException("Ruta no permitida");

        if (!AppConfig.AllowedExtensions.Contains(Path.GetExtension(fullPath)))
            throw new UnauthorizedAccessException("Extension no permitida");

        return fullPath;
    }
}
```

Depende de: Tarea 2

Criterio de aceptacion: probar con `"cancion.mp3"` (debe pasar) y con `"../../Program.cs"` (debe lanzar excepcion).

---

### Tarea 4: Esqueleto del servidor HTTP y Router

Objetivo: levantar `HttpListener` funcionando y con un dispatcher basico de rutas.

Archivos afectados: `Program.cs`, `Controllers/Router.cs`

Funcion principal: `Router.Dispatch(HttpListenerContext context)`

Pasos:
1. En `Program.cs`, crear el listener y el ciclo principal:
   ```csharp
   var listener = new HttpListener();
   listener.Prefixes.Add(AppConfig.Prefix);
   listener.Start();
   Console.WriteLine($"Servidor corriendo en {AppConfig.Prefix}");

   while (true)
   {
       var context = listener.GetContext();
       _ = Task.Run(() => Router.Dispatch(context));
   }
   ```
2. En `Router.cs`, crear el dispatcher que revisa `context.Request.Url.AbsolutePath` y delega al controller correspondiente:
   ```csharp
   public static class Router
   {
       public static void Dispatch(HttpListenerContext context)
       {
           var path = context.Request.Url.AbsolutePath;

           if (path == "/" )
               SongsController.HandleIndex(context);
           else if (path.StartsWith("/play/"))
               StreamController.HandlePlay(context);
           else
               NotFound(context);
       }

       private static void NotFound(HttpListenerContext context)
       {
           context.Response.StatusCode = 404;
           context.Response.Close();
       }
   }
   ```

Nota importante: `Task.Run` por cada request es el equivalente al `ThreadingHTTPServer` de Python, cada peticion se procesa en su propio hilo sin bloquear a las demas.

Depende de: Tarea 2

Criterio de aceptacion: `dotnet run` levanta el servidor y `curl http://localhost:8000/` responde algo (aunque sea 404 por ahora).

---

## Fase 2 - Backend: endpoints core (MEDIA)

### Tarea 5: Endpoint GET /play/{cancion} (streaming con Range)

Objetivo: reproducir audio real con soporte de adelantar/atrasar (scrubbing).

Archivos afectados: `Controllers/StreamController.cs`

Funcion principal: `StreamController.HandlePlay(HttpListenerContext context)`

Pasos:
1. Extraer el nombre de archivo de la URL y resolverlo con `SecurityService.GetSafePath`.
2. Si no existe, responder 404.
3. Leer el header `Range` de la request: `context.Request.Headers["Range"]`.
4. Si no hay header Range, responder 200 con el archivo completo, escrito por bloques (`AppConfig.ChunkSize`).
5. Si hay header Range, parsear `bytes=inicio-fin`, responder 206 con los headers `Content-Range` y `Accept-Ranges: bytes`.
6. Usar `FileStream` con `Seek()` para leer solo el rango pedido, nunca cargar el archivo completo en memoria.

Ejemplo corto (idea del flujo, no el archivo completo):
```csharp
context.Response.StatusCode = 206;
context.Response.AddHeader("Accept-Ranges", "bytes");
context.Response.AddHeader("Content-Range", $"bytes {start}-{end}/{fileLength}");
context.Response.ContentType = "audio/mpeg";
```

Depende de: Tarea 3, Tarea 4

Criterio de aceptacion: `curl -H "Range: bytes=0-1023" -i http://localhost:8000/play/algo.mp3` responde 206 con 1024 bytes; sin el header responde 200 con el archivo completo.

---

### Tarea 6: Endpoint GET / (listado de canciones)

Objetivo: mostrar la galeria de canciones disponibles.

Archivos afectados: `Controllers/SongsController.cs`, `Services/MediaService.cs`, `Views/IndexView.html`

Funciones principales: `MediaService.ListSongs()`, `SongsController.HandleIndex(HttpListenerContext context)`

Pasos:
1. En `MediaService.ListSongs()`, recorrer `AppConfig.MediaFolder` buscando archivos con extension permitida.
2. Para cada archivo, generar un objeto `Song` (ver Tarea 7 para llenar metadata completa).
3. En `SongsController.HandleIndex`, cargar `Views/IndexView.html`, reemplazar un marcador de posicion (ej: `{{SONGS}}`) por el HTML generado de las tarjetas.
4. Responder con `Content-Type: text/html`.

Ejemplo corto:
```csharp
public static List<Song> ListSongs()
{
    return Directory.GetFiles(AppConfig.MediaFolder)
        .Where(f => AppConfig.AllowedExtensions.Contains(Path.GetExtension(f)))
        .Select(f => new Song { FileName = Path.GetFileName(f) })
        .ToList();
}
```

Depende de: Tarea 4

Criterio de aceptacion: abrir `http://localhost:8000/` en el navegador muestra la lista de canciones.

---

### Tarea 7: Endpoint GET /metadata/{cancion} (TagLibSharp)

Objetivo: exponer metadata en JSON para que el frontend la consuma.

Archivos afectados: `Controllers/SongsController.cs`, `Services/MediaService.cs`, `Models/Song.cs`

Funcion principal: `MediaService.GetMetadata(string path)`

Pasos:
1. Definir el modelo `Song` con las propiedades: `FileName`, `DurationSeconds`, `Artist`, `SizeMb`, `DownloadDate`.
2. Usar TagLibSharp para leer duracion y tags:
   ```csharp
   using var file = TagLib.File.Create(path);
   var duracion = file.Properties.Duration.TotalSeconds;
   var artista = file.Tag.FirstPerformer ?? "Desconocido";
   ```
3. Calcular tamano con `new FileInfo(path).Length / (1024.0 * 1024.0)`.
4. Serializar con `System.Text.Json.JsonSerializer.Serialize(song)`.
5. Responder 404 si el archivo no existe.

Depende de: Tarea 3, Tarea 6

Criterio de aceptacion: `curl http://localhost:8000/metadata/algo.mp3` devuelve el JSON con los campos esperados.

---

### Tarea 8: Endpoint GET /thumb/{cancion} (miniaturas)

Objetivo: servir portadas para las tarjetas de la galeria.

Archivos afectados: `Controllers/ThumbController.cs`, `Services/ThumbService.cs`

Funcion principal: `ThumbService.GetOrCreateThumbnail(string songPath)`

Pasos:
1. Revisar primero si ya existe una miniatura en `AppConfig.ThumbsFolder` (cache).
2. Si no existe, intentar extraer la portada embebida en el MP3 con TagLibSharp:
   ```csharp
   using var file = TagLib.File.Create(songPath);
   var picture = file.Tag.Pictures.FirstOrDefault();
   ```
3. Si el MP3 no tiene portada embebida, generar una imagen placeholder con Xabe.FFmpeg (por ejemplo una forma de onda) o usar una imagen generica fija.
4. Guardar el resultado en `ThumbsFolder` para no repetir el trabajo la proxima vez.
5. Responder con `Content-Type: image/jpeg`.

Depende de: Tarea 3, Tarea 6

Criterio de aceptacion: la primera peticion genera el archivo en `.thumbs/`, la segunda lo sirve directo del cache.

---

## Fase 3 - Backend: descargas de YouTube (MEDIA)

### Tarea 9: Modelo y almacenamiento de estado de descargas

Objetivo: trackear tareas de descarga en progreso sin bloquear el servidor.

Archivos afectados: `Models/DownloadStatus.cs`, `Services/DownloadService.cs`

Funcion/estructura principal: `DownloadService.Tasks` (diccionario en memoria)

Pasos:
1. Definir el modelo:
   ```csharp
   public class DownloadStatus
   {
       public string TaskId { get; set; }
       public string State { get; set; } // "descargando", "convirtiendo", "completado", "error"
       public int Percentage { get; set; }
       public string SongName { get; set; }
       public string Error { get; set; }
   }
   ```
2. Usar un `ConcurrentDictionary<string, DownloadStatus>` como registro compartido entre hilos. A diferencia de Python, no hace falta un archivo JSON externo para esto porque el proceso de C# corre en memoria compartida entre todos los hilos.
   ```csharp
   public static readonly ConcurrentDictionary<string, DownloadStatus> Tasks = new();
   ```

Depende de: Tarea 1

Criterio de aceptacion: puedes escribir y leer un estado de prueba desde dos hilos distintos sin errores de concurrencia (probar con `Tasks.TryAdd` y `Tasks.TryGetValue`).

---

### Tarea 10: Endpoint POST /descargar (YoutubeExplode + Xabe.FFmpeg)

Objetivo: disparar una descarga de YouTube sin bloquear el servidor.

Archivos afectados: `Controllers/DownloadController.cs`, `Services/DownloadService.cs`

Funcion principal: `DownloadService.ProcessDownloadAsync(string url, string taskId)`

Pasos:
1. Parsear el body JSON de la request para obtener la URL.
2. Generar un `taskId` con `Guid.NewGuid().ToString()`.
3. Registrar estado inicial en `DownloadService.Tasks` ("descargando", 0).
4. Lanzar el trabajo en segundo plano sin esperar el resultado:
   ```csharp
   _ = Task.Run(() => DownloadService.ProcessDownloadAsync(url, taskId));
   ```
5. Dentro de `ProcessDownloadAsync`, usar YoutubeExplode para obtener el stream de audio:
   ```csharp
   var youtube = new YoutubeClient();
   var streamManifest = await youtube.Videos.Streams.GetManifestAsync(url);
   var audioStream = streamManifest.GetAudioOnlyStreams().GetWithHighestBitrate();
   await youtube.Videos.Streams.DownloadAsync(audioStream, rutaTemporal);
   ```
6. Actualizar estado a "convirtiendo" y usar Xabe.FFmpeg para convertir a MP3:
   ```csharp
   await FFmpeg.Conversions.New()
       .AddParameter($"-i {rutaTemporal} -vn -ar 44100 -ac 2 -b:a 192k {rutaFinal}")
       .Start();
   ```
7. Mover el archivo final a `AppConfig.MediaFolder` y marcar estado "completado".
8. Capturar excepciones con try/catch y guardar el mensaje en `Error`, estado "error".
9. El controller responde de inmediato con codigo 202 y el `taskId`, sin esperar a que termine la descarga.

Depende de: Tarea 9

Criterio de aceptacion: al hacer el POST, la respuesta llega de inmediato (no espera la descarga completa), y el estado en `DownloadService.Tasks` va cambiando con el tiempo.

---

### Tarea 11: Endpoint GET /estado-descarga/{id}

Objetivo: permitir que el frontend consulte el progreso mediante polling.

Archivos afectados: `Controllers/DownloadController.cs`

Funcion principal: `DownloadController.HandleStatus(HttpListenerContext context, string taskId)`

Pasos:
1. Buscar el `taskId` en `DownloadService.Tasks` con `TryGetValue`.
2. Si existe, responder 200 con el estado serializado en JSON.
3. Si no existe, responder 404.

Depende de: Tarea 9, Tarea 10

Criterio de aceptacion: al hacer polling cada segundo durante una descarga real, el porcentaje avanza hasta "completado".

---

## Fase 4 - Frontend / Views (MEDIA / BAJA)

### Tarea 12: Vista de galeria (IndexView.html + style.css)

Objetivo: interfaz visual tipo Spotify, mobile-first.

Archivos afectados: `Views/IndexView.html`, `Views/style.css`

Pasos:
1. Crear grid responsive con CSS Grid (2 columnas en mobile, 6 en desktop).
2. Cada tarjeta: miniatura (`/thumb/...`), nombre, duracion.
3. Header con boton de refresco.
4. Contenedor fijo abajo para el reproductor.
5. En `SongsController.HandleIndex`, leer el archivo `.html` con `File.ReadAllText` y reemplazar el marcador de posicion con las tarjetas generadas.

Depende de: Tarea 6, Tarea 8

Criterio de aceptacion: la galeria se ve correctamente tanto en el navegador del celular como en desktop.

---

### Tarea 13: Reproductor HTML5 (app.js)

Objetivo: reproduccion con controles usables.

Archivos afectados: `Views/IndexView.html`, `Views/app.js`

Pasos:
1. Elemento `<audio>` con `src` dinamico apuntando a `/play/{cancion}`.
2. Click en una tarjeta cambia el `src` y reproduce.
3. Mostrar nombre de la cancion actual y barra de progreso.
4. Atajos de teclado: espacio (play/pause), flechas (adelantar/atrasar).

Depende de: Tarea 5, Tarea 12

Criterio de aceptacion: se puede reproducir, pausar y adelantar con teclado sin que se recargue la cancion completa.

---

### Tarea 14: Formulario de descarga (app.js)

Objetivo: descargar canciones nuevas desde la interfaz.

Archivos afectados: `Views/IndexView.html`, `Views/app.js`

Pasos:
1. Formulario con input de URL de YouTube.
2. `fetch` con metodo POST a `/descargar` al enviar el formulario.
3. Ciclo de polling cada segundo a `/estado-descarga/{taskId}`, actualizando una barra de progreso.
4. Al recibir estado "completado", refrescar la galeria.
5. Mostrar mensaje de error si el estado es "error".

Depende de: Tarea 10, Tarea 11, Tarea 12

Criterio de aceptacion: pegar una URL real de YouTube termina con la cancion nueva apareciendo en la galeria, sin recargar la pagina manualmente.

---

## Fase 5 - Validacion y cierre (BAJA)

### Tarea 15: Pruebas de concurrencia y casos borde

Objetivo: confirmar que el servidor aguanta uso real con varios clientes en red local.

Archivos afectados: ninguno (pruebas manuales)

Pasos:
1. Un cliente reproduciendo mientras otro descarga al mismo tiempo.
2. Adelantar/atrasar varias veces seguidas (verificar requests Range).
3. Enviar una URL invalida a `/descargar` y confirmar respuesta de error controlada, sin que el proceso se caiga.
4. Probar `/metadata` y `/play` con un archivo inexistente o corrupto.
5. Medir el tiempo de una descarga y conversion tipica.

Depende de: Fases 2, 3 y 4 completas

Criterio de aceptacion: ningun caso de estos tumba el servidor ni deja hilos colgados.

---

### Tarea 16: Documentacion final

Objetivo: dejar registrado como compilar, ejecutar y usar el servidor.

Archivos afectados: `README.md`

Pasos:
1. Instrucciones de instalacion (resumen de la Tarea 1).
2. Tabla de endpoints con metodo, ruta y ejemplo de respuesta.
3. Como obtener la IP local para conectar otros dispositivos en la red.
4. Notas de limitaciones (dependencia del binario ffmpeg, uso de memoria, clientes concurrentes recomendados).

Depende de: todas las anteriores

Criterio de aceptacion: alguien que no seas vos podria compilar y levantar el servidor siguiendo solo el README.

---

## Orden recomendado de ejecucion

```
1 -> 2 -> 3 -> 4 -> 5 -> 6 -> 7 -> 8 -> 9 -> 10 -> 11 -> 12 -> 13 -> 14 -> 15 -> 16
```

Las tareas 5 a 8 (endpoints de lectura) y 9 a 11 (descargas) son dos ramas relativamente independientes entre si. El orden de dependencias interno de cada rama si es importante.


