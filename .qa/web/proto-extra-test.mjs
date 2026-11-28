/* Headless checks for the web prototype, including Phase 2 (VIP profiles,
   blacklist, folios, lost & found, OTA commission, reviews, inspection, audit
   KPIs) and Phase 3 (room upgrades, staff hire/fire + automation + payroll,
   floor 2 expansion to 8 rooms, daily utilities in the night audit).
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
const M = H.Model;
const C = H.constants;
const realRandom = Math.random;
const clean = s => String(s).replace(/[\u2066\u2069]/g, '');
const st = () => H.state;

let pass = 0;
const fails = [];
const check = (name, cond, detail = '') => {
  if (cond) { pass++; console.log('PASS  ' + name); }
  else { fails.push(name + (detail ? ' [' + detail + ']' : '')); console.log('FAIL  ' + name + (detail ? '  [' + detail + ']' : '')); }
};

/* Every section starts from a known hotel. */
const reset = () => {
  const s = st();
  s.day = 1; s.hour = 8; s.minute = 0; s.minuteCarryMs = 0;
  s.balanceCents = 100000;
  s.guests.length = 0;
  s.rooms = H.createState().rooms;
  s.audit = { roomNights: 0, revenueCents: 0, extrasCents: 0, commissionCents: 0, maintenanceCents: 0,
    payrollCents: 0, utilitiesCents: 0 };
  s.auditOpen = false; s.auditReport = null;
  s.starRating = 3; s.reviews.length = 0; s.lostItems.length = 0;
  s.blacklist.length = 0; s.folios.length = 0;
  s.log.length = 0;
  s.speed = 1; s.lastSpeed = 1; s.spawnInMs = 4000;
  s.staff.length = 0; s.floorTwoUnlocked = false;
};

const guest = (id, party, nights, budget, extra = {}) => Object.assign({
  id, nameEn: 'Test Guest ' + id, nameAr: 'ضيف اختبار ' + id, party, nights, budgetCents: budget,
  state: 'waiting', roomId: null, arrivalDay: st().day, departureDay: st().day + nights,
  patienceLeftMs: 60000, patienceTotalMs: 60000,
  isVip: false, preference: 'none', channel: 'walkIn', satisfaction: 80,
  preferenceMatched: false, roomWasInspected: false, isBlacklisted: false
}, extra);

// --- speed ladder ---------------------------------------------------------
const segLabels = () => els.get('speedSeg').innerHTML.match(/>([^<]+)<\/button>/g).map(m => m.slice(1, -9));
H.render();
check('speed buttons are 1x/2x/3x/Pause', JSON.stringify(segLabels()) === JSON.stringify(['1×', '2×', '3×', 'Pause']), segLabels().join(','));
check('default speed is 1x', st().speed === 1);

// --- quick clean ----------------------------------------------------------
reset();
st().guests.push(guest('q1', 1, 1, 50000));
M.checkIn('q1', '101');
const guestDeparture = M.guest('q1').departureDay;
st().day = guestDeparture; st().hour = 10; st().minute = 59; st().minuteCarryMs = 0;
sandbox.Math.random = () => 0.99;   // no random extras during the rollover
M.tick(1200);
sandbox.Math.random = realRandom;
check('checkout leaves the room dirty', M.room('101').status === 'dirty');
check('housekeeping job is running', M.room('101').taskLeftMs > 0, M.room('101').taskLeftMs);

const cashBefore = st().balanceCents;
const quick = M.quickClean('101');
check('quick clean accepted on a dirty room', quick.ok);
check('quick clean makes the room vacant', M.room('101').status === 'vacant');
check('quick clean clears the job', M.room('101').taskLeftMs === 0);
check('quick clean is free', st().balanceCents === cashBefore);
check('quick clean refused on a vacant room', M.quickClean('101').reason === 'failNoClean');

// --- maintenance is booked into the audit ---------------------------------
reset();
const cashBeforeRepair = st().balanceCents;
const logBefore = st().log.length;
M.requestRepair('102');
check('repair costs the call-out fee', M.room('102').status === 'repair' && cashBeforeRepair - st().balanceCents === 15000);
check('maintenance cost is booked for the audit', st().audit.maintenanceCents === 15000, st().audit.maintenanceCents);
check('repair writes an activity line', st().log.length > logBefore);

// --- night audit P&L and the new KPIs -------------------------------------
reset();
st().guests.push(guest('w1', 1, 1, 50000, { channel: 'walkIn' }));      // 101 @ $89
M.checkIn('w1', '101');
st().guests.push(guest('o1', 2, 1, 50000, { channel: 'ota' }));         // 102 @ $135, 10% commission
M.checkIn('o1', '102');
M.postExtraCharge('w1', 'minibar');                                     // $25
M.postExtraCharge('w1', 'laundry');                                     // $18
const settled = M.settleFolio(M.guest('w1'));
M.requestRepair('201');                                                 // $150, 201 not sellable

st().day = 4; st().hour = 2; st().minute = 59; st().minuteCarryMs = 0;
M.tick(1200);

