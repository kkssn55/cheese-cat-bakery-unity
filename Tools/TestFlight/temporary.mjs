// Temporary signer adapted from Tools/CI/asc_signing.mjs at 41181e2 (PR 10).
// Never select or revoke an existing distribution identity. The state file on this
// disposable Mac contains only the ids returned by POSTs in this invocation.
import {randomBytes, sign} from 'node:crypto';
import {execFileSync} from 'node:child_process';
import {existsSync, mkdirSync, readFileSync, renameSync, rmSync, writeFileSync} from 'node:fs';
import {homedir} from 'node:os';
import {setTimeout as pause} from 'node:timers/promises';
import path from 'node:path';

const app = 'com.studioashbell.cheesecatbakery';
const directory = path.join(process.env.RUNNER_TEMP, 'cheese-temporary-signing');
const chain = path.join(directory, 'temp.keychain-db');
const stateFile = path.join(directory, 'created.json');
const tag = process.env.GITHUB_RUN_ID + '-' + process.env.GITHUB_RUN_ATTEMPT;
const call = (cmd, ...args) => execFileSync(cmd, args, {stdio:['ignore','pipe','pipe'],encoding:'utf8',timeout:60000});
const profileDirs = ['Library/Developer/Xcode/UserData/Provisioning Profiles', 'Library/MobileDevice/Provisioning Profiles'];
const validID = id => typeof id==='string' && /^[A-Za-z0-9-]{5,80}$/.test(id);
const ensure = (ok, message) => { if (!ok) throw new Error('Temporary signing: '+message); };
function save(state) {
  writeFileSync(stateFile+'.new', JSON.stringify(state), {mode:0o600});
  renameSync(stateFile+'.new',stateFile);
}

async function apple(credentials, method, kind, id, data) {
  ensure(['certificates','profiles'].includes(kind), 'unexpected object type');
  ensure((method==='POST' && !id && data?.type===kind) ||
         (method==='DELETE' && validID(id) && !data),'unexpected operation');
  const encode = v=>Buffer.from(JSON.stringify(v)).toString('base64url');
  const now = Math.floor(Date.now()/1000);
  const input = encode({kid:credentials.id,alg:'ES256',typ:'JWT'})+'.'+
    encode({iss:credentials.issuer,iat:now-15,exp:now+600,aud:'appstoreconnect-v1'});
  const signature = sign('sha256',Buffer.from(input),{key:credentials.key,dsaEncoding:'ieee-p1363'}).toString('base64url');
  const res=await fetch('https://api.appstoreconnect.apple.com/v1/'+kind+(id?'/'+id:''),{
    method, headers:{Authorization:'Bearer '+input+'.'+signature,'Content-Type':'application/json'},
    body:data ? JSON.stringify({data}) : undefined, redirect:'error', signal:AbortSignal.timeout(60000)
  });
  if(method==='DELETE' && (res.ok || res.status===404))return;
  ensure(res.ok, method+' '+kind+' HTTP '+res.status);
  const created=(await res.json()).data;
  ensure(created?.type===kind && validID(created.id),'unexpected creation response');
  return created;
}

