# Servidor Spotify Casero en Termux/Python

**Objetivo:** Crear un servidor de streaming de música en un Moto E21 que permita reproducir canciones descargadas desde YouTube en múltiples dispositivos conectados a la misma red local (sin internet).

---

## 1. Resumen de la idea

### Problema que resuelve
- Quieres escuchar música sin descargarla en cada dispositivo
- No quieres depender de una conexión a internet
- Quieres almacenar ~6,600 canciones en 40 GB
- Máximo 2 clientes simultáneos (tu teléfono + alguien más)

### Solución
Un servidor HTTP corriendo en Termux (Moto E21) que:
1. **Descarga** videos de YouTube usando `yt-dlp`
2. **Convierte** a MP3 con `ffmpeg`
3. **Sirve** las canciones por HTTP con streaming (soporte Range)
4. **Permite reproducir** desde cualquier navegador en la red local

### Ventajas
- ✅ Todo en local network (sin internet después del setup)
- ✅ Interfaz tipo Spotify (miniaturas, lista, reproductor)
- ✅ Bajo consumo de RAM (4 GB del Moto E21 aguanta)
- ✅ Reutilizas conocimientos de HTTP, sockets, enrutamiento

---

## 2. Requerimientos técnicos

### Hardware
- **Servidor:** Moto E21 (4 GB RAM, 40 GB almacenamiento para música)
- **Clientes:** Cualquier dispositivo con navegador (teléfono, laptop, tablet)
- **Red:** Router WiFi local

### Software en el servidor (Termux)
```
- Python 3.8+
- yt-dlp (descarga de YouTube)
- ffmpeg (conversión video → MP3)
- mutagen (lectura de metadatos MP3)
```

### Instalación en Termux
```bash
pkg update
pkg install python ffmpeg
pip install yt-dlp mutagen

# Crear carpetas
mkdir -p ~/server/media
mkdir -p ~/server/downloads
```

---

## 3. Arquitectura del sistema

### Diagrama de flujo
```
┌─────────────────────────────────────────────────────────────┐
│                      CLIENTE (Navegador)                     │
│  - Lista de canciones con miniaturas                         │
│  - Reproductor HTML5 <audio>                                 │
│  - Formulario para descargar nuevas canciones                │
└──────────────────────────┬──────────────────────────────────┘
                           │ HTTP (local network)
                           │
┌──────────────────────────▼──────────────────────────────────┐
│               SERVIDOR PYTHON (Termux)                       │
│                                                              │
│  HttpListener en puerto 8000:                                │
│  ├─ GET /                       → HTML con lista (galería)   │
│  ├─ GET /play/{cancion.mp3}     → Sirve archivo con Range    │
│  ├─ GET /thumb/{cancion}        → Miniatura (jpg/png)        │
│  ├─ GET /metadata/{cancion}     → Info (duracion, artista)   │
│  ├─ POST /descargar             → Descarga desde YouTube     │
│  └─ GET /estado-descarga        → Estado actual (%)          │
│                                                              │
└──────────────────────────┬──────────────────────────────────┘
                           │
        ┌──────────────────┼──────────────────┐
        │                  │                  │
┌───────▼────────┐ ┌──────▼──────┐ ┌────────▼────────┐
│  yt-dlp        │ │   ffmpeg    │ │  Almacenamiento │
│  (descarga)    │ │ (conversión) │ │  (40 GB MP3)    │
└────────────────┘ └─────────────┘ └─────────────────┘
```

---

## 4. Especificación de endpoints

### GET /
**Propósito:** Mostrar galería de canciones

**Respuesta:** HTML con:
- Grid responsive de tarjetas (6 columnas en PC, 2 en mobile)
- Cada tarjeta:
  - Miniatura (imagen del video de YouTube, o icono genérico)
  - Nombre de la canción
  - Duración
  - Artista (si está en los metadatos)
  - Click → reproduce la canción

**Código de estado:** 200

---

### GET /play/{nombre_cancion.mp3}
**Propósito:** Servir el archivo de audio para reproducción

