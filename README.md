# Taffy · Pedidos en línea

Sitio de pedidos para **Taffy** (comida callejera): menú público, carrito, pedidos de clientes y panel de administración en vivo.

| Capa | Tecnología |
|---|---|
| Frontend | Angular 22 (standalone, signals, zoneless, lazy loading) |
| Backend | .NET 11 · ASP.NET Core Minimal APIs · C# 15 |
| Datos | SQL Server / Azure SQL · EF Core 11 |
| Seguridad | JWT corto + refresh token rotativo en cookie HttpOnly, PBKDF2-SHA512, rate limiting |

## Estructura

```
backend/
  src/Taffy.Domain          Entidades y reglas de negocio (sin dependencias)
  src/Taffy.Application     Casos de uso (CQRS propio), validaciones, interfaces
  src/Taffy.Infrastructure  EF Core, repositorios, JWT, hash de contraseñas, seed del menú
  src/Taffy.Api             Endpoints, autenticación, rate limiting, cabeceras de seguridad
  tests/Taffy.UnitTests     Pruebas de dominio y aplicación (xUnit v3)
frontend/
  src/app/core              API, sesión, interceptor, guards, carrito
  src/app/shared            Componentes reutilizables (tarjeta de producto, íconos, estado)
  src/app/features          Páginas: home, menú, login/registro, pedido, mis pedidos, admin
```

### Principios aplicados

- **Clean Architecture**: las dependencias apuntan hacia el dominio. `Domain` no conoce a nadie; `Application` solo conoce interfaces.
- **SOLID**: un handler por caso de uso (SRP); repositorios segregados por agregado (ISP); todo se inyecta por interfaz (DIP); nuevos casos de uso se agregan sin tocar los existentes (OCP).
- **Result pattern**: los errores de negocio no usan excepciones y se traducen a `ProblemDetails` (RFC 9457).
- **Dominio rico**: el pedido calcula su total con los precios del servidor, controla las transiciones de estado y guarda una copia histórica del nombre y precio de cada producto.

## Seguridad

- Contraseñas con **PBKDF2-HMAC-SHA512, 210.000 iteraciones** y comparación en tiempo constante.
- **Access token de 15 min solo en memoria** del navegador (nunca en localStorage).
- **Refresh token** en cookie `HttpOnly + Secure + SameSite=Strict`, guardado como hash SHA-256, **rotativo** y con **detección de reutilización** (si se reutiliza uno viejo, se cierra toda la familia de sesiones).
- **Bloqueo de cuenta** tras 5 intentos fallidos (15 min) y tiempos iguales cuando el correo no existe (evita enumerar cuentas).
- **Rate limiting** por IP: 10 intentos/min en login y registro, 10 pedidos cada 5 min, 300 peticiones/min en general.
- **Autorización por rol** en cada endpoint admin; los clientes solo ven sus propios pedidos (anti-IDOR).
- El registro público siempre crea **clientes**; los admins solo se crean por seed o desde el panel.
- Cabeceras OWASP (CSP, HSTS, X-Frame-Options, nosniff…), CORS restringido, límite de tamaño de petición y anti-CSRF en las rutas con cookie.
- **Sin secretos en el repositorio**: todo va por user-secrets, variables de entorno o Azure Key Vault.

## Compras y pagos

- **Compra sin cuenta**: el cliente pone nombre y celular y recibe un **enlace de seguimiento** secreto (`/pedido/seguimiento/{código}`).
- **Comprar ya**: cada producto lleva directo a pagar.
- **Pago al recibir**: efectivo, Nequi o Llave Nu (sin comisión).
- **Pago en línea con Mercado Pago (Checkout Pro)**: tarjeta de crédito o débito, PSE, Efecty y saldo de Mercado Pago. La web nunca ve los datos de la tarjeta.
- **Comisión trasladada al cliente**: se calcula para que al negocio le llegue el valor completo del pedido, con la tarifa vigente de Mercado Pago Colombia (3,29 % + $800 + IVA con dinero inmediato). Se muestra **antes** de pagar y el cliente debe aceptarla. Si prefieres asumirla, usa `MercadoPago__PassFeeToCustomer=false`.
- **Seguridad del pago**: el estado se toma **solo** de la API de Mercado Pago (webhook con firma HMAC, más una verificación al volver del pago). Además se comprueba que el monto pagado cubra el total, y la cocina no puede empezar un pedido en línea hasta que el pago esté aprobado.