const r = st().auditReport;
check('audit opens at 03:00', st().auditOpen === true && st().hour === 3);
check('folio settled extras before the audit', settled === 4300, settled);
check('report room revenue (gross)', r.revenueCents === 22400, r.revenueCents);
check('report extras revenue', r.extrasCents === 4300, r.extrasCents);
check('report OTA commission', r.commissionCents === 1350, r.commissionCents);
check('report maintenance costs', r.maintenanceCents === 15000, r.maintenanceCents);
check('report sellable rooms excludes out-of-order', r.sellableRooms === 3, r.sellableRooms);
check('report occupancy uses sellable rooms', r.occupancyPct === 67, r.occupancyPct + '% ' + r.occupied + '/' + r.sellableRooms);
check('report room nights sold', r.roomNights === 2, r.roomNights);
check('report ADR = room revenue / room nights', r.adrCents === 11200, r.adrCents);
check('report RevPAR = room revenue / sellable rooms', r.revParCents === 7467, r.revParCents);
// Phase 3 adds the daily utilities bill ($40 + $10 per occupied room = $60 here).
check('report utilities cost', r.utilitiesCents === 6000, r.utilitiesCents);
check('report payroll is zero with no staff', r.payrollCents === 0, r.payrollCents);
check('report net = revenue + extras - costs - payroll - utilities', r.netCents === 4350, r.netCents);
check('audit accumulators reset', st().audit.revenueCents === 0 && st().audit.extrasCents === 0 &&
  st().audit.commissionCents === 0 && st().audit.maintenanceCents === 0 && st().audit.roomNights === 0);

H.render();
const rows = els.get('auditRows').innerHTML;
check('modal lists the expanded KPI rows', ['ADR', 'RevPAR', 'Extras revenue', 'OTA commissions',
  'Sellable rooms', 'Net profit', 'Daily revenue', 'Payroll', 'Utilities'].every(text => rows.includes(text)),
  rows.length + ' chars');
check('approve button label', clean(els.get('auditOk').textContent) === 'Approve & start next day', els.get('auditOk').textContent);

// --- day rollover ---------------------------------------------------------
st().auditOpen = false; st().auditReport = null; st().speed = 1;
st().day = 9; st().hour = 23; st().minute = 59; st().minuteCarryMs = 0;
M.tick(1200);
check('midnight does not advance the business day', st().day === 9 && st().hour === 0, 'day ' + st().day + ' ' + st().hour + ':00');

// --- persistence keeps the new audit fields -------------------------------
st().audit.maintenanceCents = 4500;
H.save();
const raw = store.get('sunsetBay.hotel.prototype.v1');
check('save includes maintenance costs', raw.includes('"maintenanceCents"'), raw.length + ' bytes');
check('save is version 3', raw.includes('"version":3'));
const saved = st().balanceCents;
st().balanceCents = 7;
check('load restores state', H.load() === true && st().balanceCents === saved);

// --- localisation of the earlier strings ----------------------------------
st().lang = 'ar'; H.render();
check('Arabic audit label', H.t('auditNet') === 'صافي الربح', H.t('auditNet'));
check('Arabic quick-clean label', H.t('cleanNow') === 'تنظيف فوري', H.t('cleanNow'));
check('Arabic occupancy wording', H.t('auditOccupancy') === 'نسبة الإشغال');
check('Arabic Out of Order badge', H.t('repair') === 'خارج الخدمة');
st().lang = 'en';
check('English Needs Cleaning badge', H.t('dirty') === 'Needs Cleaning');
H.render();
check('reset button label', clean(els.get('newBtn').textContent) === 'Reset', els.get('newBtn').textContent);

/* ======================================================================== */
/* Phase 2                                                                  */
/* ======================================================================== */

// --- constants and catalogues ---------------------------------------------
check('OTA commission is 10%', C.OTA_COMMISSION_RATE === 0.10);
check('extra catalogue prices', JSON.stringify(C.EXTRA_CATALOG.map(e => [e.type, e.priceCents])) ===
  JSON.stringify([['minibar', 2500], ['laundry', 1800], ['breakfast', 1500]]));

// --- guest profile mix ----------------------------------------------------
reset();
for (let i = 0; i < 60; i += 1) M.spawnGuest();
const spawned = st().guests;
const channels = new Set(spawned.map(g => g.channel));
const prefs = new Set(spawned.map(g => g.preference));
check('every spawned guest has a booking channel', [...channels].every(c => c === 'ota' || c === 'walkIn'), [...channels].join(','));
check('every spawned guest has a valid preference', [...prefs].every(p => C.PREFERENCES.concat('none').includes(p)), [...prefs].join(','));
check('spawn mix contains VIPs and regular guests', spawned.some(g => g.isVip) && spawned.some(g => !g.isVip));
check('spawn mix contains OTA and walk-in bookings', channels.has('ota') && channels.has('walkIn'));
check('every VIP wants something', spawned.filter(g => g.isVip).every(g => g.preference !== 'none'));
check('satisfaction starts within 65-95', spawned.every(g => g.satisfaction >= 65 && g.satisfaction <= 95));

// --- reputation drives demand --------------------------------------------
st().starRating = 1;
const slowInterval = M.effectiveSpawnInterval();
st().starRating = 5;
const fastInterval = M.effectiveSpawnInterval();
st().starRating = 3;
const midInterval = M.effectiveSpawnInterval();
check('one star hotel fills slower than five stars', slowInterval === 16200 && fastInterval === 9000, slowInterval + ' / ' + fastInterval);
check('three star interval sits between', midInterval === 12600, midInterval);

// --- preference matching --------------------------------------------------
check('high floor matches 201 but not 101',
  M.matchesPreference('highFloor', M.room('201')) === true && M.matchesPreference('highFloor', M.room('101')) === false);
check('quiet room only matches a single', M.matchesPreference('quietRoom', M.room('101')) === true &&
  M.matchesPreference('quietRoom', M.room('102')) === false);
