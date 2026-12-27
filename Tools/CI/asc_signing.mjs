// 웹 저장소(동결)에서 쓰던 임시 배포 서명 스크립트를 옮겨 왔다.
// CI 용 임시 배포 서명 준비/정리.
// API 키에 "클라우드 관리 배포 인증서" 권한이 없어도 되도록, App Store Connect API 로
// 배포 인증서와 App Store 프로파일을 그 자리에서 만들어 쓰고 작업이 끝나면 지운다.
//
//   node Tools/CI/asc_signing.mjs setup    인증서 + 프로파일 생성, 키체인/프로파일 설치, export.plist 작성
//   node Tools/CI/asc_signing.mjs cleanup  이 작업이 만든 인증서/프로파일/키체인 삭제
//
// 환경 변수: ASC_KEY_ID, ASC_ISSUER_ID, ASC_KEY_PATH, BUNDLE_ID, TEAM_ID, RUNNER_TEMP
// 비밀 값은 출력하지 않는다.
import { createSign, randomBytes } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const { ASC_KEY_ID, ASC_ISSUER_ID, ASC_KEY_PATH, BUNDLE_ID, TEAM_ID } = process.env;
const TMP = process.env.RUNNER_TEMP || os.tmpdir();
const DIR = path.join(TMP, 'signing');
const STATE = path.join(DIR, 'state.json');
const KEYCHAIN = path.join(DIR, 'ci.keychain-db');
const OPENSSL = fs.existsSync('/usr/bin/openssl') ? '/usr/bin/openssl' : 'openssl';

const b64u = (b) => Buffer.from(b).toString('base64url');
function token() {
  const now = Math.floor(Date.now() / 1000);
  const head = b64u(JSON.stringify({ alg: 'ES256', kid: ASC_KEY_ID, typ: 'JWT' }));
  const body = b64u(JSON.stringify({ iss: ASC_ISSUER_ID, iat: now, exp: now + 600, aud: 'appstoreconnect-v1' }));
  const sig = createSign('SHA256').update(`${head}.${body}`)
    .sign({ key: fs.readFileSync(ASC_KEY_PATH, 'utf8'), dsaEncoding: 'ieee-p1363' });
  return `${head}.${body}.${b64u(sig)}`;
}
async function api(method, pathname, data) {
  const res = await fetch('https://api.appstoreconnect.apple.com' + pathname, {
    method,
    headers: { Authorization: `Bearer ${token()}`, 'Content-Type': 'application/json' },
    body: data ? JSON.stringify({ data }) : undefined,
  });
  if (res.status === 204) return null;
  const json = await res.json().catch(() => ({}));
  if (!res.ok) {
    const detail = (json.errors || []).map((e) => `${e.status} ${e.code}: ${e.detail || e.title}`).join(' / ');
    const err = new Error(`${method} ${pathname.split('?')[0]} → ${res.status} ${detail}`);
    err.status = res.status;
    throw err;
  }
  return json;
}
const run = (cmd, args, opt = {}) => execFileSync(cmd, args, { stdio: ['ignore', 'pipe', 'pipe'], ...opt });
const loadState = () => (fs.existsSync(STATE) ? JSON.parse(fs.readFileSync(STATE, 'utf8')) : {});
const saveState = (s) => fs.writeFileSync(STATE, JSON.stringify(s));

