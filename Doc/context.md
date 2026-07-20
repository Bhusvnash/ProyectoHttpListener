

## Placeholders del Backend

Los marcadores `{{...}}` deben ser reemplazados por el servidor C# **antes** de servir el HTML al cliente.  
Método recomendado: `File.ReadAllText("Views/...").Replace("{{PLACEHOLDER}}", valor)`.

---

### `Views/index.html`

| Placeholder | Tipo C# | Descripción | Quién lo resuelve |
|---|---|---|---|
| `{{TOTAL_SONGS}}` | `int` | Total de canciones en `media/` | `MediaService.ListSongs().Count` → `SongsController` |
| `{{STORAGE_USED}}` | `string` | GB usados (ej: `"39.2"`) | `MediaService.GetStorageUsedGb()` → `SongsController` |
| `{{STORAGE_PCT}}` | `int` | % de almacenamiento usado, para ancho de barra CSS | `(usedBytes * 100 / totalBytes)` → `SongsController` |
| `{{CLIENTS_CONNECTED}}` | `int` | Clientes HTTP activos en este momento | Contador global en `Router` o `Program.cs` |
| `{{SERVER_IP}}` | `string` | IP local + puerto (ej: `"192.168.1.100:8000"`) | `AppConfig.Prefix` o `Dns.GetHostEntry(...)` |
| `{{SONGS}}` | `string` (HTML) | Bloque de tarjetas `<article class="song-card">` por cada canción | `SongsController.HandleIndex()` → genera con `MediaService.ListSongs()` |

#### Estructura HTML de cada tarjeta dentro de `{{SONGS}}` (la genera el servidor):

```html
<article class="song-card"
         id="card-{SAFE_NAME}"
         data-src="/play/{FILENAME}"
         data-title="{TITLE}"
         data-artist="{ARTIST}"
         data-duration="{DURATION}"
         role="button" tabindex="0"
         aria-label="Reproducir {TITLE} de {ARTIST}">
  <div class="song-card-thumb">
    <img src="/thumb/{SAFE_NAME}" alt="Portada de {TITLE}" loading="lazy" />
    <div class="song-card-play-overlay" aria-hidden="true">
      <div class="play-circle"><!-- icono SVG play --></div>
    </div>
  </div>
  <div class="song-card-body">
    <p class="song-card-title">{TITLE}</p>
    <p class="song-card-artist">{ARTIST}</p>
    <div class="song-card-footer">
      <span class="song-card-duration">{DURATION}</span>
      <button class="song-card-menu-btn" aria-label="Opciones de {TITLE}">···</button>
    </div>
  </div>
</article>
```

> **Variables internas de la tarjeta**
> - `{SAFE_NAME}` → nombre del archivo sin extensión, URL-safe (ej: `nemure`)
> - `{FILENAME}` → nombre del archivo con extensión (ej: `Nemure.mp3`)
> - `{TITLE}` → `Song.FileName` sin extensión o `Song.Title` de los tags ID3
> - `{ARTIST}` → `Song.Artist` (TagLibSharp: `file.Tag.FirstPerformer ?? "Desconocido"`)
> - `{DURATION}` → `Song.DurationFormatted` (ej: `"5:30"`)

---

### `Views/descargas.html`

| Placeholder | Tipo C# | Descripción | Quién lo resuelve |
|---|---|---|---|
| `{{TOTAL_SONGS}}` | `int` | Total de canciones (sidebar comparte la misma info) | `MediaService.ListSongs().Count` → `DownloadController` |
| `{{STORAGE_USED}}` | `string` | GB usados | `MediaService.GetStorageUsedGb()` → `DownloadController` |
| `{{STORAGE_PCT}}` | `int` | % almacenamiento para barra CSS | Calculado igual → `DownloadController` |
| `{{SERVER_IP}}` | `string` | IP local del servidor | `AppConfig.Prefix` → `DownloadController` |

> **Nota:** Los datos del panel derecho (descargas activas, historial) se obtienen vía
> JavaScript haciendo polling a `GET /estado-descarga/{id}`. **No son placeholders HTML estáticos.**

---

### `Views/Errors/500.html`

| Placeholder | Tipo C# | Descripción | Quién lo resuelve |
|---|---|---|---|
| `{{ERROR_MESSAGE}}` | `string` | Mensaje de la excepción capturada | `ex.Message` en el `try/catch` de `Router.Dispatch()` |

---

### `Views/Errors/404.html`

| Placeholder | Tipo C# | Descripción | Quién lo resuelve |
|---|---|---|---|
| `{{REQUEST_PATH}}` | `string` | Ruta HTTP solicitada que no existe | `context.Request.Url.AbsolutePath` en `Router.NotFound()` |

---

### Ejemplo de reemplazo en C# (`SongsController.cs`)

```csharp
// Leer plantilla desde disco
string template = File.ReadAllText(
    Path.Combine(AppContext.BaseDirectory, "Views", "index.html"));

// Obtener datos
var songs  = MediaService.ListSongs();
long used  = MediaService.GetStorageUsedBytes();
long total = 40L * 1024 * 1024 * 1024; // 40 GB
int  pct   = (int)(used * 100 / total);

// Reemplazar todos los placeholders
string html = template
    .Replace("{{TOTAL_SONGS}}",       songs.Count.ToString())
    .Replace("{{STORAGE_USED}}",      (used / 1e9).ToString("F1"))
    .Replace("{{STORAGE_PCT}}",       pct.ToString())
    .Replace("{{CLIENTS_CONNECTED}}", Router.ActiveClients.ToString())
    .Replace("{{SERVER_IP}}",         AppConfig.Prefix.TrimEnd('/'))
    .Replace("{{SONGS}}",             BuildSongCards(songs));

// Enviar respuesta
byte[] buffer = Encoding.UTF8.GetBytes(html);
context.Response.ContentType     = "text/html; charset=utf-8";
context.Response.ContentLength64 = buffer.Length;
context.Response.StatusCode      = 200;
await context.Response.OutputStream.WriteAsync(buffer);
context.Response.Close();
```

---

### Resumen rápido de todos los placeholders

| Placeholder | `index.html` | `descargas.html` | `500.html` | `404.html` |
|---|:---:|:---:|:---:|:---:|
| `{{TOTAL_SONGS}}` | ✅ | ✅ | ❌ | ❌ |
| `{{STORAGE_USED}}` | ✅ | ✅ | ❌ | ❌ |
| `{{STORAGE_PCT}}` | ✅ | ✅ | ❌ | ❌ |
| `{{CLIENTS_CONNECTED}}` | ✅ | ❌ | ❌ | ❌ |
| `{{SERVER_IP}}` | ✅ | ✅ | ❌ | ❌ |
| `{{SONGS}}` | ✅ | ❌ | ❌ | ❌ |
| `{{ERROR_MESSAGE}}` | ❌ | ❌ | ✅ | ❌ |
| `{{REQUEST_PATH}}` | ❌ | ❌ | ❌ | ✅ |