check('suite only matches the suite', M.matchesPreference('suiteOnly', M.room('202')) === true &&
  M.matchesPreference('suiteOnly', M.room('201')) === false);
check('no preference always matches', ['101', '102', '201', '202'].every(id => M.matchesPreference('none', M.room(id))));

// --- room inspection ------------------------------------------------------
reset();
check('inspect accepts a vacant room', M.inspectRoom('101').ok && M.room('101').inspected === true);
check('inspect refuses an already inspected room', M.inspectRoom('101').reason === 'failInspected');
st().guests.push(guest('occ1', 1, 1, 50000));
M.checkIn('occ1', '102');
check('inspect refuses an occupied room', M.inspectRoom('102').reason === 'failRoomBusy');
M.requestRepair('101');
check('repair drops a stale inspection flag', M.room('101').inspected === false);

reset();
M.inspectRoom('101');
st().guests.push(guest('ins1', 1, 1, 50000, { satisfaction: 70 }));
M.checkIn('ins1', '101');
check('check-in records the inspection', M.guest('ins1').roomWasInspected === true);
check('inspected room adds 8 satisfaction points', M.guest('ins1').satisfaction === 78, M.guest('ins1').satisfaction);
check('assigning the guest consumes the inspection flag', M.room('101').inspected === false);

// --- VIP preference bonuses ----------------------------------------------
reset();
M.inspectRoom('202');
st().guests.push(guest('vip1', 2, 1, 200000, { isVip: true, preference: 'suiteOnly', satisfaction: 70 }));
M.checkIn('vip1', '202');
check('VIP preference match grants +14', M.guest('vip1').satisfaction === 92, M.guest('vip1').satisfaction);
check('VIP match is recorded on the guest', M.guest('vip1').preferenceMatched === true);

reset();
st().guests.push(guest('vip2', 1, 1, 200000, { isVip: true, preference: 'suiteOnly', satisfaction: 70 }));
M.checkIn('vip2', '101');
check('VIP preference miss costs 18', M.guest('vip2').satisfaction === 52, M.guest('vip2').satisfaction);
check('VIP mismatch is recorded', M.guest('vip2').preferenceMatched === false);

// --- OTA commission -------------------------------------------------------
reset();
const balanceBeforeOta = st().balanceCents;
st().guests.push(guest('ota1', 2, 3, 200000, { channel: 'ota' }));
M.checkIn('ota1', '202');                                   // $249 x 3 = $747 gross
check('OTA check-in keeps gross room revenue', st().audit.revenueCents === 74700, st().audit.revenueCents);
check('OTA commission is 10% of the stay', st().audit.commissionCents === 7470, st().audit.commissionCents);
check('cash received is net of commission', st().balanceCents - balanceBeforeOta === 74700 - 7470,
  st().balanceCents - balanceBeforeOta);

reset();
const balanceBeforeWalkIn = st().balanceCents;
st().guests.push(guest('wi1', 1, 1, 50000, { channel: 'walkIn' }));
M.checkIn('wi1', '101');
check('walk-in pays no commission', st().audit.commissionCents === 0 && st().balanceCents - balanceBeforeWalkIn === 8900);

// --- folios and extras ----------------------------------------------------
reset();
st().guests.push(guest('f1', 1, 1, 50000));
M.checkIn('f1', '101');
const balanceBeforeExtras = st().balanceCents;
check('check-in opens a folio', M.folioFor('f1') !== null);
M.postExtraCharge('f1', 'minibar');
M.postExtraCharge('f1', 'laundry');
M.postExtraCharge('f1', 'breakfast');
check('extras are itemized on the folio', M.folioFor('f1').charges.length === 3);
check('folio total adds the menu prices', M.folioTotal('f1') === 5800, M.folioTotal('f1'));
check('the fourth extra is refused', M.postExtraCharge('f1', 'minibar').ok === false);
check('posting extras takes no cash yet', st().balanceCents === balanceBeforeExtras);
check('extras settle into cash at check-out', M.settleFolio(M.guest('f1')) === 5800 && st().balanceCents === balanceBeforeExtras + 5800);
check('settled extras are booked as extras revenue', st().audit.extrasCents === 5800, st().audit.extrasCents);
check('a folio cannot be settled twice', M.settleFolio(M.guest('f1')) === 0);
check('the settled folio is closed', M.folioFor('f1') === null);

// extras accrue automatically and settle at the 11:00 check-out
reset();
st().guests.push(guest('f2', 1, 1, 50000));
M.checkIn('f2', '101');
const f2Departure = M.guest('f2').departureDay;
const balanceBefore11 = st().balanceCents;
st().day = f2Departure; st().hour = 10; st().minute = 59; st().minuteCarryMs = 0;
sandbox.Math.random = () => 0.01;      // always posts an extra, never finds an item
M.tick(1200);
sandbox.Math.random = realRandom;
check('hourly extras post while the guest is in house', st().audit.extrasCents > 0, st().audit.extrasCents);
check('11:00 check-out posts the extras to cash', st().balanceCents === balanceBefore11 + st().audit.extrasCents);
check('check-out leaves no open folio', M.folioFor('f2') === null);
check('check-out leaves a review', st().reviews.length === 1);

// --- lost & found ---------------------------------------------------------
reset();
const lostRoom = H.state.rooms[0];
lostRoom.status = 'dirty';
lostRoom.lastGuestId = 'gL';
lostRoom.lastGuestNameEn = 'Layla Hassan';
lostRoom.lastGuestNameAr = 'ليلى حسن';

