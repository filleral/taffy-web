// Deja el menú de la web igual al menú impreso (diciembre 2026), usando la API de administración.
//
//   node scripts/actualizar-menu.mjs              → solo muestra qué cambiaría
//   node scripts/actualizar-menu.mjs --aplicar    → aplica los cambios
//
// Opciones: --api https://otra-api   --email admin@ejemplo.com
// La contraseña se pide en la terminal (o TAFFY_ADMIN_PASSWORD para pruebas locales).
// Los platos que no están en el menú impreso no se borran: se marcan como no disponibles,
// así salen de la web pero siguen en la caja y en el historial.

import { createInterface } from 'node:readline';

const args = process.argv.slice(2);
const opt = (name, def) => { const i = args.indexOf(name); return i >= 0 ? args[i + 1] : def; };
const API = opt('--api', 'https://taffy-api.onrender.com').replace(/\/$/, '');
const APPLY = args.includes('--aplicar');

/** Menú impreso. `old` = nombres anteriores con los que puede existir el plato. */
const MENU = [
  { name: 'Combos', icon: 'combo', products: [
    { name: 'Combo 1', price: 5000, desc: 'Empanada + gaseosa.' },
    { name: 'Combo 2', price: 10000, desc: 'Hamburguesa + gaseosa.' },
    { name: 'Combo 3', price: 5000, desc: 'Arepa con queso + gaseosa.' },
    { name: 'Combo 4', price: 14000, desc: 'Hamburguesa + papa a la francesa + gaseosa.', badge: 'El más pedido', featured: true },
    { name: 'Combo 5', price: 9500, desc: 'Perro caliente + gaseosa.' },
    { name: 'Combo Pareja', price: 24000, desc: '2 hamburguesas + 2 papas + 2 gaseosas. Para compartir (o no).', badge: 'Ahorras $4.000', featured: true },
  ] },
  { name: 'Hamburguesas', icon: 'burger', products: [
    { name: 'Hamburguesa', price: 9000, desc: 'Carne, queso y salsas de la casa.' },
    { name: 'Hamburguesa doble carne', price: 13000, desc: 'Doble carne, doble queso y salsas.' },
    { name: 'Hamburguesa de la casa', price: 17000, desc: 'Doble carne, doble queso, jamón, tocineta, maíz, lechuga y tomate.', badge: 'Nuevo', featured: true },
  ] },
  { name: 'Empanadas y arepas', icon: 'empanada', products: [
    { name: 'Empanada de carne', price: 3000, desc: 'Crocante, rellena de carne molida y arroz.', badge: 'La favorita', featured: true },
    { name: 'Empanada de pollo', price: 3000, desc: 'Crocante, rellena de pollo y arroz.' },
    { name: 'Arepa con queso', price: 2800, desc: 'Arepa asada con queso derretido.' },
    { name: 'Chorizo con arepa', price: 8000, desc: 'Chorizo asado con arepa.' },
  ] },
  { name: 'Perros y salchipapas', icon: 'hotdog', products: [
    { name: 'Perro caliente', price: 7500, desc: 'Pan suave, salchicha americana Angus y salsas.' },
    { name: 'Salchipapa mini', price: 4000, desc: 'La versión pequeña para el antojo.' },
    { name: 'Salchipapa sencilla', old: ['Salchipapa'], price: 8000, desc: 'Papa a la francesa con salchicha americana y salsas.' },
    { name: 'Salchipapa especial', price: 15000, desc: 'Papa a la francesa, doble salchicha americana y extra salsas.', badge: 'Para antojados', featured: true },
    { name: 'Papa a la francesa', price: 5000, desc: 'Porción de papa a la francesa.' },
  ] },
  { name: 'Patacones y yuca', old: ['Patacones y yucas'], icon: 'patacon', products: [
    { name: 'Patacón con carne', price: 8000, desc: 'Patacón crocante con carne y salsas.' },
    { name: 'Yuca con carne', price: 8000, desc: 'Yuca frita con carne y salsas.' },
    { name: 'Patacón especial', price: 10000, desc: 'Patacón con carne, queso y salsas.' },
    { name: 'Yuca especial', price: 10000, desc: 'Yuca con carne, queso y salsas.' },
  ] },
  { name: 'Dorilocos', old: ['Para compartir'], icon: 'share', products: [
    { name: 'Dorilocos pequeño', price: 12000, desc: 'Tamaño personal.' },
    { name: 'Dorilocos mediano', price: 17000, desc: 'Tamaño mediano.' },
    { name: 'Dorilocos familiar', price: 33000, desc: 'Tamaño familiar, para compartir.' },
  ] },
  { name: 'Bebidas', icon: 'drink', products: [
    { name: 'Coca-Cola 250 ml', old: ['Coca-Cola'], price: 2500, desc: null },
    { name: 'Coca-Cola 400 ml', price: 3500, desc: null },
    { name: 'Agua', price: 2000, desc: null },
    { name: 'Tinto', price: 1000, desc: null },
    { name: 'Café en leche', price: 2000, desc: null },
    { name: 'Aromática', price: 1000, desc: null },
  ] },
];

