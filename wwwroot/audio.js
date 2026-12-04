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
      this._jetLoop = null;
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

    stopLoops() {
      if (this._jetLoop) {
        try { this._jetLoop.src.stop(); } catch {}
        try { this._jetLoop.src.disconnect(); } catch {}
        try { this._jetLoop.gain.disconnect(); } catch {}
        try { this._jetLoop.pan?.disconnect(); } catch {}
        this._jetLoop = null;
      }
    }

    stopAll() {
      for (const src of this.active) {
        try { src.stop(); } catch {}
      }
      this.active.clear();
      this.stopLoops();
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
      for (const name of demo.scene.soundFiles.slice(0, 120)) this._fetchBuffer(name);
      this._fetchBuffer('thrust.wav');
      this._fetchBuffer('heavy_thrust.wav');
    }

    updateLoops(demo, cam, players, playing, speed = 1) {
      if (!playing || this.muted || this.volume <= 0.001 || !this.ctx || this.ctx.state !== 'running') {
        this.stopLoops();
        return;
      }
      if (!players || !players.length || !cam?.pos) {
        if (this._jetLoop) this._jetLoop.gain.gain.setTargetAtTime(0, this.ctx.currentTime, 0.045);
        return;
      }
      let bestGain = 0, bestPan = 0, bestHeavy = false;
      const yaw = cam.yaw || 0;
      const rx = Math.cos(yaw), ry = Math.sin(yaw);
      for (const p of players) {
        if (!p.jetting || p.dead || p.mounted) continue;
        let g = 0, pan = 0;
        if (cam.firstPerson && cam.focus && p.ghost === cam.focus.ghost) {
          g = 0.42;
          pan = 0;
        } else {
          const dx = p.x - cam.pos[0], dy = p.y - cam.pos[1], dz = p.z - cam.pos[2];
          const dist = Math.sqrt(dx * dx + dy * dy + dz * dz);
          if (dist > 70) continue;
          g = 0.42 / (1 + Math.pow(dist / 22, 1.6));
          if (dist > 1) pan = clamp((dx * rx + dy * ry) / dist, -0.95, 0.95);
        }
        if (g > bestGain) {
          bestGain = g;
          bestPan = pan;
          bestHeavy = (p.shape || '').toLowerCase().startsWith('h');
        }
      }
      const now = this.ctx.currentTime;
      if (bestGain < 0.02) {
        if (this._jetLoop) this._jetLoop.gain.gain.setTargetAtTime(0, now, 0.045);
        return;
      }
      let wantName = bestHeavy ? 'heavy_thrust.wav' : 'thrust.wav';
      let buf = this.buffers.get(wantName);
      if (buf === undefined) {
        this._fetchBuffer(wantName);
        if (bestHeavy) {
          wantName = 'thrust.wav';
          buf = this.buffers.get(wantName);
          if (buf === undefined) this._fetchBuffer(wantName);
        }
      } else if (!buf && bestHeavy) {
        wantName = 'thrust.wav';
        buf = this.buffers.get(wantName);
        if (buf === undefined) this._fetchBuffer(wantName);
      }
      if (!buf) {
        if (this._jetLoop) this._jetLoop.gain.gain.setTargetAtTime(0, now, 0.045);
        return;
      }
      if (this._jetLoop && this._jetLoop.name !== wantName) this.stopLoops();
      if (!this._jetLoop) {
        try {
          const src = this.ctx.createBufferSource();
          src.buffer = buf;
          src.loop = true;
          const gain = this.ctx.createGain();
          gain.gain.setValueAtTime(0, now);
          let pan = null;
          if (typeof this.ctx.createStereoPanner === 'function') {
            pan = this.ctx.createStereoPanner();
            pan.pan.setValueAtTime(bestPan, now);
            src.connect(gain); gain.connect(pan); pan.connect(this.master);
          } else {
            src.connect(gain); gain.connect(this.master);
          }
          src.start();
          this._jetLoop = { name: wantName, src, gain, pan };
        } catch {
          return;
        }
      }
      this._jetLoop.src.playbackRate.setTargetAtTime(clamp(speed, 0.5, 2.0), now, 0.05);
      this._jetLoop.gain.gain.setTargetAtTime(clamp(bestGain, 0, 0.6), now, 0.035);
      if (this._jetLoop.pan) this._jetLoop.pan.pan.setTargetAtTime(bestPan, now, 0.035);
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