async function setup() {
  fs.mkdirSync(DIR, { recursive: true });
  const state = {};
  const tag = `CI ${new Date().toISOString().replace(/[-:T]/g, '').slice(0, 12)}`;

  // 1) 개인 키 + CSR → 배포 인증서
  const keyPem = path.join(DIR, 'dist.key'), csrPem = path.join(DIR, 'dist.csr');
  run(OPENSSL, ['req', '-new', '-newkey', 'rsa:2048', '-nodes', '-keyout', keyPem, '-out', csrPem, '-subj', '/CN=CheeseCat CI/C=KR']);
  let cert;
  try {
    cert = await api('POST', '/v1/certificates', {
      type: 'certificates',
      attributes: { certificateType: 'DISTRIBUTION', csrContent: fs.readFileSync(csrPem, 'utf8') },
    });
  } catch (e) {
    if (e.status === 403) {
      console.error('::error::API 키에 인증서를 만들 권한이 없습니다. App Store Connect > 사용자 및 액세스 > 통합 에서 '
        + '키 역할을 "관리(Admin)" 또는 "앱 관리(App Manager)"로 바꿔 주세요.');
    } else if (e.status === 409) {
      console.error('::error::배포 인증서를 더 만들 수 없습니다(개수 한도 가능성). developer.apple.com > Certificates 에서 '
        + '쓰지 않는 Distribution 인증서를 하나 정리한 뒤 다시 실행해 주세요.');
    }
    throw e;
  }
  state.certId = cert.data.id;
  saveState(state);
  console.log('임시 배포 인증서 생성');

  // 2) App Store 프로파일
  const bid = await api('GET', `/v1/bundleIds?filter[identifier]=${encodeURIComponent(BUNDLE_ID)}&limit=200`);
  const bundle = bid.data.find((b) => b.attributes.identifier === BUNDLE_ID);
  if (!bundle) throw new Error(`번들 ID ${BUNDLE_ID} 가 개발자 계정에 등록되어 있지 않습니다.`);
  const profileName = `CheeseCat ${tag}`;
  const prof = await api('POST', '/v1/profiles', {
    type: 'profiles',
    attributes: { name: profileName, profileType: 'IOS_APP_STORE' },
    relationships: {
      bundleId: { data: { type: 'bundleIds', id: bundle.id } },
      certificates: { data: [{ type: 'certificates', id: state.certId }] },
    },
  });
  state.profileId = prof.data.id;
  saveState(state);
  console.log('임시 App Store 프로파일 생성');

  // 3) 키체인에 인증서 설치
  const cer = path.join(DIR, 'dist.cer'), certPem = path.join(DIR, 'dist.pem'), p12 = path.join(DIR, 'dist.p12');
  fs.writeFileSync(cer, Buffer.from(cert.data.attributes.certificateContent, 'base64'));
  run(OPENSSL, ['x509', '-inform', 'DER', '-in', cer, '-out', certPem]);
  const pw = randomBytes(18).toString('hex');
  run(OPENSSL, ['pkcs12', '-export', '-inkey', keyPem, '-in', certPem, '-out', p12, '-passout', `pass:${pw}`]);
  run('security', ['create-keychain', '-p', pw, KEYCHAIN]);
  run('security', ['set-keychain-settings', '-lut', '21600', KEYCHAIN]);
  run('security', ['unlock-keychain', '-p', pw, KEYCHAIN]);
  run('security', ['import', p12, '-k', KEYCHAIN, '-P', pw, '-T', '/usr/bin/codesign', '-T', '/usr/bin/security', '-T', '/usr/bin/productbuild']);
  run('security', ['set-key-partition-list', '-S', 'apple-tool:,apple:,codesign:', '-s', '-k', pw, KEYCHAIN]);
  const existing = run('security', ['list-keychains', '-d', 'user']).toString().split('\n').map((s) => s.trim().replace(/"/g, '')).filter(Boolean);
  run('security', ['list-keychains', '-d', 'user', '-s', KEYCHAIN, ...existing]);
  fs.rmSync(keyPem); fs.rmSync(p12);

  // 4) 프로파일 설치 (Xcode 16+ 와 이전 위치 모두)
  const uuid = prof.data.attributes.uuid;
  const content = Buffer.from(prof.data.attributes.profileContent, 'base64');
  for (const d of ['Library/Developer/Xcode/UserData/Provisioning Profiles', 'Library/MobileDevice/Provisioning Profiles']) {
    const dir = path.join(os.homedir(), d);
    fs.mkdirSync(dir, { recursive: true });
    fs.writeFileSync(path.join(dir, `${uuid}.mobileprovision`), content);
  }

  // 5) 내보내기 옵션
  fs.writeFileSync(path.join(TMP, 'export.plist'), `<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>method</key><string>app-store-connect</string>
  <key>destination</key><string>upload</string>
  <key>signingStyle</key><string>manual</string>
  <key>signingCertificate</key><string>Apple Distribution</string>
  <key>teamID</key><string>${TEAM_ID}</string>
  <key>provisioningProfiles</key><dict><key>${BUNDLE_ID}</key><string>${profileName}</string></dict>
  <key>manageAppVersionAndBuildNumber</key><false/>
  <key>uploadSymbols</key><true/>
</dict></plist>
`);
  console.log('서명 준비 완료');
}

async function cleanup() {
  const s = loadState();
  for (const [kind, id] of [['profiles', s.profileId], ['certificates', s.certId]]) {
    if (!id) continue;
    try { await api('DELETE', `/v1/${kind}/${id}`); console.log(`임시 ${kind} 삭제`); }
    catch (e) { console.error(`::warning::임시 ${kind} 삭제 실패 — 개발자 포털에서 "CI"로 시작하는 항목을 직접 지워 주세요. (${e.message})`); }
  }
  try { run('security', ['delete-keychain', KEYCHAIN]); } catch { /* 없으면 무시 */ }
  fs.rmSync(DIR, { recursive: true, force: true });
}

const mode = process.argv[2];
(mode === 'cleanup' ? cleanup() : setup()).catch((e) => { console.error('::error::' + e.message); process.exit(mode === 'cleanup' ? 0 : 1); });
