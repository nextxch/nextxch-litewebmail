'use strict';

const CACHE_NAME = 'nx-litewebmail-shell-v1.21.4';
const SHELL_ASSETS = [
  '/',
  '/app.css?v=1.21.4',
  '/app.js?v=1.21.4',
  '/vendor/signalr.min.js?v=1.21.4',
  '/favicon.svg',
  '/icons/icon-192.png',
  '/icons/apple-touch-icon.png'
];

function createOfflineResponse() {
  return new Response('Offline', {
    status: 503,
    statusText: 'Service Unavailable',
    headers: { 'Content-Type': 'text/plain; charset=utf-8' }
  });
}

self.addEventListener('install', (event) => {
  event.waitUntil(
    caches.open(CACHE_NAME)
      .then((cache) => cache.addAll(SHELL_ASSETS))
      .then(() => self.skipWaiting())
      .catch(() => self.skipWaiting())
  );
});

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches.keys()
      .then((keys) => Promise.all(
        keys
          .filter((k) => k.startsWith('nx-litewebmail-') && k !== CACHE_NAME)
          .map((k) => caches.delete(k))
      ))
      .then(() => self.clients.claim())
  );
});

self.addEventListener('fetch', (event) => {
  const req = event.request;
  if (req.method !== 'GET') return;

  const url = new URL(req.url);
  if (url.origin !== self.location.origin) return;

  // Never intercept or cache authenticated requests, API calls, SignalR hubs, health, or manifest
  if (
    req.headers.has('Authorization') ||
    url.pathname.startsWith('/api/') ||
    url.pathname.startsWith('/hubs/') ||
    url.pathname === '/health' ||
    url.pathname === '/manifest.webmanifest' ||
    url.pathname === '/sw.js'
  ) {
    return;
  }

  // Network-first for HTML / navigation so app updates arrive immediately
  if (req.mode === 'navigate' || url.pathname === '/' || url.pathname.endsWith('.html')) {
    event.respondWith(
      fetch(req, { cache: 'no-cache' })
        .then((res) => {
          if (res && res.ok && res.type === 'basic') {
            const copy = res.clone();
            caches.open(CACHE_NAME).then((c) => c.put('/', copy)).catch(() => {});
          }
          return res;
        })
        .catch(() =>
          caches.match('/')
            .then((cached) => cached || createOfflineResponse())
            .catch(() => createOfflineResponse())
        )
    );
    return;
  }

  // Cache-first for immutable versioned assets and static icons
  if (url.searchParams.has('v') || url.pathname.startsWith('/icons/') || url.pathname === '/favicon.svg') {
    event.respondWith(
      caches.match(req)
        .catch(() => undefined)
        .then((cached) => {
          if (cached) return cached;
          return fetch(req)
            .then((res) => {
              if (res && res.ok && res.type === 'basic') {
                const copy = res.clone();
                caches.open(CACHE_NAME).then((c) => c.put(req, copy)).catch(() => {});
              }
              return res;
            })
            .catch(() => createOfflineResponse());
        })
    );
  }
});