const norm = (s) => (s ?? '').normalize('NFD').replace(/[̀-ͯ]/g, '').trim().toLowerCase();
const money = (n) => '$' + Number(n).toLocaleString('es-CO');

function askHidden(question) {
  return new Promise((resolve) => {
    const rl = createInterface({ input: process.stdin, output: process.stdout, terminal: true });
    rl._writeToOutput = (s) => { if (s.includes(question)) rl.output.write(s); };
    rl.question(question, (answer) => { rl.close(); process.stdout.write('\n'); resolve(answer); });
  });
}

function ask(question) {
  return new Promise((resolve) => {
    const rl = createInterface({ input: process.stdin, output: process.stdout });
    rl.question(question, (a) => { rl.close(); resolve(a.trim()); });
  });
}

let token = '';
async function call(method, path, body) {
  const res = await fetch(API + path, {
    method,
    headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}) },
    body: body === undefined ? undefined : JSON.stringify(body),
    signal: AbortSignal.timeout(120_000),
  });
  const text = await res.text();
  if (!res.ok) {
    let detail = text;
    try { const j = JSON.parse(text); detail = j.detail || j.title || text; } catch { /* texto plano */ }
    throw new Error(`${method} ${path} → ${res.status} ${detail}`);
  }
  return text ? JSON.parse(text) : null;
}

