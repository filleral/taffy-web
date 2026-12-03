# Publicación gratuita: Neon + Render + Firebase

| Pieza | Servicio gratis | Qué hay que saber |
|---|---|---|
| Base de datos | **Neon** (PostgreSQL) | 0,5 GB en el plan gratuito; se suspende sin uso y despierta sola. |
| API (.NET 11) | **Render** (Docker, plan Free) | Se duerme tras 15 min sin visitas; la primera petición tarda ~1 min en despertar. |
| Web (Angular) | **Firebase Hosting** (Spark) | Gratis con HTTPS; URL `https://TU-PROYECTO.web.app`. |

> Para pasar después a Azure solo hay que cambiar `Database__Provider=SqlServer` y la cadena de conexión: el código soporta ambos motores.

---

## 1. Neon (base de datos)

1. Crea una cuenta en <https://neon.tech> y un proyecto llamado `taffy`, en la región **AWS US East** (la más cercana a Colombia).
2. En **Connection Details** copia la URL de conexión. Se ve así:
   `postgresql://usuario:clave@ep-xxxx.us-east-2.aws.neon.tech/neondb?sslmode=require`
3. Guárdala: es un **secreto**, no la pegues en el código ni en GitHub.

Las tablas, el menú y el admin inicial se crean solos la primera vez que arranca la API.

## 2. Render (API)

1. Crea una cuenta en <https://render.com> con tu GitHub.
2. Ve a **New → Blueprint** y elige `filleral/taffy-web`. Render lee `render.yaml` y crea el servicio `taffy-api`.
3. Llena los valores que te pide:
   - `ConnectionStrings__Taffy`: la URL de Neon.
   - `Seed__AdminEmail` / `Seed__AdminPassword`: tu correo de admin y una contraseña de 10 o más caracteres, con letras y números, que no contenga la parte de tu correo antes de la @.
   - `Cors__AllowedOrigins__0`: `https://comidas-taffy.web.app` (pon tu ID de proyecto de Firebase).
   - `Cors__AllowedOrigins__1`: `https://comidas-taffy.firebaseapp.com`.
   - `MercadoPago__PublicApiUrl` y `MercadoPago__FrontendUrl`: las URLs de Render y de Firebase (sirven cuando actives Mercado Pago).
4. Espera el despliegue y abre `https://taffy-api.onrender.com/health`: debe decir **Healthy**.
5. Si Render le pone otro nombre al servicio, actualiza la URL en `frontend/src/environments/environment.production.ts`.

## 3. Firebase Hosting (web)

```bash
npm install -g firebase-tools
firebase login
cd frontend
# Si tu proyecto de Firebase no se llama "comidas-taffy", cámbialo en .firebaserc
npm ci
npm run build
firebase deploy --only hosting
```

1. Antes, crea el proyecto en <https://console.firebase.google.com> (plan **Spark**, gratis) y activa **Hosting**.
2. La web queda en `https://TU-PROYECTO.web.app`.

## 4. Probar

1. Abre la web y revisa que cargue el menú. Si tarda ~1 minuto la primera vez, es Render despertando.
2. Entra a `/admin/ingresar` con el admin que configuraste.
3. Haz un pedido de prueba con pago al recibir y míralo en **Panel → Pedidos**.

## Limitaciones del plan gratuito

- **Render se duerme**: la primera visita después de 15 min sin uso espera ~1 min. Para un negocio real conviene el plan pago (~7 USD/mes) o pasar a Azure.
- **Sesión entre dominios**: la web (`web.app`) y la API (`onrender.com`) están en dominios distintos. La sesión usa una cookie particionada. Chrome, Edge y Firefox la mantienen; **Safari (iPhone) puede pedir iniciar sesión de nuevo al recargar**. Comprar como invitado no se ve afectado. Se resuelve del todo con un dominio propio (por ejemplo `comidastaffy.com` y `api.comidastaffy.com`), o al pasar a Azure con la API bajo el mismo dominio.
- **Neon gratis**: 0,5 GB son suficientes para miles de pedidos.