**Parámetros:** `nombre_cancion.mp3` (URL-encoded)

**Headers de respuesta:**
```
Content-Type: audio/mpeg
Content-Length: [tamaño en bytes]
Accept-Ranges: bytes
```

**Soporte de Range:** ✅ Obligatorio
- Permite adelantar/atrasar en la canción
- Implementar: si llega header `Range: bytes=START-END`, responder con 206 Partial Content

**Código de estado:**
- 200 (canción completa)
- 206 (rango parcial)
- 404 (archivo no encontrado)

---

### GET /thumb/{nombre_cancion}
**Propósito:** Servir miniatura de la canción

**Respuesta:** Imagen JPG/PNG (si existe)

**Lógica:**
1. Si la canción tiene miniatura descargada → servir
2. Si no → generar con `ffmpeg` (captura el segundo 2 del video original)
3. Si no hay video → responder con 404 o placeholder genérico

**Caché:** Guardar miniaturas en `~/server/media/.thumbs/`

**Código de estado:** 200 / 404

---

### GET /metadata/{nombre_cancion}
**Propósito:** Devolver metadatos en JSON

**Respuesta JSON:**
```json
{
  "nombre": "Creepy Nuts Nemure",
  "duracion_segundos": 330,
  "duracion_formato": "5:30",
  "artista": "Creepy Nuts",
  "tamaño_mb": 6.5,
  "fecha_descarga": "2024-01-15"
}
```

**Nota:** Leer con `mutagen` (Python: `from mutagen.mp3 import MP3`)

**Código de estado:** 200 / 404

---

### POST /descargar
**Propósito:** Descargar nuevo video de YouTube

**Body (JSON o form):**
```json
{
  "url": "https://www.youtube.com/watch?v=...",
  "calidad": "128"  // opcional, default 192 kbps
}
```

**Respuesta inmediata (JSON):**
```json
{
  "estado": "descargando",
  "task_id": "uuid_unico",
  "porcentaje": 0
}
```

**Lógica:**
1. Validar que sea URL de YouTube
2. Lanzar `yt-dlp` en un thread/subprocess aparte (NO bloquear)
3. Convertir a MP3 con `ffmpeg`
4. Guardar en `~/server/media/`
5. Retornar task_id para que el cliente pueda consultar estado

**Código de estado:** 202 (Accepted)

---

### GET /estado-descarga/{task_id}
**Propósito:** Consultar progreso de descarga

**Respuesta JSON:**
```json
{
  "task_id": "uuid_unico",
  "estado": "convirtiendo",  // "descargando" / "convirtiendo" / "completado" / "error"
  "porcentaje": 75,
  "nombre_cancion": "Cancion - Artista.mp3",
  "error": null  // null si no hay error, string si hay
}
```

**Código de estado:** 200 / 404

---

## 5. Frontend (interfaz HTML)

### Tecnologías
- HTML5 semántico
- CSS Grid/Flexbox (responsive: mobile-first)
- JavaScript vanilla (fetch API)
- `<audio controls>` nativo del navegador

### Vistas necesarias

#### 5.1 Vista principal: Galería de canciones
```
┌────────────────────────────────────┐
│  Mi Música       [🔄]              │  ← Header con botón refresh
├────────────────────────────────────┤
│                                    │
│  ┌──────┐  ┌──────┐  ┌──────┐     │
│  │ [img]│  │ [img]│  │ [img]│     │  ← Grid 2-6 columnas
│  │ Song │  │ Song │  │ Song │     │     (responsive)
│  │ 5:30 │  │ 4:15 │  │ 3:45 │     │
│  └──────┘  └──────┘  └──────┘     │
│                                    │
│  ┌──────┐  ┌──────┐  ┌──────┐     │
│  │ [img]│  │ [img]│  │ [img]│     │
│  │ Song │  │ Song │  │ Song │     │
│  │ 5:30 │  │ 4:15 │  │ 3:45 │     │
│  └──────┘  └──────┘  └──────┘     │
│                                    │
└────────────────────────────────────┘

┌────────────────────────────────────┐
│ ▶ Ahora reproduciendo: Cancion     │  ← Info de reproductor
│ [═════════●═════════] 2:45 / 5:30  │
│ ⏮ ⏯ ⏭ 🔊 ━━━━━━━━━━━ 80%         │
└────────────────────────────────────┘

┌────────────────────────────────────┐
│ + Descargar nueva canción           │  ← Link/botón
└────────────────────────────────────┘
```

