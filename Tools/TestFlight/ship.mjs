// Runs on a fresh GitHub-hosted Mac. Read only the requested app and build.
import { createPrivateKey, sign } from 'node:crypto';
import { execFileSync, spawnSync } from 'node:child_process';
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import { cleanup, withDistribution } from './temporary.mjs';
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
const run = (cmd, args) => execFileSync(cmd, args, {
  stdio: ['ignore','pipe','pipe'], encoding: 'utf8'
}).trim();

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
    const now = Math.floor(Date.now()/1000);
    const content = encode({alg:'ES256',kid:id,typ:'JWT'})+'.'+
      encode({iss:issuer,iat:now-15,exp:now+600,aud:'appstoreconnect-v1'});
    const signature = sign('sha256', Buffer.from(content), { key, dsaEncoding:'ieee-p1363' }).toString('base64url');
    const url = new URL('https://api.appstoreconnect.apple.com/v1/'+route);
    url.search = new URLSearchParams(query);
    const res = await fetch(url, {headers:{Authorization:'Bearer '+content+'.'+signature},
                                 redirect:'error',signal:AbortSignal.timeout(30000)});
    if (!res.ok) fail('App Store Connect returned HTTP '+res.status+' for '+route.split('/')[0]);
    return (await res.json()).data;
  };
}

function identify(archive) {
  const info=path.join(archive,'Info.plist');
  const read = k => run('/usr/libexec/PlistBuddy',['-c','Print :ApplicationProperties:'+k,info]);
  if (read('CFBundleIdentifier') !== bundle || read('CFBundleShortVersionString') !== version)
    fail('Archive app ID or version differs from the verified export');
  const build = read('CFBundleVersion');
  if (!/^\d{12}$/.test(build) || build!==process.env.VERIFIED_BUILD)
    fail('Archive build number is not the expected test build');
  return build;
}

async function send(archive, keyInfo, record) {
  const team=record.attributes.seedId;
  if (typeof team !== 'string' || !/^[A-Z0-9]{10}$/.test(team)) fail('Apple team ID required');
  const help = spawnSync('xcodebuild',['-help'],{encoding:'utf8'});
  if (!((help.stdout||'')+(help.stderr||'')).includes('testFlightInternalTestingOnly'))
    fail('This Xcode does not support internal-only TestFlight distribution');
  return withDistribution(keyInfo,record,({identity,uuid})=> {
  const tmp=mkdtempSync(path.join(process.env.RUNNER_TEMP,'internal-sign-'));
  try {
    const file=path.join(tmp,'AuthKey_'+keyInfo.id+'.p8');
    writeFileSync(file,keyInfo.key.export({type:'pkcs8',format:'pem'}),{mode:0o600});
    const plist=path.join(tmp,'export.plist');
    writeFileSync(plist, '<?xml version="1.0" encoding="UTF-8"?><plist version="1.0"><dict>'+
      '<key>method</key><string>app-store-connect</string>'+
      '<key>destination</key><string>upload</string>'+
      '<key>teamID</key><string>'+team+'</string>'+
      '<key>signingStyle</key><string>manual</string>'+
      '<key>signingCertificate</key><string>'+identity+'</string>'+
      '<key>provisioningProfiles</key><dict><key>'+bundle+'</key><string>'+uuid+'</string></dict>'+
      '<key>testFlightInternalTestingOnly</key><true/>'+
      '<key>manageAppVersionAndBuildNumber</key><false/>'+
      '<key>uploadSymbols</key><true/></dict></plist>',{mode:0o600});
    console.log('TestFlight internal-only distribution requested');
    const r=spawnSync('xcodebuild', ['-exportArchive','-archivePath',archive,'-exportPath',path.join(tmp,'upload'),
        '-exportOptionsPlist',plist,'-authenticationKeyPath',file,
        '-authenticationKeyID',keyInfo.id,'-authenticationKeyIssuerID',keyInfo.issuer],
        {encoding:'utf8',maxBuffer:16*1024*1024,timeout:25*60*1000});
    const log=(r.stdout||'')+(r.stderr||'');
    if(r.status!==0) {
      const codes=[...new Set(log.match(/ITMS-\d+/g)||[])];
      for(const [re,msg] of [
        [/No signing certificate/i,'no matching signing certificate'],
        [/requires a provisioning profile|no profiles? for/i,'missing provisioning profile'],
        [/authentication failed|Unable to authenticate|not authorized/i,'Apple account access denied'],
        [/cloud.managed|cloud signing/i,'check cloud signing permission'],
        [/App Store Connect account|developer account/i,'check developer account'],
        [/no team|not a member/i,'check developer team'],
        [/already been uploaded|duplicate binary|previously used/i,'build already submitted'],
        [/not signed|no signing identity|distribution certificate/i,'check distribution signing'],
        [/Invalid Bundle/i,'invalid bundle'],
        [/does(n.t| not) include signing certificate/i,'profile and signing identity do not match'],
        [/requires a provisioning profile/i,'profile missing from this runner'],
        [/invalid.*icon/i,'invalid icon'],
        [/must be higher|must be greater/i,'version or build number is too low'],
        [/Asset validation failed/i,'asset validation failed'],
        [/non-zero exit code|errSecInternalComponent/i,'codesign error'],
        [/requires a development team|select a development team/i,'team missing on archive'],
        [/No Accounts|account.*missing/i,'account not available'],
        [/certificates?.*(limit|maximum)|maximum.*certificates?/i,'certificate limit'],
        [/agreement|license.*expired/i,'check Apple agreements'],
        [/privacy manifest/i,'check privacy manifest'],
        [/Failed to register bundle identifier/i,'check bundle identifier'],
        [/provisioning.*(permission|access)|insufficient privileges/i,'check profile permissions'],[/AppIcon|app icon/i,'check app icon'],
        [/SDK version issue/i,'check SDK'],[/version train/i,'closed version train']])
        if (re.test(log)) codes.push(msg);
      fail('Export or upload unsuccessful. '+(codes.join(', ')||'Check Xcode signing configuration.'));
    }
    console.log('Xcode completed the TestFlight upload');
  } finally { rmSync(tmp,{recursive:true,force:true}); }
  });
}

