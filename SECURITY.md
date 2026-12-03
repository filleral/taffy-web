# Seguridad de Comidas Taffy

Checklist de las 14 pruebas típicas que un atacante intenta contra una web, y cómo las resuelve este proyecto.
Cada punto indica dónde vive la defensa en el código.

| # | Ataque | Estado | Cómo se defiende |
|---|---|---|---|
| 1 | Escribir `/admin` | ✅ | El panel se protege **en la API**: todos los `/api/admin/*` exigen JWT con rol `Admin` (`AuthPolicies.Admin`). El guard de Angular es solo UX y con `CanMatch` el código del panel ni se descarga. Login de admin separado (`/api/auth/admin/login`), 5 intentos cada 5 min por IP, `noindex` y `robots.txt`. |
| 2 | Cambiar el ID en la URL (IDOR) | ✅ | `GetOrderById` y `CancelMyOrder` verifican que el pedido sea del usuario (si no, responden 404 para no revelar que existe). El seguimiento público usa un código aleatorio de 128 bits, no el número de pedido. |
| 3 | API key en el navegador | ✅ | Ningún secreto va al frontend. El Access Token de Mercado Pago, la clave JWT y la cadena de conexión viven solo en el servidor (user-secrets / Key Vault). El CI revisa el repo con gitleaks. |
| 4 | Editar el precio | ✅ | El cliente solo envía `productId` y `cantidad`. El precio, el domicilio, la comisión y el total se calculan **en el servidor** desde la base de datos (`Order.AddItem`). Hay una prueba que verifica que el comando no acepte precios. |
| 5 | Pedir -1 unidades | ✅ | Cantidad entre 1 y 50 validada en la API (`CreateOrderValidator`) **y** en el dominio (`Order.AddItem`). Con pruebas para -1, 0 y 1000. |
| 6 | Falsear un pago | ✅ | El estado del pago **nunca** viene del navegador: el webhook exige firma HMAC-SHA256 válida y luego se consulta el pago directamente a la API de Mercado Pago. Se verifica que el monto cubra el total y que la moneda sea COP. La cocina no puede tomar un pedido en línea sin pago aprobado. |
| 7 | Canjearlo 100 veces | ✅ | Tarjeta de sellos: **máximo 1 sello por día**, solo con pedidos **entregados** de más de $30.000 y solo si la tarjeta fue aprobada (sigue en Instagram). La hamburguesa gratis se reclama en el local (no hay canje automático que se pueda repetir). Pedidos limitados a 10 cada 5 min por IP. |
| 8 | Ser admin al registrarse (mass assignment) | ✅ | `RegisterCommand` no tiene campo de rol y **todo registro es Cliente**. La API rechaza cualquier campo JSON desconocido (`UnmappedMemberHandling.Disallow`), así que enviar `"role":"Admin"` devuelve 400. |
| 9 | Adivinar el código | ✅ | Códigos de seguimiento de 128 bits (imposibles de adivinar), límite de 60 consultas/min por IP. Login: bloqueo tras 5 intentos fallidos (15 min), 10 intentos/min por IP, mismo tiempo de respuesta si el correo no existe. |
| 10 | Prompt injection a tu IA | ➖ | La web no usa IA. Si se agrega en el futuro, no debe tener acceso a herramientas que modifiquen datos sin validación del servidor. |
| 11 | Script en tu usuario (XSS) | ✅ | Angular escapa todo lo que se muestra (no se usa `innerHTML`). CSP estricta (`script-src 'self'`, sin scripts en línea). El usuario de Instagram solo admite `a-z 0-9 . _`; teléfonos y URLs se validan en el servidor. |
| 12 | Subir algo que no es foto | ✅ | No existe subida de archivos. La imagen de un producto es solo una URL `https://`, y solo un admin puede editarla. |
| 13 | `.env` en Git | ✅ | `.gitignore` excluye `.env`, certificados y `appsettings.*.local.json`. `appsettings.json` no tiene secretos (están vacíos). El CI corre gitleaks en cada push. |
| 14 | Consultar tu base de datos (SQL injection) | ✅ | EF Core con consultas parametrizadas; la única SQL manual es una constante sin datos del usuario. Los errores nunca muestran SQL ni stack traces (`GlobalExceptionHandler`). La base de datos no debe ser pública: Azure SQL con firewall y Managed Identity. |

## Otras defensas

- Contraseñas con PBKDF2-SHA512 (210.000 iteraciones).
- JWT de 15 minutos guardado solo en memoria; refresh token en cookie `HttpOnly`, `Secure` y `SameSite=Strict`, rotativo y con detección de reutilización.
- Cabeceras de seguridad (HSTS, CSP, X-Frame-Options, nosniff, Referrer-Policy) en la API y en el hosting.
- CORS restringido a los orígenes configurados, anti-CSRF en las rutas con cookie y límite de 256 KB por petición.
- Rate limiting global de 300 peticiones/min por IP.

## Reportar un problema

Si encuentras una vulnerabilidad, escribe por WhatsApp al 322 335 4885. No la publiques.