**Interacciones:**
- Click en tarjeta → reproduce esa canción
- Scroll → cargar más (lazy loading si hay muchas)
- Botón refresh → recargar lista desde servidor
- Reproductor → play/pause/adelantar/retroceder/volumen

#### 5.2 Vista de descarga
```
┌────────────────────────────────────┐
│ Descargar de YouTube               │
├────────────────────────────────────┤
│                                    │
│ [https://youtube.com/...       ] │  ← Input URL
│                                    │
│ Calidad: [128 kbps ▼]             │  ← Dropdown opcional
│                                    │
│              [Descargar]            │  ← Botón
│                                    │
│ ────────────────────────────────   │
│                                    │
│ Descargando: ████████░░ 75%        │  ← Barra (si está en proceso)
│ Estado: Convirtiendo...            │
│                                    │
│              [Volver]               │  ← Botón cerrar
│                                    │
└────────────────────────────────────┘
```

**Interacciones:**
- Pega URL de YouTube
- Click "Descargar" → envía POST a `/descargar`
- Poll cada 1 segundo a `/estado-descarga/{task_id}` para actualizar barra
- Cuando termine, vuelve automáticamente a galería

#### 5.3 Reproductor (HTML5 nativo)
```html
<audio id="player" controls>
  <source src="/play/cancion.mp3" type="audio/mpeg">
  Tu navegador no soporta HTML5 audio.
</audio>
```

**Nota:** El navegador te da gratis:
- Play/Pause
- Barra de progreso (scrubbing)
- Controles de volumen
- Duración

---

## 6. Backend: Endpoints detallados (Python)

### Librerías necesarias
```python
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import unquote, parse_qs
import json
import subprocess
import os
from pathlib import Path
from mutagen.mp3 import MP3
import threading
import uuid
from datetime import datetime
```

### Estructura de carpetas
```
~/server/
├── media/              # Canciones MP3 finales
│   └── .thumbs/       # Miniaturas JPG
├── downloads/         # Descargas en progreso
├── server.py          # Tu servidor
└── estado_descargas.json  # Registro de descargas activas
```

### Configuración global
```python
MEDIA_FOLDER = Path.home() / "server" / "media"
THUMBS_FOLDER = MEDIA_FOLDER / ".thumbs"
DOWNLOADS_FOLDER = Path.home() / "server" / "downloads"

HOST = "0.0.0.0"
PORT = 8000

ALLOWED_EXT = {".mp3", ".wav", ".m4a"}
```

### Pseudocódigo de funciones clave

#### serveIndex()
```python
def serve_index():
    # 1. Listar todos los .mp3 en MEDIA_FOLDER
    files = [f for f in os.listdir(MEDIA_FOLDER) if f.endswith('.mp3')]
    
    # 2. Por cada archivo:
    #    - Leer metadatos (duracion, artista) con mutagen
    #    - Generar HTML de tarjeta con miniatura
    
    # 3. Armar HTML completo con:
    #    - Grid CSS responsive
    #    - <audio> para reproductor
    #    - Botón "Descargar"
    
    # 4. Responder con 200 + HTML
```

#### serveFile(nombre)
```python
def serve_file(nombre):
    # 1. Validar ruta (SafeMediaPath) → evitar ../ attacks
    
    # 2. Leer header "Range" si existe
    #    - Si sí: responder 206 con bytes parciales
    #    - Si no: responder 200 con archivo completo
    
    # 3. Leer archivo por chunks (64 KB)
    #    - No cargar todo en RAM
    
    # 4. Responder con audio/mpeg + Content-Length
```

