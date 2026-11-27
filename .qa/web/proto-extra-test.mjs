/* Extra headless checks for the web prototype: audit P&L, quick clean, speeds, reset.
   Run from the repo root: node .qa/web/proto-extra-test.mjs */
import fs from 'node:fs';
import vm from 'node:vm';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../..');
const html = fs.readFileSync(path.join(root, 'web_prototype/index.html'), 'utf8');
const js = html.match(/<script>([\s\S]*?)<\/script>/)[1];

const makeEl = id => ({ id, textContent: '', innerHTML: '', className: '', dataset: {}, style: {}, disabled: false,
  addEventListener() {}, setAttribute() {}, removeAttribute() {}, closest() { return null; },
  classList: { add() {}, remove() {}, toggle() {}, contains() { return false; } } });

const els = new Map();
const documentElement = { lang: '', dir: '' };
const document = {
  hidden: false, documentElement, body: { dir: '' },
  getElementById(id) { if (!els.has(id)) els.set(id, makeEl(id)); return els.get(id); },
  addEventListener() {}, querySelector() { return null; }, querySelectorAll() { return []; }
};
const store = new Map();
const localStorage = {
  getItem: k => (store.has(k) ? store.get(k) : null),
  setItem: (k, v) => store.set(k, String(v)),
  removeItem: k => store.delete(k)
};

const sandbox = {
  document, localStorage, console, JSON, Math, Date, String, Number, Array, Object, Intl,
  setTimeout: () => 0, clearTimeout: () => 0, requestAnimationFrame: () => 0, confirm: () => true,
  window: { addEventListener() {}, confirm: () => true }
};
sandbox.globalThis = sandbox;
vm.createContext(sandbox);
vm.runInContext(js, sandbox);

const H = sandbox.window.HotelProto;
const S = H.state;
const M = H.Model;
const clean = s => String(s).replace(/[\u2066\u2069]/g, '');

let pass = 0;
const fails = [];
const check = (name, cond, detail = '') => {
  if (cond) { pass++; console.log('PASS  ' + name); }
  else { fails.push(name + (detail ? ' [' + detail + ']' : '')); console.log('FAIL  ' + name + (detail ? '  [' + detail + ']' : '')); }
};

const guest = (id, party, nights, budget) => ({
  id, nameEn: 'Test Guest', nameAr: 'ضيف اختبار', party, nights, budgetCents: budget,
  state: 'waiting', roomId: null, arrivalDay: S.day, departureDay: S.day + nights,
  patienceLeftMs: 60000, patienceTotalMs: 60000
});

// --- speed ladder ---------------------------------------------------------
const segLabels = () => els.get('speedSeg').innerHTML.match(/>([^<]+)<\/button>/g).map(m => m.slice(1, -9));
H.render();
check('speed buttons are 1x/2x/3x/Pause', JSON.stringify(segLabels()) === JSON.stringify(['1×', '2×', '3×', 'Pause']), segLabels().join(','));
check('default speed is 1x', S.speed === 1);

// --- quick clean ----------------------------------------------------------
S.guests.length = 0;
S.guests.push(guest('q1', 1, 1, 50000));
M.checkIn('q1', '101');
const guestDeparture = M.guest('q1').departureDay;
S.day = guestDeparture; S.hour = 10; S.minute = 59; S.minuteCarryMs = 0;
M.tick(1200);
check('checkout leaves the room dirty', M.room('101').status === 'dirty');
check('housekeeping job is running', M.room('101').taskLeftMs > 0, M.room('101').taskLeftMs);

const cashBefore = S.balanceCents;
const quick = M.quickClean('101');
check('quick clean accepted on a dirty room', quick.ok);
check('quick clean makes the room vacant', M.room('101').status === 'vacant');
check('quick clean clears the job', M.room('101').taskLeftMs === 0);
check('quick clean is free', S.balanceCents === cashBefore);
check('quick clean refused on a vacant room', M.quickClean('101').reason === 'failNoClean');

