'use strict';
// Unified backend adapter for T1 Demo Studio.
// Desktop mode talks to the local ASP.NET Core server (/api/* with X-Studio-Key).
// Static web mode (GitHub Pages) boots T1DemoStudio.Wasm in-browser and fetches
// stock Tribes archives on demand from ./base/assets-manifest.json, with optional
// local folder/archive overlays that never leave the visitor's browser.
(function (global) {
  const apiKey = location.hash.slice(1);
  let isWeb = false;
  let initialized = false;
  let wasmPromise = null;
  let wasmApi = null;
  let manifestPromise = null;
  let manifestLabel = 'Stock Tribes 1';
  let manifestMap = new Map(); // lowerBareName -> { name, url }
  const registeredArchives = new Set(); // lowerBareName
  const localArchives = new Set();      // lowerBareName (user-supplied, never overwritten by hosted pack)
  const inFlightArchives = new Map();   // lowerBareName -> Promise<boolean>
  let lastYield = 0;

  function yieldIfNeeded() {
    const now = performance.now();
    if (now - lastYield < 14) return Promise.resolve();
    lastYield = now;
    return new Promise(r => setTimeout(r, 0));
  }

  function encodeRelPath(rel) {
    return String(rel || '')
      .replace(/\\/g, '/')
      .replace(/^\/+/, '')
      .split('/')
      .filter(Boolean)
      .map(encodeURIComponent)
      .join('/');
  }

  function bareName(path) {
    const clean = String(path || '').replace(/\\/g, '/');
    const idx = clean.lastIndexOf('/');
    return idx >= 0 ? clean.slice(idx + 1) : clean;
  }

  function isAudioVolume(name) {
    const lower = String(name || '').replace(/\\/g, '/').toLowerCase();
    if (lower.includes('voices/') || lower.endsWith('sound.vol') || lower.endsWith('sound.zip')) return true;
    const base = bareName(lower).replace(/\.[^.]+$/, '');
    return base.startsWith('male') || base.startsWith('female');
  }

  function archiveCandidates(requested, isTed) {
    const bare = bareName(requested);
    if (!bare) return [];
    const list = [];
    if (isTed) {
      const stem = bare.replace(/\.[^.]+$/, '');
      list.push(stem + '.ted');
      if (bare.toLowerCase() !== (stem + '.ted').toLowerCase()) list.push(bare);
    } else {
      list.push(bare);
      if (/\.vol$/i.test(bare)) list.push(bare.slice(0, -4) + '.zip');
      else if (/\.zip$/i.test(bare)) list.push(bare.slice(0, -4) + '.vol');
      else { list.push(bare + '.vol'); list.push(bare + '.zip'); }
    }
    return list;
  }

  async function bootWasm() {
    if (wasmApi) return wasmApi;
    if (!wasmPromise) {
      wasmPromise = (async () => {
        const dotnetUrl = new URL('_framework/dotnet.js', document.baseURI).href;
        const mod = await import(dotnetUrl);
        const runtime = await mod.dotnet.withDiagnosticTracing(false).create();
        const cfg = runtime.getConfig();
        const exports = await runtime.getAssemblyExports(cfg.mainAssemblyName);
        wasmApi = exports.WasmStudioApi;
        if (!wasmApi) throw Error('WebAssembly module did not expose WasmStudioApi.');
        return wasmApi;
      })().catch(err => {
        wasmPromise = null;
        throw err;
      });
    }
    return wasmPromise;
  }

  async function loadManifest() {
    if (!manifestPromise) {
      manifestPromise = (async () => {
        try {
          const url = new URL('base/assets-manifest.json', document.baseURI).href;
          const r = await fetch(url);
          if (!r.ok) return manifestMap;
          const data = await r.json();
          if (typeof data?.label === 'string' && data.label.trim()) manifestLabel = data.label.trim();
          const baseRoot = new URL(data?.baseUrl || 'base/', document.baseURI);
          const files = Array.isArray(data?.files) ? data.files : [];
          for (const entry of files) {
            const rel = typeof entry === 'string' ? entry : entry?.path;
            if (!rel) continue;
            const bare = bareName(rel);
            const key = bare.toLowerCase();
            if (!manifestMap.has(key)) {
              manifestMap.set(key, { name: bare, url: new URL(encodeRelPath(rel), baseRoot).href });
            }
          }
        } catch {}
        return manifestMap;
      })();
    }
    return manifestPromise;
  }

  async function fetchHostedArchive(entry) {
    const key = entry.name.toLowerCase();
    if (registeredArchives.has(key) || localArchives.has(key)) return true;
    if (inFlightArchives.has(key)) return inFlightArchives.get(key);
    const job = (async () => {
      try {
        const [api, res] = await Promise.all([bootWasm(), fetch(entry.url)]);
        if (!res.ok) return false;
        const bytes = new Uint8Array(await res.arrayBuffer());
        if (localArchives.has(key)) return true;
        if (api.RegisterArchive(entry.name, bytes)) {
          registeredArchives.add(key);
          return true;
        }
        return false;
      } catch {
        return false;
      } finally {
        inFlightArchives.delete(key);
      }
    })();
    inFlightArchives.set(key, job);
    return job;
  }

  function resolveHostedEntry(requested, isTed) {
    const cands = archiveCandidates(requested, isTed);
    for (const c of cands) {
      if (registeredArchives.has(c.toLowerCase()) || localArchives.has(c.toLowerCase())) {
        return { alreadyLoaded: true, entry: null };
      }
    }
    for (const c of cands) {
      const entry = manifestMap.get(c.toLowerCase());
      if (entry) return { alreadyLoaded: false, entry };
    }
    return { alreadyLoaded: false, entry: null };
  }

  async function ensureHostedArchives(requests, onProgress) {
    await loadManifest();
    const toFetch = [];
    const seen = new Set();
    for (const req of requests) {
      const { alreadyLoaded, entry } = resolveHostedEntry(req.name, req.isTed);
      if (alreadyLoaded || !entry) continue;
      const key = entry.name.toLowerCase();
      if (seen.has(key)) continue;
      seen.add(key);
      toFetch.push(entry);
    }
    if (!toFetch.length) return;
    let done = 0;
    const total = toFetch.length;
    const concurrency = Math.min(4, total);
    let cursor = 0;
    const worker = async () => {
      while (cursor < total) {
        const entry = toFetch[cursor++];
        if (onProgress) onProgress(done, total, entry.name);
        await fetchHostedArchive(entry);
        done++;
        if (onProgress) onProgress(done, total, entry.name);
      }
    };
    await Promise.all(Array.from({ length: concurrency }, worker));
  }

  async function ensureAudioArchivesFor(soundName) {
    await loadManifest();
    const clean = String(soundName || '').trim().replace(/\\/g, '/');
    const needed = [{ name: 'sound.vol', isTed: false }];
    const slash = clean.indexOf('/');
    if (slash > 0) {
      const pack = clean.slice(0, slash);
      if (pack) needed.unshift({ name: pack + '.vol', isTed: false });
    }
    await ensureHostedArchives(needed);
  }

  const StudioBackend = {
    get isWeb() { return isWeb; },
    get apiKey() { return apiKey; },

    async init() {
      if (initialized) return { isWeb };
      initialized = true;
      if (apiKey) {
        isWeb = false;
        return { isWeb };
      }
      try {
        const probe = await fetch(new URL('_framework/dotnet.js', document.baseURI).href, { method: 'HEAD' });
        isWeb = probe.ok;
      } catch {
        isWeb = false;
      }
      if (isWeb) {
        loadManifest();
        bootWasm().catch(() => {});
      }
      return { isWeb };
    },

    async getAssetStatus() {
      if (!initialized) await this.init();
      if (!isWeb) {
        const r = await fetch('/api/assets/status', { headers: { 'X-Studio-Key': apiKey } });
        if (!r.ok) return null;
        return r.json();
      }
      await loadManifest();
      return {
        hasAssets: manifestMap.size > 0 || localArchives.size > 0,
        tribesRoot: '',
        label: manifestLabel,
        hostedCount: manifestMap.size,
        localCount: localArchives.size
      };
    },

    async registerLocalFiles(files, onProgress) {
      const list = [...files].filter(f => /\.(vol|zip|ted)$/i.test(f.name));
      if (!list.length) return 0;
      const api = await bootWasm();
      let loaded = 0;
      for (let i = 0; i < list.length; i++) {
        const file = list[i];
        if (onProgress) onProgress(i, list.length, file.name);
        const bytes = new Uint8Array(await file.arrayBuffer());
        const bare = bareName(file.name);
        if (api.RegisterArchive(bare, bytes)) {
          const key = bare.toLowerCase();
          registeredArchives.add(key);
          localArchives.add(key);
          loaded++;
        }
        await yieldIfNeeded();
      }
      if (onProgress) onProgress(list.length, list.length, '');
      return loaded;
    },

    async indexRecording(file) {
      if (!initialized) await this.init();
      if (!isWeb) {
        const r = await fetch('/api/index', { method: 'POST', headers: { 'X-Studio-Key': apiKey }, body: file });
        if (!r.ok) throw Error((await r.text()) || r.statusText);
        return r.json();
      }
      const api = await bootWasm();
      const bytes = new Uint8Array(await file.arrayBuffer());
      const json = api.IndexRecording(bytes);
      return JSON.parse(json);
    },

    async ensureSession(volumes, palette, ted, onProgress) {
      if (!initialized) await this.init();
      if (!isWeb) {
        const res = await fetch('/api/assets/session', {
          method: 'POST',
          headers: { 'X-Studio-Key': apiKey, 'Content-Type': 'application/json' },
          body: JSON.stringify({ volumes: volumes || [], palette: palette || '', ted: ted || '' })
        });
        if (!res.ok) return null;
        return res.json();
      }
      const api = await bootWasm();
      const reqs = [];
      if (ted) {
        reqs.push({ name: ted, isTed: true });
        const stem = bareName(ted).replace(/\.[^.]+$/, '');
        if (stem) reqs.push({ name: stem + '.vol', isTed: false });
      }
      for (const v of volumes || []) {
        if (!v || isAudioVolume(v) || /\.ted$/i.test(v)) continue;
        reqs.push({ name: v, isTed: false });
      }
      for (const core of ['Interface.vol', 'Entities.vol', 'fonts.vol', 'human1DML.vol']) {
        reqs.push({ name: core, isTed: false });
      }
      const palPrefix = (String(palette || '').match(/^([a-z0-9_]+)\./i)?.[1] || 'lush').toLowerCase();
      for (const suffix of ['DML.vol', 'Terrain.vol', 'World.vol']) {
        reqs.push({ name: palPrefix + suffix, isTed: false });
      }
      if (palPrefix !== 'lush') {
        for (const suffix of ['DML.vol', 'Terrain.vol', 'World.vol']) {
          reqs.push({ name: 'lush' + suffix, isTed: false });
        }
      }
      await ensureHostedArchives(reqs, onProgress);
      if (!api.HasAssets()) return { hasAssets: false, sessionKey: '', tribesRoot: '' };
      try {
        const json = api.EnsureSession(JSON.stringify(volumes || []), palette || '', ted || '');
        return JSON.parse(json);
      } catch {
        return { hasAssets: false, sessionKey: '', tribesRoot: '' };
      }
    },

    async loadTerrain(sessionKey, ted, ox, oy) {
      if (!isWeb) {
        const q = new URLSearchParams({ session: sessionKey, ted, ox: String(ox ?? 0), oy: String(oy ?? 0) });
        const r = await fetch('/api/assets/terrain?' + q, { headers: { 'X-Studio-Key': apiKey } });
        return r.ok ? r.arrayBuffer() : null;
      }
      await yieldIfNeeded();
      try {
        const api = await bootWasm();
        const bytes = api.BuildTerrain(sessionKey, ted, Number(ox) || 0, Number(oy) || 0);
        return bytes && bytes.length ? bytes.slice().buffer : null;
      } catch {
        return null;
      }
    },

    async loadInterior(sessionKey, path) {
      if (!isWeb) {
        const q = new URLSearchParams({ session: sessionKey, path });
        const r = await fetch('/api/assets/interior?' + q, { headers: { 'X-Studio-Key': apiKey } });
        return r.ok ? r.arrayBuffer() : null;
      }
      await yieldIfNeeded();
      try {
        const api = await bootWasm();
        const bytes = api.BuildInterior(sessionKey, path);
        return bytes && bytes.length ? bytes.slice().buffer : null;
      } catch {
        return null;
      }
    },

    async loadShape(sessionKey, path) {
      if (!isWeb) {
        const q = new URLSearchParams({ session: sessionKey, path });
        const r = await fetch('/api/assets/shape?' + q, { headers: { 'X-Studio-Key': apiKey } });
        return r.ok ? r.arrayBuffer() : null;
      }
      await yieldIfNeeded();
      try {
        const api = await bootWasm();
        const bytes = api.BuildShape(sessionKey, path);
        return bytes && bytes.length ? bytes.slice().buffer : null;
      } catch {
        return null;
      }
    },

    async loadTexture(sessionKey, path, skin) {
      if (!isWeb) {
        const q = new URLSearchParams({ session: sessionKey, path });
        if (skin) q.set('skin', skin);
        const r = await fetch('/api/assets/texture?' + q, { headers: { 'X-Studio-Key': apiKey } });
        return r.ok ? r.blob() : null;
      }
      await yieldIfNeeded();
      try {
        const api = await bootWasm();
        const bytes = api.BuildTexture(sessionKey, path, skin || '');
        return bytes && bytes.length ? new Blob([bytes], { type: 'image/png' }) : null;
      } catch {
        return null;
      }
    },

    async loadAudio(name) {
      if (!isWeb) {
        const r = await fetch('/api/assets/audio?name=' + encodeURIComponent(name), { headers: { 'X-Studio-Key': apiKey } });
        return r.ok ? r.arrayBuffer() : null;
      }
      try {
        await ensureAudioArchivesFor(name);
        const api = await bootWasm();
        const bytes = api.ReadAudio(name);
        return bytes && bytes.length ? bytes.slice().buffer : null;
      } catch {
        return null;
      }
    }
  };

  global.StudioBackend = StudioBackend;
})(window);