sandbox.Math.random = () => 0.99;
check('high roll finds nothing', M.addLostItem(lostRoom) === null);
sandbox.Math.random = () => 0.01;
const found = M.addLostItem(lostRoom);
sandbox.Math.random = realRandom;
check('low roll finds an item', !!found && found.type === 'watch', found && found.type);
check('found item remembers the room and owner', found.roomNumber === '101' && found.guestNameEn === 'Layla Hassan');
check('found item is listed as unclaimed', M.openLostItems().length === 1);

const balanceBeforeTip = st().balanceCents;
const returned = M.returnLostItem(found.id);
check('returning an item succeeds', returned.ok === true);
check('returning pays the owner tip', st().balanceCents === balanceBeforeTip + 3000, st().balanceCents - balanceBeforeTip);
check('returning lifts the rating with a 5 star note', st().reviews[0].stars === 5 && st().reviews[0].commentKey === 'reviewLostItem');
check('a returned item leaves the open list', M.openLostItems().length === 0);
check('returning twice is refused', M.returnLostItem(found.id).reason === 'failItemReturned');
check('returning an unknown item is refused', M.returnLostItem('nope').reason === 'failItemMissing');

// --- reviews and star rating ---------------------------------------------
reset();
st().guests.push(guest('rv1', 1, 1, 50000, { satisfaction: 90 }));
M.checkIn('rv1', '101');
st().day = M.guest('rv1').departureDay; st().hour = 10; st().minute = 59; st().minuteCarryMs = 0;
sandbox.Math.random = () => 0.99;
M.tick(1200);
const firstReview = st().reviews[0];
check('check-out builds a review from satisfaction', !!firstReview && firstReview.stars === 5, firstReview && firstReview.stars);
check('review stores a localisation key, not English text', firstReview.commentKey === 'reviewStars5');
check('one five star review makes a five star hotel', st().starRating === 5, st().starRating);

st().guests.push(guest('rv2', 1, 1, 50000, { satisfaction: 60 }));
M.checkIn('rv2', '102');
st().day = M.guest('rv2').departureDay; st().hour = 10; st().minute = 59; st().minuteCarryMs = 0;
M.tick(1200);
sandbox.Math.random = realRandom;
check('second review is three stars', st().reviews[0].stars === 3, st().reviews[0].stars);
check('star rating averages the rolling window', st().starRating === 4, st().starRating);
check('reviews are newest first', st().reviews[0].guestId === 'rv2' && st().reviews[1].guestId === 'rv1');

// --- blacklist ------------------------------------------------------------
reset();
st().guests.push(guest('bl1', 1, 1, 50000, { nameEn: 'Omar Nasser', nameAr: 'عمر ناصر' }));
const blGuest = M.guest('bl1');
check('blacklisting a waiting guest succeeds', M.blacklistGuest('bl1').ok === true);
check('blacklisted guest is flagged', blGuest.isBlacklisted === true && M.isBlacklisted(blGuest) === true);
check('blacklisted guest leaves the queue', M.waiting().length === 0);
check('blacklisting the same guest twice is refused', M.blacklistGuest('bl1').ok === false);

st().guests.push(guest('bl2', 1, 1, 50000, { nameEn: 'Omar Nasser', nameAr: 'عمر ناصر' }));
const twin = M.guest('bl2');
check('the same person cannot return under a fresh record', M.isBlacklisted(twin) === true);
check('a blacklisted guest is refused at check-in', M.checkIn('bl2', '101').reason === 'failBlacklisted');
st().guests.push(guest('bl3', 1, 1, 50000, { nameEn: 'Sara Karim' }));
check('a different guest is still welcome', M.checkIn('bl3', '101').ok === true);

H.save();
check('blacklist survives save and load', H.load() === true && st().blacklist.length === 1);
st().guests.push(guest('bl4', 1, 1, 50000, { nameEn: 'Omar Nasser' }));
check('loaded blacklist still refuses the guest', M.checkIn('bl4', '102').reason === 'failBlacklisted');

// --- v1 save compatibility ------------------------------------------------
reset();
H.save();
const v1Payload = JSON.parse(store.get('sunsetBay.hotel.prototype.v1'));
v1Payload.version = 1;
v1Payload.day = 2; v1Payload.hour = 9; v1Payload.minute = 15;
v1Payload.balanceCents = 123456;
v1Payload.audit = { roomNights: 3, revenueCents: 50000, maintenanceCents: 0 };
delete v1Payload.starRating; delete v1Payload.reviews; delete v1Payload.lostItems;
delete v1Payload.blacklist; delete v1Payload.folios;
store.set('sunsetBay.hotel.prototype.v1', JSON.stringify(v1Payload));

check('version 1 save still loads', H.load() === true);
check('version 1 balance is preserved', st().balanceCents === 123456);
check('version 1 audit gains the new KPI fields', st().audit.extrasCents === 0 && st().audit.commissionCents === 0);
check('version 1 save defaults to a three star hotel', st().starRating === 3);
check('version 1 save gets empty Phase 2 collections', st().reviews.length === 0 &&
  st().lostItems.length === 0 && st().blacklist.length === 0 && st().folios.length === 0);
check('loaded save is upgraded to version 3', st().version === 3);