#### serveThumbnail(nombre)
```python
def serve_thumbnail(nombre):
    # 1. Buscar miniatura en THUMBS_FOLDER
    
    # 2. Si existe: responder 200 + imagen
    
    # 3. Si no existe:
    #    - Generar con ffmpeg: ffmpeg -i cancion.mp3 -vf scale=320:-1 thumb.jpg
    #    - Guardar en THUMBS_FOLDER
    #    - Responder imagen
```

#### descargar(url)
```python
def descargar(url):
    # 1. Generar task_id único
    
    # 2. Lanzar descarga en thread separado:
    #    - yt-dlp -f "best[ext=mp4]" -o "%(title)s.%(ext)s" {url}
    #    - Mientras se descarga: actualizar estado en JSON
    
    # 3. Una vez descargado:
    #    - Convertir con ffmpeg: ffmpeg -i video.mp4 -q:a 0 -map a cancion.mp3
    #    - Guardar en MEDIA_FOLDER
    #    - Actualizar metadatos
    
    # 4. Responder inmediato con 202 + task_id
```

#### estadoDescarga(task_id)
```python
def estado_descarga(task_id):
    # 1. Buscar task_id en estado_descargas.json
    
    # 2. Retornar JSON con porcentaje, estado, nombre
    
    # 3. Limpiar descargas completadas del registro
```

---

## 7. Flujo de usuario completo

### Escenario 1: Escuchar una canción ya descargada

```
1. Usuario abre navegador → http://192.168.1.5:8000
   ├─ GET / → Servidor responde con HTML + lista de canciones
   └─ Navegador renderiza galería + reproductor

2. Usuario ve la canción que quiere y hace click
   ├─ JavaScript dispara: player.src = "/play/cancion.mp3"
   └─ <audio> envía GET /play/cancion.mp3

3. Servidor recibe GET
   ├─ Valida ruta (SafeMediaPath)
   ├─ Lee archivo por chunks (64 KB)
   ├─ Responde 200 + audio/mpeg + chunks
   └─ Navegador empieza a reproducir

4. Usuario avanza en la canción (scrubbing)
   ├─ <audio> envía GET con header "Range: bytes=2000000-"
   ├─ Servidor responde 206 Partial + bytes desde 2000000
   └─ Reproducción salta sin descargar nuevamente
```

### Escenario 2: Descargar canción nueva

```
1. Usuario hace click "Descargar nueva canción"
   ├─ Se abre modal/formulario
   └─ Usuario pega URL de YouTube

2. Usuario hace click "Descargar"
   ├─ JavaScript envía POST /descargar + URL
   ├─ Servidor responde 202 + {"task_id": "abc123", "porcentaje": 0}
   └─ Modal se actualiza con barra de progreso

3. JavaScript entra en loop:
   ├─ Cada 1 segundo: GET /estado-descarga/abc123
   ├─ Actualiza barra de progreso
   └─ Cuando estado == "completado": cierra modal

4. Canción aparece en la galería automáticamente
   ├─ (O usuario hace refresh si no hay polling)
   └─ Ya está disponible para reproducir
```

---

## 8. Consideraciones técnicas importantes

### Seguridad
- ✅ Validar todas las rutas con `SafeMediaPath()` → evitar path traversal
- ✅ No permitir URLs maliciosas en POST /descargar
- ✅ Validar que los archivos descargados sean realmente MP3
- ⚠️ Sin autenticación (network local, no hay usuario anónimo)

### Rendimiento
- ✅ Streaming por chunks (no cargar archivo completo en RAM)
- ✅ Range requests (permite adelantar sin re-descargar)
- ✅ Descargas en thread separado (no bloquean reproductor)
- ✅ Caché de miniaturas (generar una sola vez)

