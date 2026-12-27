// runtime.js — Canvas2D shim + original CatController driver + original site yarn-ball toy
// for JadeCursorCompanion (mini original runtime).
// Loaded after engine.js (CatPose/CatRig/CatClips/CatController).
(function(){
  var W = 400, H = 400;
  var TAU = Math.PI * 2;
  var VA = Math.sin(CatRig.ELEVATION), COZ = Math.cos(CatRig.ELEVATION);
  var WW = 1200, WH = 800, worldScale = 1.15;
  var YA = null, prevCat = null;
  // multi-toy selection: yarn / paper / bird / butterfly can coexist (any subset, each with its own overlay window)
  var TOY_NAMES = ['yarn', 'paper', 'bird', 'butterfly'];
  var toyFlags = { yarn: false, paper: false, bird: false, butterfly: false };
  var lifeToy = 'yarn', swatToy = 'yarn', toy = 'none';
  var bird = null, flit = null;
  var paperSim = { roll: 0, lx: 0, lz: 0, inited: false, rollV: 0, bob: 0, sq: 0, prevVy: 0 };
  var frameScale = 0, frameYaw = 0, frameX = 0, frameY = 0, frameState = 'idle';
  var ballWin = 200;
  var previewMode = false;
  // Autonomous life: when the real pointer stays still the cat sits and watches for about a minute, then goes off
  // on its own: find the toy -> walk over -> swat it away (random direction & distance) -> chase / stalk / wander /
  // pause (intermittently, several minutes) -> tired: slowly walk somewhere random -> lie down -> sleep -> now and
  // then wake up to play a little and sleep again. Any pointer input makes it come over at walking/running pace
  // (never teleports). The hotspot hint hides while the cat is away and returns as soon as the pointer moves.
  var realX = null, realY = null, idleT = 0, simT = 0, tBase = null;
  var vpX = 0, vpY = 0, vpInit = false;
  var lifeMode = 'off', hideHint = false, lifeScale = 1, lifeRngState = 0;
  var observeDur = 0, lifeT = 0, findDur = 0, windT = 0, watchT = 0, stalkDur = 0, pauseT = 0, wakeAt = 0;
  var playLeft = 0, swatSide = 0, autoSwatAt = -9, wanderLegs = 0;
  var destX = 0, destY = 0, fixX = 0, fixY = 0;
  var lifeHomeX = 0, lifeHomeY = 0, lifeStuckT = 0, swatAnchorX = 0, swatAnchorY = 0, nearSwats = 0;
  var TUNE = (typeof CatController !== 'undefined' && CatController.TUNE) ? CatController.TUNE : null;
  var TUNE0 = TUNE ? { sitAfter: TUNE.sitAfter, sleepAfter: TUNE.sleepAfter } : null;
  var LIFE = {
    observeMin: 48, observeMax: 78,
    playMin: 240, playMax: 360,
    wakePlayMin: 14, wakePlayMax: 30,
    sleepQuietMin: 35, sleepQuietMax: 105, wakeChance: 0.65,
    walkV: 122, slowV: 88, runV: 430, reachPad: 92, arrivePad: 16
  };
  function synT(){ return tBase == null ? simT * 1000 : tBase + simT * 1000; }
  function clampv(v, a, b) { return v < a ? a : v > b ? b : v; }
  function enabledToys(){
    var r = [];
    if (toyFlags.yarn) r.push('yarn');
    if (toyFlags.paper) r.push('paper');
    if (toyFlags.bird) r.push('bird');
    if (toyFlags.butterfly) r.push('butterfly');
    return r;
  }
  function hasToy(){ return toyFlags.yarn || toyFlags.paper || toyFlags.bird || toyFlags.butterfly; }
  function birdScale(){ return Math.max(0.55, ((ballYarn && ballYarn.b && ballYarn.b.r) || 24.65) / 24.65); }
  function flitScale(){ return birdScale() * 0.95; }
  function scK(){ return (frameScale || worldScale || 1.45) / 1.45; }
  function rnd(){ var t = lifeRngState += 0x6D2B79F5; t = Math.imul(t ^ (t >>> 15), t | 1); t ^= t + Math.imul(t ^ (t >>> 7), t | 61); return ((t ^ (t >>> 14)) >>> 0) / 4294967296; }
  function lrand(a, b){ return a + (b - a) * rnd(); }
  function LS(sec){ return sec / lifeScale; }
  function ev(n){ if (typeof events !== 'undefined' && events) { events.push(n); if (events.length > 80) events.shift(); } }
  function applyTune(){
    if (!TUNE || !TUNE0) return;
    if (hasToy()) { TUNE.sitAfter = 1.0; TUNE.sleepAfter = 1e9; }
    else { TUNE.sitAfter = TUNE0.sitAfter; TUNE.sleepAfter = TUNE0.sleepAfter; }
  }

  // ---------------- Canvas2D shim factory (per-sink numeric command stream) ----------------
  // Opcodes: 1=M x y, 2=L x y, 3=Q cx cy x y, 4=C 6 值, 5=Z, 6=B,
  //          7=F r g b a rule, 8=K r g b a width cap join, 9=clip rule, 10=save, 11=restore
  function makeSink(buf){
    var n = 0;
    var named = { black: [0,0,0,1], white: [255,255,255,1], red: [255,0,0,1], transparent: [0,0,0,0] };
    function parseColor(s){
      if (typeof s !== 'string') return [0,0,0,1];
      s = s.trim();
      if (s.charAt(0) === '#') {
        var h = s.slice(1);
        if (h.length === 3) h = h[0]+h[0]+h[1]+h[1]+h[2]+h[2];
        if (h.length === 6) return [parseInt(h.slice(0,2),16), parseInt(h.slice(2,4),16), parseInt(h.slice(4,6),16), 1];
        if (h.length === 8) return [parseInt(h.slice(0,2),16), parseInt(h.slice(2,4),16), parseInt(h.slice(4,6),16), parseInt(h.slice(6,8),16)/255];
      }
      var m = s.match(/^rgba?\(([^)]+)\)$/i);
      if (m) {
        var p = m[1].split(/[ ,\/]+/).filter(function(x){ return x.length; }).map(parseFloat);
        return [p[0]||0, p[1]||0, p[2]||0, p.length > 3 ? p[3] : 1];
      }
      var nm = named[s.toLowerCase()];
      if (nm) return nm;
      return [0,0,0,1];
    }
    function identity(){ return { a:1, b:0, c:0, d:1, e:0, f:0 }; }
    function baseState(){ return { fillStyle:'#000', strokeStyle:'#000', lineWidth:1, lineCap:'butt', lineJoin:'miter', miterLimit:10, globalAlpha:1, globalCompositeOperation:'source-over', lineDashOffset:0, font:'10px sans-serif', textAlign:'start', textBaseline:'alphabetic', shadowBlur:0, shadowColor:'transparent', shadowOffsetX:0, shadowOffsetY:0, filter:'none' }; }
    var state = baseState();
    var ctm = identity();
    var stack = [];
    var curX = 0, curY = 0, hasCur = false, subX = 0, subY = 0, hasSub = false;
    function emitMove(x, y){
      var dx = ctm.a * x + ctm.c * y + ctm.e, dy = ctm.b * x + ctm.d * y + ctm.f;
      buf[n++] = 1; buf[n++] = dx; buf[n++] = dy;
      curX = dx; curY = dy; hasCur = true; subX = dx; subY = dy; hasSub = true;
    }
    function lineToDev(dx, dy){ buf[n++] = 2; buf[n++] = dx; buf[n++] = dy; curX = dx; curY = dy; hasCur = true; }
    function bezToDev(p1x, p1y, p2x, p2y, dx, dy){ buf[n++] = 4; buf[n++] = p1x; buf[n++] = p1y; buf[n++] = p2x; buf[n++] = p2y; buf[n++] = dx; buf[n++] = dy; curX = dx; curY = dy; hasCur = true; }
    function arcDelta(a0, a1, ccw){
      var delta;
      if (!ccw) {
        if (a1 - a0 >= TAU) delta = TAU;
        else { while (a1 < a0) a1 += TAU; delta = a1 - a0; }
      } else {
        if (a0 - a1 >= TAU) delta = -TAU;
        else { while (a1 > a0) a1 -= TAU; delta = a1 - a0; }
      }
      return delta;
    }
    function arcToCubics(cx, cy, r, a0, a1, ccw){
      var delta = arcDelta(a0, a1, ccw);
      var segs = [];
      var cnt = Math.max(1, Math.ceil(Math.abs(delta) / (Math.PI / 2)));
      var step = delta / cnt;
      var a = a0;
      for (var i = 0; i < cnt; i++) {
        var b = a + step;
        var k = 4 / 3 * Math.tan(step / 4);
        var ca = Math.cos(a), sa = Math.sin(a), cb = Math.cos(b), sb = Math.sin(b);
        var x0 = cx + r * ca, y0 = cy + r * sa;
        var x3 = cx + r * cb, y3 = cy + r * sb;
        segs.push([x0 - k * r * sa, y0 + k * r * ca, x3 + k * r * sb, y3 - k * r * cb, x3, y3]);
        a = b;
      }
      return { startX: cx + r * Math.cos(a0), startY: cy + r * Math.sin(a0), segs: segs };
    }
    function ellipseToCubics(cx, cy, rx, ry, rot, a0, a1, ccw){
      var delta = arcDelta(a0, a1, ccw);
      var cr = Math.cos(rot), sr = Math.sin(rot);
      function P(t){ var c = Math.cos(t), s = Math.sin(t); var ex = rx * c, ey = ry * s; return [cx + ex * cr - ey * sr, cy + ex * sr + ey * cr]; }
      function T(t){ var c = Math.cos(t), s = Math.sin(t); var dx = -rx * s, dy = ry * c; return [dx * cr - dy * sr, dx * sr + dy * cr]; }
      var segs = [];
      var cnt = Math.max(1, Math.ceil(Math.abs(delta) / (Math.PI / 2)));
      var step = delta / cnt;
      var a = a0;
      for (var i = 0; i < cnt; i++) {
        var b = a + step;
        var k = 4 / 3 * Math.tan(step / 4);
        var pa = P(a), pb = P(b), ta = T(a), tb = T(b);
        segs.push([pa[0] + k * ta[0], pa[1] + k * ta[1], pb[0] - k * tb[0], pb[1] - k * tb[1], pb[0], pb[1]]);
        a = b;
      }
      var st = P(a0);
      return { startX: st[0], startY: st[1], segs: segs };
    }
    function capCode(s){ return s === 'round' ? 1 : (s === 'square' ? 2 : 0); }
    function joinCode(s){ return s === 'round' ? 1 : (s === 'bevel' ? 2 : 0); }
    var ctx = {
      canvas: { width: W, height: H },
      getTransform: function(){ return { a: ctm.a, b: ctm.b, c: ctm.c, d: ctm.d, e: ctm.e, f: ctm.f }; },
      save: function(){
        stack.push({ s: { fillStyle: state.fillStyle, strokeStyle: state.strokeStyle, lineWidth: state.lineWidth, lineCap: state.lineCap, lineJoin: state.lineJoin, miterLimit: state.miterLimit, globalAlpha: state.globalAlpha, globalCompositeOperation: state.globalCompositeOperation }, m: { a: ctm.a, b: ctm.b, c: ctm.c, d: ctm.d, e: ctm.e, f: ctm.f } });
        buf[n++] = 10;
      },
      restore: function(){
        var st = stack.pop();
        buf[n++] = 11;
        if (!st) return;
        state = st.s; ctm = st.m;
      },
      translate: function(x, y){ ctm.e += ctm.a * x + ctm.c * y; ctm.f += ctm.b * x + ctm.d * y; },
      scale: function(sx, sy){ ctm.a *= sx; ctm.b *= sx; ctm.c *= sy; ctm.d *= sy; },
      rotate: function(ang){
        var c = Math.cos(ang), s = Math.sin(ang);
        var a = ctm.a, b = ctm.b, cc = ctm.c, d = ctm.d;
        ctm.a = a * c + cc * s; ctm.c = -a * s + cc * c;
        ctm.b = b * c + d * s; ctm.d = -b * s + d * c;
      },
      transform: function(a, b, c, d, e, ff){
        var a1 = ctm.a, b1 = ctm.b, c1 = ctm.c, d1 = ctm.d, e1 = ctm.e, f1 = ctm.f;
        ctm.a = a1 * a + c1 * b; ctm.c = a1 * c + c1 * d; ctm.e = a1 * e + c1 * ff + e1;
        ctm.b = b1 * a + d1 * b; ctm.d = b1 * c + d1 * d; ctm.f = b1 * e + d1 * ff + f1;
      },
      setTransform: function(a, b, c, d, e, ff){ ctm.a = a; ctm.b = b; ctm.c = c; ctm.d = d; ctm.e = e; ctm.f = ff; },
      resetTransform: function(){ ctm = identity(); },
      beginPath: function(){ buf[n++] = 6; hasCur = false; hasSub = false; },
      closePath: function(){ if (hasSub) { buf[n++] = 5; curX = subX; curY = subY; hasCur = true; } },
      moveTo: function(x, y){ emitMove(x, y); },
      lineTo: function(x, y){
        lineToDev(ctm.a * x + ctm.c * y + ctm.e, ctm.b * x + ctm.d * y + ctm.f);
      },
      quadraticCurveTo: function(cx, cy, x, y){
        var c1x = ctm.a * cx + ctm.c * cy + ctm.e, c1y = ctm.b * cx + ctm.d * cy + ctm.f;
        var dx = ctm.a * x + ctm.c * y + ctm.e, dy = ctm.b * x + ctm.d * y + ctm.f;
        buf[n++] = 3; buf[n++] = c1x; buf[n++] = c1y; buf[n++] = dx; buf[n++] = dy; curX = dx; curY = dy; hasCur = true;
      },
      bezierCurveTo: function(c1x, c1y, c2x, c2y, x, y){
        var p1x = ctm.a * c1x + ctm.c * c1y + ctm.e, p1y = ctm.b * c1x + ctm.d * c1y + ctm.f;
        var p2x = ctm.a * c2x + ctm.c * c2y + ctm.e, p2y = ctm.b * c2x + ctm.d * c2y + ctm.f;
        var dx = ctm.a * x + ctm.c * y + ctm.e, dy = ctm.b * x + ctm.d * y + ctm.f;
        bezToDev(p1x, p1y, p2x, p2y, dx, dy);
      },
      arc: function(x, y, r, a0, a1, ccw){
        var res = arcToCubics(x, y, r, a0, a1, !!ccw);
        if (hasSub && hasCur) { ctx.lineTo(res.startX, res.startY); } else { emitMove(res.startX, res.startY); }
        for (var i = 0; i < res.segs.length; i++) { var g = res.segs[i]; ctx.bezierCurveTo(g[0], g[1], g[2], g[3], g[4], g[5]); }
      },
      ellipse: function(x, y, rx, ry, rot, a0, a1, ccw){
        var res = ellipseToCubics(x, y, rx, ry, rot || 0, a0 || 0, a1 == null ? TAU : a1, !!ccw);
        if (hasSub && hasCur) { ctx.lineTo(res.startX, res.startY); } else { emitMove(res.startX, res.startY); }
        for (var i = 0; i < res.segs.length; i++) { var g = res.segs[i]; ctx.bezierCurveTo(g[0], g[1], g[2], g[3], g[4], g[5]); }
      },
      fill: function(){
        var c = parseColor(state.fillStyle);
        var a = (c[3] == null ? 1 : c[3]) * state.globalAlpha;
        buf[n++] = 7; buf[n++] = Math.round(c[0]); buf[n++] = Math.round(c[1]); buf[n++] = Math.round(c[2]); buf[n++] = a; buf[n++] = 0;
      },
      stroke: function(){
        var c = parseColor(state.strokeStyle);
        var a = (c[3] == null ? 1 : c[3]) * state.globalAlpha;
        var sc = Math.sqrt(Math.abs(ctm.a * ctm.d - ctm.b * ctm.c)) || 1;
        buf[n++] = 8; buf[n++] = Math.round(c[0]); buf[n++] = Math.round(c[1]); buf[n++] = Math.round(c[2]); buf[n++] = a; buf[n++] = state.lineWidth * sc; buf[n++] = capCode(state.lineCap); buf[n++] = joinCode(state.lineJoin);
      },
      clip: function(){ buf[n++] = 9; buf[n++] = 0; },
      clearRect: function(){},
      fillRect: function(){},
      rect: function(){},
      setLineDash: function(){},
      getLineDash: function(){ return []; }
    };
    ['fillStyle','strokeStyle','lineWidth','lineCap','lineJoin','miterLimit','globalAlpha','globalCompositeOperation','lineDashOffset','font','textAlign','textBaseline','shadowBlur','shadowColor','shadowOffsetX','shadowOffsetY','filter'].forEach(function(k){
      Object.defineProperty(ctx, k, {
        get: function(){ return state[k]; },
        set: function(v){ state[k] = v; }
      });
    });
    return {
      ctx: ctx,
      buf: buf,
      count: function(){ return n; },
      reset: function(){
        n = 0; stack.length = 0; state = baseState(); ctm = identity();
        curX = curY = subX = subY = 0; hasCur = hasSub = false;
        ctx.canvas.width = W; ctx.canvas.height = H;
      }
    };
  }
  var catSink = makeSink(new Float32Array(1 << 17));
  var ballSink = makeSink(new Float32Array(1 << 17));
  var ctx = catSink.ctx;
  var ctxB = ballSink.ctx;

  // ---------------- Yarn ball controller (verbatim port, factory so paper shares the same rolling physics) ----------------
  function makeBall(){
    var A = { x:0, z:0, y:0, vx:0, vz:0, vy:0, r:20, tail:[], m:[.8,.36,.48,-.6,.48,.64,0,-.8,.6] };
    var e = { x0:0, x1:1, z0:0, z1:1 };
    var a = false;
    var c = [];
    for (var E2 = 0; E2 < 3; E2++) for (var S2 = 0; S2 < 2; S2++) for (var U2 = -2; U2 <= 2; U2++) {
      var m1 = (E2 + 1) % 3, D = U2 * .27, u = Math.sqrt(1 - D * D), k = [];
      for (var f = -9; f <= 9; f++) {
        var v = f / 9 * .86, BA = [0,0,0];
        BA[m1] = D; BA[E2] = (S2 ? 1 : -1) * u * Math.cos(v); BA[3 - E2 - m1] = u * Math.sin(v);
        if (Math.abs(BA[E2]) >= Math.max(Math.abs(BA[m1]), Math.abs(BA[3 - E2 - m1])) - .03) k.push(BA);
      }
      if (k.length > 1) c.push(k);
    }
    function h(E3, S3, U3, m3, D3, u3) {
      A.r = 17 * D3;
      if (u3) { a = false; A.tail = []; A.vx = A.vz = A.vy = A.y = 0; }
      var k = A.r + 8;
      e.x0 = E3 + k; e.x1 = E3 + S3 - k - A.r * .4;
      e.z0 = (U3 + k * 1.2) / VA; e.z1 = (m3 - A.r * .6) / VA;
      if (!a) {
        a = true;
        A.x = E3 + S3 * (S3 < 560 ? .8 : .74);
        A.z = (U3 + (m3 - U3) * (S3 < 560 ? .88 : .78)) / VA;
        for (var f2 = 0; f2 < 15; f2++) A.tail.push({ x: A.x + A.r * .2 + f2 * A.r * .2, z: A.z + A.r * .5 + Math.sin(f2 * .62) * A.r * .42 });
      }
      A.x = clampv(A.x, e.x0, e.x1);
      A.z = clampv(A.z, e.z0, e.z1);
    }
    function p(E4, S4) {
      var U4 = Math.hypot(E4, S4); if (U4 < 1e-4) return;
      var m4 = U4 / A.r, D4 = S4 / U4, u4 = -E4 / U4, k4 = Math.cos(m4), f4 = Math.sin(m4), v4 = 1 - k4;
      var BA4 = [v4*D4*D4+k4, -f4*u4, v4*D4*u4, f4*u4, k4, -f4*D4, v4*D4*u4, f4*D4, v4*u4*u4+k4];
      var uA4 = A.m, AA4 = [];
      for (var N4 = 0; N4 < 3; N4++) for (var O4 = 0; O4 < 3; O4++) AA4.push(BA4[N4*3]*uA4[O4] + BA4[N4*3+1]*uA4[3+O4] + BA4[N4*3+2]*uA4[6+O4]);
      A.m = AA4;
    }
    function T4(E5, S5, U5) {
      A.vx += E5; A.vz += S5; A.vy = Math.max(A.vy, U5 || 0);
      var m5 = Math.hypot(A.vx, A.vz), D5 = 1500;
      if (m5 > D5) { A.vx *= D5 / m5; A.vz *= D5 / m5; }
    }
    function R4(E6, S6, U6) {
      var m6 = E6 - A.x, D6 = S6 - A.z, u6 = 1 - Math.exp(-U6 / .06), k6 = 1 / Math.max(U6, .004);
      A.x = E6; A.z = S6; A.y = A.vy = 0; p(m6, D6);
      A.vx += (m6 * k6 - A.vx) * u6; A.vz += (D6 * k6 - A.vz) * u6;
    }
    function iA(E7, S7) {
      var U7 = S7 ? 0 : Math.hypot(A.vx, A.vz), m7 = 1 - Math.exp(-E7 / .09);
      if (!S7) {
        var axes = [["x", e.x0, e.x1], ["z", e.z0, e.z1]];
        for (var ai = 0; ai < 2; ai++) {
          var f7 = axes[ai][0], v7 = axes[ai][1], BA7 = axes[ai][2];
          var uA7 = A[f7] < v7 ? v7 - A[f7] : A[f7] > BA7 ? BA7 - A[f7] : 0;
          if (uA7) { A[f7] += Math.abs(uA7) < .5 ? uA7 : uA7 * m7; A["v" + f7] = 0; }
        }
      }
      if (U7 > 0) {
        var f8 = Math.max(0, U7 * Math.exp(-1.05 * E7) - 46 * E7), v8 = f8 / U7;
        A.vx *= v8; A.vz *= v8;
        var BA8 = A.vx * E7, uA8 = A.vz * E7;
        A.x += BA8; A.z += uA8; p(BA8, uA8);
        if (A.x < e.x0 && A.vx < 0) { A.x = e.x0; A.vx = Math.abs(A.vx) * .72; }
        if (A.x > e.x1 && A.vx > 0) { A.x = e.x1; A.vx = -Math.abs(A.vx) * .72; }
        if (A.z < e.z0 && A.vz < 0) { A.z = e.z0; A.vz = Math.abs(A.vz) * .72; }
        if (A.z > e.z1 && A.vz > 0) { A.z = e.z1; A.vz = -Math.abs(A.vz) * .72; }
      }
      if (A.y > 0 || A.vy > 0) {
        A.vy -= 1500 * E7; A.y += A.vy * E7;
        if (A.y <= 0) { A.y = 0; A.vy = A.vy < -90 ? -A.vy * .42 : 0; }
      }
      var D8 = A.x, u8 = A.z, k8 = A.r * .55;
      for (var f9 = 0; f9 < A.tail.length; f9++) {
        var v9 = A.tail[f9], BA9 = v9.x - D8, uA9 = v9.z - u8, AA9 = Math.hypot(BA9, uA9) || 1;
        if (AA9 > k8) {
          var N9 = BA9 / AA9, O9 = uA9 / AA9, H9 = Math.min(AA9 - k8, k8) * .5 * Math.sin(f9 * .75);
          v9.x = D8 + N9 * k8 - O9 * H9; v9.z = u8 + O9 * k8 + N9 * H9;
        }
        D8 = v9.x; u8 = v9.z; k8 = A.r * .24;
      }
    }
    function W9(E10, S10) {
      E10.beginPath(); E10.moveTo(S10[0].x, S10[0].y);
      for (var m10 = 1; m10 < S10.length - 1; m10++) E10.quadraticCurveTo(S10[m10].x, S10[m10].y, (S10[m10].x + S10[m10+1].x) / 2, (S10[m10].y + S10[m10+1].y) / 2);
      var U10 = S10[S10.length - 1]; E10.lineTo(U10.x, U10.y);
    }
    function b10(){ return { x: A.x, y: A.z * VA - (A.y + A.r) * COZ }; }
    function qA10(E11) {
      var S11 = A.r, U11 = A.x + S11 * .5 + A.y * .34, m11 = A.z * VA + S11 * .1 + A.y * .08;
      E11.fillStyle = "rgba(0,0,0,.03)";
      for (var D11 = 0; D11 < 6; D11++) {
        var u11 = S11 * (1.22 - D11 * .12);
        E11.beginPath(); E11.ellipse(U11, m11, u11, u11 * VA, 0, 0, TAU); E11.fill();
      }
    }
    function i10(E12) {
      var S12 = A.r, U12 = b10();
      E12.save();
      E12.lineCap = E12.lineJoin = "round";
      qA10(E12);
      var m12 = [{ x: A.x, y: A.z * VA - 2 }].concat(A.tail.map(function(u12){ return { x: u12.x, y: u12.z * VA - 1.5 }; }));
      W9(E12, m12);
      E12.strokeStyle = "#F6F6F3"; E12.lineWidth = S12 * .135 + 5; E12.stroke();
      E12.beginPath(); E12.arc(U12.x, U12.y, S12 + 3.4, 0, TAU); E12.fillStyle = "#F6F6F3"; E12.fill();
      W9(E12, m12);
      E12.strokeStyle = "#E9B53A"; E12.lineWidth = S12 * .135; E12.stroke();
      E12.beginPath(); E12.arc(U12.x, U12.y, S12, 0, TAU); E12.fillStyle = "#E9B53A"; E12.fill(); E12.clip();
      E12.strokeStyle = "#B98717"; E12.lineWidth = Math.max(1.3, S12 * .085);
      E12.beginPath();
      var D12 = A.m;
      for (var si = 0; si < c.length; si++) {
        var u13 = c[si], k13 = false;
        for (var fi = 0; fi < u13.length; fi++) {
          var f13 = u13[fi];
          var v13 = D12[0] * f13[0] + D12[1] * f13[1] + D12[2] * f13[2];
          var BA13 = D12[3] * f13[0] + D12[4] * f13[1] + D12[5] * f13[2];
          var uA13 = D12[6] * f13[0] + D12[7] * f13[1] + D12[8] * f13[2];
          if (uA13 * COZ + BA13 * VA < 0) { k13 = false; continue; }
          var AA13 = U12.x + v13 * S12, N13 = U12.y + (uA13 * VA - BA13 * COZ) * S12;
          if (k13) E12.lineTo(AA13, N13); else E12.moveTo(AA13, N13);
          k13 = true;
        }
      }
      E12.stroke();
      E12.restore();
    }
    function I14() {
      var E15 = A.x - A.r * 1.5, S15 = A.x + A.r * 2 + A.y * .4, U15 = A.z * VA - (A.y + A.r * 2) * COZ - 8, m15 = A.z * VA + A.r * 1.3;
      for (var D15 = 0; D15 < A.tail.length; D15++) {
        var u15 = A.tail[D15];
        E15 = Math.min(E15, u15.x); S15 = Math.max(S15, u15.x);
        U15 = Math.min(U15, u15.z * VA); m15 = Math.max(m15, u15.z * VA);
      }
      return [E15 - 8, U15 - 8, S15 + 8, m15 + 8];
    }
    return { b: A, box: e, bounds: h, push: T4, step: iA, carry: R4, center: b10, draw: i10, box2: I14 };
  }

  var ballYarn = makeBall();
  var ballPaper = makeBall();
  function placeBall(ball, sx, sy, resetRoll){
    var A = ball.b;
    A.x = clampv(sx, ball.box.x0, ball.box.x1);
    A.z = clampv(sy / VA, ball.box.z0, ball.box.z1);
    A.vx = A.vz = A.vy = 0; A.y = 0;
    A.tail = [];
    for (var f2 = 0; f2 < 15; f2++) A.tail.push({ x: A.x + A.r * .2 + f2 * A.r * .2, z: A.z + A.r * .5 + Math.sin(f2 * .62) * A.r * .42 });
    if (resetRoll) { paperSim.roll = rnd() * TAU; paperSim.lx = A.x; paperSim.lz = A.z; paperSim.rollV = 0; paperSim.bob = 0; paperSim.sq = 0; paperSim.prevVy = 0; paperSim.inited = true; }
  }

  // ---------------- toy interaction logic (nearest enabled toy owns the paw hit) ----------------
  function nearestToyTo(x, y){
    var best = '', bestD = 1e9;
    if (toyFlags.yarn && ballYarn) { var c = ballYarn.center(); var d = Math.hypot(c.x - x, c.y - y) / (ballYarn.b.r + 26); if (d < bestD) { bestD = d; best = 'yarn'; } }
    if (toyFlags.paper && ballPaper) { var c2 = ballPaper.center(); var d2 = Math.hypot(c2.x - x, c2.y - y) / (ballPaper.b.r + 26); if (d2 < bestD) { bestD = d2; best = 'paper'; } }
    if (toyFlags.bird && bird) { var bs = birdScreen(); var d3 = Math.hypot(bs.x - x, bs.y - y) / (96 * birdScale()); if (d3 < bestD) { bestD = d3; best = 'bird'; } }
    if (toyFlags.butterfly && flit) { var f0 = flitScreen(); var d4 = Math.hypot(f0.x - x, f0.y - y) / (86 * flitScale()); if (d4 < bestD) { bestD = d4; best = 'butterfly'; } }
    return best;
  }
  function toyHit(e) {
    if (!hasToy()) return;
    var sc = frameScale || worldScale;
    var auto = autoSwatAt >= 0 && simT - autoSwatAt < 1.2 && lifeMode !== 'off' && lifeMode !== 'return';
    if (auto) autoSwatAt = -1;
    var target = auto ? lifeToy : nearestToyTo(e.x, e.y);
    if (!target) target = swatToy;
    if (target === 'bird') { birdSwipeHit(e); return; }
    if (target === 'butterfly') { flitSwipeHit(e); return; }
    var ball = target === 'paper' ? ballPaper : ballYarn;
    if (!ball || !toyFlags[target]) {
      if (toyFlags.yarn) { ball = ballYarn; target = 'yarn'; }
      else if (toyFlags.paper) { ball = ballPaper; target = 'paper'; }
      else return;
    }
    var h = ball.b;
    var cen = ball.center();
    var dpx = Math.hypot(cen.x - e.x, cen.y - e.y);
    var reachN = h.r + 26 * sc + (auto ? 30 * sc : 0);
    if (dpx > reachN && auto) {
      var alt = target === 'yarn' ? (toyFlags.paper ? ballPaper : null) : (toyFlags.yarn ? ballYarn : null);
      if (alt) { var ac = alt.center(); if (Math.hypot(ac.x - e.x, ac.y - e.y) <= alt.b.r + 30 * sc) { ball = alt; h = alt.b; cen = ac; dpx = Math.hypot(cen.x - e.x, cen.y - e.y); target = (ball === ballPaper) ? 'paper' : 'yarn'; } }
    }
    if (dpx > reachN) {
      if (lifeMode !== 'off' && lifeMode !== 'return' && auto) ev('life:miss dpx=' + Math.round(dpx) + ' e=' + Math.round(e.x) + ',' + Math.round(e.y) + ' ball=' + Math.round(cen.x) + ',' + Math.round(cen.y) + ' vp=' + Math.round(vpX) + ',' + Math.round(vpY) + ' cat=' + Math.round(frameX) + ',' + Math.round(frameY) + ' mode=' + lifeMode + ' side=' + e.side);
      return;
    }
    if (auto) {
      var sideK = e.side === 'left' ? -0.22 : (e.side === 'right' ? 0.22 : 0);
      var ang = frameYaw + sideK + lrand(-0.9, 0.9);
      var sp = lrand(330, 1040);
      h.vx = 0; h.vz = 0;
      ball.push(Math.sin(ang) * sp, Math.cos(ang) * sp, lrand(70, 240));
      ev('life:push:' + target + ' sp=' + Math.round(sp) + ' ang=' + Math.round(ang * 57.3));
      return;
    }
    var T = h.x - e.x, R = h.z - e.y / VA;
    var dist = Math.hypot(T, R);
    var Wt = e.side === 'both' ? 0 : (e.side === 'left' ? -.22 : .22);
    var b = frameYaw + Wt;
    var qA = dist > 4 ? .45 / dist : 0;
    var i = Math.sin(b) + T * qA, I = Math.cos(b) + R * qA;
    var E = Math.hypot(i, I) || 1;
    var S = (760 + 160 * sc) * (e.side === 'both' ? 1.4 : 1);
    h.vx *= .2; h.vz *= .2;
    ball.push(i / E * S, I / E * S, 210);
  }
  function toyDribbleBall(ball, dt, cvx, cvz) {
    var a = frameScale || worldScale, c = ball.b, h = frameYaw, p = frameY / VA;
    var T = frameX + Math.sin(h) * 6 * a, R = p + Math.cos(h) * 6 * a;
    if (c.y > c.r * 1.5) return;
    var b = c.x - T, qA = c.z - R, d = Math.hypot(b, qA) || 1, I = 13 * a + c.r;
    if (d >= I) return;
    var E = b / d, S = qA / d, U = (cvx - c.vx) * E + (cvz - c.vz) * S;
    c.x += E * (I - d); c.z += S * (I - d);
    if (U > 0) ball.push(E * U * 1.12, S * U * 1.12, U > 500 ? 90 : 0);
  }
  function ballHitTest(ball, x, y) {
    if (!ball) return false;
    var cen = ball.center(), st = ball.b;
    var d = Math.hypot(x - cen.x, y - cen.y);
    if (Math.hypot(st.vx, st.vz) > 25 && d < st.r + 130) return true;
    if (d < st.r + 14) return true;
    for (var i = 0; i < st.tail.length; i++) {
      var p = st.tail[i];
      if (Math.hypot(x - p.x, y - p.z * VA) < 12) return true;
    }
    return false;
  }
  function tryGrabYarn() {
    if (!YA || YA.on) return;
    if (YA.kind !== 'yarn' && YA.kind !== 'paper') { YA = null; return; }
    var ball = YA.ball;
    if (!ball) { YA = null; return; }
    var r = ball.b.r, sc = frameScale || worldScale || 1.15;
    var ok = ctrl.grab({ height: r * 1.45 / sc, dy: r * COZ });
    if (ok) { YA.on = true; YA.ct = 0; } else { YA = null; }
  }
  function pointerDown(x, y, t) {
    if (!hasToy()) return '';
    if (YA) return 'toy';
    var pick = null, kind = '';
    if (toyFlags.yarn && ballHitTest(ballYarn, x, y)) { pick = ballYarn; kind = 'yarn'; }
    if (toyFlags.paper && ballHitTest(ballPaper, x, y)) { pick = ballPaper; kind = 'paper'; }
    if (!pick) return '';
    YA = { on: false, x: x, y: y, px: x, py: y, t: 0, ct: 0, ball: pick, kind: kind };
    return 'toy';
  }
  function pointerUp(x, y, t) {
    if (!YA) return '';
    var e = YA; YA = null;
    if (e.on) {
      ctrl.drop();
      var a = e.ball.b;
      var sp = Math.hypot(a.vx, a.vz);
      var h = sp < 60 ? 0 : Math.min(1, 1100 / sp);
      a.vx *= h; a.vz *= h;
    } else {
      ctrl.press('left', x, y, t);
    }
    return 'toy';
  }

  // ---------------- autonomous life state machine ----------------
  // Motion model: the cat controller springs toward the pointer target, so we place a "carrot" ahead of the cat
  // at (bodyRadius + speed*dt/0.47) px along the wanted direction -> the cat walks/runs at the chosen screen speed.
  function catScale(){ return frameScale || worldScale || 1.45; }
  var GROUND_DV = 0.3746;                        // sin(camera elevation 22deg): ground depth -> screen y compression
  function bodyR(){ return 41.8 * catScale(); }  // controller reach radius (model units) * scale = stand-off px (horizontal)
  function speedK(){ return catScale() / 1.45; }
  var lastDt = 1 / 60;
  function resetLife(){
    lifeMode = 'off'; hideHint = false; lifeT = 0; autoSwatAt = -9; vpInit = false;
    observeDur = lrand(LIFE.observeMin, LIFE.observeMax);
    applyTune();
  }
  function rawMove(x, y){
    // reset the pointer shake detector: our scripted target zig-zags must never read as a user "shake"
    try { ctrl.pointerLeave(); } catch (e) {}
    ctrl.pointerMove(x, y, synT());
  }
  function setTarget(tx, ty){
    tx = clampv(tx, 6, WW - 6); ty = clampv(ty, 6, WH - 6);
    if (!vpInit) { vpInit = true; vpX = tx; vpY = ty; }
    var dx = tx - vpX, dy = ty - vpY, d = Math.hypot(dx, dy);
    if (d > 40) { vpX += dx * 40 / d; vpY += dy * 40 / d; } else { vpX = tx; vpY = ty; }
    rawMove(vpX, vpY);
  }
  function dirF(ux, uy){ return Math.sqrt(ux * ux + (uy / GROUND_DV) * (uy / GROUND_DV)); }
  function moveToward(ux, uy, speed){
    // carrot gap (screen px) so the cat travels at `speed` px/s in direction (ux,uy); see motion model note
    var step = speed * speedK() * lastDt;
    var L = bodyR() / dirF(ux, uy) + Math.min(step / 0.474, 40);
    var p = catPos();
    setTarget(p.x + ux * L, p.y + uy * L);
  }
  function catPos(){ return { x: frameX, y: frameY }; }
  function lifeToyBall(){
    if (lifeToy === 'paper') return ballPaper;
    return ballYarn;
  }
  function ballCen(){
    if (lifeToy === 'bird' && bird) return birdGround();
    if (lifeToy === 'butterfly' && flit) return flitGround();
    var bl = lifeToyBall();
    return bl ? bl.center() : { x: frameX, y: frameY };
  }
  function ballReach(){
    if (lifeToy === 'bird') return 62 * catScale();
    if (lifeToy === 'butterfly') return 52 * catScale();
    var bl = lifeToyBall();
    return ((bl && bl.b.r) || 24) + LIFE.reachPad;
  }
  function ballSpeed(){
    if (lifeToy === 'bird' || lifeToy === 'butterfly') return 0;
    var bl = lifeToyBall();
    return bl ? Math.hypot(bl.b.vx || 0, bl.b.vz || 0) : 0;
  }
  function pickLifeToy(preferDifferent){
    var l = enabledToys();
    if (!l.length) { lifeToy = 'yarn'; return lifeToy; }
    if (preferDifferent && l.length > 1) {
      var others = l.filter(function(k){ return k !== lifeToy; });
      lifeToy = others[Math.floor(rnd() * others.length)];
    } else {
      lifeToy = l[Math.floor(rnd() * l.length)];
    }
    nearSwats = 0;
    var c = ballCen(); swatAnchorX = c.x; swatAnchorY = c.y;
    return lifeToy;
  }
  function maybeSwitchToy(p){
    if (enabledToys().length < 2) return false;
    if (rnd() >= p) return false;
    pickLifeToy(true);
    ev('life:toy=' + lifeToy);
    return true;
  }
  function arriveR(){ return bodyR() + LIFE.arrivePad; }
  function exitLife(){
    if (lifeMode === 'off' || lifeMode === 'return') return;
    lifeMode = 'return'; hideHint = false; autoSwatAt = -9;
    if (TUNE && hasToy()) TUNE.sleepAfter = 1e9;
    ev('life:return');
  }
  function finishReturn(){
    lifeMode = 'off'; hideHint = false; lifeT = 0; autoSwatAt = -9;
    vpInit = true; vpX = realX == null ? vpX : realX; vpY = realY == null ? vpY : realY;
    if (realX != null) rawMove(vpX, vpY);
    observeDur = lrand(LIFE.observeMin, LIFE.observeMax);
    idleT = 0; ev('life:arrived');
  }
  function enterLife(){
    if (!hasToy() || (YA && YA.on)) return;
    var p0 = catPos();
    lifeHomeX = p0.x; lifeHomeY = p0.y; lifeStuckT = 0; nearSwats = 0;
    pickLifeToy(false);
    var c0 = ballCen();
    swatAnchorX = c0.x; swatAnchorY = c0.y;
    lifeMode = 'find'; hideHint = true; lifeT = 0; findDur = lrand(0.9, 1.8);
    playLeft = LS(lrand(LIFE.playMin, LIFE.playMax));
    swatSide = rnd() < 0.5 ? 0 : 1;
    ev('life:start');
  }
  function enterWindup(){
    lifeMode = 'windup'; lifeT = 0; windT = lrand(0.32, 0.72);
    // fix a standing point right in front of the cat toward the toy: it settles there facing the toy (no orbiting)
    var p = catPos(), cen = ballCen();
    var dx = cen.x - p.x, dy = cen.y - p.y, d = Math.hypot(dx, dy) || 1;
    var ux = dx / d, uy = dy / d;
    var gap = bodyR() / dirF(ux, uy); // rest stand-off in this direction: the cat settles facing the toy
    fixX = clampv(p.x + ux * gap, 6, WW - 6); fixY = clampv(p.y + uy * gap, 6, WH - 6);
    setTarget(fixX, fixY);
    ev('life:windup');
  }
  function doSwat(){
    swatToy = lifeToy;
    var cen = ballCen(), p = catPos();
    var side = (swatSide++ % 2 === 0) ? 'left' : 'right';
    var dx = cen.x - p.x, dy = cen.y - p.y, d = Math.hypot(dx, dy) || 1;
    // aim at the toy, but keep the press point at/near the rest stand-off so the lunge stays short
    var ux = dx / d, uy = dy / d, rest = bodyR() / dirF(ux, uy);
    var rp = Math.min(d, Math.max(rest, d - 54));
    var px = p.x + ux * rp, py = p.y + uy * rp;
    autoSwatAt = simT; vpInit = true; vpX = px; vpY = py;
    try { ctrl.pointerLeave(); } catch (e) {}
    ctrl.press(side, px, py, synT());
    lifeMode = 'watch'; lifeT = 0; watchT = lrand(0.45, 1.05);
    ev('life:swat:' + side + ' bd=' + Math.round(d) + ' st=' + frameState);
  }
  function chooseAfter(list){
    var r = rnd();
    for (var i = 0; i < list.length; i++) { if (r < list[i][1]) return list[i][0]; r -= list[i][1]; }
    return list[list.length - 1][0];
  }
  function startChase(){ lifeMode = 'chase'; lifeT = 0; ev('life:chase'); }
  function startStalk(){
    lifeMode = 'stalk'; lifeT = 0; stalkDur = lrand(1.9, 4.4);
    var p = catPos(); vpInit = true; vpX = p.x; vpY = p.y; rawMove(p.x, p.y);
    ev('life:stalk');
  }
  function startPause(){
    lifeMode = 'pause'; lifeT = 0; pauseT = lrand(0.7, 2.4);
    var p = catPos(); vpInit = true; vpX = p.x; vpY = p.y; rawMove(p.x, p.y);
    ev('life:pause');
  }
  function startWander(){
    lifeMode = 'wander'; lifeT = 0; wanderLegs = 1 + (rnd() < 0.4 ? 1 : 0);
    pickWanderPoint(); ev('life:wander');
  }
  function startWanderFar(){
    lifeMode = 'wander'; lifeT = 0; wanderLegs = 2;
    var p = catPos(), m = 110;
    for (var k = 0; k < 16; k++) {
      var a = rnd() * TAU, d = lrand(300, 640);
      var tx = clampv(p.x + Math.cos(a) * d, m, Math.max(m + 1, WW - m));
      var ty = clampv(p.y + Math.sin(a) * d, m, Math.max(m + 1, WH - m));
      if (Math.hypot(tx - p.x, ty - p.y) > 240 && Math.hypot(tx - lifeHomeX, ty - lifeHomeY) > 220) { destX = tx; destY = ty; ev('life:wander-far'); return; }
    }
    pickWanderPoint(); ev('life:wander');
  }
  function pickWanderPoint(){
    var p = catPos(), m = 110;
    for (var k = 0; k < 10; k++) {
      var a = rnd() * TAU, d = lrand(170, 520);
      var tx = clampv(p.x + Math.cos(a) * d, m, Math.max(m + 1, WW - m));
      var ty = clampv(p.y + Math.sin(a) * d, m, Math.max(m + 1, WH - m));
      if (Math.hypot(tx - p.x, ty - p.y) > 120 || k === 9) { destX = tx; destY = ty; return; }
    }
  }
  function goTired(){
    lifeMode = 'tired'; lifeT = 0;
    var p = catPos(), m = 120, bestX = 0, bestY = 0, bestD = -1;
    for (var k = 0; k < 18; k++) {
      var tx = lrand(m, Math.max(m + 1, WW - m)), ty = lrand(m, Math.max(m + 1, WH - m));
      var dc = Math.hypot(tx - p.x, ty - p.y), dh = Math.hypot(tx - lifeHomeX, ty - lifeHomeY);
      var score = dc + dh * 0.6 + (dc < 190 ? -500 : 0);
      if (score > bestD) { bestD = score; bestX = tx; bestY = ty; }
      if (dc > 190 && dh > 240) { bestX = tx; bestY = ty; break; }
    }
    destX = bestX; destY = bestY;
    ev('life:tired');
  }
  function startSleepRoutine(){
    lifeMode = 'tosleep'; lifeT = 0;
    var p = catPos(); vpInit = true; vpX = p.x; vpY = p.y; rawMove(p.x, p.y);
    if (TUNE && hasToy()) TUNE.sleepAfter = 1.5;
    ev('life:tosleep');
  }
  function enterSleep(){
    lifeMode = 'sleep'; lifeT = 0;
    if (TUNE && hasToy()) TUNE.sleepAfter = 1e9;
    wakeAt = simT + LS(lrand(LIFE.sleepQuietMin, LIFE.sleepQuietMax));
    ev('life:sleep');
  }
  function wakeForPlay(){
    // wake gently: nudge the pointer a little ahead of the cat so the controller plays its wake transition
    var p = catPos(), a = rnd() * TAU, ux = Math.cos(a), uy = Math.sin(a);
    var gap = bodyR() / dirF(ux, uy) + 14;
    vpInit = true; vpX = clampv(p.x + Math.cos(a) * gap, 8, WW - 8); vpY = clampv(p.y + Math.sin(a) * gap, 8, WH - 8);
    rawMove(vpX, vpY);
    lifeMode = 'waking'; lifeT = 0; ev('life:wake');
  }
  function beginWakePlay(){
    if (enabledToys().length > 1 && rnd() < 0.5) { pickLifeToy(true); ev('life:toy=' + lifeToy); }
    lifeMode = 'find'; lifeT = 0; findDur = lrand(0.8, 1.5);
    playLeft = LS(lrand(LIFE.wakePlayMin, LIFE.wakePlayMax));
    ev('life:wakeplay');
  }
  function lifeTick(dt){
    lastDt = dt;
    if (lifeMode === 'off') {
      idleT += dt;
      if (idleT >= LS(observeDur) && !(YA && YA.on)) enterLife();
      return;
    }
    if (lifeToy === 'bird' && bird && bird.state === 'caught') return; // spellbound by the struggling bird
    lifeT += dt;
    var p = catPos(), cen = ballCen();
    var inPlay = (lifeMode === 'find' || lifeMode === 'approach' || lifeMode === 'windup' || lifeMode === 'watch' || lifeMode === 'chase' || lifeMode === 'stalk' || lifeMode === 'wander' || lifeMode === 'pause');
    if (inPlay) {
      playLeft -= dt;
      if (lifeMode !== 'find' && Math.hypot(p.x - lifeHomeX, p.y - lifeHomeY) < 190) {
        lifeStuckT += dt;
        if (lifeStuckT > LS(28)) { ev('life:leave'); goTired(); return; } // loitering near where we started -> go find a sleeping spot elsewhere
      } else lifeStuckT = 0;
      if (playLeft <= 0 && lifeMode !== 'windup') { goTired(); return; }
    }
    var bx = cen.x - p.x, by = cen.y - p.y, bd = Math.hypot(bx, by) || 1, bux = bx / bd, buy = by / bd;
    switch (lifeMode) {
      case 'find':
        // pause & spot the toy from where we sit (no target change -> stays sitting)
        if (lifeT >= findDur) { lifeMode = 'approach'; lifeT = 0; }
        break;
      case 'approach':
        if (bd <= ballReach()) { enterWindup(); break; }
        if ((lifeToy === 'bird' || lifeToy === 'butterfly') && bd > 250) { startChase(); break; }
        moveToward(bux, buy, LIFE.walkV);
        break;
      case 'windup':
        if (bd > ballReach() + 70) { lifeMode = (lifeToy === 'bird' || lifeToy === 'butterfly') ? 'chase' : 'approach'; lifeT = 0; break; }
        setTarget(fixX, fixY);
        if (lifeT >= windT) {
          var bv = ballSpeed();
          var swR = ballReach() + (lifeToy === 'butterfly' ? 62 : 22);
          if (bd <= swR) { if (bv < 170) doSwat(); }   // swipe when the toy is inside paw reach & slow enough
          else if (bv < 80) { lifeMode = 'approach'; lifeT = 0; }   // toy rolled away and stopped -> walk closer first
        }
        break;
      case 'watch':
        if (autoSwatAt >= 0) break; // keep the target on the ball until the paw lands (hit uses the target coords)
        setTarget(fixX, fixY);      // stay put and watch the toy roll away
        if (lifeT >= watchT) {
          autoSwatAt = -1;
          var cen2 = ballCen();
          if (Math.hypot(cen2.x - swatAnchorX, cen2.y - swatAnchorY) < 190) nearSwats++; else { swatAnchorX = cen2.x; swatAnchorY = cen2.y; nearSwats = 0; }
          if (nearSwats >= 2) { nearSwats = 0; swatAnchorX = cen2.x; swatAnchorY = cen2.y; startWanderFar(); break; }
          if (maybeSwitchToy(0.26)) { startChase(); break; }
          var w = chooseAfter([['chase', 0.50], ['stalk', 0.20], ['wander', 0.20], ['pause', 0.10]]);
          if (w === 'chase') startChase(); else if (w === 'stalk') startStalk(); else if (w === 'wander') startWander(); else startPause();
        }
        break;
      case 'chase':
        if (bd <= ballReach()) { enterWindup(); break; }
        moveToward(bux, buy, LIFE.runV);
        if (bd > 620 && lifeT > 9) startStalk(); // lost it / gave up -> stalk
        break;
      case 'stalk':
        if (lifeT >= stalkDur) {
          if (nearSwats >= 2) { nearSwats = 0; var cs = ballCen(); swatAnchorX = cs.x; swatAnchorY = cs.y; startWanderFar(); break; }
          if (maybeSwitchToy(0.24)) { startChase(); break; }
          var w2 = chooseAfter([['chase', 0.58], ['wander', 0.24], ['pause', 0.18]]);
          if (w2 === 'chase') startChase(); else if (w2 === 'wander') startWander(); else startPause();
        }
        break;
      case 'wander':
        var wdx = destX - p.x, wdy = destY - p.y, wd = Math.hypot(wdx, wdy) || 1;
        if (wd <= arriveR()) {
          if (wanderLegs > 1) { wanderLegs--; pickWanderPoint(); break; }
          startPause(); break;
        }
        moveToward(wdx / wd, wdy / wd, LIFE.slowV);
        if (lifeT > 16) startPause();
        break;
      case 'pause':
        if (lifeT >= pauseT) {
          if (nearSwats >= 2) { nearSwats = 0; var cp = ballCen(); swatAnchorX = cp.x; swatAnchorY = cp.y; startWanderFar(); break; }
          if (maybeSwitchToy(0.24)) { startChase(); break; }
          var w3 = chooseAfter([['chase', 0.56], ['stalk', 0.18], ['wander', 0.16], ['pause', 0.10]]);
          if (w3 === 'chase') startChase(); else if (w3 === 'stalk') startStalk(); else if (w3 === 'wander') startWander(); else startPause();
        }
        break;
      case 'tired':
        var tdx = destX - p.x, tdy = destY - p.y, td = Math.hypot(tdx, tdy) || 1;
        if (td <= arriveR()) { startSleepRoutine(); break; }
        moveToward(tdx / td, tdy / td, LIFE.slowV);
        break;
      case 'tosleep':
        if (frameState === 'sleep') { enterSleep(); break; }
        if (frameState === 'lieDown') { if (TUNE && hasToy()) TUNE.sleepAfter = 1e9; break; }
        if (lifeT > 9) { enterSleep(); ev('life:sleep-fb'); }
        break;
      case 'sleep':
        if (simT >= wakeAt) {
          if (rnd() < LIFE.wakeChance) wakeForPlay();
          else wakeAt = simT + LS(lrand(LIFE.sleepQuietMin, LIFE.sleepQuietMax));
        }
        break;
      case 'waking':
        if (frameState === 'idle' || frameState === 'walk' || frameState === 'sit') beginWakePlay();
        else if (lifeT > 6) beginWakePlay();
        break;
      case 'return': {
        if (realX == null) { finishReturn(); break; }
        var rdx = realX - p.x, rdy = realY - p.y, rd = Math.hypot(rdx, rdy) || 1;
        var rux = rdx / rd, ruy = rdy / rd, rrest = bodyR() / dirF(rux, ruy);
        if (rd <= rrest + 14) { finishReturn(); break; }
        var rL = rrest + Math.min(LIFE.runV * speedK() * dt / 0.474, 40);
        if (rd <= rL + 12) { vpInit = true; vpX = realX; vpY = realY; setTarget(realX, realY); }
        else moveToward(rux, ruy, LIFE.runV);
        break;
      }
    }
  }

  // ---------------- runtime API ----------------
  var ctrl = null, events = [];
  function resetBallWorld(){
    ballYarn.bounds(0, WW, 0, WH, worldScale, true);
    ballPaper.bounds(0, WW, 0, WH, worldScale, true);
    placeBall(ballPaper, clampv(WW * 0.84, 90, Math.max(91, WW - 90)), clampv(WH * 0.36, 110, Math.max(111, WH - 110)), true);
    resetBird(null);
    resetFlit(null);
  }
  function normToys(spec){
    var out = [];
    if (spec == null) return out;
    if (Object.prototype.toString.call(spec) === '[object Array]') spec = spec.join(',');
    String(spec).split(/[,;|\s]+/).forEach(function(s){
      s = String(s).trim().toLowerCase();
      if (s === 'mouse') s = 'bird';
      if (s === 'none' || s === 'off' || s === '') return;
      if ((s === 'yarn' || s === 'paper' || s === 'bird' || s === 'butterfly') && out.indexOf(s) < 0) out.push(s);
    });
    return out;
  }
  function init(opt){
    opt = opt || {};
    previewMode = !!opt.preview;
    W = opt.w || 400; H = opt.h || 400;
    WW = opt.bw || W; WH = opt.bh || H;
    worldScale = opt.scale || 1.45;
    ctx.canvas.width = W; ctx.canvas.height = H;
    ctrl = CatController.create({ x: opt.x != null ? opt.x : WW * 0.5, y: opt.y != null ? opt.y : WH * 0.62, scale: worldScale, reducedMotion: false });
    ctrl.setBounds(WW, WH);
    ctrl.setScale(worldScale);
    events = [];
    prevCat = null; YA = null;
    lifeMode = 'off'; hideHint = false; lifeT = 0; autoSwatAt = -9; swatSide = 0;
    vpX = opt.x != null ? opt.x : WW * 0.5; vpY = opt.y != null ? opt.y : WH * 0.62; vpInit = false;
    lifeRngState = ((Date.now() & 0x7fffffff) ^ Math.floor(Math.random() * 0x7fffffff)) >>> 0;
    observeDur = lrand(LIFE.observeMin, LIFE.observeMax);
    resetBallWorld();
    var l0 = enabledToys();
    lifeToy = l0.length ? l0[0] : 'yarn'; swatToy = lifeToy;
    applyTune();
    ctrl.on('state', function(e){ events.push('state:' + e.state); if (events.length > 80) events.shift(); });
    ctrl.on('hit', function(e){ events.push('hit:' + e.side); if (events.length > 80) events.shift(); toyHit(e); });
    ctrl.on('meow', function(e){ events.push('meow:' + e.loud); if (events.length > 80) events.shift(); });
    return 'init-ok';
  }
  function resize(w, h, scale){
    W = w; H = h;
    ctx.canvas.width = W; ctx.canvas.height = H;
    if (ctrl && scale > 0) ctrl.setScale(scale);
    if (scale > 0) worldScale = scale;
    ballYarn.bounds(0, WW, 0, WH, worldScale, false);
    ballPaper.bounds(0, WW, 0, WH, worldScale, false);
    if (bird) { bird.x = clampv(bird.x, 60, Math.max(61, WW - 60)); bird.y = clampv(bird.y, 110, Math.max(111, WH - 60)); bird.tx = clampv(bird.tx, 60, Math.max(61, WW - 60)); bird.ty = clampv(bird.ty, 110, Math.max(111, WH - 60)); }
    if (flit) { flit.x = clampv(flit.x, 50, Math.max(51, WW - 50)); flit.y = clampv(flit.y, 120, Math.max(121, WH - 70)); flit.tx = clampv(flit.tx, 50, Math.max(51, WW - 50)); flit.ty = clampv(flit.ty, 120, Math.max(121, WH - 70)); }
    return 'ok';
  }
  function setToy(spec){
    var list = normToys(spec);
    var changed = false;
    TOY_NAMES.forEach(function(k){
      var on = list.indexOf(k) >= 0;
      if (on && !toyFlags[k]) {
        changed = true;
        if (k === 'yarn') ballYarn.bounds(0, WW, 0, WH, worldScale, true);
        else if (k === 'paper') { ballPaper.bounds(0, WW, 0, WH, worldScale, true); placeBall(ballPaper, clampv(WW * 0.84, 90, Math.max(91, WW - 90)), clampv(WH * 0.36, 110, Math.max(111, WH - 110)), true); }
        else if (k === 'bird') resetBird(null);
        else if (k === 'butterfly') resetFlit(null);
      }
      if (!on && toyFlags[k]) {
        changed = true;
        if (k === 'yarn' || k === 'paper') { var bb = k === 'yarn' ? ballYarn : ballPaper; bb.b.vx = 0; bb.b.vz = 0; bb.b.vy = 0; bb.b.y = 0; }
        else if (k === 'bird' && bird && bird.state === 'caught') { try { ctrl.drop(); } catch (e) {} }
      }
      toyFlags[k] = on;
    });
    var listNow = enabledToys();
    toy = listNow.length ? listNow[0] : 'none';
    if (changed) {
      if (YA && (YA.kind === 'yarn' || YA.kind === 'paper')) {
        if (!toyFlags[YA.kind]) { var wasOn = YA.on; YA = null; if (wasOn) { try { ctrl.drop(); } catch (e) {} } }
      } else if (YA) { YA = null; }
      if (!YA) prevCat = null;
      if (!listNow.length) { lifeMode = 'off'; hideHint = false; autoSwatAt = -9; observeDur = lrand(LIFE.observeMin, LIFE.observeMax); }
      else if (listNow.indexOf(lifeToy) < 0) {
        pickLifeToy(false);
        if (lifeMode !== 'off' && lifeMode !== 'return') { lifeMode = 'approach'; lifeT = 0; ev('life:toy=' + lifeToy); }
      }
      applyTune();
    }
    return listNow.length ? listNow.join(',') : 'none';
  }
  function next(dt, draw){
    simT += dt;
    if (hasToy()) lifeTick(dt);
    var fr = ctrl.update(dt);
    frameScale = fr.scale; frameYaw = fr.pose.root.yaw; frameX = fr.x; frameY = fr.y; frameState = fr.state;
    var catGroundZ = frameY / VA;
    var cvx = prevCat ? (frameX - prevCat.x) / Math.max(dt, 0.002) : 0, cvz = prevCat ? (catGroundZ - prevCat.z) / Math.max(dt, 0.002) : 0;
    if (draw === false) {
      if (hasToy()) {
        if (YA && YA.on && (YA.kind === 'yarn' || YA.kind === 'paper')) {
          YA.ball.step(dt, true);
          if (YA.kind === 'paper') paperUpdate(dt, YA.ball);
        } else if (YA && !YA.on && (YA.kind === 'yarn' || YA.kind === 'paper')) {
          YA.ball.step(dt, false);
          if (YA.kind === 'paper') paperUpdate(dt, YA.ball);
        } else {
          if (toyFlags.yarn) ballYarn.step(dt, false);
          if (toyFlags.paper) { ballPaper.step(dt, false); paperUpdate(dt, ballPaper); }
        }
        if (toyFlags.bird) birdStep(dt);
        if (toyFlags.butterfly) flitStep(dt);
      }
      return 'skip';
    }
    if (hasToy()) {
      if (YA && !YA.on && (YA.kind === 'yarn' || YA.kind === 'paper')) { YA.t += dt; if (YA.t > 0.22) tryGrabYarn(); }
      var held = !!(YA && YA.on);
      if (held && (YA.kind === 'yarn' || YA.kind === 'paper')) {
        YA.ct = (YA.ct || 0) + dt;
        var hb = YA.ball, iA = hb.b;
        var Wg = fr.grip ? fr.grip.g : 0, b = fr.hotspot.x, qA = fr.hotspot.y + iA.r * COZ;
        var inner = Math.max(1 - Math.exp(-dt / .035), Math.min(1, YA.ct / .3));
        var Iy = fr.pose.root.yaw;
        var E = fr.grip ? fr.grip.x + Math.sin(Iy) * iA.r * .85 : 0;
        var S = fr.grip ? fr.grip.y + Math.cos(Iy) * iA.r * .85 * VA : 0;
        var U = b + (E - b) * Wg, m = qA + (S - qA) * Wg;
        hb.carry(iA.x + (U - iA.x) * inner, iA.z + (m / VA - iA.z) * inner, dt);
        hb.step(dt, true);
        if (YA.kind === 'paper') paperUpdate(dt, hb);
        prevCat = null;
      } else if (!YA) {
        if (toyFlags.yarn) { ballYarn.step(dt, false); toyDribbleBall(ballYarn, dt, cvx, cvz); }
        if (toyFlags.paper) { ballPaper.step(dt, false); paperUpdate(dt, ballPaper); toyDribbleBall(ballPaper, dt, cvx, cvz); }
        prevCat = { x: frameX, z: catGroundZ };
      } else if (YA.kind === 'yarn' || YA.kind === 'paper') {
        YA.ball.step(dt, false);
        if (YA.kind === 'paper') paperUpdate(dt, YA.ball);
        prevCat = null;
      } else {
        prevCat = null;
      }
      if (toyFlags.bird) birdStep(dt);
      if (toyFlags.butterfly) flitStep(dt);
    }
    var ox = previewMode ? 0 : Math.round(fr.x - W * 0.5);
    var oy = previewMode ? 0 : Math.round(fr.y - H * 0.66);
    catSink.reset();
    CatRig.draw(ctx, fr.pose, { x: fr.x - ox, y: fr.y - oy, scale: fr.scale, view: [0, 0, W, H] });
    var nCat = catSink.count();
    var toyFields = 'none,0,0,0,0,0,0';
    if (hasToy()) {
      var items = [];
      if (toyFlags.yarn) { var yc = ballYarn.center(); items.push({ kind: 'yarn', inFront: !(held && YA.kind === 'yarn') && ballYarn.b.z * VA > fr.y, cx: yc.x, cy: yc.y, win: Math.ceil(ballYarn.b.r * 6.5 + 48) }); }
      if (toyFlags.paper) { var pc = ballPaper.center(); items.push({ kind: 'paper', inFront: !(held && YA.kind === 'paper') && ballPaper.b.z * VA > fr.y, cx: pc.x, cy: pc.y - paperSim.bob, win: Math.ceil(ballPaper.b.r * 6.5 + 64) }); }
      if (toyFlags.bird && bird) { var bsc = birdScreen(); items.push({ kind: 'bird', inFront: (bird.h > 6 || bird.y > fr.y), cx: bsc.x, cy: bsc.y, win: Math.ceil(300 * birdScale()) }); }
      if (toyFlags.butterfly && flit) { var fsc = flitScreen(); items.push({ kind: 'butterfly', inFront: (flit.h > 8 || flit.y > fr.y), cx: fsc.x, cy: fsc.y, win: Math.ceil(280 * flitScale()) }); }
      ballSink.reset();
      var groups = [];
      for (var it = 0; it < items.length; it++) {
        var item = items[it];
        var win = item.win, bx0 = Math.round(item.cx - win * 0.5), by0 = Math.round(item.cy - win * 0.5);
        var op0 = ballSink.count();
        ctxB.save();
        ctxB.translate(-bx0, -by0);
        drawToyKind(ctxB, item.kind);
        ctxB.restore();
        var op1 = ballSink.count();
        groups.push('toy,' + bx0 + ',' + by0 + ',' + win + ',' + win + ',' + (item.inFront ? 1 : 0) + ',' + (op1 - op0) + ',' + op0);
      }
      if (groups.length) toyFields = groups.join(';');
    }
    var hs = fr.hotspot || { x: 0, y: 0 };
    return fr.state + '|' + Math.round(fr.x) + '|' + Math.round(fr.y) + '|' + Math.round(fr.scale * 1000) / 1000 + '|' + Math.round((hs.x || 0)) + '|' + Math.round((hs.y || 0)) + '|' + ox + '|' + oy + '|' + W + '|' + H + '|' + nCat + '|' + toyFields + '|' + (hideHint ? 'nh' : '');
  }
  function drawToyShadow(c, A, r, VA2, COZ2) {
    var U = A.x + r * .5 + A.y * .34, V = A.z * VA2 + r * .1 + A.y * .08;
    c.fillStyle = 'rgba(0,0,0,.03)';
    for (var i = 0; i < 5; i++) { var u = r * (1.2 - i * .13); c.beginPath(); c.ellipse(U, V, u, u * VA2, 0, 0, TAU); c.fill(); }
  }
  function fs(c, fill, ol, olCol) {
    if (ol > 0) { c.strokeStyle = olCol || '#FFFFFF'; c.lineWidth = ol; c.lineJoin = 'round'; c.lineCap = 'round'; c.stroke(); }
    c.fillStyle = fill; c.fill();
  }
  function ell(c, x, y, rx, ry, rot) { c.beginPath(); c.ellipse(x, y, rx, ry, rot || 0, 0, TAU); }
  function circ(c, x, y, r) { c.beginPath(); c.arc(x, y, r, 0, TAU); }

  // =================== alive 3D songbird (rigged: layered body, articulated wings, fan tail, head/eyes/beak/crest/legs) ===================
  function resetBird(place){
    var bx = place ? place.x : clampv(WW * 0.76, 120, Math.max(121, WW - 120));
    var by = place ? place.y : clampv(WH * 0.72, 140, Math.max(141, WH - 140));
    if (place && place.z != null) by = place.z * VA;
    bird = {
      x: bx, y: by, h: 0, state: 'perch', t: 0, flyT: 0, flyDur: 1,
      sx: bx, sy: by, sh: 0, tx: bx, ty: by, flyMaxH: 60, curve: 1, wob: 20, wobPh: 0,
      react: lrand(0.10, 0.28), escape: false,
      dir: rnd() < .5 ? -1 : 1, yaw: 0, pitch: 0, roll: 0,
      flap: 0.06, flapPhase: 0, fold: 1, glide: 1,
      peck: 0, peckT: lrand(0.5, 1.8), hopT: 0, hopDur: 0.34, hopWait: lrand(1.0, 2.8),
      lookT: lrand(1.0, 2.8), look: 0, lookTarget: 0, stepT: lrand(1.6, 3.6), stepPh: 0, stepAmt: 0,
      blinkT: lrand(1.5, 4.5), blink: 0, tail: 0, tailFan: 0.3, crest: 0,
      struggleT: 0, struggleDur: 1.4, nextFeather: 0, feathers: [],
      prevX: bx, prevY: by
    };
    if (place && place.h != null) bird.h = place.h;
  }
  function birdGround(){ return { x: bird.x, y: bird.y }; }
  function birdScreen(){ var K = birdScale(); return { x: bird.x, y: bird.y - bird.h - 8 * K }; }
  function spawnFeather(n, burst){
    if (!bird) return;
    var sp = birdScreen(), K = birdScale();
    for (var i = 0; i < n; i++) {
      var a = rnd() * TAU, v = lrand(40, 150) * K;
      bird.feathers.push({ x: sp.x + lrand(-8, 8), y: sp.y - lrand(0, 12), vx: Math.cos(a) * v * (burst ? 1.5 : 0.6), vy: -lrand(40, 140) * K,
        rot: rnd() * TAU, vr: lrand(-5, 5), life: 0, max: lrand(1.3, 2.5), size: lrand(4.6, 8.2), ph: rnd() * TAU });
    }
    if (bird.feathers.length > 48) bird.feathers.splice(0, bird.feathers.length - 48);
  }
  function birdScare(){
    if (!bird || bird.state !== 'perch') return;
    bird.state = 'takeoff'; bird.t = 0; bird.react = lrand(0.10, 0.26);
    bird.hopT = 0; bird.peck = 0; bird.glide = 1; bird.fold = 1; bird.flap = 0.3; bird.flapPhase = 0;
    ev('bird:flush');
  }
  function birdStartFly(escape){
    var K = birdScale();
    var sx = bird.x, sy = bird.y, sh = Math.max(0, bird.h);
    var best = null, bestScore = -1e9;
    for (var k = 0; k < 20; k++) {
      var tx = lrand(70, Math.max(71, WW - 70)), ty = lrand(Math.min(150, Math.max(151, WH - 90)), Math.max(Math.min(152, WH - 89), WH - 70));
      var ds = Math.hypot(tx - sx, ty - sy);
      var dcat = Math.hypot(tx - frameX, ty - frameY);
      if (ds < (escape ? 240 : 170) * K || ds > (escape ? 820 : 620) * K) continue;
      var score = dcat * (escape ? 1.15 : 0.85) + rnd() * 120;
      if (score > bestScore) { bestScore = score; best = { x: tx, y: ty }; }
    }
    if (!best) {
      var side = sx > WW * 0.5 ? -1 : 1;
      best = { x: clampv(sx + side * lrand(180, 380) * K, 80, Math.max(81, WW - 80)), y: clampv(sy + lrand(-120, 120), 130, Math.max(131, WH - 80)) };
    }
    bird.sx = sx; bird.sy = sy; bird.sh = sh; bird.tx = best.x; bird.ty = best.y;
    var gd = Math.hypot(best.x - sx, best.y - sy);
    bird.state = 'fly'; bird.t = 0; bird.flyT = 0;
    bird.flyDur = Math.max(0.55, gd / ((escape ? lrand(520, 700) : lrand(270, 420)) * K));
    bird.flyMaxH = (escape ? lrand(100, 150) : lrand(56, 100)) * K;
    bird.curve = (rnd() < .5 ? -1 : 1) * lrand(0.5, 1.4);
    bird.wob = lrand(16, 46) * K; bird.wobPh = rnd() * TAU; bird.escape = !!escape;
    bird.glide = 1; bird.fold = 1; bird.flapPhase = 0; bird.pitch = 0; bird.roll = 0;
    if (best.x < sx - 4) bird.dir = -1; else if (best.x > sx + 4) bird.dir = 1;
    bird.yaw = Math.atan2(best.y - sy, best.x - sx);
    bird.tailFan = 0.95; bird.crest = -0.2;
    ev(escape ? 'bird:escape' : 'bird:fly');
  }
  function birdCatch(){
    if (!bird || bird.state === 'caught') return;
    bird.state = 'caught'; bird.t = 0; bird.struggleT = 0; bird.struggleDur = lrand(1.15, 1.8);
    bird.nextFeather = 0; bird.feathers.length = 0; bird.h = 20 * birdScale(); bird.pitch = 0; bird.fold = 0; bird.tailFan = 1;
    spawnFeather(12 + Math.floor(rnd() * 7), true);
    ev('bird:caught');
  }
  function birdSwipeHit(e){
    if (!bird) return;
    var K = birdScale(), bs = birdScreen();
    var dd = Math.hypot(bs.x - e.x, bs.y - e.y);
    var catchR = 106 * K;
    if (bird.state === 'caught') return;
    if (bird.state === 'perch') {
      if (dd < catchR && rnd() < 0.15) { birdCatch(); return; }
      if (dd < catchR + 46 * K) { spawnFeather(1 + Math.floor(rnd() * 2), true); ev('bird:dodge'); birdScare(); }
      return;
    }
    if (bird.state === 'takeoff' || bird.state === 'fly') {
      var early = (bird.state === 'takeoff' && bird.t < 0.13) || (bird.state === 'fly' && bird.flyT < 0.20);
      if (dd < catchR && early && rnd() < 0.28) { birdCatch(); return; }
      if (dd < 66 * K && rnd() < 0.12) { birdCatch(); return; }
      if (dd < catchR + 34 * K) {
        spawnFeather(2 + Math.floor(rnd() * 3), true);
        ev('bird:dodge');
        if (bird.state === 'takeoff') { bird.h = Math.max(bird.h, 6 * K); birdStartFly(true); }
        else { bird.escape = true; bird.flyMaxH = Math.max(bird.flyMaxH, 110 * K); bird.flyDur *= 0.78; bird.curve *= 1.35; }
      } else if (bird.state === 'fly' && dd < 92 * K) { spawnFeather(1, false); ev('bird:graze'); }
      return;
    }
  }
  function birdStep(dt){
    if (!bird) resetBird(null);
    var K = birdScale(), sc = scK();
    bird.t += dt;
    var ff = bird.feathers;
    for (var fi = ff.length - 1; fi >= 0; fi--) {
      var f = ff[fi]; f.life += dt;
      if (f.life > f.max) { ff.splice(fi, 1); continue; }
      f.vy = Math.min(52 * K, f.vy + 64 * K * dt);
      var drag = Math.exp(-dt * 2.0); f.vx *= drag;
      f.x += (f.vx + Math.sin(f.life * 5 + f.ph) * 24 * K) * dt; f.y += f.vy * dt; f.rot += f.vr * dt;
    }
    bird.blinkT -= dt;
    if (bird.blinkT <= 0) { bird.blinkT = lrand(1.8, 4.6); bird.blink = 1; }
    if (bird.blink > 0) bird.blink = Math.max(0, bird.blink - dt * 6.5);
    var vyNow = (bird.y - bird.prevY) / Math.max(dt, 0.004);
    bird.prevY = bird.y; bird.prevX = bird.x;
    var tailTarget = clampv(vyNow * 0.018 - (bird.state === 'fly' ? 0.12 : 0), -0.5, 0.5);
    bird.tail += (tailTarget - bird.tail) * Math.min(1, dt * 8);
    if (bird.state === 'perch') {
      bird.h = 0;
      bird.peckT -= dt; bird.hopWait -= dt; bird.lookT -= dt; bird.stepT -= dt;
      if (bird.hopT > 0) {
        bird.hopT -= dt;
        var hp = 1 - Math.max(0, bird.hopT) / bird.hopDur;
        bird.h = Math.sin(Math.min(1, hp) * Math.PI) * 7 * K;
      }
      if (bird.peck > 0) bird.peck = Math.max(0, bird.peck - dt * 3.2);
      if (bird.peckT <= 0 && bird.hopT <= 0) { bird.peckT = lrand(1.6, 4.6); bird.peck = 1; }
      if (bird.hopWait <= 0 && bird.hopT <= 0) { bird.hopWait = lrand(2.2, 6.0); bird.hopT = bird.hopDur; }
      if (bird.lookT <= 0) { bird.lookT = lrand(1.8, 4.6); bird.lookTarget = (rnd() - 0.5) * 2; if (rnd() < 0.45) bird.dir = rnd() < .5 ? -1 : 1; }
      bird.look += (bird.lookTarget - bird.look) * Math.min(1, dt * 4.5);
      if (bird.stepT <= 0 && bird.hopT <= 0) {
        bird.stepT = lrand(2.4, 5.4);
        bird.hopWait = Math.min(bird.hopWait, 0.25);
        bird.x = clampv(bird.x + bird.dir * lrand(12, 36) * K, 54, Math.max(55, WW - 54));
      }
      bird.stepAmt += ((bird.hopT > 0 ? 1 : 0) - bird.stepAmt) * Math.min(1, dt * 9);
      bird.stepPh += dt * 12 * bird.stepAmt;
      bird.flap = 0.06 + Math.sin(bird.t * 1.7) * 0.015;
      bird.fold = 1; bird.glide = 0;
      bird.tailFan = 0.25 + Math.sin(bird.t * 1.3) * 0.05 + bird.peck * 0.15;
      bird.pitch = bird.peck > 0 ? Math.sin(bird.peck * Math.PI) * 0.22 : 0;
      bird.roll = 0; bird.crest = Math.sin(bird.t * 2.1) * 0.12;
      bird.y = clampv(bird.y, 110, Math.max(111, WH - 56));
      var scareR = 124 * sc * K;
      if (Math.hypot(frameX - bird.x, frameY - bird.y) < scareR) birdScare();
      return;
    }
    if (bird.state === 'takeoff') {
      var tp = Math.min(1, bird.t / Math.max(0.05, bird.react));
      bird.flapPhase += dt * 30;
      bird.flap = Math.sin(bird.flapPhase); bird.fold = 1 - 0.78 * tp; bird.glide = 1;
      bird.h = Math.max(bird.h, tp * 9 * K);
      bird.tailFan = 0.5 + tp * 0.5; bird.pitch = -tp * 0.22; bird.crest = -tp * 0.25;
      if (bird.t >= bird.react) birdStartFly(false);
      return;
    }
    if (bird.state === 'caught') {
      bird.struggleT += dt;
      bird.flapPhase += dt * 44;
      bird.flap = Math.sin(bird.flapPhase);
      bird.roll = Math.sin(bird.struggleT * 21) * 0.30;
      bird.pitch = Math.sin(bird.struggleT * 15) * 0.16;
      bird.fold = 0; bird.tailFan = 1; bird.escape = false; bird.look = 0;
      var fscale = frameScale || worldScale;
      bird.x = clampv(frameX + Math.sin(frameYaw) * 20 * fscale, 50, Math.max(51, WW - 50));
      bird.y = clampv(frameY - 10, 90, Math.max(91, WH - 50));
      bird.h = 24 * K + Math.abs(Math.sin(bird.struggleT * 17)) * 5 * K;
      if (bird.struggleT >= bird.nextFeather) { bird.nextFeather = bird.struggleT + 0.12; spawnFeather(1 + Math.floor(rnd() * 2), true); }
      if (bird.struggleT >= bird.struggleDur) {
        ev('bird:free'); spawnFeather(3, true); bird.roll = 0; bird.pitch = 0;
        birdStartFly(true);
      }
      return;
    }
    if (bird.state === 'fly') {
      bird.flyT += dt;
      var u = Math.min(1, bird.flyT / bird.flyDur), su = u * u * (3 - 2 * u);
      var dx = bird.tx - bird.sx, dy = bird.ty - bird.sy;
      var dl = Math.hypot(dx, dy) || 1, px = -dy / dl, py = dx / dl;
      var env = Math.sin(Math.min(1, u * 1.15) * Math.PI);
      var wob = Math.sin(u * Math.PI * 1.7 + bird.wobPh) * bird.wob * env * bird.curve;
      bird.x = clampv(bird.sx + dx * su + px * wob, 46, Math.max(47, WW - 46));
      bird.y = clampv(bird.sy + dy * su + py * wob, 96, Math.max(97, WH - 44));
      var climb = Math.sin(Math.min(1, u * 2.6) * Math.PI * 0.5);
      var land = Math.sin(Math.min(1, (1 - u) * 2.8) * Math.PI * 0.5);
      bird.h = Math.max(0, bird.sh * (1 - Math.min(1, u * 3)) + bird.flyMaxH * climb * land + Math.sin(bird.flyT * 7 + bird.wobPh) * 2.2 * K);
      bird.h = Math.min(bird.h, Math.max(0, bird.y - 30 * K));
      var glideT = (bird.flyDur > 1.1 && !bird.escape && u > 0.44 && u < 0.62) ? 0.12 : 1;
      bird.glide += (glideT - bird.glide) * Math.min(1, dt * 9);
      bird.fold += (0 - bird.fold) * Math.min(1, dt * 12);
      bird.flapPhase += dt * (bird.escape ? 35 : 28);
      bird.flap = Math.sin(bird.flapPhase) * bird.glide;
      var vy2 = (bird.y - bird.prevY) / Math.max(dt, 0.004);
      var pitchT = clampv(-vy2 * 0.0022, -0.40, 0.40) + ((climb > 0.3 && u < 0.5) ? -0.10 : 0);
      bird.pitch += (pitchT - bird.pitch) * Math.min(1, dt * 8);
      bird.roll = 0; bird.tailFan = 0.85 + Math.sin(bird.flyT * 6) * 0.12; bird.crest = -0.15;
      bird.dir = dx < -2 ? -1 : (dx > 2 ? 1 : bird.dir);
      if (u > 0.86) { bird.fold += (1 - bird.fold) * Math.min(1, dt * 10); bird.flap *= 0.55; bird.flapPhase += dt * 6; }
      if (u >= 1) {
        bird.state = 'perch'; bird.h = 0; bird.t = 0; bird.pitch = 0; bird.roll = 0; bird.fold = 1; bird.glide = 0;
        bird.stepT = lrand(1.2, 3.2); bird.peckT = lrand(0.4, 1.6); bird.lookT = lrand(0.9, 2.4); bird.hopWait = lrand(0.5, 1.8); bird.hopT = 0.26;
        ev('bird:perch');
      }
      return;
    }
  }
  function drawFeathers(c, K, list) {
    for (var i = 0; i < list.length; i++) {
      var f = list[i];
      c.save(); c.translate(f.x, f.y); c.rotate(f.rot);
      var fs2 = f.size * K, al = Math.max(0, Math.min(1, (f.max - f.life) / 0.5));
      c.globalAlpha = al;
      c.beginPath(); c.moveTo(-fs2, 0); c.quadraticCurveTo(-fs2 * .3, -fs2 * .5, fs2, 0); c.quadraticCurveTo(-fs2 * .3, fs2 * .5, -fs2, 0); c.closePath();
      c.fillStyle = '#F8F6F0'; c.fill();
      c.strokeStyle = '#C9D2E0'; c.lineWidth = 0.8; c.stroke();
      c.beginPath(); c.moveTo(-fs2 * .85, 0); c.lineTo(fs2 * .9, 0); c.strokeStyle = '#8C98AE'; c.lineWidth = Math.max(0.8, 1.05 * K); c.stroke();
      c.globalAlpha = 1;
      c.restore();
    }
  }
  function birdWingOpen(c, K, ang, far, glide) {
    c.save();
    c.rotate(ang);
    var main = far ? '#2E64AA' : '#3E7FCB', main2 = far ? '#265394' : '#356EB8', tip = far ? '#1E427C' : '#27508A';
    var bodyC = far ? '#3B6FB4' : '#5896DE';
    c.beginPath();
    c.moveTo(0.5 * K, -4.2 * K);
    c.quadraticCurveTo(-8 * K, -8.6 * K, -14.5 * K, -4.6 * K);
    c.quadraticCurveTo(-17 * K, -0.5 * K, -12 * K, 3.2 * K);
    c.quadraticCurveTo(-6 * K, 5.4 * K, 0.5 * K, 3.4 * K);
    c.closePath();
    fs(c, main2, 4.2 * K);
    for (var i = 0; i < 6; i++) {
      var a = -0.30 + i * 0.125;
      var len = (23 - i * 1.35) * K;
      var wdt = (3.9 - i * 0.18) * K;
      c.save(); c.translate(-9.5 * K, -1.2 * K); c.rotate(a);
      c.beginPath(); c.moveTo(0, -wdt);
      c.quadraticCurveTo(-len * 0.55, -wdt * 1.1, -len, -wdt * 0.15);
      c.quadraticCurveTo(-len * 1.03, wdt * 0.45, -len * 0.92, wdt * 0.8);
      c.quadraticCurveTo(-len * 0.5, wdt * 1.05, 0, wdt);
      c.closePath(); fs(c, i % 2 ? main : main2, 3.8 * K);
      c.beginPath(); c.moveTo(-len * 0.68, -wdt * 0.72); c.quadraticCurveTo(-len * 0.88, -wdt * 0.5, -len, -wdt * 0.15); c.quadraticCurveTo(-len * 0.98, wdt * 0.4, -len * 0.86, wdt * 0.7); c.quadraticCurveTo(-len * 0.78, wdt * 0.1, -len * 0.68, -wdt * 0.2); c.closePath();
      c.fillStyle = tip; c.globalAlpha = 0.86; c.fill(); c.globalAlpha = 1;
      c.strokeStyle = 'rgba(228,242,255,.55)'; c.lineWidth = 0.85 * K;
      c.beginPath(); c.moveTo(-1 * K, 0); c.lineTo(-len * 0.86, wdt * 0.05); c.stroke();
      c.restore();
    }
    for (var s2 = 0; s2 < 4; s2++) {
      c.save(); c.translate(-1.5 * K - s2 * 0.4 * K, 1.4 * K + s2 * 0.25 * K); c.rotate(0.28 + s2 * 0.16);
      var l2 = (12.5 - s2 * 0.9) * K, w2 = 2.9 * K;
      c.beginPath(); c.moveTo(0, -w2); c.quadraticCurveTo(-l2 * 0.6, -w2 * 1.15, -l2, -w2 * 0.1); c.quadraticCurveTo(-l2 * 0.72, w2 * 0.9, 0, w2); c.closePath();
      fs(c, far ? '#2F62A6' : '#4C8CD4', 3.4 * K);
      c.restore();
    }
    for (var v = 0; v < 4; v++) {
      var px = -2.2 * K - v * 2.8 * K, py = -1.9 * K + v * 0.85 * K - Math.max(0, v - 1) * 0.25 * K;
      ell(c, px, py, (4.2 - v * 0.35) * K, (2.5 - v * 0.15) * K, -0.45);
      fs(c, bodyC, 3.0 * K);
      ell(c, px - 0.2 * K, py + 0.5 * K, (2.6 - v * 0.25) * K, (1.4 - v * 0.1) * K, -0.45);
      c.fillStyle = far ? '#2F62A8' : '#4785CC'; c.fill();
    }
    c.strokeStyle = 'rgba(255,255,255,.35)'; c.lineWidth = 1.6 * K; c.lineCap = 'round';
    c.beginPath(); c.moveTo(-1.5 * K, -4.4 * K); c.quadraticCurveTo(-8 * K, -7.8 * K, -13.6 * K, -4.4 * K); c.stroke();
    c.restore();
  }
  function birdWingFolded(c, K, far) {
    c.save();
    var main = far ? '#3167AE' : '#4384CE', tip = far ? '#234B85' : '#2C5C9E';
    for (var i = 0; i < 4; i++) {
      c.save(); c.translate((-2.2 - i * 1.6) * K, (-3.6 + i * 1.75) * K); c.rotate(0.16 + i * 0.06);
      c.beginPath(); c.moveTo(0, -2.6 * K);
      c.quadraticCurveTo((-9 - i * 1.2) * K, -3.4 * K, (-19 + i * 2.2) * K, 0.6 * K);
      c.quadraticCurveTo((-9 - i * 0.6) * K, 2.8 * K, 0, 2.4 * K);
      c.closePath(); fs(c, i % 2 ? main : tip, 3.8 * K);
      c.restore();
    }
    ell(c, -3.0 * K, -1.6 * K, 5.6 * K, 3.4 * K, 0.22);
    fs(c, far ? '#3C72B9' : '#5E9CE2', 3.2 * K);
    c.restore();
  }
  function drawBirdTail(c, K, fan, lift) {
    c.save();
    c.translate(-13.2 * K, 1.4 * K);
    c.rotate(0.14 + lift * 0.8);
    var n = 5;
    for (var i = 0; i < n; i++) {
      var t = (i - (n - 1) / 2) / ((n - 1) / 2);
      c.save(); c.rotate(t * (0.18 + fan * 0.38));
      var len = (21.5 - Math.abs(t) * 3.2) * K;
      c.beginPath(); c.moveTo(0, -2.2 * K);
      c.quadraticCurveTo(-len * 0.55, -3.4 * K, -len, 0.2 * K);
      c.quadraticCurveTo(-len * 0.55, 3.4 * K, 0, 2.6 * K); c.closePath();
      fs(c, i % 2 === 0 ? '#356FB6' : '#2D62A6', 4.2 * K);
      c.beginPath(); c.moveTo(-len * 0.72, -1.9 * K); c.quadraticCurveTo(-len * 0.88, -1.0 * K, -len, 0.2 * K); c.quadraticCurveTo(-len * 0.88, 1.6 * K, -len * 0.72, 1.5 * K); c.closePath();
      c.fillStyle = '#1F437A'; c.fill();
      c.strokeStyle = 'rgba(210,230,255,.55)'; c.lineWidth = 0.9 * K;
      c.beginPath(); c.moveTo(-1.5 * K, 0.2 * K); c.lineTo(-len * 0.86, 0.1 * K); c.stroke();
      c.restore();
    }
    ell(c, 1.2 * K, 0.2 * K, 5.6 * K, 4.0 * K, 0.15); fs(c, '#4787CF', 3.2 * K);
    c.restore();
  }
  function drawBirdLegs(c, K, b) {
    if (b.state === 'perch' || (b.state === 'takeoff' && b.t < 0.08)) {
      var lift1 = Math.max(0, Math.sin(b.stepPh || 0)) * 2.2 * K * (b.stepAmt || 0);
      var lift2 = Math.max(0, Math.sin((b.stepPh || 0) + Math.PI)) * 2.2 * K * (b.stepAmt || 0);
      for (var pass = 0; pass < 2; pass++) {
        c.strokeStyle = pass === 0 ? '#FFFFFF' : '#EF9C3C';
        c.lineWidth = pass === 0 ? 4.2 * K : 2.0 * K;
        c.lineCap = 'round';
        c.beginPath();
        c.moveTo(-2.6 * K, 8.4 * K); c.lineTo(-3.4 * K, 16.2 * K - lift1);
        c.moveTo(3.6 * K, 8.4 * K); c.lineTo(4.4 * K, 16.2 * K - lift2);
        c.stroke();
        c.lineWidth = pass === 0 ? 3.4 * K : 1.6 * K;
        c.beginPath();
        c.moveTo(-3.4 * K, 16.2 * K - lift1); c.lineTo(-7.8 * K, 17.0 * K - lift1);
        c.moveTo(-3.4 * K, 16.2 * K - lift1); c.lineTo(-2.8 * K, 18.6 * K - lift1);
        c.moveTo(-3.4 * K, 16.2 * K - lift1); c.lineTo(0.8 * K, 17.6 * K - lift1);
        c.moveTo(4.4 * K, 16.2 * K - lift2); c.lineTo(0.4 * K, 17.0 * K - lift2);
        c.moveTo(4.4 * K, 16.2 * K - lift2); c.lineTo(5.4 * K, 18.6 * K - lift2);
        c.moveTo(4.4 * K, 16.2 * K - lift2); c.lineTo(8.8 * K, 17.4 * K - lift2);
        c.stroke();
      }
    } else {
      for (var pass2 = 0; pass2 < 2; pass2++) {
        c.strokeStyle = pass2 === 0 ? '#FFFFFF' : '#E8953A';
        c.lineWidth = pass2 === 0 ? 3.6 * K : 1.7 * K;
        c.lineCap = 'round';
        c.beginPath();
        c.moveTo(-1.0 * K, 10.2 * K); c.lineTo(-4.6 * K, 13.0 * K); c.lineTo(-6.8 * K, 12.2 * K);
        c.moveTo(2.2 * K, 10.2 * K); c.lineTo(-1.2 * K, 13.4 * K); c.lineTo(-3.4 * K, 12.8 * K);
        c.stroke();
      }
    }
  }
  function drawBirdHead(c, K, b) {
    var peck = b.peck || 0, look = b.look || 0;
    var hx = 9.6 * K + peck * 4.4 * K + look * 1.1 * K;
    var hy = -11.4 * K + Math.sin(peck * Math.PI * 0.5) * 5.0 * K + Math.sin((b.t || 0) * 2.2) * 0.35 * K;
    for (var i = 0; i < 3; i++) {
      c.save(); c.translate(hx + (-3.2 + i * 1.4) * K, hy - 7.4 * K); c.rotate(-0.42 + i * 0.22 + (b.crest || 0) * 0.06);
      c.beginPath(); c.moveTo(0, 2 * K); c.quadraticCurveTo(-1.4 * K, -3.4 * K, (-3.4 - i * 1.0) * K, -7.2 * K + i * 1.0 * K); c.quadraticCurveTo(1.2 * K, -4.4 * K, 2.2 * K, 1.6 * K); c.closePath();
      fs(c, i === 1 ? '#3F7EC6' : '#4E90DA', 3.4 * K);
      c.restore();
    }
    c.save();
    c.translate(hx, hy);
    c.rotate(peck * 0.30 + look * 0.05);
    circ(c, 0, 0, 9.7 * K); fs(c, '#58A0E8', 5.2 * K);
    ell(c, -2.6 * K, -3.2 * K, 7.6 * K, 6.2 * K, -0.2); c.fillStyle = '#4488D2'; c.fill();
    ell(c, 1.8 * K, 3.4 * K, 6.6 * K, 5.2 * K, 0.1); c.fillStyle = '#7FBBF2'; c.fill();
    ell(c, 4.4 * K, 5.6 * K, 4.6 * K, 3.8 * K, 0.35); c.fillStyle = '#F1F8FF'; c.fill();
    ell(c, -0.8 * K, 3.2 * K, 2.8 * K, 2.0 * K, 0.1); c.fillStyle = 'rgba(255,180,192,.55)'; c.fill();
    ell(c, -2.2 * K, -5.0 * K, 4.4 * K, 2.0 * K, -0.3); c.fillStyle = 'rgba(255,255,255,.25)'; c.fill();
    circ(c, 3.0 * K, -1.2 * K, 2.45 * K); c.fillStyle = '#12203A'; c.fill();
    circ(c, 3.0 * K, -1.2 * K, 1.75 * K); c.fillStyle = '#4E3B2A'; c.fill();
    circ(c, 3.1 * K, -1.2 * K, 1.35 * K); c.fillStyle = '#0E182E'; c.fill();
    circ(c, 3.65 * K, -1.85 * K, 0.80 * K); c.fillStyle = '#FFFFFF'; c.fill();
    circ(c, 2.5 * K, -0.55 * K, 0.36 * K); c.fillStyle = 'rgba(255,255,255,.75)'; c.fill();
    var bl = b.blink || 0;
    if (bl > 0.12) {
      var lidH = 2.9 * K * Math.min(1, bl * 1.4);
      c.save(); circ(c, 3.0 * K, -1.2 * K, 2.7 * K); c.clip();
      c.beginPath(); c.moveTo(0.1 * K, -4.2 * K); c.lineTo(5.9 * K, -4.2 * K); c.lineTo(5.9 * K, -1.2 * K - lidH); c.lineTo(0.1 * K, -1.2 * K - lidH); c.closePath();
      c.fillStyle = '#4E93DA'; c.fill();
      c.strokeStyle = '#23456F'; c.lineWidth = 1.15 * K;
      c.beginPath(); c.moveTo(0.2 * K, -1.2 * K - lidH); c.lineTo(5.8 * K, -1.2 * K - lidH); c.stroke();
      c.restore();
    } else {
      c.strokeStyle = 'rgba(30,60,100,.55)'; c.lineWidth = 1.0 * K;
      c.beginPath(); c.arc(3.0 * K, -1.2 * K, 2.8 * K, -1.15 * Math.PI, -0.55 * Math.PI); c.stroke();
    }
    var openM = 0.10 + peck * 0.12;
    c.beginPath(); c.moveTo(8.0 * K, -2.0 * K);
    c.quadraticCurveTo(12.4 * K, -2.6 * K, 16.2 * K, 0.4 * K);
    c.quadraticCurveTo(12.0 * K, 1.2 * K, 8.2 * K, 1.4 * K); c.closePath();
    fs(c, '#F6A83E', 3.6 * K);
    c.beginPath(); c.moveTo(8.6 * K, -1.6 * K); c.quadraticCurveTo(12.2 * K, -2.0 * K, 15.2 * K, 0.1 * K); c.quadraticCurveTo(12.0 * K, -0.4 * K, 8.8 * K, -0.4 * K); c.closePath();
    c.fillStyle = 'rgba(255,236,178,.7)'; c.fill();
    c.beginPath(); c.moveTo(8.2 * K, 1.0 * K); c.quadraticCurveTo(11.8 * K, 2.0 * K + openM * 2.4 * K, 14.4 * K, 1.0 * K + openM * 2.6 * K);
    c.quadraticCurveTo(11.4 * K, 3.6 * K + openM * 2.0 * K, 8.2 * K, 3.0 * K); c.closePath();
    fs(c, '#E08C2E', 3.0 * K);
    if (openM > 0.14) { c.beginPath(); c.moveTo(8.4 * K, 1.2 * K); c.lineTo(13.4 * K, 1.2 * K + openM * 2.2 * K); c.lineTo(8.4 * K, 2.2 * K); c.closePath(); c.fillStyle = '#7A3A1E'; c.fill(); }
    circ(c, 9.4 * K, -0.8 * K, 0.42 * K); c.fillStyle = '#8A4B16'; c.fill();
    c.restore();
  }
  function drawBirdToy(c) {
    if (!bird) resetBird(null);
    var K = birdScale();
    var U = { x: bird.x, y: bird.y - bird.h - 8 * K };
    if (bird.h < 90 * K) {
      var sh = Math.max(0, 1 - bird.h / (90 * K));
      c.fillStyle = 'rgba(0,0,0,' + (0.10 * sh).toFixed(3) + ')';
      for (var si = 0; si < 4; si++) {
        var sr = (9 + si * 2.8) * K * (0.45 + 0.55 * sh);
        c.beginPath(); c.ellipse(bird.x + si * 0.6, bird.y + 2 * K, sr, sr * .34, 0, 0, TAU); c.fill();
      }
    }
    drawFeathers(c, K, bird.feathers);
    c.save();
    c.translate(U.x, U.y);
    c.scale(bird.dir >= 0 ? 1 : -1, 1);
    c.rotate((bird.pitch || 0) + (bird.roll || 0) * 0.55);
    c.lineCap = c.lineJoin = 'round';
    var flap = bird.flap || 0, fold = bird.fold, open = 1 - fold;
    drawBirdTail(c, K, bird.tailFan, bird.tail);
    var wingAng = flap * 1.12 - 0.06;
    var shX = -1.5 * K, shY = -3.2 * K;
    if (fold < 0.66) {
      c.save(); c.translate(shX, shY); c.globalAlpha = Math.min(1, (0.66 - fold) / 0.26 + 0.25);
      birdWingOpen(c, K, wingAng - 0.14, true, bird.glide); c.restore();
    }
    if (fold > 0.40) {
      c.save(); c.translate(shX, shY); c.globalAlpha = Math.min(1, (fold - 0.40) / 0.26 + 0.25);
      birdWingFolded(c, K, true); c.restore();
    }
    drawBirdLegs(c, K, bird);
    ell(c, 0, 0, 16.0 * K, 13.0 * K, -0.06); fs(c, '#4C90D8', 5.6 * K);
    ell(c, -3.2 * K, -3.6 * K, 11.4 * K, 8.0 * K, -0.14); c.fillStyle = '#3B7BC4'; c.fill();
    ell(c, -1.5 * K, -2.2 * K, 8.6 * K, 6.0 * K, -0.2); c.fillStyle = '#4E92DB'; c.fill();
    ell(c, 4.0 * K, 4.2 * K, 10.6 * K, 8.4 * K, -0.12); c.fillStyle = '#EEF6FF'; c.fill();
    ell(c, 6.4 * K, 0.6 * K, 7.4 * K, 6.2 * K, -0.08); c.fillStyle = '#DCEBFA'; c.fill();
    ell(c, 7.4 * K, 3.2 * K, 5.0 * K, 4.4 * K, -0.1); c.fillStyle = '#FBF6EC'; c.fill();
    c.strokeStyle = 'rgba(120,150,190,.5)'; c.lineWidth = 1.05 * K;
    c.beginPath(); c.arc(5.2 * K, 2.2 * K, 4.6 * K, 0.35, 1.25); c.stroke();
    c.beginPath(); c.arc(2.4 * K, 4.6 * K, 4.2 * K, 0.5, 1.35); c.stroke();
    c.beginPath(); c.arc(7.8 * K, 5.0 * K, 3.4 * K, 0.2, 1.1); c.stroke();
    ell(c, -4.0 * K, -6.4 * K, 6.2 * K, 2.6 * K, -0.3); c.fillStyle = 'rgba(255,255,255,.22)'; c.fill();
    if (fold < 0.66) {
      c.save(); c.translate(1.5 * K, -1.2 * K); c.globalAlpha = Math.min(1, (0.66 - fold) / 0.26 + 0.25);
      birdWingOpen(c, K, wingAng + 0.06, false, bird.glide); c.restore();
    }
    if (fold > 0.40) {
      c.save(); c.translate(1.5 * K, -1.0 * K); c.globalAlpha = Math.min(1, (fold - 0.40) / 0.26 + 0.25);
      birdWingFolded(c, K, false); c.restore();
    }
    drawBirdHead(c, K, bird);
    c.restore();
  }

  // =================== alive 3D butterfly (never caught: it flutters, basks and flees on approach) ===================
  var FLIT_PALS = [
    { top: '#5B8DF6', topD: '#3E6BD8', mid: '#9FBFFF', base: '#2B4BB4', edge: '#1D2F6E', spot: '#DFF2FF', acc: '#FFD98A', body: '#2F2B55', bodyD: '#1F1C3D' },
    { top: '#F7A85C', topD: '#E2853A', mid: '#FFD08A', base: '#C9662A', edge: '#6E3414', spot: '#FFF6DA', acc: '#FFF0A8', body: '#3B2B24', bodyD: '#2A1D18' },
    { top: '#C58CF0', topD: '#A56ADB', mid: '#E4C4FF', base: '#7D4CB8', edge: '#472766', spot: '#FBF1FF', acc: '#FFE0EE', body: '#33284A', bodyD: '#221A33' }
  ];
  function resetFlit(place){
    var x = place ? place.x : clampv(WW * lrand(0.25, 0.75), 90, Math.max(91, WW - 90));
    var gy = place ? place.y : clampv(WH * lrand(0.30, 0.70), 130, Math.max(131, WH - 110));
    var h = place ? (place.h || 48) : lrand(36, 96);
    flit = {
      x: x, y: gy, gy: gy, h: h, tx: x, ty: gy, th: h,
      vx: 0, vy: 0, vh: 0,
      state: 'flutter', t: 0, dur: 1, ph: rnd() * TAU, dir: rnd() < .5 ? -1 : 1,
      flapPhase: rnd() * TAU, flapAmp: 1, flapRate: 15, glide: 1,
      tilt: 0, roll: 0, speed: lrand(62, 108), flee: 0, size: lrand(0.86, 1.14), pal: Math.floor(rnd() * 3),
      baskT: lrand(4, 9), landing: 0, dust: [], alert: 0, alertLim: lrand(0.18, 0.5)
    };
  }
  function flitGround(){ return { x: flit.x, y: flit.gy }; }
  function flitScreen(){ var K = flitScale(); return { x: flit.x, y: flit.y - flit.h - 6 * K }; }
  function flitPickTarget(){
    var best = null, sc = scK(), K = flitScale();
    for (var k = 0; k < 12; k++) {
      var ang = rnd() * TAU, d = lrand(150, 420);
      var tx = clampv(flit.x + Math.cos(ang) * d, 70, Math.max(71, WW - 70));
      var ty = clampv(flit.y + Math.sin(ang) * d * 0.7, 130, Math.max(131, WH - 90));
      if (Math.hypot(tx - frameX, ty - frameY) < 130 * sc * K) continue;
      best = { x: tx, y: ty, h: lrand(34, 120) * (0.7 + K * 0.3) };
      break;
    }
    if (!best) best = { x: clampv(flit.x + (rnd() < .5 ? -1 : 1) * 220, 70, Math.max(71, WW - 70)), y: clampv(flit.y + lrand(-80, 80), 130, Math.max(131, WH - 90)), h: lrand(40, 110) };
    flit.tx = best.x; flit.ty = best.y; flit.th = best.h;
    flit.dur = lrand(1.1, 2.4) / Math.max(0.7, K);
    flit.t = 0; flit.alert = 0;
  }
  function flitStartFlee(){
    if (!flit) return;
    var fromX = flit.x, fromY = flit.y, best = null, bestScore = -1e9, K = flitScale();
    for (var k = 0; k < 16; k++) {
      var ang = rnd() * TAU, d = lrand(260, 620);
      var tx = clampv(fromX + Math.cos(ang) * d, 70, Math.max(71, WW - 70));
      var ty = clampv(fromY + Math.sin(ang) * d * 0.75, 130, Math.max(131, WH - 90));
      var dc = Math.hypot(tx - frameX, ty - frameY);
      if (dc < 230) continue;
      var score = dc + rnd() * 120;
      if (score > bestScore) { bestScore = score; best = { x: tx, y: ty }; }
    }
    if (!best) { var s = fromX > WW * 0.5 ? -1 : 1; best = { x: clampv(fromX + s * 320, 70, Math.max(71, WW - 70)), y: clampv(fromY - 100, 130, Math.max(131, WH - 90)) }; }
    flit.state = 'flee'; flit.alert = 0; flit.tx = best.x; flit.ty = best.y; flit.th = lrand(110, 175) * K;
    flit.dur = lrand(1.0, 1.9); flit.t = 0; flit.speed = lrand(290, 410); flit.flapRate = 26;
    if (best.x < fromX - 4) flit.dir = -1; else if (best.x > fromX + 4) flit.dir = 1;
    var fs0 = flitScreen();
    for (var i = 0; i < 5; i++) flit.dust.push({ x: flit.x + lrand(-6, 6), y: fs0.y + lrand(-6, 6), vx: lrand(-40, 40), vy: lrand(-50, 10), life: 0, max: lrand(0.35, 0.7), r: lrand(1.2, 2.6) });
    ev('butterfly:flee');
  }
  function flitSwipeHit(e){
    if (!flit) return;
    var f0 = flitScreen(), fg = flitGround(), K = flitScale();
    var dvis = Math.hypot(f0.x - e.x, f0.y - e.y);
    var dg = Math.hypot(fg.x - e.x, fg.y - e.y);
    if (dvis < 92 * K || dg < 98 * K) { flitStartFlee(); ev('butterfly:dodge'); }
  }
  function flitStep(dt){
    if (!flit) resetFlit(null);
    var K = flitScale(), sc = scK();
    flit.t += dt;
    for (var di = flit.dust.length - 1; di >= 0; di--) {
      var d = flit.dust[di]; d.life += dt;
      if (d.life > d.max) { flit.dust.splice(di, 1); continue; }
      d.x += d.vx * dt; d.y += d.vy * dt; d.vy += 26 * dt;
    }
    flit.x = clampv(flit.x, 54, Math.max(55, WW - 54));
    flit.y = clampv(flit.y, 122, Math.max(123, WH - 70));
    flit.gy = flit.y;
    var cd = Math.hypot(frameX - flit.x, frameY - flit.gy);
    var scareR = (flit.state === 'bask' ? 96 : 60) * sc * K;
    if (flit.state !== 'flee') {
      if (cd < scareR) flit.alert += dt * (flit.state === 'bask' ? 2.4 : 1.5);
      else flit.alert = Math.max(0, flit.alert - dt * 1.8);
      if (flit.alert > flit.alertLim) { flit.alert = 0; flitStartFlee(); }
    }
    if (flit.state === 'bask') {
      flit.landing = Math.min(1, flit.landing + dt * 2.2);
      flit.h += (3 * K - flit.h) * Math.min(1, dt * 4.5);
      flit.flapPhase += dt * 2.6;
      flit.flapAmp += (0.45 - flit.flapAmp) * Math.min(1, dt * 5);
      flit.tilt = Math.sin(flit.t * 1.2) * 0.08;
      flit.baskT -= dt;
      if (flit.baskT <= 0) { flit.state = 'flutter'; flit.flapAmp = 1; flit.t = 0; flitPickTarget(); ev('butterfly:takeoff'); }
      return;
    }
    var dx = flit.tx - flit.x, dy = flit.ty - flit.y, dh = flit.th - flit.h;
    var dist = Math.hypot(dx, dy);
    var sp = flit.speed * (0.75 + 0.5 * K);
    if (flit.state === 'flee') sp *= 2.6;
    var desiredVx = dist > 1 ? (dx / dist) * sp : 0;
    var desiredVy = dist > 1 ? (dy / dist) * sp * 0.85 : 0;
    var wobA = (flit.state === 'flee' ? 26 : 44) * K;
    var perpX = dist > 1 ? -dy / dist : 0, perpY = dist > 1 ? dx / dist : 0;
    var wob = Math.sin(flit.t * 6.7 + flit.ph) * wobA;
    desiredVx += perpX * wob; desiredVy += perpY * wob * 0.6;
    var kk = 1 - Math.exp(-dt * (flit.state === 'flee' ? 6.5 : 3.6));
    flit.vx += (desiredVx - flit.vx) * kk;
    flit.vy += (desiredVy - flit.vy) * kk;
    flit.vh += (dh * 2.2 - flit.vh) * Math.min(1, dt * 3.2);
    flit.x = clampv(flit.x + flit.vx * dt, 60, Math.max(61, WW - 60));
    flit.y = clampv(flit.y + flit.vy * dt, 122, Math.max(123, WH - 76));
    flit.gy = flit.y;
    flit.h = Math.max(6 * K, flit.h + flit.vh * dt + Math.sin(flit.t * 5.1 + flit.ph) * 16 * K * dt);
    flit.h = Math.min(flit.h, Math.max(8 * K, flit.y - 30 * K));
    if (Math.abs(flit.vx) > 12) flit.dir = flit.vx < 0 ? -1 : 1;
    flit.roll += (clampv(flit.vy * 0.004, -0.32, 0.32) - flit.roll) * Math.min(1, dt * 5);
    flit.tilt += (clampv(-flit.vy * 0.002, -0.2, 0.2) - flit.tilt) * Math.min(1, dt * 5);
    var rate = flit.state === 'flee' ? 26 : (14 + Math.sin(flit.t * 0.9 + flit.ph) * 2.5);
    var gl = (flit.state !== 'flee' && Math.sin(flit.t * 1.3 + flit.ph * 2) > 0.72) ? 0.35 : 1;
    flit.glide += (gl - flit.glide) * Math.min(1, dt * (gl < 1 ? 6 : 3));
    flit.flapAmp += ((flit.glide > 0.8 ? 1 : 0.55) - flit.flapAmp) * Math.min(1, dt * 4);
    flit.flapPhase += dt * rate;
    if (flit.state === 'flutter') {
      if (dist < 34 || flit.t > flit.dur) {
        if (rnd() < 0.28 && Math.hypot(frameX - flit.x, frameY - flit.y) > 210 * sc * K) {
          flit.state = 'bask'; flit.ty = clampv(flit.y + lrand(-30, 30), 140, Math.max(141, WH - 90)); flit.tx = flit.x; flit.th = 3 * K; flit.t = 0; flit.baskT = lrand(3.5, 8.5); flit.flee = 0; flit.landing = 0;
          ev('butterfly:bask');
        } else flitPickTarget();
      }
    } else if (flit.state === 'flee') {
      if (dist < 48 || flit.t > flit.dur * 1.4) {
        flit.state = 'flutter'; flit.flee = 0; flit.t = 0; flit.flapAmp = 1; flitPickTarget();
      }
    }
  }
  function flitWingPath(c, kind, S, K) {
    c.beginPath();
    if (kind === 'fore') {
      c.moveTo(1.5 * K, -2.0 * K);
      c.bezierCurveTo(0.35 * S, -0.95 * S, 1.02 * S, -0.72 * S, 0.98 * S, -0.22 * S);
      c.bezierCurveTo(0.95 * S, 0.10 * S, 0.62 * S, 0.22 * S, 0.28 * S, 0.14 * S);
      c.bezierCurveTo(0.12 * S, 0.06 * S, 0.04 * S, -0.04 * S, 1.5 * K, 0.8 * K);
    } else {
      c.moveTo(1.2 * K, 2.0 * K);
      c.bezierCurveTo(0.30 * S, 0.05 * S, 0.86 * S, 0.05 * S, 0.88 * S, 0.42 * S);
      c.bezierCurveTo(0.86 * S, 0.82 * S, 0.44 * S, 0.98 * S, 0.22 * S, 0.72 * S);
      c.bezierCurveTo(0.10 * S, 0.56 * S, 0.04 * S, 0.42 * S, 1.2 * K, 1.2 * K);
    }
    c.closePath();
  }
  function drawOneButterflyWing(c, pal, K, S, kind) {
    flitWingPath(c, kind, S, K);
    fs(c, pal.top, 3.5 * K);
    c.save(); flitWingPath(c, kind, S, K); c.clip();
    flitWingPath(c, kind, S, K);
    c.strokeStyle = pal.edge; c.lineWidth = 5.0 * K; c.lineJoin = 'round'; c.stroke();
    c.save(); c.scale(0.74, 0.78);
    flitWingPath(c, kind, S, K); c.fillStyle = pal.mid; c.fill();
    c.restore();
    if (kind === 'fore') {
      c.strokeStyle = 'rgba(20,30,60,.32)'; c.lineWidth = 1.0 * K;
      var ve = [[0.92, -0.5], [0.86, -0.28], [0.68, -0.08], [0.46, 0.04]];
      for (var i = 0; i < ve.length; i++) {
        c.beginPath(); c.moveTo(0.06 * S, -0.02 * S);
        c.quadraticCurveTo(ve[i][0] * S * 0.45, ve[i][1] * S * 0.55, ve[i][0] * S, ve[i][1] * S); c.stroke();
      }
      circ(c, 0.72 * S, -0.40 * S, 2.7 * K); c.fillStyle = pal.spot; c.fill();
      circ(c, 0.72 * S, -0.40 * S, 1.3 * K); c.fillStyle = pal.acc; c.fill();
      circ(c, 0.50 * S, -0.20 * S, 1.7 * K); c.fillStyle = 'rgba(255,255,255,.55)'; c.fill();
      circ(c, 0.32 * S, -0.52 * S, 1.2 * K); c.fillStyle = 'rgba(255,255,255,.4)'; c.fill();
    } else {
      c.strokeStyle = 'rgba(20,30,60,.30)'; c.lineWidth = 0.9 * K;
      var vh = [[0.70, 0.36], [0.56, 0.68], [0.36, 0.6]];
      for (var j = 0; j < vh.length; j++) {
        c.beginPath(); c.moveTo(0.08 * S, 0.16 * S);
        c.quadraticCurveTo(vh[j][0] * S * 0.5, vh[j][1] * S * 0.55, vh[j][0] * S, vh[j][1] * S); c.stroke();
      }
      circ(c, 0.50 * S, 0.50 * S, 2.3 * K); c.fillStyle = pal.spot; c.fill();
      circ(c, 0.50 * S, 0.50 * S, 1.15 * K); c.fillStyle = pal.acc; c.fill();
      circ(c, 0.72 * S, 0.40 * S, 1.3 * K); c.fillStyle = 'rgba(255,255,255,.45)'; c.fill();
    }
    c.restore();
  }
  function drawFlitToy(c) {
    if (!flit) resetFlit(null);
    var K = flitScale(), pal = FLIT_PALS[flit.pal % 3];
    var U = flitScreen(), S = 25 * flit.size * K;
    // ground shadow
    var shA = 0.10 * Math.max(0.15, 1 - flit.h / (150 * K));
    c.fillStyle = 'rgba(0,0,0,' + shA.toFixed(3) + ')';
    for (var si = 0; si < 3; si++) {
      var sr = (7 + si * 3) * K;
      c.beginPath(); c.ellipse(flit.x + si * 0.8, flit.gy + 3 * K, sr, sr * 0.36, 0, 0, TAU); c.fill();
    }
    for (var di = 0; di < flit.dust.length; di++) {
      var d = flit.dust[di], al = Math.max(0, 1 - d.life / d.max);
      c.fillStyle = 'rgba(255,246,214,' + (0.75 * al).toFixed(3) + ')';
      circ(c, d.x, d.y, d.r * K * (0.6 + 0.4 * al)); c.fill();
    }
    c.save();
    c.translate(U.x, U.y);
    c.lineCap = c.lineJoin = 'round';
    var baseA = 0.14 + (0.5 + 0.5 * Math.sin(flit.flapPhase)) * 1.10 * (0.55 + 0.45 * flit.flapAmp);
    var ca = Math.max(0.16, Math.cos(baseA)), sa = Math.sin(baseA) * 0.88;
    c.rotate((flit.tilt || 0) * 0.6);
    function drawSide(side) {
      c.save();
      c.scale(side, 1);
      c.transform(ca, -sa, 0, 1, 0, 0);
      drawOneButterflyWing(c, pal, K, S, 'hind');
      drawOneButterflyWing(c, pal, K, S, 'fore');
      c.restore();
    }
    drawSide(-1);
    drawSide(1);
    // body on top
    for (var i = 0; i < 4; i++) {
      ell(c, 0, (4.6 + i * 3.0) * K, (3.6 - i * 0.55) * K, (2.4 - i * 0.18) * K, 0);
      fs(c, i % 2 ? pal.bodyD : pal.body, 2.4 * K);
    }
    ell(c, 0, 0.6 * K, 4.6 * K, 5.4 * K, 0); fs(c, pal.body, 2.8 * K);
    ell(c, -0.8 * K, -0.6 * K, 2.8 * K, 3.8 * K, -0.15); c.fillStyle = 'rgba(255,255,255,.22)'; c.fill();
    circ(c, 0, -6.4 * K, 3.7 * K); fs(c, pal.body, 2.6 * K);
    circ(c, -2.2 * K, -7.0 * K, 1.9 * K); c.fillStyle = '#101728'; c.fill();
    circ(c, 2.2 * K, -7.0 * K, 1.9 * K); c.fillStyle = '#101728'; c.fill();
    circ(c, -2.7 * K, -7.6 * K, 0.7 * K); c.fillStyle = '#FFFFFF'; c.fill();
    circ(c, 1.7 * K, -7.6 * K, 0.7 * K); c.fillStyle = '#FFFFFF'; c.fill();
    var sway = Math.sin((flit.t || 0) * 2.3) * 0.6 * K;
    for (var pass = 0; pass < 2; pass++) {
      c.strokeStyle = pass === 0 ? '#FFFFFF' : pal.bodyD;
      c.lineWidth = pass === 0 ? 3.0 * K : 1.6 * K;
      c.lineCap = 'round';
      c.beginPath();
      c.moveTo(-1.6 * K, -9.2 * K); c.quadraticCurveTo(-5.4 * K, -14.0 * K, (-8.6 * K + sway * 0.4), -19.0 * K);
      c.moveTo(1.6 * K, -9.2 * K); c.quadraticCurveTo(5.4 * K, -14.0 * K, (8.6 * K + sway * 0.4), -19.0 * K);
      c.stroke();
    }
    circ(c, (-8.9 * K + sway * 0.4), -19.3 * K, 1.15 * K); c.fillStyle = pal.bodyD; c.fill();
    circ(c, (8.9 * K + sway * 0.4), -19.3 * K, 1.15 * K); c.fillStyle = pal.bodyD; c.fill();
    if (flit.state === 'bask') {
      c.strokeStyle = pal.bodyD; c.lineWidth = 1.3 * K;
      for (var lg = 0; lg < 3; lg++) {
        var ly = (0.4 + lg * 2.0) * K;
        c.beginPath(); c.moveTo(-2.0 * K, ly); c.lineTo(-5.4 * K, ly + 2.6 * K); c.moveTo(2.0 * K, ly); c.lineTo(5.4 * K, ly + 2.6 * K); c.stroke();
      }
    }
    c.restore();
  }

  // =================== crumpled paper ball: uneven silhouette, bob & uneven rolling speed ===================
  var PAPER = null;
  function smooth01(x){ x = x < 0 ? 0 : x > 1 ? 1 : x; return x * x * (3 - 2 * x); }
  function paperShape(ang){
    var a = ((ang % TAU) + TAU) % TAU;
    var flat = 1.0 + 0.028 * Math.sin(a * 3.0 + 0.4) + 0.014 * Math.sin(a * 5.0 + 2.1);
    if (a > 4.15 && a < 6.283) {
      var w = smooth01((a - 4.15) / 0.42) * smooth01((6.283 - a) / 0.36);
      if (w > 0.001) {
        var u = (a - 4.15) / 2.133;
        var steep = 1.0 - 0.30 * Math.sin(u * Math.PI) + 0.07 * Math.sin(u * Math.PI * 5.0 + 0.4) + 0.03 * Math.sin(u * Math.PI * 11.0);
        return flat * (1 - w) + steep * w;
      }
    }
    return flat;
  }
  function paperUpdate(dt, ball){
    var A = ball.b;
    if (!paperSim.inited) { paperSim.roll = rnd() * TAU; paperSim.lx = A.x; paperSim.lz = A.z; paperSim.rollV = 0; paperSim.bob = 0; paperSim.sq = 0; paperSim.prevVy = A.vy || 0; paperSim.inited = true; }
    var dxp = A.x - paperSim.lx, dzp = A.z - paperSim.lz;
    var spd = Math.sqrt(dxp * dxp + dzp * dzp) / Math.max(dt, 0.004);
    paperSim.lx = A.x; paperSim.lz = A.z;
    var rC = Math.max(0.55, paperShape(paperSim.roll));
    var rolling = spd > 6;
    if (rolling) {
      var rpx = A.r * rC;
      var dirSign;
      if (Math.abs(dxp) >= Math.abs(dzp) * 0.85) dirSign = dxp >= 0 ? 1 : -1;
      else dirSign = dzp >= 0 ? -1 : 1;
      var w = (spd / Math.max(5, rpx)) * 4.6;
      w *= (rC < 0.86 ? 1.12 : 0.88);
      paperSim.rollV += (w * dirSign - paperSim.rollV) * Math.min(1, dt * 12);
    } else {
      paperSim.rollV *= Math.exp(-dt * 3.2);
    }
    paperSim.roll += paperSim.rollV * dt;
    var rNow = paperShape(paperSim.roll);
    var targetBob = (rNow - 0.93) * A.r * 0.95;
    paperSim.bob += (targetBob - paperSim.bob) * Math.min(1, dt * 15);
    var targetSq = rolling ? Math.min(0.09, spd / 2400) + Math.min(0.10, Math.abs(paperSim.rollV) / 26) : 0;
    paperSim.sq += (targetSq - paperSim.sq) * Math.min(1, dt * 11);
    var vy = A.vy || 0;
    if (paperSim.prevVy < -90 && vy > 40 && A.y <= 1) paperSim.sq = Math.min(0.26, paperSim.sq + Math.abs(vy) / 1500);
    paperSim.prevVy = vy;
  }
  function ensurePaper(){
    if (PAPER) return;
    var seed = 20261227; var rr = function(){ seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; };
    var sph = function(){ var z = rr() * 2 - 1, a = rr() * Math.PI * 2, r = Math.sqrt(Math.max(0, 1 - z * z)); return [r * Math.cos(a), z, r * Math.sin(a)]; };
    var facets = [];
    for (var i = 0; i < 12; i++) {
      var c = sph(), pts = [];
      for (var k = 0; k < 3; k++) {
        var p = sph(); if (p[0] * c[0] + p[1] * c[1] + p[2] * c[2] < 0) p = [-p[0], -p[1], -p[2]];
        pts.push(p);
      }
      facets.push(pts);
    }
    var lines = [];
    for (var i = 0; i < 16; i++) {
      var n = 2 + Math.floor(rr() * 3), seg = [];
      for (var k = 0; k < n; k++) {
        var q = sph();
        if (k > 0) { var pr = seg[seg.length - 1]; q = [pr[0] * .55 + q[0] * .45, pr[1] * .55 + q[1] * .45, pr[2] * .55 + q[2] * .45]; var l = Math.hypot(q[0], q[1], q[2]) || 1; q = [q[0] / l, q[1] / l, q[2] / l]; }
        seg.push(q);
      }
      lines.push(seg);
    }
    PAPER = { facets: facets, lines: lines };
  }
  function drawPaperToy(c){
    ensurePaper();
    var A = ballPaper.b, r = A.r;
    var cen = ballPaper.center();
    var bob = paperSim.bob || 0, sq = paperSim.sq || 0;
    var cx = cen.x, cy = cen.y - bob;
    var gx = A.x, gy = A.z * VA + r * 0.06;
    var lift = Math.max(0, A.y + bob * 0.6);
    var shA = 0.11 * Math.max(0.25, 1 - lift / (r * 3.2));
    c.fillStyle = 'rgba(0,0,0,' + shA.toFixed(3) + ')';
    for (var si = 0; si < 5; si++) {
      var su = r * (1.14 - si * 0.12) * (1 + sq * 0.5);
      c.beginPath(); c.ellipse(gx + r * 0.28, gy, su, su * VA, 0, 0, TAU); c.fill();
    }
    c.save();
    c.lineCap = c.lineJoin = 'round';
    var roll = paperSim.roll || 0;
    var syS = 1 - sq * 0.9, sxS = 1 + sq * 0.65;
    function outlinePath(scale){
      var N = 54;
      c.beginPath();
      for (var i = 0; i <= N; i++) {
        var a = i / N * TAU;
        var rr = r * paperShape(a - roll) * scale;
        var px = Math.cos(a) * rr * sxS, py = Math.sin(a) * rr * syS;
        if (i === 0) c.moveTo(cx + px, cy + py); else c.lineTo(cx + px, cy + py);
      }
      c.closePath();
    }
    outlinePath(1.0);
    c.strokeStyle = '#F8F6F0'; c.lineWidth = r * 0.16 + 5; c.stroke();
    c.fillStyle = '#EFE8D9'; c.fill();
    c.save(); outlinePath(1.0); c.clip();
    c.save(); c.translate(cx - r * 0.25, cy - r * 0.3); c.rotate(-0.6);
    c.beginPath(); c.ellipse(0, 0, r * 0.78 * sxS, r * 0.5 * syS, 0, 0, TAU); c.fillStyle = 'rgba(255,253,246,.75)'; c.fill(); c.restore();
    c.save(); c.translate(cx + r * 0.35, cy + r * 0.42); c.rotate(0.4);
    c.beginPath(); c.ellipse(0, 0, r * 0.86, r * 0.5, 0, 0, TAU); c.fillStyle = 'rgba(150,132,100,.22)'; c.fill(); c.restore();
    for (var b = 0; b < 10; b++) {
      var ang0 = b / 10 * TAU;
      var r0 = paperShape(ang0 - roll), r1 = paperShape(ang0 + TAU / 20 - roll), r2 = paperShape(ang0 + TAU / 10 - roll);
      var higher = r1 > Math.max(r0, r2);
      c.beginPath();
      c.moveTo(cx, cy);
      c.lineTo(cx + Math.cos(ang0) * r * r0 * sxS, cy + Math.sin(ang0) * r * r0 * syS);
      c.lineTo(cx + Math.cos(ang0 + TAU / 20) * r * r1 * sxS, cy + Math.sin(ang0 + TAU / 20) * r * r1 * syS);
      c.lineTo(cx + Math.cos(ang0 + TAU / 10) * r * r2 * sxS, cy + Math.sin(ang0 + TAU / 10) * r * r2 * syS);
      c.closePath();
      c.fillStyle = higher ? 'rgba(255,252,242,.30)' : 'rgba(122,104,74,.13)'; c.fill();
    }
    c.save(); c.translate(cx, cy); c.scale(sxS, syS); c.translate(-cx, -cy);
    function proj(f) {
      var m = A.m;
      var vx = m[0] * f[0] + m[1] * f[1] + m[2] * f[2];
      var vy = m[3] * f[0] + m[4] * f[1] + m[5] * f[2];
      var vz = m[6] * f[0] + m[7] * f[1] + m[8] * f[2];
      return { x: cx + vx * r * 0.96, y: cy + (vz * VA - vy * COZ) * r * 0.96, vis: (vz * COZ + vy * VA) > 0.02 };
    }
    var cols = ['rgba(222,212,192,.62)', 'rgba(248,244,234,.66)', 'rgba(206,194,168,.58)', 'rgba(232,224,208,.6)'];
    for (var i = 0; i < PAPER.facets.length; i++) {
      var f = PAPER.facets[i], p0 = proj(f[0]), p1 = proj(f[1]), p2 = proj(f[2]);
      var fx = (f[0][0] + f[1][0] + f[2][0]) / 3, fy = (f[0][1] + f[1][1] + f[2][1]) / 3, fz = (f[0][2] + f[1][2] + f[2][2]) / 3;
      var fl = Math.hypot(fx, fy, fz) || 1;
      var fc = proj([fx / fl, fy / fl, fz / fl]);
      if (!fc.vis) continue;
      c.beginPath(); c.moveTo(p0.x, p0.y); c.lineTo(p1.x, p1.y); c.lineTo(p2.x, p2.y); c.closePath();
      c.fillStyle = cols[i % 4]; c.fill();
    }
    for (var j = 0; j < PAPER.lines.length; j++) {
      var ln = PAPER.lines[j], started = false;
      c.beginPath();
      for (var k = 0; k < ln.length; k++) {
        var pp = proj(ln[k]);
        if (!pp.vis) { started = false; continue; }
        if (started) c.lineTo(pp.x, pp.y); else { c.moveTo(pp.x, pp.y); started = true; }
      }
      c.strokeStyle = (j % 3 === 0) ? 'rgba(150,134,102,.78)' : 'rgba(172,156,126,.68)';
      c.lineWidth = Math.max(1.1, r * (j % 3 === 0 ? .085 : .06));
      c.stroke();
    }
    c.restore();
    c.restore();
    outlinePath(0.96);
    c.strokeStyle = 'rgba(150,136,108,.75)'; c.lineWidth = Math.max(1.2, r * 0.12); c.stroke();
    c.restore();
  }
  function drawToyKind(c, kind) {
    if (kind === 'bird') drawBirdToy(c);
    else if (kind === 'butterfly') drawFlitToy(c);
    else if (kind === 'paper') drawPaperToy(c);
    else if (ballYarn) ballYarn.draw(c);
  }
  function pollEvents(){ var s = events.join(','); events.length = 0; return s; }
  function toyInfo(){
    var l = enabledToys();
    var o = { toy: l.length ? l.join(',') : 'none', toys: l, lifeToy: lifeToy, held: !!(YA && YA.on), dragging: !!YA, life: lifeMode, hint: hideHint ? 0 : 1,
      vp: [Math.round(vpX), Math.round(vpY)], cat: [Math.round(frameX), Math.round(frameY)] };
    if (toyFlags.yarn && ballYarn) { var cy = ballYarn.center(); o.yarn = { x: Math.round(ballYarn.b.x), z: Math.round(ballYarn.b.z), y: Math.round(ballYarn.b.y), vx: Math.round(ballYarn.b.vx), vz: Math.round(ballYarn.b.vz), cx: Math.round(cy.x), cy: Math.round(cy.y) }; }
    if (toyFlags.paper && ballPaper) { var cp = ballPaper.center(); o.paper = { x: Math.round(ballPaper.b.x), z: Math.round(ballPaper.b.z), y: Math.round(ballPaper.b.y), vx: Math.round(ballPaper.b.vx), vz: Math.round(ballPaper.b.vz), cx: Math.round(cp.x), cy: Math.round(cp.y), roll: Math.round(paperSim.roll * 100) / 100, bob: Math.round(paperSim.bob * 10) / 10 }; }
    if (toyFlags.bird && bird) { o.bird = bird.state; o.bx = Math.round(bird.x); o.by = Math.round(bird.y); o.bh = Math.round(bird.h); o.bdir = bird.dir; o.feathers = bird.feathers.length; }
    if (toyFlags.butterfly && flit) { o.butterfly = flit.state; o.fx = Math.round(flit.x); o.fy = Math.round(flit.y); o.fh = Math.round(flit.h); o.fdir = flit.dir; o.fpal = flit.pal; }
    var b0 = lifeToyBall();
    if (b0) { o.r = b0.b.r; o.x = b0.b.x; o.z = b0.b.z; o.y = b0.b.y; o.vx = b0.b.vx; o.vz = b0.b.vz; var c0 = b0.center(); o.cx = c0.x; o.cy = c0.y; }
    return JSON.stringify(o);
  }
  globalThis.__rt = {
    f32buf: catSink.buf.buffer,
    btoybuf: ballSink.buf.buffer,
    init: init, resize: resize, next: next, setToy: setToy,
    setSetting: function(k, v){
      if (k === 'lifeFast') {
        var n = parseInt(v, 10) || 0;
        if (n > 1) { lifeScale = n; lifeRngState = 123456789; observeDur = lrand(LIFE.observeMin, LIFE.observeMax); ev('life:fast=' + n); }
      }
    },
    move: function(x, y, t){
      if (tBase == null && t) tBase = t;
      var jd = realX == null ? 1e9 : Math.hypot(x - realX, y - realY);
      realX = x; realY = y;
      if (lifeMode === 'off') {
        if (jd >= 2.5) idleT = 0;
        vpInit = true; vpX = x; vpY = y; ctrl.pointerMove(x, y, t);
      } else if (lifeMode === 'return') {
        // destination updated; the return handler walks over
      } else if (jd >= 4) {
        exitLife();
      }
      if (YA && !YA.on && Math.hypot(x - YA.x, y - YA.y) > 4) tryGrabYarn();
    },
    press: function(side, x, y, t){
      idleT = 0; realX = x; realY = y;
      if (lifeMode !== 'off') { if (lifeMode !== 'return') exitLife(); var pp = catPos(); if (Math.hypot(x - pp.x, y - pp.y) > 170) return true; }
      vpInit = true; vpX = x; vpY = y;
      return ctrl.press(side, x, y, t);
    },
    scroll: function(dx, dy, t){
      idleT = 0;
      if (lifeMode !== 'off') { if (lifeMode !== 'return') exitLife(); return false; }
      return ctrl.scroll(dx, dy, t);
    },
    grabH: function(h, dy){
      idleT = 0;
      if (lifeMode !== 'off' && lifeMode !== 'return') exitLife();
      return ctrl.grab({ height: h, dy: dy });
    },
    drop: function(){ return ctrl.drop(); },
    pointerDown: pointerDown,
    pointerUp: pointerUp,
    meow: function(l){ return ctrl.meow(l); },
    trigger: function(nm){ return ctrl.trigger(nm); },
    state: function(){ return ctrl ? ctrl.state : ''; },
    events: pollEvents,
    size: function(){ return [W, H]; },
    toyInfo: toyInfo,
    _oA: ballYarn,
    _toys: toyFlags,
    _bird: function(){ return bird; },
    _flit: function(){ return flit; },
    _paper: paperSim
  };
})();