// --- version 2 round trip -------------------------------------------------
reset();
st().starRating = 4.2;
st().reviews.push({ id: 'r1', guestId: 'x', guestNameEn: 'A', guestNameAr: 'ب', stars: 4, commentKey: 'reviewStars4', day: 1, vip: false, ota: true, preferenceMatched: true });
st().lostItems.push({ id: 'li1', type: 'phone', roomNumber: '101', guestId: 'x', guestNameEn: 'A', guestNameAr: 'ب', foundDay: 1, returned: false });
st().blacklist.push({ guestId: 'y', guestName: 'Bad Guest', day: 1 });
H.render();
H.save();
check('save includes reviews and lost items',
  store.get('sunsetBay.hotel.prototype.v1').includes('"reviewStars4"') &&
  store.get('sunsetBay.hotel.prototype.v1').includes('"li1"'));
check('load restores star rating, reviews, items and blacklist', H.load() === true &&
  st().starRating === 4.2 && st().reviews.length === 1 && st().lostItems.length === 1 && st().blacklist.length === 1);
check('load restores a room inspection flag', (() => {
  st().rooms = H.createState().rooms;
  st().rooms[0].inspected = true;
  H.save(); H.load();
  return st().rooms[0].inspected === true;
})());

// --- phase 2 UI -----------------------------------------------------------
reset(); st().lang = 'en'; H.render();
check('header shows the star rating', /★ 3\.0/.test(clean(els.get('starChip').textContent)), els.get('starChip').textContent);

st().guests.push(guest('ui1', 1, 2, 200000, { isVip: true, channel: 'ota', preference: 'quietRoom' }));
reset(); st().guests.push(guest('ui2', 1, 2, 200000, { isVip: true, channel: 'ota', preference: 'quietRoom' }));
H.render();
const queueHtml = els.get('queueList').innerHTML;
check('queue card shows a VIP badge', queueHtml.includes('VIP'));
check('queue card shows the preference', queueHtml.includes('Prefers: Quiet room'));
check('queue card shows the booking channel', queueHtml.includes('BookNow (OTA)'));

H.pickGuest('ui2');
check('blacklist button enables with a waiting guest selected', els.get('blacklistBtn').disabled === false);
H.pickRoom('');
check('blacklist button label is localised', els.get('blacklistBtn').textContent === 'Blacklist');

reset(); M.inspectRoom('101'); H.render();
check('inspected room shows its badge', els.get('roomsGrid').innerHTML.includes('Inspected'));

st().guests.push(guest('ui3', 1, 1, 50000));
M.checkIn('ui3', '102');
M.postExtraCharge('ui3', 'minibar');
H.render();
check('occupied room shows its folio total', els.get('roomsGrid').innerHTML.includes('Extras:'));

reset();
const uiRoom = st().rooms[0];
uiRoom.lastGuestNameEn = 'Maya Farouk';
uiRoom.lastGuestNameAr = 'مايا فاروق';
sandbox.Math.random = () => 0.01;
M.addLostItem(uiRoom);
sandbox.Math.random = realRandom;
H.render();
check('lost and found lists the item with a return action', els.get('foundList').innerHTML.includes('data-action="return-item"') &&
  els.get('foundList').innerHTML.includes('Watch'));
check('lost and found header counts unclaimed items', clean(els.get('foundSub').textContent) === '1 unclaimed',
  els.get('foundSub').textContent);
check('reviews panel has an empty state', els.get('reviewsList').innerHTML.includes('No reviews yet'));

M.returnLostItem(st().lostItems[0].id);
H.render();
check('returned item appears in the reviews panel', els.get('reviewsList').innerHTML.includes('★★★★★') &&
  els.get('reviewsList').innerHTML.includes('returned my lost item'));

// --- bilingual parity for every Phase 2 string ----------------------------
const phase2Keys = [
  'vip', 'preferencePrefix', 'prefNone', 'prefHighFloor', 'prefQuietRoom', 'prefSuiteOnly',
  'channelWalkIn', 'channelOta', 'commissionCharged', 'folioLine', 'extrasMinibar', 'extrasLaundry',
  'extrasBreakfast', 'extraPosted', 'folioSettled', 'blacklist', 'blacklisted', 'failBlacklisted',
  'inspect', 'inspected', 'inspectedToast', 'failInspected', 'lostFound', 'lostFoundSub', 'lostFoundEmpty',
  'lostItemWatch', 'lostItemPhone', 'lostItemPassport', 'lostItemSunglasses', 'lostItemLine', 'lostItemFound',
  'lostItemReturn', 'lostItemReturned', 'failItemReturned', 'failItemMissing', 'reviews', 'reviewsEmpty',
  'reviewReceived', 'reviewStars5', 'reviewStars4', 'reviewStars3', 'reviewStars2', 'reviewStars1',
  'reviewLostItem', 'auditSellable', 'auditAdr', 'auditRevPar', 'auditExtras', 'auditCommission'
];

st().lang = 'en';
const missingEn = phase2Keys.filter(key => H.t(key) === key);
check('every Phase 2 key has English text', missingEn.length === 0, missingEn.join(','));

st().lang = 'ar';
const missingAr = phase2Keys.filter(key => {
  const value = H.t(key);
  return value === key || !/[\u0600-\u06FF]/.test(value);
});
check('every Phase 2 key has Arabic text', missingAr.length === 0, missingAr.join(','));
check('Arabic VIP badge', H.t('vip') === 'كبار الشخصيات', H.t('vip'));
check('Arabic ADR label', H.t('auditAdr').startsWith('متوسط سعر الغرفة'), H.t('auditAdr'));
check('Arabic return label', H.t('lostItemReturn') === 'إرجاع', H.t('lostItemReturn'));
check('Arabic review comment', H.t('reviewStars2').length > 0 && H.t('reviewStars2') !== 'reviewStars2');
check('Arabic empty lost and found', H.t('lostFoundEmpty').includes('الغرف'));
st().lang = 'en'; H.render();