async function main(){
  const credentials=teamKey();
  if(process.env.CLEANUP_ONLY==='true')return cleanup(credentials);
  const get=appleClient(credentials);
  const archive=path.resolve(process.argv[2]);
  const build=identify(archive);
  const apps=await get('apps',{'filter[bundleId]':bundle,'fields[apps]':'bundleId',limit:'2'});
  if (apps.length!==1 || apps[0].attributes.bundleId!==bundle) fail('Exact App Store Connect app not found');
  const app=apps[0].id;
  if (!/^\d+$/.test(app)) fail('Apple app identifier unavailable');
  const find=async()=>{
    const rows=await get('builds',{
      'filter[app]':app, 'filter[version]':build, 'filter[preReleaseVersion.platform]':'IOS',
      'fields[builds]':'version,processingState,expired,buildAudienceType,preReleaseVersion',
      include:'preReleaseVersion', 'fields[preReleaseVersions]':'version,platform', limit:'2'
    });
    if(rows.length>1) fail('More than one build matches');
    const entry=rows[0];
    if(entry){
      const rel=entry.relationships?.preReleaseVersion?.data?.id;
      if(!rel)fail('Version details unavailable');
      if(entry.attributes.version!==build)fail('Test build number differs');
      const train=await get('preReleaseVersions/'+rel);
      if(train.attributes.version!==version || train.attributes.platform!=='IOS')fail('Test build version collision');
    }
    return entry;
  };
  console.log('TestFlight target verified',bundle,version,build);
  let entry=await find();
  if(!entry) {
    if(process.env.STATUS_ONLY==='true')fail('Build not visible yet');
    const ids=await get('bundleIds',{'filter[identifier]':bundle,'fields[bundleIds]':'identifier,seedId'});
    const record=ids.find(v=>v.attributes.identifier===bundle);
    if(!record)fail('Bundle ID not available to team key');
    await send(archive,credentials,record);
  } else console.log('Existing build detected. Skipping upload.');
  for(let i=0;i<60;i++) {
    if(!entry||i>0) entry=await find();
    const state=entry?.attributes?.processingState;
    if (state && !/^(VALID|PROCESSING|FAILED|INVALID)$/.test(state)) fail('Unexpected Apple processing state');
    if(i%4===0 || state==='VALID') console.log('TestFlight processing',state||'waiting');
    if(state==='FAILED'||state==='INVALID'||entry?.attributes?.expired)fail('Apple did not accept the build');
    if(state==='VALID') {
      if(entry.attributes.buildAudienceType!=='INTERNAL_ONLY')
        fail('Apple did not confirm internal-only access');
      console.log('TestFlight build audience INTERNAL_ONLY');
      console.log('App Store Connect https://appstoreconnect.apple.com/apps/'+app+'/testflight/ios');
      const detail=await get('builds/'+entry.id+'/buildBetaDetail');
      const status=detail.attributes.internalBuildState;
      if(!/^[A-Z_]+$/.test(status))fail('Unknown internal build state');
      console.log('TestFlight internal build state',status);
      if (status==='MISSING_EXPORT_COMPLIANCE') fail('Apple requests export compliance information');
      if (['PROCESSING_EXCEPTION','EXPIRED','IN_EXPORT_COMPLIANCE_REVIEW'].includes(status))
        fail('Apple internal beta requires follow-up');
      if (['IN_BETA_TESTING','READY_FOR_BETA_TESTING'].includes(status)) {
        try {
          const groups=await get('betaGroups',{'filter[app]':app,'filter[builds]':entry.id,
            'filter[isInternalGroup]':'true','fields[betaGroups]':'isInternalGroup',limit:'200'});
          console.log('TestFlight assigned internal groups',groups.filter(x=>x.attributes.isInternalGroup).length);
        } catch { console.log('TestFlight internal group membership unverified'); }
        return;
      }
    }
    await pause(30000);
  }
  fail('Check processing in App Store Connect before any further upload');
}

main().catch(err=>{
  const reason=err.message||'';
  // Never print API responses, Xcode logs, paths, tokens or exception stacks.
  const safe=/^(Temporary signing:|Missing App Store Connect|Invalid team key|Invalid App Store Connect|App Store Connect returned HTTP|This Xcode|Archive |Apple |Export or upload|Exact App|More than one|Version details|Test build|Build not visible|Bundle ID not|Unexpected Apple|Unknown internal|Check processing)/;
  console.error('::error::'+(safe.test(reason)?reason:'TestFlight step interrupted. Check the network and archive metadata.'));
  process.exitCode=1;
});
