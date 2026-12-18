#!/usr/bin/env node
// 웹 저장소(동결)에서 TestFlight 업로드에 실제로 쓰던 스크립트를 옮겨 왔다. Unity 내보내기에도 그대로 쓴다.
// CI 용: App Store Connect API 키(시크릿)를 찾아 검증하고, 번들 ID · 팀 ID 를 확정한다.
//
// 입력 (환경 변수)
//   APP_STORE_CONNECT_*  시크릿. 이름이 조금 달라도 이름/형태로 Key ID · Issuer ID · 개인 키를 분류한다
//   IOS_BUNDLE_ID  (선택) 저장소 변수. 없으면 App Store Connect 에 등록된 앱에서 고른다
//   APPLE_TEAM_ID  (선택) 없으면 번들 ID 의 seedId 로 알아낸다
// 출력 ($GITHUB_OUTPUT): key_id, issuer_id, key_path, bundle_id, team_id, app_name
// 값은 절대 로그에 찍지 않는다 (이름만).
import crypto from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';

const fail = (msg) => { console.error(`::error::${msg}`); process.exit(1); };
const secrets = process.env; // 워크플로우가 APP_STORE_CONNECT_* 시크릿을 환경 변수로 넘겨 준다
const names = Object.keys(secrets).filter((n) => /^(APP_STORE_CONNECT|ASC|APPLE)_/.test(n) && secrets[n]);
console.log('발견한 시크릿 이름:', names.join(', ') || '(없음)');

const find = (re, shape) => names.find((n) => re.test(n) && (!shape || shape(secrets[n].trim())));
const looksKey = (v) => v.includes('BEGIN') || v.replace(/\s+/g, '').length > 150;
const keyName = find(/KEY|P8/, looksKey);
const issuerName = find(/ISSUER/) || names.find((n) => /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(secrets[n].trim()));
const keyIdName = find(/KEY_?ID/, (v) => !looksKey(v)) || names.find((n) => n !== keyName && !/TEAM|ISSUER|BUNDLE/.test(n) && /^[A-Z0-9]{10}$/.test(secrets[n].trim()));
if (!keyName || !issuerName || !keyIdName) {
  fail(`App Store Connect API 키 시크릿을 다 찾지 못했습니다 (개인 키: ${keyName || '없음'}, Issuer ID: ${issuerName || '없음'}, Key ID: ${keyIdName || '없음'}). ` +
    'APP_STORE_CONNECT_KEY_ID / APP_STORE_CONNECT_ISSUER_ID / APP_STORE_CONNECT_PRIVATE_KEY(.p8 내용) 형태로 등록해 주세요.');
}
console.log(`사용: 개인 키=${keyName}, Issuer=${issuerName}, Key ID=${keyIdName}`);
const keyId = secrets[keyIdName].trim(), issuerId = secrets[issuerName].trim();

// .p8 은 PEM 원문 / \n 이 글자로 들어간 한 줄 / base64 로 감싼 것 모두 받아 준다
function normalizeKey(raw) {
  let k = raw.trim().replace(/\\n/g, '\n');
  if (!k.includes('BEGIN')) {
    const dec = Buffer.from(k.replace(/\s+/g, ''), 'base64').toString('utf8');
    k = dec.includes('BEGIN') ? dec : `-----BEGIN PRIVATE KEY-----\n${k}\n-----END PRIVATE KEY-----`;
  }
  const m = k.match(/-----BEGIN ([A-Z ]+)-----([\s\S]*?)-----END \1-----/);
  if (!m) fail(`${keyName} 이 .p8 개인 키 형식이 아닙니다.`);
  return `-----BEGIN ${m[1]}-----\n${m[2].replace(/\s+/g, '').match(/.{1,64}/g).join('\n')}\n-----END ${m[1]}-----\n`;
}
const pem = normalizeKey(secrets[keyName]);
const keyDir = path.join(process.env.RUNNER_TEMP || '/tmp', 'asc');
fs.mkdirSync(keyDir, { recursive: true });
const keyPath = path.join(keyDir, `AuthKey_${keyId}.p8`);
fs.writeFileSync(keyPath, pem, { mode: 0o600 });