/* ======================================================================== */
/* Phase 3                                                                  */
/* ======================================================================== */

// --- the hotel now has an expansion wing ----------------------------------
reset();
check('boot builds eight rooms', st().rooms.length === 8, st().rooms.length);
check('four rooms are sellable at boot', M.enabledRooms().length === 4, M.enabledRooms().length);
check('the expansion wing starts locked', M.lockedRooms().length === 4 && M.lockedRooms().every(r => r.expansion));
check('expansion rooms sit on floor 2', M.lockedRooms().every(r => r.floor === 2));
check('locked rooms are excluded from capacity', M.sellable() === 4 && M.vacant() === 4);

// --- room upgrades --------------------------------------------------------
reset();
check('upgrade shop has four items', C.UPGRADE_CATALOG.length === 4);
check('upgrade prices match the Unity catalogue',
  JSON.stringify(C.UPGRADE_CATALOG.map(u => [u.type, u.priceCents, u.rateBonusCents, u.satBonus])) ===
  JSON.stringify([['smartTv', 25000, 1500, 2], ['premiumBed', 40000, 3000, 5],
    ['luxuryAc', 35000, 2200, 3], ['decorPackage', 30000, 1800, 4]]));

const cashBeforeUpgrade = st().balanceCents;
const bought = M.buyUpgrade('101', 'smartTv');
check('buying an upgrade succeeds', bought.ok === true);
check('the upgrade price leaves the balance', st().balanceCents === cashBeforeUpgrade - 25000,
  cashBeforeUpgrade - st().balanceCents);
check('the upgrade is recorded on the room', M.hasUpgrade(M.room('101'), 'smartTv') === true);
check('buying the same upgrade twice is refused', M.buyUpgrade('101', 'smartTv').reason === 'failUpgradeOwned');
check('the saved base rate is untouched', M.room('101').rateCents === 8900, M.room('101').rateCents);
check('the upgrade lifts the effective rate', M.roomRate(M.room('101')) === 10400, M.roomRate(M.room('101')));
check('upgrades on a locked room are refused', M.buyUpgrade('301', 'smartTv').reason === 'failRoomLocked');

st().balanceCents = 100;
check('an upgrade needs cash', M.buyUpgrade('102', 'premiumBed').reason === 'failUpgradeCash');
st().balanceCents = 100000;

st().guests.push(guest('u1', 1, 2, 100000, { satisfaction: 80 }));
const upgraded = M.checkIn('u1', '101');
check('check-in bills the upgraded rate', upgraded.total === 20800, upgraded.total);
check('the upgrade satisfaction bonus reaches the guest', M.guest('u1').satisfaction === 82,
  M.guest('u1').satisfaction);
check('upgrades stack across the catalogue', (() => {
  M.buyUpgrade('102', 'premiumBed');
  M.buyUpgrade('102', 'decorPackage');
  return M.roomRate(M.room('102')) === 13500 + 3000 + 1800 && M.upgradeSatBonus(M.room('102')) === 9;
})(), M.roomRate(M.room('102')));

// --- staff roster and payroll --------------------------------------------
reset();
check('three staff roles on offer', C.STAFF_CATALOG.length === 3);
check('wages match the Unity catalogue',
  JSON.stringify(C.STAFF_CATALOG.map(s => [s.role, s.wageCents])) ===
  JSON.stringify([['housekeeper', 6000], ['receptionist', 7500], ['maintenanceTech', 7000]]));

const hired = M.hire('housekeeper');
check('hiring records the employee', hired.ok === true && M.isHired('housekeeper') && st().staff.length === 1);
check('hiring the same role twice is refused', M.hire('housekeeper').reason === 'failAlreadyHired');
check('payroll totals the daily wages', M.payrollTotal() === 6000, M.payrollTotal());
check('firing removes the employee', M.fire('housekeeper').ok === true && M.isHired('housekeeper') === false);
check('firing someone who is not hired is refused', M.fire('housekeeper').reason === 'failNoRole');

// housekeeper: half the cleaning time and an automatic inspection
reset();
M.hire('housekeeper');
st().guests.push(guest('hk1', 1, 1, 50000));
M.checkIn('hk1', '101');
st().day = M.guest('hk1').departureDay; st().hour = 10; st().minute = 59; st().minuteCarryMs = 0;
sandbox.Math.random = () => 0.99;
M.tick(1200);
check('housekeeper halves the cleaning job', Math.round(M.room('101').taskLeftMs) === C.CLEAN_MS * 0.5,
  M.room('101').taskLeftMs);
M.tick(10000);
sandbox.Math.random = realRandom;
check('housekeeper finishes the room', M.room('101').status === 'vacant', M.room('101').status);
check('housekeeper inspects the room automatically', M.room('101').inspected === true);

// receptionist: slower patience decay and automatic check-ins
reset();
st().guests.push(guest('rc1', 1, 1, 50000));
const patienceBefore = M.guest('rc1').patienceLeftMs;
M.tick(1000);
check('without a receptionist patience drains at full speed',
  M.guest('rc1').patienceLeftMs === patienceBefore - 1000, patienceBefore - M.guest('rc1').patienceLeftMs);

reset();
M.hire('receptionist');
st().guests.push(guest('rc2', 1, 1, 50000));
const patienceHired = M.guest('rc2').patienceLeftMs;
M.tick(1000);
check('receptionist halves the patience decay', M.guest('rc2').patienceLeftMs === patienceHired - 500,
  patienceHired - M.guest('rc2').patienceLeftMs);