### Limitaciones reales
- 📊 **RAM:** ~700 MB fijo + 1-2 MB por cliente = OK para 2 clientes
- 🔋 **Batería:** El servidor 24/7 destruye el Moto E21. Solución: enchufar siempre
- 🖥️ **CPU:** ffmpeg es pesado. No descargar mientras hay mucho tráfico
- 📡 **Ancho de banda:** Todo es local, no hay límite de internet

### Testing
- Probar con 1 cliente reproductor + 1 descargando simultáneamente
- Probar adelantar/atrasar una canción (Range requests)
- Probar URL inválida en /descargar (validar error)
- Probar descargar 6,600 archivos (¿cuánto tarda?)

---

## 9. Ejemplo de uso con Gemini

Cuando uses Gemini para crear las vistas, puedes preguntar:

### Pregunta 1
"Quiero una interfaz HTML5 que muestre una galería de canciones en grid responsive. Cada tarjeta tiene una imagen de portada, nombre y duración. Click en la tarjeta reproduce la canción. Usa CSS Grid, no frameworks. Mobile-first."

### Pregunta 2
"Crea un formulario para descargar canciones de YouTube. Debe tener un input para la URL, selector de calidad, botón descargar y una barra de progreso que se actualiza cada 1 segundo con fetch polling. Muestra estado: 'Descargando...' / 'Convirtiendo...' / 'Completado'."

### Pregunta 3
"Dame un reproductor HTML5 `<audio>` personalizado con botones play/pause/adelantar/atrasar, barra de progreso interactiva, y controles de volumen. Funciona con eventos de teclado (espacio = play/pause, ← → para adelantar)."

**Tip:** Siempre especifica "sin frameworks" o "vanilla JS" para evitar que Gemini te devuelva React/Vue.

---

## 10. Checklist de implementación

- [ ] Crear carpetas (`~/server/media`, `~/server/downloads`, `~/server/media/.thumbs`)
- [ ] Instalar dependencias (Python, yt-dlp, ffmpeg, mutagen)
- [ ] Escribir endpoint GET / (listar canciones + HTML)
- [ ] Escribir endpoint GET /play/{cancion} (streaming con Range)
- [ ] Escribir endpoint GET /thumb/{cancion} (miniaturas)
- [ ] Escribir endpoint GET /metadata/{cancion} (JSON con info)
- [ ] Escribir endpoint POST /descargar (descarga en thread)
- [ ] Escribir endpoint GET /estado-descarga/{task_id} (progreso)
- [ ] Crear interfaz HTML galería (con Gemini)
- [ ] Crear interfaz formulario descarga (con Gemini)
- [ ] Integrar reproductor HTML5 (con Gemini)
- [ ] Probar con 2 clientes simultáneos
- [ ] Probar adelantar/atrasar canción
- [ ] Documentar todos los endpoints

---

## 11. Referencias útiles

### Documentación
- `http.server`: https://docs.python.org/3/library/http.server.html
- `mutagen`: https://mutagen.readthedocs.io/
- `yt-dlp`: https://github.com/yt-dlp/yt-dlp
- `ffmpeg`: https://ffmpeg.org/documentation.html
- HTML5 `<audio>`: https://developer.mozilla.org/en-US/docs/Web/HTML/Element/audio

### Comandos útiles en Termux
```bash
# Ver archivos MP3
ls -lh ~/server/media/

# Ver espacio disponible
df -h ~/server/

# Ver procesos de ffmpeg
ps aux | grep ffmpeg

# Matar un ffmpeg si se traba
pkill ffmpeg

# Ver IP del Moto para conectar desde otro dispositivo
hostname -I
```

---

## 12. Notas finales

- **Aprende sin internet:** Toda esta especificación está en un .md. Puedes leerla offline.
- **Usa Gemini para vistas:** Él entiende bien de HTML/CSS/JS. Tu enfócate en el backend (Python).
- **Vuelve a leer esto:** Cada sección corresponde a una parte del código. No necesitas todo hoy.
- **Dos clientes máximo:** El servidor aguanta sin problemas. Si después crece, optimizas.

Suerte, bro. Dale duro. 🚀
