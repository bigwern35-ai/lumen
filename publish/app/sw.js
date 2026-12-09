// Keeps Lumen working when the local server isn't running, and lets Spotify's sign-in
// redirect (http://127.0.0.1:43117/?code=...) load. Pages come from the server when it's
// up (so updates show at once) and from the cache when it isn't.
const CACHE = 'lumen-v2';
const SHELL = ['./', './index.html', './manifest.webmanifest', './icon-192.png', './icon-512.png'];

self.addEventListener('install', e => {
  e.waitUntil(caches.open(CACHE).then(c => c.addAll(SHELL)));
  self.skipWaiting();
});
self.addEventListener('activate', e => {
  e.waitUntil(caches.keys().then(keys => Promise.all(keys.filter(k => k !== CACHE).map(k => caches.delete(k)))).then(() => self.clients.claim()));
});
const withTimeout = (p, ms) => Promise.race([p, new Promise((_, rej) => setTimeout(() => rej(new Error('timeout')), ms))]);

self.addEventListener('fetch', e => {
  const url = new URL(e.request.url);
  if (url.origin !== location.origin || e.request.method !== 'GET') return;
  const nav = e.request.mode === 'navigate';
  const key = nav ? './index.html' : e.request;
  e.respondWith((async () => {
    const cache = await caches.open(CACHE);
    try {
      const r = await withTimeout(fetch(nav ? './index.html' : e.request, { cache: 'no-store' }), 1500);
      if (r.ok) { await cache.put(key, r.clone()); return r; }
    } catch {}
    return (await cache.match(key, { ignoreSearch: true })) || new Response('Lumen is offline', { status: 503 });
  })());
});