reset();
st().guests.push(guest('rc3', 1, 1, 50000));
st().hour = 9; st().minute = 59; st().minuteCarryMs = 0;
M.tick(1200);
check('without a receptionist a guest waits at the desk', M.guest('rc3').state === 'waiting');
M.hire('receptionist');
st().minute = 59; st().minuteCarryMs = 0;
M.tick(1200);
check('the receptionist checks waiting guests in', M.guest('rc3').state === 'staying', M.guest('rc3').state);
check('the automatic check-in fills a real room', M.room('101').status === 'occupied');
check('the receptionist still respects the front desk rules', (() => {
  st().guests.push(guest('rc4', 5, 1, 50000));      // no room sleeps 5
  st().minute = 59; st().minuteCarryMs = 0;
  M.tick(1200);
  return M.guest('rc4').state === 'waiting';
})());

// maintenance technician: cheaper, faster repairs
reset();
check('call-out is $150 without a technician', M.maintenanceCost() === 15000 && M.repairMs() === C.REPAIR_MS);
M.hire('maintenanceTech');
check('technician discounts the call-out to $100', M.maintenanceCost() === 10000, M.maintenanceCost());
check('technician halves the repair time', M.repairMs() === C.REPAIR_MS * 0.5, M.repairMs());
const cashBeforeTechRepair = st().balanceCents;
M.requestRepair('102');
check('repair charges the discounted fee', cashBeforeTechRepair - st().balanceCents === 10000,
  cashBeforeTechRepair - st().balanceCents);
check('repair books the discounted fee in the audit', st().audit.maintenanceCents === 10000);
check('repair job uses the discounted duration', M.room('102').taskTotalMs === C.REPAIR_MS * 0.5);

// --- payroll and utilities at the night audit ----------------------------
reset();
M.hire('housekeeper');
M.hire('receptionist');                                   // $60 + $75 = $135
st().guests.push(guest('pay1', 1, 1, 50000));
M.checkIn('pay1', '101');
const cashBeforeAudit = st().balanceCents;
st().day = 4; st().hour = 2; st().minute = 59; st().minuteCarryMs = 0;
M.tick(1200);

const payrollReport = st().auditReport;
check('the audit charges payroll', payrollReport.payrollCents === 13500, payrollReport.payrollCents);
check('utilities are $40 + $10 per occupied room', payrollReport.utilitiesCents === 5000,
  payrollReport.utilitiesCents);
check('payroll and utilities leave the balance',
  st().balanceCents === cashBeforeAudit - 13500 - 5000, cashBeforeAudit - st().balanceCents);
check('net profit subtracts payroll and utilities',
  payrollReport.netCents === payrollReport.revenueCents + payrollReport.extrasCents -
    payrollReport.maintenanceCents - payrollReport.commissionCents -
    payrollReport.payrollCents - payrollReport.utilitiesCents, payrollReport.netCents);
check('the utilities bill scales with occupancy', M.pendingUtilities() === 5000, M.pendingUtilities());
check('an empty hotel still pays the base utility fee', (() => {
  st().guests.length = 0;
  st().rooms.forEach(room => { if (room.status === 'occupied') { room.status = 'vacant'; room.guestId = null; } });
  return M.pendingUtilities() === 4000;
})(), M.pendingUtilities());

// mandatory costs never overdraw the account
reset();
M.hire('receptionist');
st().balanceCents = 10000;
st().day = 4; st().hour = 2; st().minute = 59; st().minuteCarryMs = 0;
M.tick(1200);
check('payroll takes what is left, never more', st().balanceCents === 0 &&
  st().auditReport.utilitiesCents === 4000 && st().auditReport.payrollCents === 6000,
  st().auditReport.utilitiesCents + '/' + st().auditReport.payrollCents);

// --- floor 2 expansion ----------------------------------------------------
reset();
check('floor 2 starts locked', st().floorTwoUnlocked === false && M.canUnlockFloorTwo() === false);
check('floor 2 needs a 3.5 star rating', M.unlockFloorTwo().reason === 'failFloorTwoStars');
st().starRating = 3.5;
st().balanceCents = 199900;
check('floor 2 needs $2,000', M.unlockFloorTwo().reason === 'failFloorTwoCash');
st().balanceCents = 250000;
const unlocked = M.unlockFloorTwo();
check('floor 2 unlocks at 3.5 stars with the cash', unlocked.ok === true && st().floorTwoUnlocked === true);
check('the unlock costs $2,000', st().balanceCents === 50000, st().balanceCents);
check('all eight rooms are sellable afterwards', M.enabledRooms().length === 8 && M.sellable() === 8);
check('the expansion rooms are no longer locked', M.lockedRooms().length === 0);
check('unlocking twice is refused', M.unlockFloorTwo().reason === 'failFloorTwoOwned');
st().guests.push(guest('f2a', 4, 1, 100000));
check('an expansion room can be sold', M.checkIn('f2a', '304').ok === true && M.room('304').status === 'occupied');
check('expansion room rates match the Unity wing', M.room('304').rateCents === 34900 && M.room('303').rateCents === 24900);

// --- UI -------------------------------------------------------------------
reset(); st().lang = 'en'; H.render();
check('locked rooms render as locked', els.get('roomsGrid').innerHTML.includes('data-status="locked"'));
check('operations panel lists the three roles', ['Housekeeper', 'Receptionist', 'Maintenance Tech']
  .every(name => els.get('opsList').innerHTML.includes(name)));
