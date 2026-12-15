namespace Lighter.Services;

public static class LanWebApp
{
    public const string Html = """
<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Lighter remote</title>
<style>
body{font-family:Segoe UI,system-ui,sans-serif;background:#0b0f14;color:#f2f4f8;margin:0;padding:18px}
.card{background:#141a22;border:1px solid #232b37;border-radius:14px;padding:16px;margin-bottom:14px}
h1{font-size:20px;margin:0 0 6px}h2{font-size:14px;margin:0 0 10px}
p{color:#8b97a8;font-size:13px;line-height:1.4}
button{background:#1a2230;color:#f2f4f8;border:1px solid #2f3a49;border-radius:10px;padding:10px 14px;font-size:14px;margin:4px 4px 4px 0}
button.primary{background:#ffc24b;color:#0b0f14;border-color:#ffc24b;font-weight:600}
input{width:100%;box-sizing:border-box;background:#0b0f14;color:#f2f4f8;border:1px solid #232b37;border-radius:10px;padding:10px;font-size:14px;margin:4px 0 10px}
input[type=range]{padding:0;height:32px}
.row{display:flex;justify-content:space-between;align-items:center;gap:10px;margin:8px 0}
.status{color:#ffc24b;font-size:13px;white-space:pre-wrap}
</style>
</head>
<body>
<h1>Lighter remote</h1>
<div class="card" id="pairCard">
  <h2>Pair this device</h2>
  <p>Enter the pairing code shown in Lighter on the PC. This page is served locally over HTTPS; accept the certificate warning once.</p>
  <label>Device name<input id="deviceName" value="Phone"></label>
  <label>Pairing code<input id="pairCode" inputmode="numeric" autocomplete="one-time-code"></label>
  <button class="primary" onclick="pair()">Pair</button>
</div>
<div class="card" id="controlCard" style="display:none">
  <h2 id="title">Controls</h2>
  <div class="row"><span>All displays</span><span id="percentLabel">--</span></div>
  <input id="percent" type="range" min="0" max="100" onchange="setAll(this.value)">
  <div id="displays"></div>
  <h2 style="margin-top:14px">Profiles</h2>
  <div id="presets"></div>
  <button onclick="setBlackout(true)">Blackout on</button>
  <button onclick="setBlackout(false)">Blackout off</button>
  <button onclick="unpair()">Forget this device</button>
</div>
<div class="card"><div class="status" id="status"></div></div>
<script>
const $ = id => document.getElementById(id);
let token = localStorage.getItem('lighterToken') || '';
function status(t){ $('status').textContent = t; }
async function api(path, options){
  options = options || {};
  options.headers = Object.assign({ 'Authorization': 'Bearer ' + token, 'Content-Type': 'application/json' }, options.headers || {});
  const r = await fetch(path, options);
  if (r.status === 401) { localStorage.removeItem('lighterToken'); token=''; showPair(); throw new Error('Unauthorized'); }
  return r;
}
function showPair(){ $('pairCard').style.display='block'; $('controlCard').style.display='none'; }
async function pair(){
  const r = await fetch('/v1/pair', {method:'POST', headers:{'Content-Type':'application/json'}, body: JSON.stringify({code:$('pairCode').value, deviceName:$('deviceName').value})});
  const d = await r.json();
  if(!r.ok){ status(d.error || 'Pairing failed'); return; }
  token = d.token; localStorage.setItem('lighterToken', token); $('pairCode').value=''; await refresh(); status('Paired.');
}
function unpair(){ token=''; localStorage.removeItem('lighterToken'); showPair(); status('Device forgotten locally. Revoke it on the PC if needed.'); }
async function refresh(){
  if(!token){ showPair(); return; }
  try{
    const r = await api('/v1/status'); const d = await r.json();
    $('pairCard').style.display='none'; $('controlCard').style.display='block';
    $('title').textContent = 'Lighter ' + d.version + (d.workspace ? ' · ' + d.workspace : '');
    $('percentLabel').textContent = d.globalPercent + '%'; $('percent').value = d.globalPercent;
    $('displays').innerHTML = (d.displays||[]).map(x => '<div class="row"><span>'+x.title+'</span><span>'+x.percent+'%</span></div>').join('');
    $('presets').innerHTML = (d.presets||[]).map((p,i) => '<button onclick="profile(\''+String(p).replace(/'/g,'')+'\')">'+p+'</button>').join('');
    status('Connected.');
  }catch(e){ status(e.message || 'Connection failed'); }
}
async function setAll(v){ try{ await api('/v1/set',{method:'POST',body:JSON.stringify({value:Number(v)})}); await refresh(); }catch(e){ status(e.message); } }
async function profile(name){ try{ await api('/v1/profile',{method:'POST',body:JSON.stringify({name:name})}); await refresh(); }catch(e){ status(e.message); } }
async function setBlackout(enabled){ try{ await api('/v1/blackout',{method:'POST',body:JSON.stringify({enabled:enabled})}); await refresh(); }catch(e){ status(e.message); } }
if(token) refresh(); else showPair();
setInterval(() => { if(token) refresh(); }, 5000);
</script>
</body>
</html>
""";
}