### Configurar Mercado Pago

1. Entra a <https://www.mercadopago.com.co/developers/panel/app> y crea una aplicación (Checkout Pro).
2. Copia el **Access Token**. Para pruebas usa el de prueba (`TEST-...`).
3. En **Webhooks**, apunta a `https://TU-API/api/payments/mercadopago/webhook`, activa el evento **Pagos** y copia la **clave secreta**.
4. Configura (user-secrets en local, App Settings o Key Vault en Azure):

```bash
dotnet user-secrets set "MercadoPago:Enabled" "true"
dotnet user-secrets set "MercadoPago:AccessToken" "TEST-xxxxxxxx"
dotnet user-secrets set "MercadoPago:WebhookSecret" "xxxxxxxx"
dotnet user-secrets set "MercadoPago:PublicApiUrl" "https://api.tudominio.com"
dotnet user-secrets set "MercadoPago:FrontendUrl" "https://tudominio.com"
```

Las tarifas (`FeePercent`, `FeeFixed`, `FeeVatPercent`) se cambian en la configuración sin recompilar.

## Domicilios solo en Facatativá

- En el checkout la ciudad viene fija (Facatativá) y se piden barrio, dirección y referencia.
- El servidor **rechaza** direcciones que mencionen otros municipios (Madrid, Mosquera, Funza, El Rosal, Subachoque, Zipacón, Bojacá…).
- Si el cliente toca **"Confirmar con mi ubicación"**, se verifica con el GPS que esté a menos de 5 km del centro de Facatativá (4.81367, -74.35453). Si está fuera, se le ofrece recoger en el local.
- Zona configurable sin recompilar en `DeliveryZone` (`RadiusKm`, `BlockedPlaces`, centro).

## Tarjeta de sellos (requiere seguir a @comidas_taffy)

