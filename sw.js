const CACHE='nexuscraft-web-v7';const ASSETS=['./','./index.html','./manifest.webmanifest','./icon.svg',"./catalog/v6/mod-1.json","./catalog/v6/mod-2.json","./catalog/v6/mod-3.json","./catalog/v6/mod-4.json","./catalog/v6/mod-5.json","./catalog/v6/mod-6.json","./catalog/v6/mod-7.json","./catalog/v6/modpack-1.json","./catalog/v6/modpack-2.json","./catalog/v6/modpack-3.json","./catalog/v6/resourcepack-1.json","./catalog/v6/resourcepack-2.json","./catalog/v6/resourcepack-3.json","./catalog/v6/shader-1.json","./catalog/v6/shader-2.json"];
self.addEventListener('install',e=>e.waitUntil(caches.open(CACHE).then(c=>c.addAll(ASSETS)).then(()=>self.skipWaiting())));
self.addEventListener('activate',e=>e.waitUntil(caches.keys().then(keys=>Promise.all(keys.filter(k=>k.startsWith('nexuscraft-web-')&&k!==CACHE).map(k=>caches.delete(k)))).then(()=>self.clients.claim())));
self.addEventListener('fetch',e=>{
 const u=new URL(e.request.url),scope=new URL(self.registration.scope);
 if(e.request.method!=='GET'||u.origin!==scope.origin||!u.pathname.startsWith(scope.pathname))return;
 e.respondWith(fetch(e.request).catch(async()=>await caches.match(e.request,{cacheName:CACHE})||((e.request.mode==='navigate')?await caches.match('./index.html',{cacheName:CACHE}):Response.error())));
});