function install(certificate,profile,state){
  const key=path.join(directory,'dist.key'), cer=path.join(directory,'dist.cer');
  const pem=path.join(directory,'dist.pem'), p12=path.join(directory,'dist.p12');
  const password=randomBytes(24).toString('hex');
  writeFileSync(cer,Buffer.from(certificate.attributes.certificateContent,'base64'),{mode:0o600});
  call('/usr/bin/openssl','x509','-inform','DER','-in',cer,'-out',pem);
  call('/usr/bin/openssl','pkcs12','-export','-inkey',key,'-in',pem,'-out',p12,'-passout','pass:'+password);
  const security=(...args)=>call('/usr/bin/security',...args);
  const existing=security('list-keychains','-d','user').trim().split('\n')
    .map(s=>s.trim().replace(/"/g,'')).filter(Boolean);
  security('create-keychain','-p',password,chain);
  security('set-keychain-settings','-lut','3600',chain);
  security('unlock-keychain','-p',password,chain);
  security('import',p12,'-k',chain,'-P',password,'-T','/usr/bin/codesign','-T','/usr/bin/security','-T','/usr/bin/productbuild');
  security('set-key-partition-list','-S','apple-tool:,apple:,codesign:','-s','-k',password,chain);
  security('list-keychains','-d','user','-s',chain,...existing);
  rmSync(key); rmSync(p12);
  const identity=security('find-identity','-v','-p','codesigning',chain)
    .match(/\b([0-9A-F]{40})\s+"Apple Distribution:/i);
  ensure(identity,'certificate not available to codesign');
  const uuid=profile.attributes.uuid;
  ensure(typeof uuid==='string' && /^[A-Fa-f0-9-]{36}$/.test(uuid),'invalid profile format');
  const content=Buffer.from(profile.attributes.profileContent,'base64');
  ensure(content.length>0,'profile is empty');
  state.uuid=uuid;
  for (const suffix of profileDirs) {
    const dir=path.join(homedir(),suffix);
    mkdirSync(dir,{recursive:true});
    writeFileSync(path.join(dir,uuid+'.mobileprovision'),content,{flag:'wx',mode:0o600});
    state.installed.push(suffix);
    save(state);
  }
  return {identity:identity[1],uuid};
}

export async function cleanup(credentials) {
  if(!existsSync(stateFile))return;
  const state=JSON.parse(readFileSync(stateFile,'utf8'));
  ensure(state.run===tag && state.bundle===app,'refusing to touch unrelated state');
  if (existsSync(chain)) {
    try { call('/usr/bin/security','delete-keychain',chain); } catch { /* ephemeral runner */ }
  }
  for(const suffix of state.installed){
    ensure(profileDirs.includes(suffix) && /^[A-Fa-f0-9-]{36}$/.test(state.uuid),'unexpected profile location');
    rmSync(path.join(homedir(),suffix,state.uuid+'.mobileprovision'),{force:true});
  }
  for (const kind of ['profiles','certificates']) {
    if (!state[kind]) continue;
    // Only retry deletion of a resource created by this exact job. 404 is
    // success when Apple deleted it before dropping the response.
    for (let attempt=0; ; ++attempt) {
      try {
        await apple(credentials,'DELETE',kind,state[kind]);
        break;
      } catch (err) {
        const status=/ HTTP (\d{3})$/.exec(err.message||'');
        if (attempt>=2 || (status && Number(status[1])<500 && status[1]!=='429'))
          throw new Error('Temporary signing: cleanup incomplete for '+kind);
        console.log('Temporary signing cleanup waiting for Apple',kind);
        await pause(status?.[1]==='429' ? 30000 : 3000*(attempt+1));
      }
    }
    delete state[kind]; save(state);
    console.log('Temporary signing removed '+kind);
  }
  rmSync(directory,{recursive:true,force:true});
}

export async function withDistribution(credentials,record,exportOnce){
  ensure(record?.attributes?.identifier===app && validID(record.id) &&
    /^[A-Z0-9]{10}$/.test(record.attributes.seedId),'bundle mismatch');
  ensure(/^\d+-1$/.test(tag) && process.env.GITHUB_REPOSITORY==='kkssn55/cheese-cat-bakery-unity' &&
    process.env.GITHUB_REF==='refs/heads/codex/testflight-internal-abb98b9-090','not the authorized run');
  mkdirSync(directory,{mode:0o700});
  const state={run:tag,bundle:app,installed:[]};
  save(state);
  let step='CSR';
  try {
    const csr=path.join(directory,'request.csr');
    call('/usr/bin/openssl','req','-new','-newkey','rsa:2048','-nodes','-keyout',path.join(directory,'dist.key'),
      '-out',csr,'-subj','/CN=CheeseCat TestFlight/C=KR');
    step='distribution certificate';
    const certificate=await apple(credentials,'POST','certificates',null,{
      type:'certificates',attributes:{certificateType:'DISTRIBUTION',csrContent:readFileSync(csr,'utf8')}
    });
    state.certificates=certificate.id;save(state);
    console.log('Temporary signing created certificate');
    step='app profile';
    const profile=await apple(credentials,'POST','profiles',null,{
      type:'profiles',attributes:{name:'CheeseCat Internal '+tag,profileType:'IOS_APP_STORE'},
      relationships:{bundleId:{data:{type:'bundleIds',id:record.id}},
        certificates:{data:[{type:'certificates',id:state.certificates}]}}
    });
    state.profiles=profile.id;save(state);
    console.log('Temporary signing created profile');
    step='keychain installation';
    const selection=install(certificate,profile,state);
    step='internal export';
    return await exportOnce(selection);
  } catch(error) {
    if (step==='internal export'||error.message?.startsWith('Temporary signing:'))throw error;
    throw new Error('Temporary signing: failed at '+step);
  } finally {
    await cleanup(credentials);
  }
}