const b64 = (o) => Buffer.from(JSON.stringify(o)).toString('base64url');
function token() {
  const now = Math.floor(Date.now() / 1000);
  const data = `${b64({ alg: 'ES256', kid: keyId, typ: 'JWT' })}.${b64({ iss: issuerId, iat: now, exp: now + 900, aud: 'appstoreconnect-v1' })}`;
  let sig;
  try { sig = crypto.sign('sha256', Buffer.from(data), { key: pem, dsaEncoding: 'ieee-p1363' }); } catch (e) { fail(`개인 키로 서명할 수 없습니다: ${e.message}`); }
  return `${data}.${sig.toString('base64url')}`;
}
async function api(pathname) {
  const res = await fetch('https://api.appstoreconnect.apple.com' + pathname, { headers: { Authorization: `Bearer ${token()}` } });
  const body = await res.json().catch(() => ({}));
  if (!res.ok) fail(`App Store Connect API ${res.status} (${pathname.split('?')[0]}): ${body.errors?.map((e) => e.detail || e.title).join(' / ') || '응답 없음'}`);
  return body;
}

// 앱 레코드 확인 (API 로는 앱을 새로 만들 수 없어서, App Store Connect 에 미리 만들어져 있어야 한다)
const apps = (await api('/v1/apps?limit=200&fields[apps]=name,bundleId')).data.map((a) => ({ id: a.id, ...a.attributes }));
console.log(`API 키 확인 완료. 등록된 앱 ${apps.length}개.`);
const want = (process.env.IOS_BUNDLE_ID || names.filter((n) => /BUNDLE_ID/.test(n)).map((n) => secrets[n].trim())[0] || '').trim();
let app;
if (want) {
  app = apps.find((a) => a.bundleId === want);
  if (!app) fail(`번들 ID ${want} 의 앱이 App Store Connect 에 없습니다. App Store Connect › 앱 › + 로 먼저 앱을 만들어 주세요. (현재: ${apps.map((a) => a.bundleId).join(', ') || '없음'})`);
} else if (apps.length === 1) {
  app = apps[0];
} else {
  const hits = apps.filter((a) => /cheese|bakery|치즈|베이커리/i.test(`${a.name} ${a.bundleId}`));
  if (hits.length !== 1) {
    fail(`어느 앱에 올릴지 정할 수 없습니다. 저장소 변수 IOS_BUNDLE_ID 를 설정해 주세요. 등록된 앱: ${apps.map((a) => `${a.name} (${a.bundleId})`).join(', ') || '없음 — App Store Connect 에 앱을 먼저 만들어야 합니다'}`);
  }
  app = hits[0];
}
console.log(`대상 앱: ${app.name} (${app.bundleId})`);

let teamId = (process.env.APPLE_TEAM_ID || names.filter((n) => /TEAM/.test(n)).map((n) => secrets[n].trim())[0] || '').trim();
if (!teamId) {
  const ids = (await api(`/v1/bundleIds?filter[identifier]=${encodeURIComponent(app.bundleId)}&fields[bundleIds]=identifier,seedId&limit=200`)).data;
  teamId = ids.find((b) => b.attributes.identifier === app.bundleId)?.attributes.seedId || '';
  if (!teamId) fail('팀 ID 를 알아내지 못했습니다. 저장소 변수 APPLE_TEAM_ID 를 설정해 주세요.');
}

const out = { key_id: keyId, issuer_id: issuerId, key_path: keyPath, bundle_id: app.bundleId, team_id: teamId, app_name: app.name };
if (process.env.GITHUB_OUTPUT) {
  console.log(`::add-mask::${issuerId}`);
  fs.appendFileSync(process.env.GITHUB_OUTPUT, Object.entries(out).map(([k, v]) => `${k}=${v}`).join('\n') + '\n');
}
console.log('번들 ID:', out.bundle_id, '/ 팀 ID 확인됨');
