'use strict';
// Web Audio 3D sound engine for T1 Demo Studio (live playback + spatial cue extraction for MP4/MKV export).
(function (global) {
  const clamp = (v, lo, hi) => Math.max(lo, Math.min(hi, v));

  function cueStartIndex(sounds, ms) {
    let lo = 0, hi = sounds.length;
    while (lo < hi) {
      const mid = (lo + hi) >>> 1;
      if (sounds[mid][0] <= ms) lo = mid + 1;
      else hi = mid;
    }
    return lo;
  }

  function spatialize(cue, cam) {
    const kind = cue[2] | 0;
    const baseGain = cue[6] ?? 0.8;
    if (kind !== 1 || !cam?.pos) return { gain: baseGain, pan: 0 };
    const dx = cue[3] - cam.pos[0], dy = cue[4] - cam.pos[1], dz = cue[5] - cam.pos[2];
    const dist = Math.sqrt(dx * dx + dy * dy + dz * dz);
    if (dist > 280) return { gain: 0, pan: 0 };
    const att = 1 / (1 + Math.pow(dist / 45, 1.45));
    let pan = 0;
    if (dist > 1) {
      const yaw = cam.yaw || 0;
      const rx = Math.cos(yaw), ry = Math.sin(yaw);
      pan = clamp((dx * rx + dy * ry) / dist, -0.95, 0.95);
    }
    return { gain: baseGain * att, pan };
  }

  class ReplayAudioEngine {
    constructor(apiKey) {
      this.apiKey = apiKey;
      this.ctx = null;
      this.master = null;
      this.volume = 0.8;
      this.muted = false;
      this.buffers = new Map(); // soundName -> AudioBuffer | null
      this.pending = new Set();
      this.active = new Set();
      this.loadedCount = 0;
    }

    unlock() {
      const Ctx = global.AudioContext || global.webkitAudioContext;
      if (!Ctx) return false;
      if (!this.ctx) {
        this.ctx = new Ctx();
        this.master = this.ctx.createGain();
        this.master.gain.value = this.muted ? 0 : this.volume;
        this.master.connect(this.ctx.destination);
      }
      if (this.ctx.state === 'suspended') this.ctx.resume().catch(() => {});
      return true;
    }

    setVolume(v) {
      this.volume = clamp(Number(v) || 0, 0, 1);
      if (this.master) this.master.gain.value = this.muted ? 0 : this.volume;
    }

    setMuted(m) {
      this.muted = !!m;
      if (this.master) this.master.gain.value = this.muted ? 0 : this.volume;
      if (this.muted) this.stopAll();
    }

    stopAll() {
      for (const src of this.active) {
        try { src.stop(); } catch {}
      }
      this.active.clear();
    }

    _fetchBuffer(name) {
      if (!name || this.buffers.has(name) || this.pending.has(name) || !this.ctx) return;
      this.pending.add(name);
      const loader = global.StudioBackend
        ? global.StudioBackend.loadAudio(name)
        : fetch('/api/assets/audio?name=' + encodeURIComponent(name), { headers: { 'X-Studio-Key': this.apiKey } }).then(r => r.ok ? r.arrayBuffer() : null);
      loader
        .then(buf => buf && this.ctx ? this.ctx.decodeAudioData(buf) : null)
        .then(decoded => {
          this.buffers.set(name, decoded);
          if (decoded) this.loadedCount++;
        })
        .catch(() => this.buffers.set(name, null))
        .finally(() => this.pending.delete(name));
    }

    preloadDemo(demo) {
      if (!demo?.scene?.soundFiles?.length) return;
      if (!this.ctx) return;
      for (const name of demo.scene.soundFiles.slice(0, 90)) this._fetchBuffer(name);
    }

    step(demo, prevSec, curSec, cam, speed = 1) {
      if (this.muted || this.volume <= 0.001 || !demo?.scene?.sounds?.length) return;
      if (curSec <= prevSec || curSec - prevSec > 0.6) return;
      if (!this.ctx || this.ctx.state !== 'running') return;
      const sounds = demo.scene.sounds;
      const files = demo.scene.soundFiles;
      const start = cueStartIndex(sounds, prevSec * 1000);
      const endMs = curSec * 1000;
      let fired = 0;
      for (let i = start; i < sounds.length && sounds[i][0] <= endMs; i++) {
        if (fired >= 10) break;
        const cue = sounds[i];
        const name = files[cue[1] | 0];
        if (!name) continue;
        const { gain, pan } = spatialize(cue, cam);
        if (gain < 0.025) continue;
        const buf = this.buffers.get(name);
        if (buf === undefined) { this._fetchBuffer(name); continue; }
        if (!buf) continue;
        try {
          const src = this.ctx.createBufferSource();
          src.buffer = buf;
          src.playbackRate.value = clamp(speed, 0.5, 2.0);
          const g = this.ctx.createGain();
          g.gain.value = clamp(gain, 0, 1.2);
          if (typeof this.ctx.createStereoPanner === 'function') {
            const p = this.ctx.createStereoPanner();
            p.pan.value = pan;
            src.connect(g); g.connect(p); p.connect(this.master);
          } else {
            src.connect(g); g.connect(this.master);
          }
          this.active.add(src);
          src.onended = () => this.active.delete(src);
          src.start();
          fired++;
        } catch {}
      }
    }

    collectExportCues(segments, camFor) {
      const audioCues = [];
      let timelineOffset = 0;
      for (const seg of segments) {
        const dur = Math.max(0, seg.end - seg.start);
        const sounds = seg.item?.scene?.sounds;
        const files = seg.item?.scene?.soundFiles;
        if (sounds?.length && files?.length && dur > 0) {
          const startIdx = cueStartIndex(sounds, seg.start * 1000 - 1);
          const endMs = seg.end * 1000;
          for (let i = startIdx; i < sounds.length && sounds[i][0] <= endMs; i++) {
            const cue = sounds[i];
            const name = files[cue[1] | 0];
            if (!name) continue;
            const cueSec = cue[0] / 1000;
            if (cueSec < seg.start) continue;
            const cam = camFor ? camFor(seg.item, cueSec) : null;
            const { gain, pan } = spatialize(cue, cam);
            if (gain < 0.025) continue;
            audioCues.push({
              t: Number((timelineOffset + (cueSec - seg.start)).toFixed(4)),
              file: name,
              gain: Number(gain.toFixed(3)),
              pan: Number(pan.toFixed(3))
            });
          }
        }
        timelineOffset += dur;
      }
      return { duration: Number(timelineOffset.toFixed(4)), audioCues };
    }
  }

  global.ReplayAudioEngine = ReplayAudioEngine;
})(globalThis);