check('operations panel shows the floor 2 offer', els.get('opsList').innerHTML.includes('Unlock floor 2') &&
  els.get('opsList').innerHTML.includes('$2,000.00'));
check('room cards offer an upgrades button', els.get('roomsGrid').innerHTML.includes('data-action="upgrades"'));

H.pickRoom('101');
M.buyUpgrade('101', 'luxuryAc');
H.render();
check('the room card shows the upgraded rate', els.get('roomsGrid').innerHTML.includes('$111.00'),
  '$89 + $22 = $111');
check('the room card counts installed upgrades', els.get('roomsGrid').innerHTML.includes('Upgrades 1/4'));

st().auditReport = { day: 3, occupied: 1, total: 8, sellableRooms: 8, occupancyPct: 13, guestsInHouse: 1,
  roomNights: 1, revenueCents: 8900, extrasCents: 0, commissionCents: 0, maintenanceCents: 0,
  payrollCents: 7500, utilitiesCents: 5000, adrCents: 8900, revParCents: 1113, netCents: -3600 };
st().auditOpen = true;
H.render();
const auditHtml = els.get('auditRows').innerHTML;
check('audit modal lists payroll and utilities', auditHtml.includes('Payroll') && auditHtml.includes('Utilities'));
check('audit modal shows the payroll amount', auditHtml.includes('$75.00') && auditHtml.includes('$50.00'));
st().auditOpen = false; st().auditReport = null;

// --- bilingual parity for every Phase 3 string ----------------------------
const phase3Keys = [
  'operations', 'staffSub', 'locked', 'lockedRoomHint', 'staffHousekeeper', 'staffReceptionist',
  'staffMaintenanceTech', 'staffHire', 'staffFire', 'staffWage', 'staffOnStaff', 'staffEffectHousekeeper',
  'staffEffectReceptionist', 'staffEffectMaintenanceTech', 'staffHiredToast', 'staffFiredToast',
  'failAlreadyHired', 'failNoRole', 'auditPayroll', 'auditUtilities', 'floorTwoTitle', 'floorTwoDesc',
  'floorTwoBuy', 'floorTwoUnlocked', 'floorTwoToast', 'failFloorTwoStars', 'failFloorTwoCash',
  'failFloorTwoOwned', 'manageUpgrades', 'upgradeTitle', 'upgradeSub', 'upgradeSmartTv', 'upgradePremiumBed',
  'upgradeLuxuryAc', 'upgradeDecorPackage', 'upgradeBuy', 'upgradeOwned', 'upgradeClose', 'upgradeRate',
  'upgradeSat', 'upgradeBought', 'failUpgradeOwned', 'failUpgradeCash', 'failRoomLocked', 'autoCheckedIn'
];

st().lang = 'en';
const missingPhase3En = phase3Keys.filter(key => H.t(key) === key);
check('every Phase 3 key has English text', missingPhase3En.length === 0, missingPhase3En.join(','));
st().lang = 'ar';
const missingPhase3Ar = phase3Keys.filter(key => {
  const value = H.t(key);
  return value === key || !/[\u0600-\u06FF]/.test(value);
});
check('every Phase 3 key has Arabic text', missingPhase3Ar.length === 0, missingPhase3Ar.join(','));
check('Arabic staff label', H.t('staffHousekeeper') === 'مدبرة الغرف', H.t('staffHousekeeper'));
check('Arabic locked badge', H.t('locked') === 'مقفلة', H.t('locked'));
check('Arabic payroll label', H.t('auditPayroll') === 'الرواتب', H.t('auditPayroll'));
st().lang = 'en'; H.render();

// --- persistence ----------------------------------------------------------
reset();
st().starRating = 4;
st().balanceCents = 250000;
M.hire('housekeeper');
M.buyUpgrade('101', 'smartTv');
M.unlockFloorTwo();
H.save();
const savedV3 = JSON.parse(store.get('sunsetBay.hotel.prototype.v1'));
check('save is version 3 with staff and the unlock flag',
  savedV3.version === 3 && savedV3.staff.length === 1 && savedV3.floorTwoUnlocked === true);
st().staff.length = 0; st().floorTwoUnlocked = false; st().rooms = H.createState().rooms;
check('load restores staff, upgrades and floor 2', H.load() === true && M.isHired('housekeeper') &&
  st().floorTwoUnlocked === true && M.hasUpgrade(M.room('101'), 'smartTv') && M.enabledRooms().length === 8);

reset();
H.save();
const v2Payload = JSON.parse(store.get('sunsetBay.hotel.prototype.v1'));
v2Payload.version = 2;
v2Payload.rooms = v2Payload.rooms.filter(room => !room.expansion);
delete v2Payload.staff;
delete v2Payload.floorTwoUnlocked;
store.set('sunsetBay.hotel.prototype.v1', JSON.stringify(v2Payload));
check('a version 2 save still loads', H.load() === true);
check('a version 2 save gains the locked expansion wing', st().rooms.length === 8 && M.lockedRooms().length === 4,
  st().rooms.length + '/' + M.lockedRooms().length);
check('a version 2 save has no staff and no floor 2', st().staff.length === 0 && st().floorTwoUnlocked === false);
check('a version 2 save is upgraded to version 3', st().version === 3, st().version);

console.log('\nRESULT: ' + pass + ' passed, ' + fails.length + ' failed');
if (fails.length) { fails.forEach(f => console.log('  - ' + f)); process.exit(1); }
