// Read-only TestFlight crash triage for the two PR 32 builds.
import { createPrivateKey, sign } from 'node:crypto';
import { setTimeout as pause } from 'node:timers/promises';
const fail = reason => { throw new Error(reason); };
const required = (key, field) => {
  const raw = process.env[key]?.trim();
  delete process.env[key];
  if (!raw) fail('Missing App Store Connect ' + field);
  return raw;
};
function teamKey() {
  const id = required('ASC_KEY_ID', 'Key ID');
  const issuer = required('ASC_ISSUER_ID', 'Issuer ID');
  let raw = required('ASC_PRIVATE_KEY', 'private key');
  if (!/^[A-Z0-9]{10}$/.test(id) || !/^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/i.test(issuer))
    fail('Invalid team key ID or issuer format');
  raw = raw.replace(/\\n/g,'\n');
  let key;
  try {
    if (raw.includes('BEGIN')) key = createPrivateKey(raw);
    else {
      const bytes = Buffer.from(raw, 'base64');
      key = bytes.includes('BEGIN') ? createPrivateKey(bytes) :
        createPrivateKey({key:bytes, type:'pkcs8', format:'der'});
    }
    if (key.asymmetricKeyType !== 'ec' || key.asymmetricKeyDetails?.namedCurve !== 'prime256v1') fail();
  } catch { fail('Invalid App Store Connect signing key format'); }
  return {id, issuer, key};
}

function appleClient({id, issuer, key}) {
  const encode = v => Buffer.from(JSON.stringify(v)).toString('base64url');
  return async function get(route, query = {}) {
    if (!/^(builds|builds\/[A-Za-z0-9-]+\/metrics\/betaBuildUsages|apps\/6846642853\/betaFeedbackCrashSubmissions|betaFeedbackCrashSubmissions\/[A-Za-z0-9-]+\/crashLog)$/.test(route))
      fail('Unexpected Apple status route');
    const now = Math.floor(Date.now()/1000);
    const content = encode({alg:'ES256',kid:id,typ:'JWT'})+'.'+
      encode({iss:issuer,iat:now-15,exp:now+600,aud:'appstoreconnect-v1'});
    const signature = sign('sha256', Buffer.from(content), { key, dsaEncoding:'ieee-p1363' }).toString('base64url');
    const url = new URL('https://api.appstoreconnect.apple.com/v1/'+route);
    url.search = new URLSearchParams(query);
    let res;
    for(let attempt=0;attempt<3;attempt++) {
      try {
        res = await fetch(url, {method:'GET',headers:{Authorization:'Bearer '+content+'.'+signature},
                                redirect:'error',signal:AbortSignal.timeout(30000)});
        if(res.status<500 && res.status!==429) break;
      } catch {
        if(attempt===2)fail('Apple status network unavailable');
      }
      await pause(res?.status===429 ? 45000 : 5000);
    }
    if (!res.ok) fail('App Store Connect returned HTTP '+res.status+' for '+route.split('/')[0]);
    return await res.json();
  };
}

