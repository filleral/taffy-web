import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import { AnalyticsService } from '../../core/analytics/analytics.service';
import { BRAND, whatsappLink } from '../../core/brand';

type Doc = 'terminos' | 'privacidad' | 'cookies' | 'devoluciones';

const UPDATED = '4 de diciembre de 2026';

/**
 * Páginas legales: términos y condiciones, política de tratamiento de datos personales (Ley 1581 de 2012),
 * cookies y cambios/devoluciones/reversión del pago (Ley 1480 de 2011).
 * Los datos del responsable salen de BRAND.legal (core/brand.ts).
 */
@Component({
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, NgTemplateOutlet],
  template: `
    <article class="wrap legal">
      <nav class="tabs" aria-label="Documentos legales">
        <a routerLink="/legal/terminos" [class.on]="doc() === 'terminos'">Términos</a>
        <a routerLink="/legal/privacidad" [class.on]="doc() === 'privacidad'">Datos personales</a>
        <a routerLink="/legal/devoluciones" [class.on]="doc() === 'devoluciones'">Cambios y devoluciones</a>
        <a routerLink="/legal/cookies" [class.on]="doc() === 'cookies'">Cookies</a>
      </nav>

      <ng-template #responsable>
        <ul class="facts">
          <li><b>Responsable:</b> {{ owner() }}@if (brand.legal.document) { · {{ brand.legal.document }} }</li>
          <li><b>Dirección:</b> {{ brand.address }}, {{ brand.neighborhood }}, {{ brand.city }} (Cundinamarca, Colombia)</li>
          <li><b>WhatsApp:</b> {{ brand.whatsapp[0].label }} · {{ brand.whatsapp[1].label }}</li>
          @if (brand.legal.email) { <li><b>Correo:</b> <a [href]="'mailto:' + brand.legal.email">{{ brand.legal.email }}</a></li> }
          <li><b>Sitio web:</b> esta página y el Instagram &#64;{{ brand.instagram.handle }}</li>
        </ul>
      </ng-template>

      @switch (doc()) {
        @case ('terminos') {
          <h1>Términos y <em>condiciones</em></h1>
          <p class="upd">Última actualización: {{ updated }}</p>
          <p>Estos términos regulan el uso de esta página y las compras que hagas en {{ brand.name }}. Al hacer un pedido aceptas estas condiciones.
            Se aplican las normas colombianas, en especial el Estatuto del Consumidor (Ley 1480 de 2011) y la Ley 527 de 1999 de comercio electrónico.</p>

          <h2>1. Quiénes somos</h2>
          <ng-container *ngTemplateOutlet="responsable" />

          <h2>2. Productos y precios</h2>
          <p>Los precios se muestran en pesos colombianos (COP) e incluyen los impuestos que apliquen. Antes de confirmar ves el
            <b>precio total</b>: productos, domicilio y, si pagas en línea, la comisión de la pasarela de pago. Las fotos son de referencia:
            la presentación puede variar un poco. La disponibilidad depende del inventario del día.</p>

          <h2>3. Pedidos</h2>
          <p>Cuando confirmas, recibes un número de pedido y un enlace de seguimiento con el resumen de tu compra. Podemos comunicarnos
            contigo por WhatsApp o llamada para confirmar la dirección. Puedes cancelar mientras el pedido esté <b>pendiente</b>; una vez
            entra en preparación ya no se puede cancelar porque es comida hecha al momento.</p>

          <h2>4. Domicilios</h2>
          <p>Hacemos domicilios <b>solo dentro de Facatativá</b>. El costo del domicilio se muestra antes de confirmar. Los tiempos de entrega
            son estimados y pueden variar por clima, tráfico o volumen de pedidos; si hay un retraso importante te avisamos.
            Atendemos de {{ brand.hours }} ({{ brand.closed.toLowerCase() }}).</p>

          <h2>5. Formas de pago</h2>
          <p>Efectivo, Nequi, Llave Nu y pago en línea con Mercado Pago (tarjeta débito/crédito y PSE). Los pagos en línea los procesa
            Mercado Pago; nosotros no vemos ni guardamos los datos de tu tarjeta. Si un pago en línea no se aprueba, el pedido queda
            pendiente de pago y puedes reintentar desde el seguimiento.</p>

          <h2>6. Calidad, retracto y reversión del pago</h2>
          <p>Por tratarse de alimentos perecederos, <b>no aplica el derecho de retracto</b> (artículo 47, numeral 6, de la Ley 1480 de 2011).
            Eso no te quita tu garantía: si algo llega en mal estado, incompleto o no corresponde a lo que pediste, te lo reponemos o te
            devolvemos el dinero. Mira <a routerLink="/legal/devoluciones">Cambios, devoluciones y reversión del pago</a>.</p>

          <h2>7. Tarjeta de sellos</h2>
          <ul>
            <li>Se activa cuando sigues a &#64;{{ brand.instagram.handle }} en Instagram y lo verificamos.</li>
            <li>Ganas <b>un sello por día</b> con una compra entregada de $30.000 o más hecha con tu cuenta.</li>
            <li>Con 5 sellos recibes una hamburguesa gratis. Los sellos no tienen valor en dinero ni se pueden transferir.</li>
            <li>Podemos ajustar o terminar el programa avisando con anticipación en esta página; los premios ya ganados se respetan.</li>
          </ul>

          <h2>8. Cuentas</h2>
          <p>Eres responsable de mantener tu contraseña en secreto. Podemos suspender cuentas que se usen para fraude o abuso.
            Puedes comprar como invitado sin crear cuenta.</p>

          <h2>9. Peticiones, quejas y reclamos (PQRS)</h2>
          <p>Escríbenos por <a [href]="wa" target="_blank" rel="noopener noreferrer">WhatsApp</a>@if (brand.legal.email) { o a {{ brand.legal.email }} }.
            Respondemos lo antes posible y como máximo en <b>15 días hábiles</b>. Si no quedas conforme, puedes acudir a la
            <a href="https://www.sic.gov.co" target="_blank" rel="noopener noreferrer">Superintendencia de Industria y Comercio</a>.</p>

          <h2>10. Datos personales</h2>
          <p>Tratamos tus datos según nuestra <a routerLink="/legal/privacidad">Política de tratamiento de datos personales</a>.</p>
        }

        @case ('privacidad') {
          <h1>Tratamiento de <em>datos personales</em></h1>
          <p class="upd">Última actualización: {{ updated }} · Versión {{ version }}</p>
          <p>Esta política cumple la Ley Estatutaria 1581 de 2012, el Decreto 1377 de 2013 (compilado en el Decreto 1074 de 2015) y demás normas
            de protección de datos personales en Colombia.</p>

          <h2>1. Responsable del tratamiento</h2>
          <ng-container *ngTemplateOutlet="responsable" />

          <h2>2. Qué datos recogemos</h2>
          <ul>
            <li><b>Para tus pedidos:</b> nombre, celular, correo (opcional), dirección, barrio, punto de referencia y, si la compartes, tu ubicación GPS.</li>
            <li><b>Si creas cuenta:</b> nombre, correo, celular, contraseña (guardada cifrada; nadie puede verla) e historial de pedidos.</li>
            <li><b>Tarjeta de sellos:</b> tu usuario de Instagram.</li>
            <li><b>Datos técnicos:</b> dirección IP y datos de la sesión, para seguridad y para evitar fraudes.</li>
            <li><b>Analítica (solo si la aceptas):</b> páginas visitadas y uso de la tienda, sin tu nombre ni tu celular.</li>
          </ul>
          <p>No recogemos datos sensibles ni datos de tarjetas: los pagos en línea los procesa Mercado Pago.</p>

          <h2>3. Para qué los usamos</h2>
          <ul>
            <li>Recibir, preparar, entregar y cobrar tus pedidos, y contactarte sobre ellos.</li>
            <li>Verificar que el domicilio esté dentro de nuestra zona de cobertura.</li>
            <li>Administrar tu cuenta, tu historial y la tarjeta de sellos.</li>
            <li>Atender peticiones, quejas, reclamos y garantías.</li>
            <li>Prevenir fraudes y proteger la seguridad de la página.</li>
            <li>Cumplir obligaciones legales, contables y tributarias.</li>
            <li>Mejorar la página con estadísticas de uso (solo si aceptas la analítica).</li>
          </ul>
          <p><b>No vendemos ni alquilamos tus datos.</b> Solo te enviamos promociones si tú nos lo pides.</p>

          <h2>4. Quién más los procesa</h2>
          <p>Usamos proveedores que guardan o procesan los datos por cuenta nuestra (encargados): Google Firebase (alojamiento de la página),
            Render (servidor), Neon (base de datos), Mercado Pago (pagos en línea) y, si la aceptas, Google Analytics. Algunos tienen
            servidores fuera de Colombia, por lo que puede haber transmisión internacional de datos con las garantías que exige la ley.</p>

          <h2>5. Tus derechos</h2>
          <p>Como titular puedes, de forma gratuita:</p>
          <ul>
            <li>Conocer, actualizar y rectificar tus datos.</li>
            <li>Pedir prueba de la autorización que nos diste.</li>
            <li>Saber cómo hemos usado tus datos.</li>
            <li>Revocar la autorización o pedir que borremos tus datos, cuando no exista un deber legal de conservarlos.</li>
            <li>Presentar quejas ante la Superintendencia de Industria y Comercio, después de haber agotado el trámite con nosotros.</li>
          </ul>

          <h2>6. Cómo ejercerlos</h2>
          <p>Escríbenos por <a [href]="wa" target="_blank" rel="noopener noreferrer">WhatsApp</a>@if (brand.legal.email) { o a {{ brand.legal.email }} }
            con tu nombre, el celular o correo con el que compraste y lo que necesitas.</p>
          <ul>
            <li><b>Consultas:</b> respuesta en máximo 10 días hábiles (prorrogables 5 más, avisándote).</li>
            <li><b>Reclamos</b> (corregir, actualizar, suprimir o revocar): respuesta en máximo 15 días hábiles (prorrogables 8 más, avisándote).</li>
          </ul>

          <h2>7. Autorización</h2>
          <p>Al marcar la casilla de aceptación al crear tu cuenta o al pedir como invitado, nos autorizas a tratar tus datos para las
            finalidades de esta política. Guardamos la fecha, la versión de la política y el canal en que aceptaste, como prueba.</p>

          <h2>8. Seguridad y conservación</h2>
          <p>Protegemos tus datos con conexión cifrada (HTTPS), contraseñas cifradas, acceso restringido al panel y controles contra ataques.
            Los guardamos mientras tengas relación con nosotros y el tiempo que exijan las normas contables y tributarias.</p>

          <h2>9. Menores de edad</h2>
          <p>La página no está dirigida a menores de edad. Si un menor nos da datos sin autorización de su representante, los eliminaremos al enterarnos.</p>

          <h2>10. Cambios</h2>
          <p>Si cambiamos esta política, publicaremos la nueva versión aquí con su fecha. Si el cambio es importante, te pediremos aceptarla de nuevo.</p>
        }

        @case ('devoluciones') {
          <h1>Cambios, devoluciones y <em>reversión del pago</em></h1>
          <p class="upd">Última actualización: {{ updated }}</p>

          <h2>Si algo salió mal con tu pedido</h2>
          <p>Si recibes un producto en mal estado, incompleto, frío por demora nuestra o distinto a lo que pediste, escríbenos por
            <a [href]="wa" target="_blank" rel="noopener noreferrer">WhatsApp</a> <b>el mismo día</b>, con tu número de pedido y,
            si puedes, una foto. Según el caso te reponemos el producto o te devolvemos el dinero por el mismo medio con el que pagaste.</p>

          <h2>Derecho de retracto</h2>
          <p>La comida preparada es un bien perecedero, así que no aplica el retracto (artículo 47, numeral 6, de la Ley 1480 de 2011).
            Puedes cancelar sin costo mientras el pedido siga <b>pendiente</b>.</p>

          <h2>Reversión del pago (pagos en línea)</h2>
          <p>Si pagaste con tarjeta, PSE u otro medio electrónico, puedes pedir la reversión del pago (artículo 51 de la Ley 1480 de 2011)
            cuando:</p>
          <ul>
            <li>fuiste víctima de fraude o la compra no fue hecha ni autorizada por ti;</li>
            <li>no recibiste el pedido;</li>
            <li>lo que llegó no corresponde a lo que pediste o está defectuoso.</li>
          </ul>
          <p>Para hacerlo: presenta la queja ante nosotros y avisa al banco o entidad emisora del medio de pago, dentro de los
            <b>5 días hábiles</b> siguientes a la fecha en que conociste el problema. El emisor reversará el pago según el procedimiento
            del Decreto 587 de 2016.</p>
        }

        @case ('cookies') {
          <h1>Política de <em>cookies</em></h1>
          <p class="upd">Última actualización: {{ updated }}</p>
          <p>Las cookies y el almacenamiento del navegador son pequeños archivos que la página guarda en tu dispositivo.</p>

          <h2>Necesarias (siempre activas)</h2>
          <ul>
            <li><b>Sesión segura:</b> cookie protegida que mantiene tu sesión iniciada. No se puede leer desde la página.</li>
            <li><b>Carrito y pedidos recientes:</b> se guardan en tu navegador para que no los pierdas.</li>
            <li><b>Tu decisión sobre cookies:</b> para no volver a preguntarte.</li>
          </ul>

          <h2>Analítica (solo si aceptas)</h2>
          <p>Google Analytics nos dice cuántas personas visitan la página y qué productos se ven más, para mejorarla. Usa cookies
            <code>_ga</code> que duran hasta 2 años. No incluye tu nombre, celular ni dirección, y no usamos publicidad personalizada.</p>
          @if (analytics.enabled) {
            <p>Ahora mismo la analítica está: <b>{{ analytics.consent() === 'granted' ? 'aceptada' : analytics.consent() === 'denied' ? 'rechazada' : 'sin decidir' }}</b>.</p>
            <div class="acts">
              <button class="btn btn-brand" type="button" (click)="analytics.setConsent('granted')">Aceptar analítica</button>
              <button class="btn btn-ghost" type="button" (click)="analytics.setConsent('denied')">Rechazar</button>
            </div>
          } @else {
            <p>En este momento la página <b>no</b> usa analítica.</p>
          }
          <p>También puedes borrar las cookies desde la configuración de tu navegador.</p>
        }
      }
    </article>
  `,
  styles: `
    .legal { max-width: 820px; padding-top: 2.5rem; padding-bottom: 4rem; }
    .tabs { display: flex; flex-wrap: wrap; gap: .4rem; margin-bottom: 2rem; }
    .tabs a { padding: .45rem .9rem; border: 2px solid var(--cocoa); border-radius: 999px; font-weight: 700; font-size: .88rem; text-decoration: none; color: var(--cocoa); }
    .tabs a.on { background: var(--cocoa); color: var(--cream); }
    h1 { font-size: clamp(2.2rem, 5vw, 3.4rem); line-height: 1; margin-bottom: .6rem; }
    h2 { font-size: 1.3rem; margin: 2rem 0 .6rem; }
    p, li { line-height: 1.65; color: var(--cocoa); }
    ul { padding-left: 1.2rem; display: grid; gap: .35rem; }
    .upd { color: var(--cocoa-soft); font-size: .88rem; margin-bottom: 1.4rem; }
    .facts { list-style: none; padding: 1rem 1.2rem; border: 2px solid var(--cocoa); border-radius: 18px; background: #fffdf9; }
    a { color: var(--brand-deep); font-weight: 700; }
    .acts { display: flex; gap: .6rem; flex-wrap: wrap; margin: 1rem 0; }
  `,
})
export default class LegalPage {
  protected readonly analytics = inject(AnalyticsService);
  readonly doc = input<Doc>('terminos');
  protected readonly brand = BRAND;
  protected readonly updated = UPDATED;
  protected readonly version = '2026-12-04';
  protected readonly wa = whatsappLink('Hola Taffy, tengo una petición sobre mis datos o un pedido:');
  protected readonly owner = computed(() => this.brand.legal.owner || this.brand.name);
}