// --- maintenance is booked into the audit ---------------------------------
const cashBeforeRepair = S.balanceCents;
const logBefore = S.log.length;
M.requestRepair('102');
check('repair costs the call-out fee', M.room('102').status === 'repair' && cashBeforeRepair - S.balanceCents === 15000);
check('maintenance cost is booked for the audit', S.audit.maintenanceCents === 15000, S.audit.maintenanceCents);
check('repair writes an activity line', S.log.length > logBefore);

// --- night audit P&L ------------------------------------------------------
S.guests.length = 0;
S.guests.push(guest('a1', 2, 3, 200000));
M.checkIn('a1', '202');           // $249 x 3 = $747, occupancy 1/4
const revenue = S.audit.revenueCents;
const maintenance = S.audit.maintenanceCents;
S.day = 4; S.hour = 2; S.minute = 59; S.minuteCarryMs = 0;
M.tick(1200);

const r = S.auditReport;
check('audit opens at 03:00', S.auditOpen === true && S.hour === 3);
check('report occupancy percent', r.occupancyPct === 25, r.occupancyPct + '% ' + r.occupied + '/' + r.total);
check('report room nights sold', r.roomNights === 4, r.roomNights); // 1 earlier + 3 from a1
check('report daily revenue', r.revenueCents === revenue, clean(H.money(r.revenueCents)));
check('report maintenance costs', r.maintenanceCents === maintenance && maintenance === 15000, r.maintenanceCents);
check('report net profit = revenue - maintenance', r.netCents === revenue - maintenance, r.netCents);
check('audit accumulators reset', S.audit.revenueCents === 0 && S.audit.maintenanceCents === 0 && S.audit.roomNights === 0);

H.render();
const rows = els.get('auditRows').innerHTML;
check('modal lists the five P&L rows', ['25%', '3', 'Net profit', 'Maintenance costs', 'Daily revenue']
  .every(text => rows.includes(text)), rows.length + ' chars');
check('approve button label', clean(els.get('auditOk').textContent) === 'Approve & start next day', els.get('auditOk').textContent);

// --- day rollover ---------------------------------------------------------
S.auditOpen = false; S.auditReport = null; S.speed = 1;
S.day = 9; S.hour = 23; S.minute = 59; S.minuteCarryMs = 0;
M.tick(1200);
check('midnight does not advance the business day', S.day === 9 && S.hour === 0, 'day ' + S.day + ' ' + S.hour + ':00');

// --- persistence keeps the new audit fields -------------------------------
S.audit.maintenanceCents = 4500;
H.save();
const raw = store.get('sunsetBay.hotel.prototype.v1');
check('save includes maintenance costs', raw.includes('"maintenanceCents"'), raw.length + ' bytes');
const saved = S.balanceCents;
S.balanceCents = 7;
check('load restores state', H.load() === true && H.state.balanceCents === saved);

// --- localisation of the new strings --------------------------------------
H.state.lang = 'ar'; H.render();   // load() replaced the state object, so re-read it
check('Arabic audit label', H.t('auditNet') === 'صافي الربح', H.t('auditNet'));
check('Arabic quick-clean label', H.t('cleanNow') === 'تنظيف فوري', H.t('cleanNow'));
H.state.lang = 'ar';
check('Arabic occupancy wording', H.t('auditOccupancy') === 'نسبة الإشغال');
check('Arabic Out of Order badge', H.t('repair') === 'خارج الخدمة');
check('English Needs Cleaning badge', (H.state.lang = 'en', H.t('dirty')) === 'Needs Cleaning');
H.state.lang = 'en'; H.render();
check('reset button label', clean(els.get('newBtn').textContent) === 'Reset', els.get('newBtn').textContent);

console.log('\nRESULT: ' + pass + ' passed, ' + fails.length + ' failed');
if (fails.length) { fails.forEach(f => console.log('  - ' + f)); process.exit(1); }
