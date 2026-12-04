'use strict';
// 2D Route & Heatmap renderer for T1 Demo Studio (Density, By Team, and By Player modes).
(function (global) {
  const clamp = (v, lo, hi) => Math.max(lo, Math.min(hi, v));
  const lerp = (a, b, t) => a + (b - a) * t;

  const TEAM_RGB = [
    [255, 86, 56],   // Team 0 (Blood Eagle)
    [56, 198, 255],  // Team 1 (Diamond Sword)
    [255, 210, 58],  // Team 2 (Children of the Phoenix)
    [196, 124, 255], // Team 3 (Starwolf)
    [124, 255, 138], // Team 4
    [255, 124, 200], // Team 5
    [180, 195, 205], // Team 6
    [242, 246, 248], // Team 7
  ];
  const NEUTRAL_RGB = [148, 216, 194];

  const PLAYER_PALETTE = [
    [255, 92, 72],   // coral red
    [56, 200, 255],  // sky cyan
    [255, 214, 64],  // warm gold
    [110, 240, 140], // mint green
    [204, 128, 255], // lavender
    [255, 146, 60],  // tangerine
    [255, 112, 196], // hot pink
    [64, 232, 208],  // turquoise
    [190, 245, 76],  // lime
    [122, 152, 255], // periwinkle
    [255, 180, 138], // peach
    [152, 224, 255], // ice blue
    [255, 96, 136],  // rose
    [182, 255, 186], // pale green
    [234, 172, 255], // orchid
    [255, 234, 140], // pale gold
  ];

  const HEAT_STOPS = [
    [0.00, 16, 40, 68, 0],
    [0.14, 20, 90, 122, 130],
    [0.36, 42, 182, 146, 195],
    [0.60, 240, 210, 66, 226],
    [0.82, 255, 108, 42, 244],
    [1.00, 255, 248, 214, 255],
  ];

  function hslToRgb(h, s, l) {
    const c = (1 - Math.abs(2 * l - 1)) * s;
    const x = c * (1 - Math.abs(((h / 60) % 2) - 1));
    const m = l - c / 2;
    let r = 0, g = 0, b = 0;
    if (h < 60) [r, g, b] = [c, x, 0];
    else if (h < 120) [r, g, b] = [x, c, 0];
    else if (h < 180) [r, g, b] = [0, c, x];
    else if (h < 240) [r, g, b] = [0, x, c];
    else if (h < 300) [r, g, b] = [x, 0, c];
    else [r, g, b] = [c, 0, x];
    return [Math.round((r + m) * 255), Math.round((g + m) * 255), Math.round((b + m) * 255)];
  }

  function teamColor(team) {
    return (team >= 0 && team < TEAM_RGB.length) ? TEAM_RGB[team] : NEUTRAL_RGB;
  }

  function playerColor(index) {
    if (index < PLAYER_PALETTE.length) return PLAYER_PALETTE[index];
    return hslToRgb((index * 137.508) % 360, 0.82, 0.64);
  }

  function rgbCss(rgb, alpha = 1) {
    return alpha >= 1
      ? `rgb(${rgb[0]},${rgb[1]},${rgb[2]})`
      : `rgba(${rgb[0]},${rgb[1]},${rgb[2]},${alpha})`;
  }

  function sampleHeatRamp(t) {
    const u = clamp(t, 0, 1);
    for (let i = 1; i < HEAT_STOPS.length; i++) {
      const a = HEAT_STOPS[i - 1], b = HEAT_STOPS[i];
      if (u <= b[0]) {
        const f = b[0] > a[0] ? (u - a[0]) / (b[0] - a[0]) : 0;
        return [
          Math.round(lerp(a[1], b[1], f)),
          Math.round(lerp(a[2], b[2], f)),
          Math.round(lerp(a[3], b[3], f)),
          Math.round(lerp(a[4], b[4], f)),
        ];
      }
    }
    const last = HEAT_STOPS[HEAT_STOPS.length - 1];
    return [last[1], last[2], last[3], last[4]];
  }

  function buildGaussianKernel(radius, sigma) {
    const k = new Float32Array(radius * 2 + 1);
    let sum = 0;
    for (let i = -radius; i <= radius; i++) {
      const v = Math.exp(-(i * i) / (2 * sigma * sigma));
      k[i + radius] = v;
      sum += v;
    }
    for (let i = 0; i < k.length; i++) k[i] /= sum;
    return k;
  }
  const BLUR_RADIUS = 3;
  const BLUR_KERNEL = buildGaussianKernel(BLUR_RADIUS, 1.55);

  function blurGrid(src, w, h, tmp) {
    const r = BLUR_RADIUS, k = BLUR_KERNEL;
    for (let y = 0; y < h; y++) {
      const row = y * w;
      for (let x = 0; x < w; x++) {
        let acc = 0;
        for (let d = -r; d <= r; d++) {
          const sx = x + d < 0 ? 0 : (x + d >= w ? w - 1 : x + d);
          acc += src[row + sx] * k[d + r];
        }
        tmp[row + x] = acc;
      }
    }
    for (let y = 0; y < h; y++) {
      const row = y * w;
      for (let x = 0; x < w; x++) {
        let acc = 0;
        for (let d = -r; d <= r; d++) {
          const sy = y + d < 0 ? 0 : (y + d >= h ? h - 1 : y + d);
          acc += tmp[sy * w + x] * k[d + r];
        }
        src[row + x] = acc;
      }
    }
  }

  function teamTag(name) {
    const words = (name || '').trim().split(/\s+/).filter(Boolean);
    return (words.length > 1 ? words.map(w => w[0]).join('') : (words[0] || '?').slice(0, 4)).toUpperCase();
  }

  function normalizeTeam(team, teamCount) {
    if (typeof team !== 'number' || !Number.isFinite(team)) return -1;
    const t = team | 0;
    if (t < 0 || t >= 8) return -1;
    if (teamCount > 0 && t >= teamCount) return -1;
    return t;
  }

  function extractData(item) {
    if (item._heatmap2dData) return item._heatmap2dData;
    const byKey = new Map();
    const actors = item.scene?.actors || [];
    const teamCount = item.scene?.teamNames?.length || 0;
    const xs = [], ys = [];
    const includePoint = (x, y) => {
      if (!Number.isFinite(x) || !Number.isFinite(y)) return;
      xs.push(x); ys.push(y);
    };

    for (const a of actors) {
      if (a.kind !== 'Player' || !a.samples || !a.samples.length) continue;
      const samples = a.samples.filter(s => s && !((s[6] | 0) & 16));
      if (!samples.length) continue;
      const normTeam = normalizeTeam(a.team, teamCount);
      const rawName = (a.name || '').trim();
      const isGeneric = !rawName || /^Player \d+$/i.test(rawName);
      // Group named players by name so reconnects across reused clientIds merge cleanly without colliding.
      const key = !isGeneric
        ? 'n:' + rawName.toLowerCase()
        : (a.clientId >= 0 ? 'c:' + a.clientId : 'g:' + a.ghost);
      let entry = byKey.get(key);
      if (!entry) {
        entry = {
          key,
          clientId: a.clientId ?? -1,
          name: rawName || (a.clientId >= 0 ? 'Player ' + a.clientId : 'Ghost ' + a.ghost),
          team: normTeam,
          segments: [],
          sampleCount: 0,
        };
        byKey.set(key, entry);
      } else if (entry.team < 0 && normTeam >= 0) {
        entry.team = normTeam;
      }
      const segTeam = normTeam >= 0 ? normTeam : entry.team;
      entry.segments.push({ ghost: a.ghost, team: segTeam, samples });
      entry.sampleCount += samples.length;
      for (let i = 0; i < samples.length; i += Math.max(1, Math.floor(samples.length / 250))) {
        includePoint(samples[i][1], samples[i][2]);
      }
    }

    // Fallback for recordings that only carry the POV route list
    if (!byKey.size && item.route && item.route.length) {
      const samples = item.route.map(p => [p.ms, p.x, p.y, p.z, 0, 0, 0]);
      for (const p of item.route) includePoint(p.x, p.y);
      byKey.set('pov', {
        key: 'pov',
        clientId: -1,
        name: item.info?.recorder || 'Recorded player',
        team: 0,
        segments: [{ ghost: item.route[0].ghost, team: 0, samples }],
        sampleCount: samples.length,
      });
    }

    const tracks = [...byKey.values()];
    tracks.sort((a, b) => {
      const ta = a.team >= 0 ? a.team : 99;
      const tb = b.team >= 0 ? b.team : 99;
      if (ta !== tb) return ta - tb;
      // Named players before generic "Player <id>" ghosts in the legend
      const aGen = /^Player \d+$/.test(a.name) ? 1 : 0;
      const bGen = /^Player \d+$/.test(b.name) ? 1 : 0;
      if (aGen !== bGen) return aGen - bGen;
      return a.name.localeCompare(b.name);
    });
    tracks.forEach((tr, idx) => {
      tr.playerIndex = idx;
      tr.playerRgb = playerColor(idx);
      tr.teamRgb = teamColor(tr.team);
    });

    // Compute robust 1st–99th percentile bounds so stray observer/spawn outliers don't zoom the map way out
    let x0 = -100, x1 = 100, y0 = -100, y1 = 100;
    if (xs.length) {
      xs.sort((a, b) => a - b);
      ys.sort((a, b) => a - b);
      const lo = Math.floor(xs.length * 0.01);
      const hi = Math.min(xs.length - 1, Math.ceil(xs.length * 0.99));
      x0 = xs[lo]; x1 = xs[hi];
      y0 = ys[lo]; y1 = ys[hi];
      const padX = Math.max(35, (x1 - x0) * 0.08);
      const padY = Math.max(35, (y1 - y0) * 0.08);
      x0 -= padX; x1 += padX; y0 -= padY; y1 += padY;
    }

    // Collect relevant map structures (interiors & up to 1 home flag stand per real team)
    const structures = [];
    const flagByTeam = new Map();
    if (xs.length && item.scene?.statics) {
      const span = Math.max(200, Math.hypot(x1 - x0, y1 - y0));
      const pad = span * 0.25;
      for (const s of item.scene.statics) {
        if (!Number.isFinite(s.x) || !Number.isFinite(s.y)) continue;
        if (s.x < x0 - pad || s.x > x1 + pad || s.y < y0 - pad || s.y > y1 + pad) continue;
        const stTeam = normalizeTeam(s.team, teamCount);
        if (s.kind === 'Interior') {
          structures.push({ x: s.x, y: s.y, rotZ: s.rotZ || 0, team: stTeam });
        } else if (stTeam >= 0 && (/flagstand/i.test(s.kind || '') || /flagstand/i.test(s.shape || ''))) {
          if (!flagByTeam.has(stTeam)) flagByTeam.set(stTeam, { x: s.x, y: s.y, team: stTeam, name: s.name || '' });
        }
      }
    }
    if (!flagByTeam.size && item.scene?.actors) {
      for (const a of item.scene.actors) {
        const ft = normalizeTeam(a.team, teamCount);
        if (a.kind === 'Flag' && ft >= 0 && !flagByTeam.has(ft) && a.samples && a.samples.length) {
          const s = a.samples[0];
          flagByTeam.set(ft, { x: s[1], y: s[2], team: ft, name: a.name || 'Flag' });
        }
      }
    }
    const flags = [...flagByTeam.values()];

    const data = { tracks, structures, flags, bounds: { x0, y0, x1, y1 } };
    item._heatmap2dData = data;
    return data;
  }

  function sampleTrackAt(track, ms, teamFilter = 'all') {
    // Find the active segment containing ms (most recent segment whose start <= ms)
    const wantTeam = teamFilter !== 'all' ? Number(teamFilter) : null;
    let best = null;
    for (const seg of track.segments) {
      if (wantTeam !== null && seg.team !== wantTeam) continue;
      const list = seg.samples;
      if (!list.length || list[0][0] > ms) continue;
      let lo = 0, hi = list.length;
      while (lo < hi) {
        const mid = (lo + hi) >>> 1;
        if (list[mid][0] <= ms) lo = mid + 1;
        else hi = mid;
      }
      const idx = lo - 1;
      if (idx < 0) continue;
      const a = list[idx];
      if (ms - a[0] > 1500) continue;
      if (!best || a[0] > best.a[0]) best = { seg, list, idx, a };
    }
    if (!best) return null;
    const { seg, list, idx, a } = best;
    let x = a[1], y = a[2], yaw = a[4] || 0;
    const flags = a[6] | 0;
    const b = list[idx + 1];
    if (b && b[0] > a[0] && b[0] - a[0] <= 600 && Math.hypot(b[1] - a[1], b[2] - a[2]) < 45) {
      const f = clamp((ms - a[0]) / (b[0] - a[0]), 0, 1);
      x = lerp(a[1], b[1], f);
      y = lerp(a[2], b[2], f);
      const dyaw = Math.atan2(Math.sin((b[4] || 0) - yaw), Math.cos((b[4] || 0) - yaw));
      yaw = yaw + dyaw * f;
    }
    return {
      x, y, yaw,
      team: seg.team,
      dead: !!(flags & 1),
      hasFlag: !!(flags & 64),
      jetting: !!(flags & 2),
    };
  }

  function niceMeters(raw) {
    if (!Number.isFinite(raw) || raw <= 0) return 100;
    const pow = Math.pow(10, Math.floor(Math.log10(raw)));
    const frac = raw / pow;
    if (frac <= 1.5) return pow;
    if (frac <= 3.5) return 2 * pow;
    if (frac <= 7.5) return 5 * pow;
    return 10 * pow;
  }

  function splatBilinear(grid, gw, gh, gx, gy, weight) {
    const x0 = Math.floor(gx);
    const y0 = Math.floor(gy);
    const fx = gx - x0;
    const fy = gy - y0;
    if (x0 >= 0 && x0 < gw && y0 >= 0 && y0 < gh) grid[y0 * gw + x0] += weight * (1 - fx) * (1 - fy);
    if (x0 + 1 >= 0 && x0 + 1 < gw && y0 >= 0 && y0 < gh) grid[y0 * gw + x0 + 1] += weight * fx * (1 - fy);
    if (x0 >= 0 && x0 < gw && y0 + 1 >= 0 && y0 + 1 < gh) grid[(y0 + 1) * gw + x0] += weight * (1 - fx) * fy;
    if (x0 + 1 >= 0 && x0 + 1 < gw && y0 + 1 >= 0 && y0 + 1 < gh) grid[(y0 + 1) * gw + x0 + 1] += weight * fx * fy;
  }

  function percentile99(arr) {
    const nonZero = [];
    let max = 0;
    for (let i = 0; i < arr.length; i++) {
      const v = arr[i];
      if (v > 1e-6) {
        nonZero.push(v);
        if (v > max) max = v;
      }
    }
    if (!nonZero.length) return { p99: 0, max: 0 };
    nonZero.sort((a, b) => a - b);
    const idx = Math.min(nonZero.length - 1, Math.floor(nonZero.length * 0.99));
    return { p99: nonZero[idx], max };
  }

  let bgCache = null; // { key, canvas, transform, filtered, legendEntries }
  let heatOffscreen = null;

  function buildBackground(item, data, filtered, w, h, opts) {
    const { mapStyle, colorMode, teamFilter = 'all', dpr = 1 } = opts;
    const wantTeam = teamFilter !== 'all' ? Number(teamFilter) : null;
    const { bounds, structures, flags } = data;
    const padX = 48, padY = 42;
    const spanX = Math.max(20, bounds.x1 - bounds.x0);
    const spanY = Math.max(20, bounds.y1 - bounds.y0);
    const scale = Math.min((w - padX * 2) / spanX, (h - padY * 2) / spanY);
    const cx = (bounds.x0 + bounds.x1) / 2;
    const cy = (bounds.y0 + bounds.y1) / 2;
    const toScreen = (wx, wy) => [w / 2 + (wx - cx) * scale, h / 2 - (wy - cy) * scale];

    const bg = document.createElement('canvas');
    bg.width = Math.max(1, Math.round(w * dpr));
    bg.height = Math.max(1, Math.round(h * dpr));
    const g = bg.getContext('2d');
    g.setTransform(dpr, 0, 0, dpr, 0, 0);

    // Dark tactical backdrop + subtle grid
    g.fillStyle = '#0e1517';
    g.fillRect(0, 0, w, h);
    const gridMeters = niceMeters(90 / Math.max(0.01, scale));
    const gridStep = gridMeters * scale;
    if (gridStep >= 18) {
      g.strokeStyle = 'rgba(54, 78, 82, 0.35)';
      g.lineWidth = 1;
      g.beginPath();
      const startX = ((w / 2 - cx * scale) % gridStep + gridStep) % gridStep;
      const startY = ((h / 2 + cy * scale) % gridStep + gridStep) % gridStep;
      for (let x = startX; x < w; x += gridStep) { g.moveTo(x, 0); g.lineTo(x, h); }
      for (let y = startY; y < h; y += gridStep) { g.moveTo(0, y); g.lineTo(w, y); }
      g.stroke();
    }

    // 1. Structures (underneath heatmap so bases anchor the terrain without blocking hotspots)
    if (structures.length) {
      for (const s of structures) {
        const [sx, sy] = toScreen(s.x, s.y);
        const col = s.team >= 0 ? rgbCss(teamColor(s.team), 0.22) : 'rgba(175, 200, 196, 0.16)';
        const stroke = s.team >= 0 ? rgbCss(teamColor(s.team), 0.5) : 'rgba(175, 200, 196, 0.36)';
        g.save();
        g.translate(sx, sy);
        g.rotate(-(s.rotZ || 0));
        g.fillStyle = col;
        g.strokeStyle = stroke;
        g.lineWidth = 1;
        g.fillRect(-4, -4, 8, 8);
        g.strokeRect(-4, -4, 8, 8);
        g.restore();
      }
    }

    // 2. Heatmap density layer (exact linear 4-channel accumulation: R, G, B, W -> O(1) memory & blur time)
    if (mapStyle === 'heatmap' || mapStyle === 'both') {
      const gw = clamp(Math.round(w / 4), 96, 240);
      const gh = clamp(Math.round(h / 4), 64, 180);
      const sxGrid = gw / w;
      const syGrid = gh / h;
      const nCells = gw * gh;
      const sumW = new Float32Array(nCells);
      const weightedColor = colorMode !== 'heat';
      const sumR = weightedColor ? new Float32Array(nCells) : null;
      const sumG = weightedColor ? new Float32Array(nCells) : null;
      const sumB = weightedColor ? new Float32Array(nCells) : null;
      let anyData = false;

      const splat = (gx, gy, weight, rgb) => {
        anyData = true;
        splatBilinear(sumW, gw, gh, gx, gy, weight);
        if (weightedColor) {
          splatBilinear(sumR, gw, gh, gx, gy, weight * rgb[0]);
          splatBilinear(sumG, gw, gh, gx, gy, weight * rgb[1]);
          splatBilinear(sumB, gw, gh, gx, gy, weight * rgb[2]);
        }
      };

      for (const tr of filtered) {
        for (const seg of tr.segments) {
          if (wantTeam !== null && seg.team !== wantTeam) continue;
          const bRgb = colorMode === 'team' ? teamColor(seg.team) : tr.playerRgb;
          const list = seg.samples;
          for (let i = 0; i < list.length; i++) {
            const a = list[i];
            const [ax, ay] = toScreen(a[1], a[2]);
            const gax = ax * sxGrid, gay = ay * syGrid;
            const next = list[i + 1];
            if (next && next[0] > a[0] && next[0] - a[0] <= 1250 && Math.hypot(next[1] - a[1], next[2] - a[2]) < 45) {
              const dt = clamp((next[0] - a[0]) / 1000, 0.03, 0.45);
              const [bx, by] = toScreen(next[1], next[2]);
              const gbx = bx * sxGrid, gby = by * syGrid;
              const steps = clamp(Math.ceil(Math.hypot(gbx - gax, gby - gay) * 1.5), 1, 24);
              const stepW = dt / steps;
              for (let s = 0; s < steps; s++) {
                const f = (s + 0.5) / steps;
                splat(lerp(gax, gbx, f), lerp(gay, gby, f), stepW, bRgb);
              }
            } else {
              splat(gax, gay, 0.08, bRgb);
            }
          }
        }
      }

      if (anyData) {
        const tmp = new Float32Array(nCells);
        blurGrid(sumW, gw, gh, tmp);
        if (weightedColor) {
          blurGrid(sumR, gw, gh, tmp);
          blurGrid(sumG, gw, gh, tmp);
          blurGrid(sumB, gw, gh, tmp);
        }
        const { p99, max } = percentile99(sumW);
        const ref = Math.max(p99 * 1.15, max * 0.22, 1e-4);
        const logDenom = Math.log1p(7);

        if (!heatOffscreen) heatOffscreen = document.createElement('canvas');
        heatOffscreen.width = gw;
        heatOffscreen.height = gh;
        const hctx = heatOffscreen.getContext('2d');
        const img = hctx.createImageData(gw, gh);
        const px = img.data;

        if (!weightedColor) {
          for (let i = 0; i < nCells; i++) {
            const d = sumW[i];
            if (d <= 1e-5) continue;
            const norm = clamp(Math.log1p((d / ref) * 7) / logDenom, 0, 1);
            if (norm < 0.02) continue;
            const [r, gr, bl, al] = sampleHeatRamp(norm);
            const o = i * 4;
            px[o] = r; px[o + 1] = gr; px[o + 2] = bl; px[o + 3] = al;
          }
        } else {
          // Exact weighted RGB blend across teams or players + subtle hotspot white-core boost
          for (let i = 0; i < nCells; i++) {
            const sum = sumW[i];
            if (sum <= 1e-5) continue;
            const norm = clamp(Math.log1p((sum / ref) * 7) / logDenom, 0, 1);
            if (norm < 0.025) continue;
            const r = sumR[i] / sum;
            const gr = sumG[i] / sum;
            const bl = sumB[i] / sum;
            const hot = norm > 0.68 ? ((norm - 0.68) / 0.32) * 0.34 : 0;
            const o = i * 4;
            px[o] = Math.round(lerp(r, 255, hot));
            px[o + 1] = Math.round(lerp(gr, 255, hot));
            px[o + 2] = Math.round(lerp(bl, 255, hot));
            px[o + 3] = Math.round(235 * Math.pow(norm, 0.82));
          }
        }
        hctx.putImageData(img, 0, 0);
        g.save();
        g.imageSmoothingEnabled = true;
        g.drawImage(heatOffscreen, 0, 0, w, h);
        g.restore();
      }
    }

    // 3. Route polylines
    if (mapStyle === 'routes' || mapStyle === 'both') {
      const singleFocus = filtered.length === 1;
      const lineAlpha = mapStyle === 'routes' ? (singleFocus ? 0.9 : 0.72) : (singleFocus ? 0.72 : 0.34);
      const lineWidth = singleFocus ? 2.1 : (mapStyle === 'routes' ? 1.55 : 1.15);
      g.lineWidth = lineWidth;
      g.lineJoin = 'round';
      g.lineCap = 'round';
      for (const tr of filtered) {
        for (const seg of tr.segments) {
          if (wantTeam !== null && seg.team !== wantTeam) continue;
          const rgb = colorMode === 'player' ? tr.playerRgb
            : colorMode === 'team' ? teamColor(seg.team)
            : [110, 212, 186];
          g.strokeStyle = rgbCss(rgb, lineAlpha);
          g.beginPath();
          const list = seg.samples;
          for (let i = 0; i < list.length; i++) {
            const p = list[i], prev = list[i - 1];
            const [sx, sy] = toScreen(p[1], p[2]);
            if (!prev || p[0] - prev[0] > 1250 || Math.hypot(p[1] - prev[1], p[2] - prev[2]) > 45) g.moveTo(sx, sy);
            else g.lineTo(sx, sy);
          }
          g.stroke();
        }
      }
    }

    // 4. Flag markers (crisp pennant icons)
    for (const f of flags) {
      const [fx, fy] = toScreen(f.x, f.y);
      const col = rgbCss(teamColor(f.team));
      g.save();
      g.strokeStyle = '#090e10';
      g.lineWidth = 3;
      g.beginPath();
      g.moveTo(fx, fy + 5); g.lineTo(fx, fy - 9);
      g.stroke();
      g.strokeStyle = '#eef5f3';
      g.lineWidth = 1.5;
      g.beginPath();
      g.moveTo(fx, fy + 5); g.lineTo(fx, fy - 9);
      g.stroke();
      g.fillStyle = col;
      g.beginPath();
      g.moveTo(fx + 0.5, fy - 9);
      g.lineTo(fx + 10, fy - 5.5);
      g.lineTo(fx + 0.5, fy - 2);
      g.closePath();
      g.fill();
      g.restore();
    }

    // 5. Distance scale bar (bottom-left)
    const barMeters = niceMeters(110 / Math.max(0.01, scale));
    const barPx = barMeters * scale;
    if (barPx >= 24 && barPx <= w * 0.4) {
      const bx = 16, by = h - 18;
      g.fillStyle = 'rgba(10, 16, 18, 0.72)';
      g.fillRect(bx - 6, by - 16, barPx + 12, 24);
      g.strokeStyle = '#a8cfc2';
      g.lineWidth = 2;
      g.beginPath();
      g.moveTo(bx, by - 4); g.lineTo(bx, by); g.lineTo(bx + barPx, by); g.lineTo(bx + barPx, by - 4);
      g.stroke();
      g.fillStyle = '#cfe5dd';
      g.font = '11px Consolas, monospace';
      g.textAlign = 'center';
      g.textBaseline = 'bottom';
      g.fillText(`${barMeters} m`, bx + barPx / 2, by - 4);
    }

    return { canvas: bg, toScreen, scale };
  }

  function drawLegend(ctx, w, h, item, filtered, opts) {
    const { mapStyle, colorMode, teamFilter = 'all' } = opts;
    const wantTeam = teamFilter !== 'all' ? Number(teamFilter) : null;
    const teamNames = item.scene?.teamNames || [];
    const title = colorMode === 'team' ? 'By Team' : colorMode === 'player' ? 'By Player' : 'Density';
    const modeLabel = mapStyle === 'heatmap' ? 'Heatmap' : mapStyle === 'routes' ? 'Routes' : 'Heatmap + Routes';
    const header = `${modeLabel} · ${title}`;

    const rows = [];
    if (colorMode === 'team') {
      const teamsSeen = new Set();
      for (const tr of filtered) {
        for (const seg of tr.segments) {
          if (wantTeam !== null && seg.team !== wantTeam) continue;
          teamsSeen.add(seg.team);
        }
      }
      const sortedTeams = [...teamsSeen].sort((a, b) => (a < 0 ? 99 : a) - (b < 0 ? 99 : b));
      for (const t of sortedTeams) {
        const label = t < 0 ? 'Neutral / Obs' : (teamNames[t] || `Team ${t}`);
        rows.push({ rgb: teamColor(t), label });
      }
    } else if (colorMode === 'player') {
      const multiTeam = teamNames.length > 1;
      for (const tr of filtered) {
        const tag = multiTeam && tr.team >= 0 && teamNames[tr.team] ? ` [${teamTag(teamNames[tr.team])}]` : '';
        rows.push({ rgb: tr.playerRgb, label: tr.name + tag });
      }
    }

    ctx.save();
    ctx.font = '12px "Segoe UI", sans-serif';
    const maxRows = Math.max(3, Math.floor((h - 90) / 17));
    const shownRows = rows.slice(0, maxRows);
    const overflow = rows.length - shownRows.length;

    let boxW = Math.max(150, ctx.measureText(header).width + 22);
    for (const r of shownRows) {
      boxW = Math.max(boxW, ctx.measureText(r.label).width + 34);
    }
    boxW = Math.min(boxW, Math.max(170, w * 0.32));

    const headerH = 22;
    const bodyH = colorMode === 'heat'
      ? 34
      : (shownRows.length * 17 + (overflow > 0 ? 16 : 0) + 6);
    const boxH = headerH + bodyH;
    const x = w - boxW - 12;
    const y = 12;

    ctx.fillStyle = 'rgba(10, 16, 18, 0.80)';
    ctx.strokeStyle = 'rgba(110, 160, 145, 0.38)';
    ctx.lineWidth = 1;
    ctx.fillRect(x, y, boxW, boxH);
    ctx.strokeRect(x, y, boxW, boxH);

    ctx.fillStyle = '#bfe3d6';
    ctx.font = '600 12px "Segoe UI", sans-serif';
    ctx.textAlign = 'left';
    ctx.textBaseline = 'middle';
    ctx.fillText(header, x + 10, y + 12);

    if (colorMode === 'heat') {
      const gx = x + 10, gy = y + 26, gw = boxW - 20, gh = 10;
      const grad = ctx.createLinearGradient(gx, 0, gx + gw, 0);
      for (const [stop, r, g, b] of HEAT_STOPS) {
        grad.addColorStop(stop, `rgb(${r},${g},${b})`);
      }
      ctx.fillStyle = grad;
      ctx.fillRect(gx, gy, gw, gh);
      ctx.strokeStyle = 'rgba(200, 230, 220, 0.35)';
      ctx.strokeRect(gx, gy, gw, gh);
      ctx.fillStyle = '#9dbab2';
      ctx.font = '11px Consolas, monospace';
      ctx.textBaseline = 'top';
      ctx.textAlign = 'left';
      ctx.fillText('Low', gx, gy + gh + 3);
      ctx.textAlign = 'right';
      ctx.fillText('High', gx + gw, gy + gh + 3);
    } else {
      ctx.font = '12px "Segoe UI", sans-serif';
      ctx.textAlign = 'left';
      ctx.textBaseline = 'middle';
      let ry = y + headerH + 8;
      for (const r of shownRows) {
        ctx.fillStyle = rgbCss(r.rgb);
        ctx.fillRect(x + 10, ry - 5, 10, 10);
        ctx.fillStyle = '#e2ece9';
        // Truncate very long names to stay inside legend box
        let text = r.label;
        const maxTw = boxW - 32;
        if (ctx.measureText(text).width > maxTw) {
          while (text.length > 3 && ctx.measureText(text + '…').width > maxTw) text = text.slice(0, -1);
          text += '…';
        }
        ctx.fillText(text, x + 25, ry);
        ry += 17;
      }
      if (overflow > 0) {
        ctx.fillStyle = '#95b2aa';
        ctx.font = '11px "Segoe UI", sans-serif';
        ctx.fillText(`+${overflow} more players`, x + 10, ry);
      }
    }
    ctx.restore();
  }

  function matchesFocus(tr, focusTarget, focusClient) {
    if (focusTarget && focusTarget !== '-1') {
      if (focusTarget.startsWith('name:')) return (tr.name || '').trim().toLowerCase() === focusTarget.slice(5);
      const num = Number(focusTarget);
      if (Number.isFinite(num) && num >= 0) return tr.clientId === num;
    }
    if (focusClient >= 0) return tr.clientId === focusClient;
    return false;
  }

  function render(targetCtx, w, h, item, atSec, opts = {}) {
    const mapStyle = opts.mapStyle || 'both';
    const colorMode = opts.colorMode || 'team';
    const focusTarget = typeof opts.focusTarget === 'string' ? opts.focusTarget : '';
    const focusClient = typeof opts.focusClient === 'number' ? opts.focusClient : -1;
    const hasFocus = (focusTarget && focusTarget !== '-1') || focusClient >= 0;
    const teamFilter = opts.teamFilter ?? 'all';
    const showLabels = opts.showLabels !== false;

    if (!item) {
      targetCtx.fillStyle = '#0e1517';
      targetCtx.fillRect(0, 0, w, h);
      targetCtx.fillStyle = '#94aaa4';
      targetCtx.font = '18px "Segoe UI", sans-serif';
      targetCtx.textAlign = 'center';
      targetCtx.textBaseline = 'middle';
      targetCtx.fillText('Drop a .rec file to inspect its 2D heatmap & routes', w / 2, h / 2);
      return;
    }

    const data = extractData(item);
    if (!data.tracks.length) {
      targetCtx.fillStyle = '#0e1517';
      targetCtx.fillRect(0, 0, w, h);
      targetCtx.fillStyle = '#94aaa4';
      targetCtx.font = '18px "Segoe UI", sans-serif';
      targetCtx.textAlign = 'center';
      targetCtx.textBaseline = 'middle';
      targetCtx.fillText('No player positions in this recording', w / 2, h / 2);
      return;
    }

    const filtered = data.tracks.filter(tr => {
      if (hasFocus && !matchesFocus(tr, focusTarget, focusClient)) return false;
      if (teamFilter !== 'all') {
        const want = Number(teamFilter);
        if (!tr.segments.some(seg => seg.team === want)) return false;
      }
      return true;
    });

    const activeTracks = filtered.length ? filtered : data.tracks;
    const dpr = opts.dpr || 1;
    const cacheKey = `${item.file?.name || ''}|${item.duration}|${w}x${h}@${dpr}|${mapStyle}|${colorMode}|${focusTarget || focusClient}|${teamFilter}`;
    if (!bgCache || bgCache.key !== cacheKey) {
      const built = buildBackground(item, data, activeTracks, w, h, { mapStyle, colorMode, teamFilter, dpr });
      bgCache = { key: cacheKey, ...built };
    }

    targetCtx.drawImage(bgCache.canvas, 0, 0, w, h);

    // Live playhead player markers
    const ms = atSec * 1000;
    const toScreen = bgCache.toScreen;
    const showAllNames = showLabels && activeTracks.length <= 12;
    targetCtx.save();
    for (const tr of activeTracks) {
      const st = sampleTrackAt(tr, ms, teamFilter);
      if (!st) continue;
      const [px, py] = toScreen(st.x, st.y);
      const rgb = colorMode === 'player' ? tr.playerRgb : teamColor(st.team);
      const isFocused = hasFocus && matchesFocus(tr, focusTarget, focusClient);

      if (st.dead) {
        targetCtx.strokeStyle = rgbCss(rgb, 0.75);
        targetCtx.lineWidth = 2;
        targetCtx.beginPath();
        targetCtx.moveTo(px - 4, py - 4); targetCtx.lineTo(px + 4, py + 4);
        targetCtx.moveTo(px + 4, py - 4); targetCtx.lineTo(px - 4, py + 4);
        targetCtx.stroke();
        continue;
      }

      if (st.hasFlag) {
        targetCtx.strokeStyle = '#ffe45c';
        targetCtx.lineWidth = 2.2;
        targetCtx.beginPath();
        targetCtx.arc(px, py, 9.5, 0, 2 * Math.PI);
        targetCtx.stroke();
      }

      // Facing arrow
      const fx = -Math.sin(st.yaw);
      const fy = -Math.cos(st.yaw); // screen Y is inverted relative to world +Y
      targetCtx.strokeStyle = 'rgba(235, 245, 242, 0.85)';
      targetCtx.lineWidth = 1.6;
      targetCtx.beginPath();
      targetCtx.moveTo(px, py);
      targetCtx.lineTo(px + fx * 10, py + fy * 10);
      targetCtx.stroke();

      // Player dot
      const r = isFocused ? 6 : 4.5;
      targetCtx.fillStyle = rgbCss(rgb);
      targetCtx.strokeStyle = '#081012';
      targetCtx.lineWidth = 1.8;
      targetCtx.beginPath();
      targetCtx.arc(px, py, r, 0, 2 * Math.PI);
      targetCtx.fill();
      targetCtx.stroke();

      if (showAllNames || isFocused || st.hasFlag) {
        targetCtx.font = isFocused ? '600 12px "Segoe UI", sans-serif' : '11px "Segoe UI", sans-serif';
        targetCtx.textAlign = 'center';
        targetCtx.textBaseline = 'bottom';
        targetCtx.fillStyle = 'rgba(8, 14, 16, 0.75)';
        targetCtx.fillText(tr.name, px + 1, py - r - 3);
        targetCtx.fillStyle = st.hasFlag ? '#ffe97a' : '#eaf4f1';
        targetCtx.fillText(tr.name, px, py - r - 4);
      }
    }
    targetCtx.restore();

    drawLegend(targetCtx, w, h, item, activeTracks, { mapStyle, colorMode, teamFilter });
  }

  function invalidate() {
    bgCache = null;
  }

  global.Heatmap2D = { render, invalidate, teamColor, playerColor };
})(window);