async function main() {
  console.log(`API: ${API}  (${APPLY ? 'APLICANDO cambios' : 'solo vista previa, usa --aplicar para guardar'})`);
  console.log('Despertando la API (en Render puede tardar ~1 minuto)...');
  await fetch(API + '/health', { signal: AbortSignal.timeout(180_000) });

  const email = opt('--email', null) ?? await ask('Correo de administrador: ');
  const password = process.env.TAFFY_ADMIN_PASSWORD ?? await askHidden('Contraseña: ');
  token = (await call('POST', '/api/auth/admin/login', { email, password })).accessToken;
  console.log('Sesión iniciada.\n');

  const categories = await call('GET', '/api/admin/categories');
  const products = await call('GET', '/api/admin/products');
  const changes = [];

  // 1) Categorías: nombre, ícono y orden del menú impreso.
  const catIdByName = new Map();
  MENU.forEach((c, i) => {
    const names = [c.name, ...(c.old ?? [])].map(norm);
    const found = categories.find((x) => names.includes(norm(x.name)));
    if (!found) { changes.push({ kind: 'cat-new', c, sortOrder: i + 1 }); return; }
    catIdByName.set(c.name, found.id);
    if (found.name !== c.name || found.icon !== c.icon || found.sortOrder !== i + 1) {
      changes.push({ kind: 'cat', id: found.id, from: found, body: { name: c.name, icon: c.icon, sortOrder: i + 1 } });
    }
  });
  // Las demás categorías van al final, en su orden actual.
  categories
    .filter((x) => !MENU.some((c) => [c.name, ...(c.old ?? [])].map(norm).includes(norm(x.name))))
    .forEach((x, i) => {
      const sortOrder = MENU.length + i + 1;
      if (x.sortOrder !== sortOrder) changes.push({ kind: 'cat', id: x.id, from: x, body: { name: x.name, icon: x.icon, sortOrder } });
    });

  // 2) Platos del menú impreso: crear o actualizar, y dejarlos disponibles.
  const used = new Set();
  for (const c of MENU) {
    c.products.forEach((p, i) => {
      const names = [p.name, ...(p.old ?? [])].map(norm);
      const found = products.find((x) => !used.has(x.id) && names.includes(norm(x.name)));
      const want = { name: p.name, description: p.desc ?? null, price: p.price, isFeatured: !!p.featured, badge: p.badge ?? null, sortOrder: i + 1 };
      if (!found) { changes.push({ kind: 'prod-new', cat: c.name, want }); return; }
      used.add(found.id);
      const diffs = [];
      if (found.name !== want.name) diffs.push(`nombre "${found.name}" → "${want.name}"`);
      if (Number(found.price) !== want.price) diffs.push(`precio ${money(found.price)} → ${money(want.price)}`);
      if ((found.description ?? null) !== want.description) diffs.push('descripción');
      if (found.isFeatured !== want.isFeatured) diffs.push(want.isFeatured ? 'destacado' : 'no destacado');
      if ((found.badge ?? null) !== want.badge) diffs.push(`etiqueta "${found.badge ?? ''}" → "${want.badge ?? ''}"`);
      if (found.sortOrder !== want.sortOrder) diffs.push('orden');
      if (found.categoryName !== c.name) diffs.push(`categoría "${found.categoryName}" → "${c.name}"`);
      if (diffs.length) changes.push({ kind: 'prod', found, cat: c.name, want, diffs });
      if (!found.isAvailable && found.stock !== 0) changes.push({ kind: 'show', found });
    });
  }

  // 3) Lo que no está en el menú impreso: se oculta de la web (no se borra).
  for (const x of products) {
    if (!used.has(x.id) && x.isAvailable) changes.push({ kind: 'hide', found: x });
  }

  if (!changes.length) { console.log('El menú ya está igual al impreso. Nada que cambiar.'); return; }

  for (const ch of changes) {
    switch (ch.kind) {
      case 'cat': console.log(`Categoría  "${ch.from.name}": ${ch.from.name !== ch.body.name ? `se llama "${ch.body.name}", ` : ''}orden ${ch.body.sortOrder}`); break;
      case 'cat-new': console.log(`Categoría  nueva "${ch.c.name}"`); break;
      case 'prod': console.log(`Plato      ${ch.want.name}: ${ch.diffs.join(', ')}`); break;
      case 'prod-new': console.log(`Plato      nuevo "${ch.want.name}" ${money(ch.want.price)} en ${ch.cat}`); break;
      case 'show': console.log(`Mostrar    ${ch.found.name}`); break;
      case 'hide': console.log(`Ocultar    ${ch.found.name} (${ch.found.categoryName}, ${money(ch.found.price)})`); break;
    }
  }
  console.log(`\n${changes.length} cambios.`);
  if (!APPLY) { console.log('Vista previa: no se guardó nada. Para aplicarlos, repite el comando con --aplicar'); return; }

  // Aplicar: primero categorías (los platos pueden moverse a ellas).
  for (const ch of changes.filter((x) => x.kind === 'cat-new')) {
    const created = await call('POST', '/api/admin/categories', { name: ch.c.name, icon: ch.c.icon, sortOrder: ch.sortOrder });
    catIdByName.set(ch.c.name, created.id);
  }
  for (const ch of changes.filter((x) => x.kind === 'cat')) await call('PUT', `/api/admin/categories/${ch.id}`, ch.body);
  for (const ch of changes) {
    if (ch.kind === 'prod') {
      const f = ch.found;
      await call('PUT', `/api/admin/products/${f.id}`, { categoryId: catIdByName.get(ch.cat), ...ch.want, imageUrl: f.imageUrl ?? null, stock: f.stock ?? null });
    } else if (ch.kind === 'prod-new') {
      await call('POST', '/api/admin/products', { categoryId: catIdByName.get(ch.cat), ...ch.want, imageUrl: null, stock: null });
    } else if (ch.kind === 'show' || ch.kind === 'hide') {
      await call('PATCH', `/api/admin/products/${ch.found.id}/availability`, { isAvailable: ch.kind === 'show' });
    }
  }
  console.log('Listo: menú actualizado. La web lo muestra al recargar.');
}

main().catch((e) => { console.error('\nError: ' + e.message); process.exit(1); });