// The repository is public. Never print a raw message, device info, report ID, path or tester content.
const app = '6846642853';
const known = new Set(['202612270255','202612261326']);
const causes = [
  ['NoSceneLifecycleAdoption',/NoSceneLifecycleAdoption|UIScene lifecycle.*(required|must)/i],
  ['UIScene',/UIWindowScene|UIApplicationSceneManifest|sceneWillEnterForeground|sceneDidBecomeActive|willConnectToSession/],
  ['LaunchWatchdog',/8badf00d|2343432205|watchdog transgression/i],
  ['Jetsam',/jetsam|per-process-limit|highwater|EXC_RESOURCE.*MEMORY/i],
  ['MissingLibrary',/Library not loaded|library missing|dependent dylib/i],
  ['MissingSymbol',/Symbol not found|symbol missing|lazy symbol binding failed/i],
  ['CodeSigning',/code signature invalid|Namespace CODESIGNING/i],
  ['Permission',/NS\w+UsageDescription|Namespace TCC/i],
  ['UnityStartup',/UnityInitApplication|UnityInitRuntime|UnityAppController|UnityFrameworkRun|startUnity|UnityStartApplication/i],
  ['GameScene',/CheeseCatSceneDelegate|CheeseCatAppController/],
  ['ManagedException',/il2cpp::vm::Exception|il2cpp_unhandled_exception|Unhandled Exception|[.]NullReferenceException/],
  ['Graphics',/AGXMetal|MetalDevice|MTLDebug|MetalGfx|GfxDevice|UnityRenderingView/],
  ['Sprite',/CreateSprite|SpriteAtlas|Texture2D/],
  ['AssetBundle',/AssetBundle|SerializedFile::|global-metadata/i],
  ['MemoryAllocation',/out of memory|malloc.*failed|bad_alloc|AllocateMemory/i],
  ['Audio',/AudioSession|FMOD|AudioUnitInitialize/],
  ['Preferences',/PlayerPrefs|ShopStorage|ReadShop|ResumeBakery|WorkshopEntry/],
  ['SwiftRuntime',/swift_dynamicCastFailure|_swift_runtime_on_report/],
  ['ObjCException',/objc_exception_throw|NSInvalidArgumentException|NSInternalInconsistencyException/],
];
const hits = (text)=>causes.filter(([,rx])=>rx.test(text)).map(([what])=>what);
const shortVersion = x=>String(x||'').match(/\b\d{1,2}\.\d{1,2}(?:\.\d{1,2})?\b/)?.[0] || 'unknown';
function summarize(text) {
  if(typeof text!=='string'||!text.length) {console.log('Report body unavailable');return;}
  const lines=text.split(/\r?\n/);
  const start=lines.findIndex(l=>/^Thread \d+.*Crashed/i.test(l));
  let fault=lines.slice(start,start+23).join('\n');
  let addresses=[];
  try {
    let json;
    try{json=JSON.parse(text);}catch{json=JSON.parse(text.slice(text.indexOf('\n')+1));}
    const thread=json?.threads?.[json.faultingThread]||json?.threads?.find(t=>t.triggered);
    if(thread?.frames){
      fault=JSON.stringify(thread.frames.slice(0,28));
      for(const f of thread.frames.slice(0,28)){
        const module = json?.usedImages?.[f.imageIndex]?.name||'';
        if(['UnityFramework','CheeseCatBakery','Unity-iPhone','치즈냥 베이커리'].includes(module)&&Number.isSafeInteger(f.imageOffset))
          addresses.push(module+'+'+f.imageOffset);
      }
    }
  } catch {}
  if(start>=0) for (const line of lines.slice(start,start+28)){
    const m=line.match(/^\d+\s+(UnityFramework|CheeseCatBakery|Unity-iPhone|치즈냥 베이커리)\s+(?:0x[a-f0-9]+\s+)?0x[a-f0-9]+\s+\+\s+(\d{1,10})\b/i);
    if(m) addresses.push(m[1]+'+'+m[2]);
  }
  const codes=[...new Set(text.match(/\b(?:EXC_(?:BAD_ACCESS|BAD_INSTRUCTION|BREAKPOINT|CRASH|GUARD|RESOURCE|ARITHMETIC|SOFTWARE|CORPSE_NOTIFY)|SIG(?:SEGV|BUS|ILL|TRAP|ABRT|KILL|TERM|FPE)|DYLD|CODESIGNING|FRONTBOARD|RUNNINGBOARD|SPRINGBOARD|TCC)\b/g)||[])];
  console.log('Crash categories',codes.join(',')||'unknown','format',start<0?'other':'text');
  console.log('Primary frame signatures',hits(fault).join(',')||'none');
  console.log('Report signals',hits(text).join(',')||'none');
  if(addresses.length) console.log('Game relative offsets',addresses.join(','));
}
async function main(){
  const get=appleClient(teamKey());
  const versions=(await get('builds',{'filter[app]':app,'filter[preReleaseVersion.platform]':'IOS',sort:'-uploadedDate',limit:'8','fields[builds]':'version,processingState'})).data;
  const index=new Map(versions.map(row=>[row.id,row.attributes.version]));
  if(![...known].every(v=>versions.some(x=>x.attributes.version===v))) fail('Required builds unavailable');
  for(const version of versions) {
    const build=version.attributes.version;
    if(!known.has(build)) continue;
    try {
      const usage=await get('builds/'+version.id+'/metrics/betaBuildUsages');
      const total={};
      for(const row of usage.data||[]) for(const point of row.dataPoints||[]) for(const [metric,value] of Object.entries(point.values||{}))
        if(['installCount','crashCount','sessionCount','feedbackCount'].includes(metric)&&Number.isSafeInteger(value))
          total[metric]=(total[metric]||0)+value;
      console.log('TestFlight aggregate',build,JSON.stringify(total));
    }catch{ console.log('Aggregate unavailable',build); }
  }
  const crashes=await get('apps/'+app+'/betaFeedbackCrashSubmissions',{limit:'25',sort:'-createdDate',include:'build',
    'fields[betaFeedbackCrashSubmissions]':'createdDate,osVersion,build','fields[builds]':'version'});
  const recent=crashes.data||[];
  const reports=recent.map(row=>({row,build:index.get(row.relationships?.build?.data?.id)}));
  console.log('Apple reports available',recent.length);
  for(const {row,build} of reports.slice(0,10)) {
    if(!/^\d{12}$/.test(build||'')) continue;
    console.log('Crash build',build,'iOS',shortVersion(row.attributes?.osVersion));
    if (!known.has(build)) continue;
    try {
      const data=(await get('betaFeedbackCrashSubmissions/'+row.id+'/crashLog')).data;
      summarize(data?.attributes?.logText);
    }catch{console.log('Report body unavailable');}
  }
}
main().catch(err=>{
  const reason=err?.message||'';
  console.error('::error::'+(/^(App Store Connect returned HTTP \d+ for [a-zA-Z]+|Required builds unavailable|Unexpected Apple status route)$/.test(reason)?reason:'Cannot read Apple diagnostic status.'));
  process.exitCode=1;
});
