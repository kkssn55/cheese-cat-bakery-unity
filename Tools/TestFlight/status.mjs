// Read-only Apple verification for a build of PR #32.
// Only GET the Apple processing and internal testing status. No signing, invitation or upload.
import { createPrivateKey, sign } from 'node:crypto';
import { setTimeout as pause } from 'node:timers/promises';
const bundle = 'com.studioashbell.cheesecatbakery';
const version = '0.1.0';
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
    if (!/^(apps|builds|builds\/[A-Za-z0-9-]+|preReleaseVersions\/[A-Za-z0-9-]+|builds\/[A-Za-z0-9-]+\/buildBetaDetail)$/.test(route))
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
    const response=await res.json();
    // Inspect only this exact build. Never fetch tester records, names or addresses.
    if (query.include==='betaGroups') {
      const links=response.data.relationships?.betaGroups;
      const included=response.included?.filter(x=>x.type==='betaGroups')||[];
      if (!links || !Array.isArray(links.data) || links.links?.next ||
          links.data.length!==included.length ||
          !links.data.every(r=>r.type==='betaGroups' && included.some(g=>g.id===r.id)) ||
          new Set(included.map(g=>g.id)).size!==included.length ||
          (links.meta?.paging?.total!==undefined && links.meta.paging.total!==included.length) ||
          !included.every(x=>typeof x.attributes.isInternalGroup==='boolean'))
        fail('Apple group count not available');
      return included;
    }
    return response.data;
  };
}

async function main(){
  const credentials=teamKey();
  const get=appleClient(credentials);
  const build=process.env.VERIFIED_BUILD;
  // LATEST_BUILD is the build that must still be the newest one before another upload.
  const previous=process.env.LATEST_BUILD||'';
  if (!/^\d{12}$/.test(build||'') || !/^(\d{12})?$/.test(previous)) fail('Unexpected Apple build requested');
  const apps=await get('apps',{'filter[bundleId]':bundle,'fields[apps]':'bundleId',limit:'2'});
  if (apps.length!==1 || apps[0].attributes.bundleId!==bundle) fail('Exact App Store Connect app not found');
  const app=apps[0].id;
  if (app!=='6846642853') fail('Apple app identifier unavailable');
  if (build===previous) {
    // Do not publish over another person's fix, including a build still in processing.
    const latest=await get('builds',{
      'filter[app]':app,'filter[preReleaseVersion.platform]':'IOS',sort:'-uploadedDate',
      'fields[builds]':'version,processingState',limit:'1'
    });
    if (latest.length!==1 || latest[0].attributes.version!==previous) {
      const number=latest[0]?.attributes?.version;
      if (/^\d{12}$/.test(number||'')) console.log('TestFlight newer build',number);
      fail('Apple latest build changed, check before another upload');
    }
  }
  const find=async()=>{
    const rows=await get('builds',{
      'filter[app]':app, 'filter[version]':build, 'filter[preReleaseVersion.platform]':'IOS',
      'fields[builds]':'version,processingState,expired,buildAudienceType,preReleaseVersion,uploadedDate,expirationDate,minOsVersion,usesNonExemptEncryption',
      include:'preReleaseVersion', 'fields[preReleaseVersions]':'version,platform', limit:'2'
    });
    if(rows.length>1) fail('More than one build matches');
    const entry=rows[0];
    if(entry){
      const rel=entry.relationships?.preReleaseVersion?.data?.id;
      if(!/^[A-Za-z0-9-]+$/.test(rel||'')||!/^[A-Za-z0-9-]+$/.test(entry.id||''))fail('Version details unavailable');
      if(entry.attributes.version!==build)fail('Test build number differs');
      const train=await get('preReleaseVersions/'+rel);
      if(train.attributes.version!==version || train.attributes.platform!=='IOS')fail('Test build version collision');
    }
    return entry;
  };
  console.log('TestFlight target verified',bundle,version,build);
  console.log('App Store Connect https://appstoreconnect.apple.com/apps/'+app+'/testflight/ios');
  let entry;
  for(let i=0;i<60;i++) {
    entry=await find();
    const state=entry?.attributes?.processingState;
    if (state && !/^(VALID|PROCESSING|FAILED|INVALID)$/.test(state)) fail('Unexpected Apple processing state');
    if(i%4===0 || state==='VALID') console.log('TestFlight processing',state||'waiting');
    if(state==='FAILED'||state==='INVALID'||entry?.attributes?.expired)fail('Apple did not accept the build');
    if(state==='VALID') {
      if(entry.attributes.expired!==false) fail('Apple did not confirm an active build');
      const encryption=entry.attributes.usesNonExemptEncryption;
      console.log('TestFlight usesNonExemptEncryption',typeof encryption==='boolean'? encryption : 'unset');
      if(build===previous && encryption!==false) fail('Apple prior app metadata changed');
      const audience = entry.attributes.buildAudienceType;
      if (/^[A-Z_]{1,48}$/.test(audience || '')) console.log('TestFlight build audience', audience);
      console.log('TestFlight build URL https://appstoreconnect.apple.com/apps/'+app+'/testflight/ios/'+entry.id);
      for (const field of ['uploadedDate','expirationDate']) {
        const value=entry.attributes[field];
        if (!value || !Number.isFinite(Date.parse(value))) fail('Apple build dates unavailable');
        console.log('TestFlight',field,new Date(value).toISOString());
      }
      if (/^\d+(?:\.\d+){0,2}$/.test(entry.attributes.minOsVersion))
        console.log('TestFlight minimum iOS',entry.attributes.minOsVersion);

      const detail=await get('builds/'+entry.id+'/buildBetaDetail');
      const status=detail.attributes.internalBuildState;
      if(!/^[A-Z_]+$/.test(status))fail('Unknown internal build state');
      console.log('TestFlight internal build state',status);
      if (['MISSING_EXPORT_COMPLIANCE','IN_EXPORT_COMPLIANCE_REVIEW'].includes(status)) {
        console.log('::warning::Apple accepted this upload. Export compliance is pending. No declaration submitted.');
        return;
      }
      if (['PROCESSING_EXCEPTION','EXPIRED'].includes(status))
        fail('Apple internal beta requires follow-up');
      if (['IN_BETA_TESTING','READY_FOR_BETA_TESTING'].includes(status)) {
        const groups=await get('builds/'+entry.id,{include:'betaGroups',
          'fields[builds]':'betaGroups','fields[betaGroups]':'isInternalGroup'});
        const internal = groups.filter(g=>g.attributes.isInternalGroup).length;
        console.log('TestFlight assigned internal groups',internal);
        console.log('TestFlight assigned external groups',groups.length - internal);
        console.log('TestFlight verified',version,build,'VALID',status);
        if (internal === 0 || status !== 'IN_BETA_TESTING')
          console.log('::warning::Internal group testing not confirmed. No changes to testers.');
        return;
      }
    }
    await pause(30000);
  }
  fail('Check processing in App Store Connect before any further upload');
}

main().catch(err=>{
  const reason=err.message||'';
  const safe=/^(Missing App Store Connect|Invalid team key|Invalid App Store Connect|App Store Connect returned HTTP|Apple |Exact App|More than one|Version details|Test build|Unexpected Apple|Unknown internal|Check processing)/;
  console.error('::error::'+(safe.test(reason)?reason:'Check access to TestFlight processing state.'));
  process.exitCode=1;
});