1. El cliente, con su cuenta, sigue a [@comidas_taffy](https://www.instagram.com/comidas_taffy) y escribe su usuario de Instagram en **Mis pedidos**.
2. En el panel, **Usuarios → Por verificar en Instagram**, el admin abre el perfil, confirma que los sigue y pulsa **Sí nos sigue**.
3. Desde ese momento, cada pedido **entregado** de más de $30.000 suma un sello; con 5 sellos el cliente gana una hamburguesa gratis.

Instagram no permite que otra aplicación consulte si una persona sigue una cuenta, por eso la verificación es manual.

## Accesos separados

| Quién | Página | Endpoint |
|---|---|---|
| Clientes | `/ingresar` | `POST /api/auth/login` (no admite cuentas admin) |
| Administración | `/admin/ingresar` | `POST /api/auth/admin/login` (solo admins, máximo 5 intentos cada 5 min por IP) |

## Correr en local

### Requisitos
- .NET SDK 11
- Node 22+
- SQL Server (local o en Docker)

```bash
docker run -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD='Tu_Clave_Segura_123' -p 1433:1433 -d mcr.microsoft.com/mssql/server:2022-latest
```

### Backend

```bash
cd backend/src/Taffy.Api
dotnet user-secrets set "ConnectionStrings:Taffy" "Server=localhost,1433;Database=TaffyDb;User Id=sa;Password=Tu_Clave_Segura_123;TrustServerCertificate=True;Encrypt=True"
dotnet user-secrets set "Jwt:SigningKey" "$(openssl rand -base64 48)"
dotnet user-secrets set "Seed:AdminEmail" "tu-correo@ejemplo.com"
dotnet user-secrets set "Seed:AdminPassword" "UnaClaveLarga2026"

# Migración inicial (solo la primera vez)
dotnet tool install --global dotnet-ef
cd ../..
dotnet ef migrations add Initial -p src/Taffy.Infrastructure -s src/Taffy.Api -o Persistence/Migrations

dotnet run --project src/Taffy.Api
```

Al arrancar, la API aplica las migraciones, carga el menú (31 productos del menú impreso) y crea el admin inicial.
OpenAPI en desarrollo: `https://localhost:7080/openapi/v1.json`.

### Frontend

```bash
cd frontend
npm install
npm start   # http://localhost:4200, con proxy /api → https://localhost:7080
```

## Publicar en Azure (recomendado)

| Pieza | Servicio |
|---|---|
| Frontend | Azure Static Web Apps (`frontend/dist/frontend/browser`; ya incluye `staticwebapp.config.json` con cabeceras de seguridad) |
| API | Azure App Service (Linux, .NET 11), vinculado al Static Web App como backend para que `/api` quede en el **mismo dominio** |
| Base de datos | Azure SQL Database |
| Secretos | Azure Key Vault + Managed Identity |

Configuración de la API en App Service (variables de entorno):

```
ConnectionStrings__Taffy   = (cadena de Azure SQL, idealmente con Managed Identity)
Jwt__SigningKey            = (desde Key Vault)
Seed__AdminEmail           = ...
Seed__AdminPassword        = (desde Key Vault; bórrala después del primer arranque)
ReverseProxy__Enabled      = true
Cors__AllowedOrigins__0    = https://tu-dominio
```

Si el frontend y la API quedan en **dominios distintos**, cambia `AuthCookie__SameSite=None` (sigue siendo `Secure`).

## Próximas funcionalidades sugeridas

- Notificaciones en tiempo real con SignalR (hoy el tablero se actualiza cada 15 s).
- Subida de fotos de productos a Azure Blob Storage.
- Inventario y recetas conectados a cada venta (como en la hoja Caja TAFFY).
- Cierre de caja diario y reportes exportables.
- Pruebas de integración con Testcontainers.

## Gestión de la tienda (reemplaza el Excel «Caja TAFFY»)

Panel → **Tienda**: panel con KPIs y proyección, caja rápida (ventas del local), cierre de caja, fiados,
compras, insumos e inventario (se descuenta con cada venta según la receta), lista por comprar,
recetas y costos (precio recomendado por margen), saldos de cuentas y metas/inversión.
Los pedidos web marcados como **Entregado** entran solos a la caja.

**Importar el Excel (una sola vez):** en Google Sheets → Archivo → Descargar → .xlsx, y en
Panel → Tienda → Importar Excel. El archivo se lee en el navegador y va directo a la API:
los datos del negocio nunca se guardan en este repositorio.

**Esquema de base de datos:** mientras no haya migraciones, al arrancar se crean solas las tablas
nuevas en una base existente (`SchemaSync`, solo PostgreSQL). Regla: las funcionalidades nuevas
van en tablas nuevas; no agregar columnas a tablas existentes sin migración.

**Fotos de los platos:** Panel → Menú y fotos → editar plato. Hasta 6 por plato, se comprimen a
WEBP en el navegador y se guardan en la base (Render gratis no tiene disco).

## Legal, rendimiento, Search Console y Analytics

- **Páginas legales** (`/legal/terminos`, `/legal/privacidad`, `/legal/devoluciones`, `/legal/cookies`): Ley 1581 de 2012 y
  Ley 1480 de 2011. Completa `BRAND.legal` (titular, cédula/NIT y correo) en `frontend/src/app/core/brand.ts`.
  Registro y pedidos de invitados exigen aceptar la política; la API guarda la prueba en `PolicyConsents`
  (versión `PolicyConsent.CurrentVersion`: súbela si cambian los textos).
- **Rendimiento:** inicio, menú y páginas legales se pre-renderizan en el build (HTML listo, con hidratación).
  Precios y menú se piden siempre en el navegador. Hidratación sin scripts en línea, compatible con la CSP.
- **Search Console:** `public/sitemap.xml`, `public/robots.txt`, datos estructurados `Restaurant` en `index.html`,
  canónicas y `noindex` en páginas privadas. Para verificar: Search Console → Prefijo de URL → «Etiqueta HTML»,
  pega la etiqueta en `frontend/src/index.html` (hay un comentario donde va) y envía `sitemap.xml`.
- **Analytics (GA4):** pon tu ID `G-XXXXXXX` en `environment.production.ts` (`gaMeasurementId`). Sin ID no se carga
  nada ni aparece el aviso de cookies. Con ID, Google solo se carga si la persona acepta. Eventos: `page_view`,
  `add_to_cart`, `begin_checkout`, `purchase`, `sign_up`, `generate_lead` (WhatsApp). Nunca se mide el panel admin.
