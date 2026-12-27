// Read-only: how often did each recent TestFlight build crash, and why? Only GET requests.
// The log of this public repository gets build numbers, counts, the iOS version and the crash reason.
// Tester names, addresses and comments are neither requested nor printed.
import { createPrivateKey, sign } from 'node:crypto';

const APP = '6846642853';
const env = key => { const value = (process.env[key] || '').trim(); delete process.env[key]; return value; };
const id = env('ASC_KEY_ID'), issuer = env('ASC_ISSUER_ID');
let raw = env('ASC_PRIVATE_KEY').replace(/\\n/g, '\n');
if (!raw.includes('BEGIN')) {
  const text = Buffer.from(raw, 'base64').toString();
  raw = text.includes('BEGIN') ? text : `-----BEGIN PRIVATE KEY-----\n${raw}\n-----END PRIVATE KEY-----`;
}
const key = createPrivateKey(raw);
const encode = value => Buffer.from(JSON.stringify(value)).toString('base64url');

async function get(path) {
  const now = Math.floor(Date.now() / 1000);
  const body = encode({ alg: 'ES256', kid: id, typ: 'JWT' }) + '.' +
    encode({ iss: issuer, iat: now - 15, exp: now + 600, aud: 'appstoreconnect-v1' });
  const token = body + '.' + sign('sha256', Buffer.from(body), { key, dsaEncoding: 'ieee-p1363' }).toString('base64url');
  const reply = await fetch('https://api.appstoreconnect.apple.com/v1/' + path,
    { headers: { Authorization: 'Bearer ' + token }, redirect: 'error', signal: AbortSignal.timeout(30000) });
  if (!reply.ok) { console.log('HTTP', reply.status, path.split('?')[0].replace(/[0-9a-f-]{30,}/, '<id>')); return null; }
  return reply.json();
}

const builds = await get(`builds?filter[app]=${APP}&sort=-uploadedDate&limit=8&fields[builds]=version,uploadedDate,processingState`);
for (const build of builds?.data || []) {
  const usage = await get(`builds/${build.id}/metrics/betaBuildUsages`);
  const total = {};
  for (const row of usage?.data || []) for (const point of row.dataPoints || [])
    for (const [name, value] of Object.entries(point.values || {})) total[name] = (total[name] || 0) + value;
  console.log('build', build.attributes.version, build.attributes.processingState, JSON.stringify(total));
}
const crashes = await get(`apps/${APP}/betaFeedbackCrashSubmissions?limit=10&sort=-createdDate&include=build` +
  '&fields[betaFeedbackCrashSubmissions]=createdDate,osVersion,build&fields[builds]=version');
console.log('crash reports sent by testers', crashes?.data?.length ?? 'unavailable');
for (const crash of crashes?.data || []) {
  const build = crashes.included?.find(item => item.id === crash.relationships?.build?.data?.id)?.attributes.version;
  console.log('crash', crash.attributes.createdDate?.slice(0, 10), 'iOS', crash.attributes.osVersion, 'build', build);
  const text = (await get(`betaFeedbackCrashSubmissions/${crash.id}/crashLog`))?.data?.attributes?.logText || '';
  const lines = text.split('\n');
  for (const line of lines.filter(l => /^(Exception|Termination|Triggered|Abort|Application Specific|abort|\*\*\* )/i.test(l)).slice(0, 12))
    console.log('   ', line.slice(0, 240));
  const start = lines.findIndex(l => /^Thread \d+.*Crashed/.test(l));
  for (const line of start < 0 ? [] : lines.slice(start, start + 14)) console.log('   ', line.replace(/0x[0-9a-f]{6,}/g, '').slice(0, 160));
}
