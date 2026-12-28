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
  var attn = { yarn: 0, paper: 0, bird: 0, butterfly: 0 }, attnBase = null, attnDecay = { yarn: 1, paper: 1, bird: 1, butterfly: 1 };
  var attnFocus = '', attnJitT = 0, disturbCD = 0, disturbToy = null, attnSwitchT = 0;
  var lastSwatContact = false, probeT = 0, gazeT = 0, chaseOver = 0, chaseOverSign = 1;
  var windX = 0, windY = 0, windDrift = 0, lastLifeFX = null, lastLifeFY = null, lifeFrameSpd = 0, returnNudged = false;
  var swatPlan = null; // { toy, catchIt, dodged, miss, dodgeAt } resolved before the paw lands
  var swatResolve = null, chaseOverCD = 0;
  var chaseStyle = null, chaseAggro = 1;
  var swatDodgeStreak = { bird: 0, butterfly: 0 }; // pity counter so the struggle animation is actually seen
  var steerPivot = false, steerRingAng = null;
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
  var TUNE0 = TUNE ? { sitAfter: TUNE.sitAfter, sleepAfter: TUNE.sleepAfter, faceAfter: TUNE.faceAfter, back: TUNE.back, lead: TUNE.lead ? TUNE.lead.slice() : null } : null;
  var LIFE = {
    observeMin: 6, observeMax: 12,
    playMin: 300, playMax: 480,
    wakePlayMin: 18, wakePlayMax: 42,
    sleepQuietMin: 45, sleepQuietMax: 140, wakeChance: 0.62,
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
    else { TUNE.sitAfter = TUNE0.sitAfter; TUNE.sleepAfter = TUNE0.sleepAfter; TUNE.faceAfter = TUNE0.faceAfter; if (TUNE0.back != null) TUNE.back = TUNE0.back; if (TUNE0.lead) TUNE.lead = TUNE0.lead; }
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
    if (auto && swatResolve && swatResolve.toy === target) {
      var sp = swatResolve; swatResolve = null; swatPlan = null;
      if (sp.miss) { lastSwatContact = false; autoSwatAt = -1; if (lifeMode !== 'off' && lifeMode !== 'return') ev('life:miss-dodge:' + target); return; }
      if (sp.catchIt) {
        lastSwatContact = true; autoSwatAt = -1;
        if (target === 'bird') { birdCatch(); return; }
        if (target === 'butterfly') { flitCatch(); return; }
      }
    }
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
      if (auto) lastSwatContact = false;
      if (lifeMode !== 'off' && lifeMode !== 'return' && auto) ev('life:miss dpx=' + Math.round(dpx) + ' e=' + Math.round(e.x) + ',' + Math.round(e.y) + ' ball=' + Math.round(cen.x) + ',' + Math.round(cen.y) + ' vp=' + Math.round(vpX) + ',' + Math.round(vpY) + ' cat=' + Math.round(frameX) + ',' + Math.round(frameY) + ' mode=' + lifeMode + ' side=' + e.side);
      return;
    }
    if (auto) {
      var sideK = e.side === 'left' ? -0.22 : (e.side === 'right' ? 0.22 : 0);
      var ang = frameYaw + sideK + lrand(-0.9, 0.9);
      var sp = lrand(330, 1040);
      h.vx = 0; h.vz = 0;
      ball.push(Math.sin(ang) * sp, Math.cos(ang) * sp, lrand(70, 240));
      lastSwatContact = true;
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
  // The CatController is driven exactly like a real cursor hotspot: a virtual pointer glides to the toy /
  // waypoint and the cat follows it with its own native walk / run / turn / gait animation. We never push the
  // cat directly, so facing and footwork always come from the controller itself.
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
    x = clampv(x, 6, WW - 6); y = clampv(y, 6, WH - 6);
    vpX = x; vpY = y; vpInit = true;
    ctrl.pointerMove(x, y, synT());
  }
  function dirF(ux, uy){ return Math.sqrt(ux * ux + (uy / GROUND_DV) * (uy / GROUND_DV)); }
  function lifeSit(v){ if (TUNE) TUNE.sitAfter = v; }
  function catPos(){ return { x: frameX, y: frameY }; }
  // glide the virtual hotspot toward (tx,ty) at screen speed px/s; returns true when it has arrived
  function glideTo(tx, ty, speed, dt){
    tx = clampv(tx, 6, WW - 6); ty = clampv(ty, 6, WH - 6);
    var dx = tx - vpX, dy = ty - vpY, d = Math.hypot(dx, dy);
    var step = Math.max(12, speed) * Math.max(dt, 0.001);
    if (d <= Math.max(step, 0.6)) { rawMove(tx, ty); return true; }
    rawMove(vpX + dx / d * step, vpY + dy / d * step);
    return false;
  }
  function holdPoint(tx, ty){ rawMove(tx, ty); }
  // native hotspot stand-off (screen px) of the controller for a direction: the cat settles with the hotspot
  // exactly this far ahead of its root toward the toy.
  function nativeRest(bux, buy){ return bodyR() / dirF(bux, buy); }
  // The CatController's pointer tow ignores body yaw: when the hotspot is off-axis it slides the root
  // sideways/backwards around the stand-off ring. Scripted steering therefore sets the heading directly and
  // keeps the (hidden) hotspot exactly on the facing ray; the controller still supplies native gait/footwork.
  function targetYawOf(tx, ty){
    var p = catPos();
    return Math.atan2(tx - p.x, (ty - p.y) / GROUND_DV);
  }
  function setCtrlYaw(y){
    y = normAngle(y);
    if (ctrl && typeof ctrl.setYaw === 'function') {
      ctrl.setYaw(y);
      frameYaw = y;
    }
  }
  function scriptedDrive(tx, ty, speed, dt, stopDist){
    tx = clampv(tx, 6, WW - 6); ty = clampv(ty, 6, WH - 6);
    dt = Math.max(dt || lastDt || 0.016, 0.001);
    var p = catPos(), dx = tx - p.x, dy = ty - p.y, d = Math.hypot(dx, dy) || 1;
    var tYaw = Math.atan2(dx, dy / GROUND_DV);
    var err = normAngle(tYaw - frameYaw), absErr = Math.abs(err);
    var maxTurn = 6.5;
    var ny = frameYaw + clampv(err, -maxTurn * dt, maxTurn * dt);
    setCtrlYaw(ny);
    var arrived = stopDist != null && d <= stopDist;
    var spd = 0;
    if (!arrived && speed > 0) {
      // slow naturally in sharp turns so the body never skids sideways
      var align = 0.25 + 0.75 * (0.5 + 0.5 * Math.cos(err));
      spd = speed * clampv(align, 0.25, 1);
    }
    var sc = catScale(), ex = 0;
    if (spd > 1) {
      var k = sc * 0.81 * (1 - Math.exp(-dt / 0.026)) / dt;
      ex = clampv(spd / Math.max(1, k), 0, 18);
    }
    var D = 41.8 + ex;
    var px = frameX + Math.sin(ny) * D * sc;
    var py = frameY + Math.cos(ny) * D * sc * GROUND_DV;
    rawMove(px, py);
    return arrived;
  }
  function ringPointer(tx, ty, dt, omega, jitter){
    scriptedDrive(tx, ty, 0, dt || lastDt, null);
    return true;
  }
  function steerTo(tx, ty, speed, dt){
    var p = catPos(), dx = tx - p.x, dy = ty - p.y, d = Math.hypot(dx, dy) || 1;
    var stop = nativeRest(dx / d, dy / d) + 8;
    return scriptedDrive(tx, ty, speed, dt, stop);
  }
  function lifeToyBall(){
    if (lifeToy === 'paper') return ballPaper;
    return ballYarn;
  }
  // Target used for approach / windup / chase / swat: the visible body point of flying toys, so the cat
  // starts aiming at the real swat location from the beginning and the paw never snaps at press time.
  function toyPoint(){
    if (lifeToy === 'bird' && bird) return birdScreen();
    if (lifeToy === 'butterfly' && flit) return flitScreen();
    var bl = lifeToyBall();
    return bl ? bl.center() : { x: frameX, y: frameY };
  }
  function toyVisualPoint(){ return toyPoint(); }
  function toyGroundPoint(){
    if (lifeToy === 'bird' && bird) return { x: bird.x, y: bird.y };
    if (lifeToy === 'butterfly' && flit) return { x: flit.x, y: flit.y };
    return toyPoint();
  }
  function ballCen(){ return toyPoint(); }
  function ballReach(){
    var p = catPos(), tp = toyPoint();
    var dx = tp.x - p.x, dy = tp.y - p.y, d = Math.hypot(dx, dy) || 1;
    return nativeRest(dx / d, dy / d);
  }
  function ballSpeed(){
    if (lifeToy === 'bird' || lifeToy === 'butterfly') return 0;
    var bl = lifeToyBall();
    return bl ? Math.hypot(bl.b.vx || 0, bl.b.vz || 0) : 0;
  }
  function preyStill(){
    if (lifeToy === 'bird') return !bird || bird.state === 'perch';
    if (lifeToy === 'butterfly') return !flit || flit.state === 'bask';
    return ballSpeed() < 42;
  }
  function facingDot(tx, ty){
    var dx = tx - frameX, dy = ty - frameY, d = Math.hypot(dx, dy) || 1;
    var fx = Math.sin(frameYaw), fy = Math.cos(frameYaw) * GROUND_DV, fl = Math.hypot(fx, fy) || 1;
    return (dx * fx + dy * fy) / (d * fl);
  }
  function closeCalm(tx, ty){
    return lifeFrameSpd < 48 && facingDot(tx, ty) > 0.80 && frameState !== 'run' && frameState !== 'wake';
  }
  function attnBound(raw){
    var l = enabledToys(), w = {}, out = {};
    if (!l.length) return out;
    if (l.length === 1) { out[l[0]] = 1; return out; }
    var sum = 0;
    for (var i = 0; i < l.length; i++) { w[l[i]] = Math.max(0.001, raw[l[i]] || 0); sum += w[l[i]]; }
    for (var j = 0; j < l.length; j++) w[l[j]] /= sum;
    for (var it = 0; it < 60; it++) {
      for (var a = 0; a < l.length; a++) { var ka = l[a]; if (w[ka] > 0.5) w[ka] = 0.5; else if (w[ka] < 0.1) w[ka] = 0.1; }
      var tot = 0; for (var b = 0; b < l.length; b++) tot += w[l[b]];
      var diff = 1 - tot;
      if (Math.abs(diff) < 1e-8) break;
      var room = 0;
      for (var c = 0; c < l.length; c++) { var kc = l[c]; room += diff > 0 ? Math.max(0, 0.5 - w[kc]) : Math.max(0, w[kc] - 0.1); }
      if (room < 1e-9) break;
      for (var d2 = 0; d2 < l.length; d2++) {
        var kd = l[d2];
        var cap = diff > 0 ? Math.max(0, 0.5 - w[kd]) : Math.max(0, w[kd] - 0.1);
        if (cap <= 0) continue;
        w[kd] += diff * (cap / room);
        w[kd] = Math.max(0.1, Math.min(0.5, w[kd]));
      }
    }
    return w;
  }
  function toyDistCat(k){
    var p = catPos(), tx = 400, ty = 400;
    if (k === 'bird' && bird) { tx = bird.x; ty = bird.y - bird.h - 8 * birdScale(); }
    else if (k === 'butterfly' && flit) { tx = flit.x; ty = flit.y - flit.h - 6 * flitScale(); }
    else { var bl = k === 'paper' ? ballPaper : ballYarn; if (bl) { var c = bl.center(); tx = c.x; ty = c.y; } }
    return Math.hypot(tx - p.x, ty - p.y);
  }
  function attnRecalc(){
    var l = enabledToys();
    if (!l.length) { attn = { yarn: 0, paper: 0, bird: 0, butterfly: 0 }; return; }
    if (!attnBase) attnInit(true);
    var raw = {}, sc = catScale();
    for (var i = 0; i < l.length; i++) {
      var k = l[i], dist = toyDistCat(k);
      var prox = 1 / (0.35 + dist / (260 * sc));
      raw[k] = (attnBase[k] || 0.6) * prox * (attnDecay[k] || 1);
    }
    var w = attnBound(raw);
    for (var j = 0; j < l.length; j++) attn[l[j]] = w[l[j]];
  }
  function attnInit(resetBase){
    var l = enabledToys();
    if (resetBase || !attnBase) {
      attnBase = { yarn: 0, paper: 0, bird: 0, butterfly: 0 };
      attnDecay = { yarn: 1, paper: 1, bird: 1, butterfly: 1 };
      for (var i = 0; i < l.length; i++) { attnBase[l[i]] = lrand(0.45, 1.0); attnDecay[l[i]] = lrand(0.62, 1.0); }
    }
    for (var j = 0; j < l.length; j++) if (!attnBase[l[j]]) { attnBase[l[j]] = lrand(0.45, 1.0); attnDecay[l[j]] = 1; }
    attnRecalc();
  }
  function attnTick(dt){
    if (!hasToy()) return;
    var l = enabledToys(); if (!l.length) return;
    if (!attnBase) attnInit(true);
    attnJitT -= dt;
    if (attnJitT <= 0) {
      attnJitT = lrand(3.4, 6.2);
      for (var i = 0; i < l.length; i++) { var k = l[i]; attnBase[k] = clampv(attnBase[k] + lrand(-0.08, 0.08), 0.3, 1.2); }
    }
    for (var j = 0; j < l.length; j++) {
      var k2 = l[j];
      if (k2 === attnFocus) attnDecay[k2] = Math.max(0.32, attnDecay[k2] - dt * 0.022);
      else attnDecay[k2] = Math.min(1, attnDecay[k2] + dt * 0.018);
    }
    attnRecalc();
  }
  function attnPick(){
    var l = enabledToys(); if (!l.length) { lifeToy = 'yarn'; return lifeToy; }
    if (l.length === 1) { lifeToy = l[0]; swatToy = lifeToy; attnFocus = lifeToy; return lifeToy; }
    attnRecalc();
    var total = 0; for (var i = 0; i < l.length; i++) total += Math.max(0, attn[l[i]] || 0);
    var r = rnd() * total, acc = 0, pick = l[l.length - 1];
    for (var j = 0; j < l.length; j++) { acc += attn[l[j]] || 0; if (r <= acc) { pick = l[j]; break; } }
    lifeToy = pick; swatToy = pick; attnFocus = pick;
    attnDecay[pick] = Math.min(attnDecay[pick], 0.82);
    nearSwats = 0; var c = ballCen(); swatAnchorX = c.x; swatAnchorY = c.y;
    return pick;
  }
  function pickLifeToy(preferDifferent){
    if (!enabledToys().length) { lifeToy = 'yarn'; return lifeToy; }
    if (!attnBase) attnInit(true);
    return attnPick();
  }
  function maybeSwitchToy(p){
    var l = enabledToys();
    if (l.length < 2) return false;
    if (rnd() >= p) return false;
    attnRecalc();
    var others = l.filter(function(k){ return k !== lifeToy; });
    var total = 0; for (var i = 0; i < others.length; i++) total += Math.max(0, attn[others[i]] || 0);
    if (total <= 0) return false;
    var r = rnd() * total, acc = 0, pick = others[others.length - 1];
    for (var j = 0; j < others.length; j++) { acc += attn[others[j]]; if (r <= acc) { pick = others[j]; break; } }
    lifeToy = pick; swatToy = pick; attnFocus = pick; attnDecay[pick] = Math.min(attnDecay[pick], 0.8);
    nearSwats = 0; var c = ballCen(); swatAnchorX = c.x; swatAnchorY = c.y;
    chaseOver = 0;
    ev('life:toy=' + pick);
    return true;
  }
  function exitLife(){
    if (lifeMode === 'off' || lifeMode === 'return') return;
    lifeMode = 'return'; hideHint = false; autoSwatAt = -9; returnNudged = false; swatPlan = null; swatResolve = null;
    if (TUNE && hasToy()) TUNE.sleepAfter = 1e9;
    ev('life:return');
  }
  function finishReturn(){
    lifeMode = 'off'; hideHint = false; lifeT = 0; autoSwatAt = -9; returnNudged = false; steerPivot = false; steerRingAng = null; swatPlan = null; swatResolve = null;
    vpInit = true; vpX = realX == null ? vpX : realX; vpY = realY == null ? vpY : realY;
    if (realX != null) rawMove(vpX, vpY);
    observeDur = lrand(LIFE.observeMin, LIFE.observeMax);
    idleT = 0; ev('life:arrived');
  }
  function enterLife(forceToy){
    if (!hasToy() || (YA && YA.on)) return;
    if (realX != null) { vpX = realX; vpY = realY; vpInit = true; }
    swatPlan = null; swatResolve = null;
    var p0 = catPos();
    lifeHomeX = p0.x; lifeHomeY = p0.y; lifeStuckT = 0; nearSwats = 0;
    if (forceToy && enabledToys().indexOf(forceToy) >= 0) { lifeToy = forceToy; swatToy = forceToy; attnFocus = forceToy; attnDecay[forceToy] = Math.min(attnDecay[forceToy], 0.75); }
    else pickLifeToy(false);
    var c0 = ballCen();
    swatAnchorX = c0.x; swatAnchorY = c0.y;
    lifeSit(1.0); steerPivot = false; steerRingAng = null;
    lifeMode = 'find'; hideHint = true; lifeT = 0; findDur = lrand(0.9, 1.8);
    playLeft = LS(lrand(LIFE.playMin, LIFE.playMax));
    swatSide = rnd() < 0.5 ? 0 : 1;
    ev('life:start');
  }
  function birdPreDodge(){
    if (!bird || bird.state !== 'perch') return false;
    birdStartFly(true);         // instant flush: white wings snap open and it is well clear before the paw lands
    bird.tuck = 0;
    spawnFeather(1 + (rnd() < 0.5 ? 1 : 0), true);
    ev('bird:dodge');
    return true;
  }
  function flitPreDodge(){
    if (!flit || flit.state === 'caught') return false;
    flitStartFlee();
    // burst away immediately (the normal flee steer ramps up smoothly and would still be under the paw at hit time)
    var K = flitScale(), sp = flit.speed * (0.95 + 0.25 * K) * 1.35;
    var dx = flit.tx - flit.x, dy = flit.ty - flit.y, dl = Math.hypot(dx, dy) || 1;
    flit.vx = dx / dl * sp; flit.vy = dy / dl * sp * 0.85; flit.vh = 150 * K;
    flit.h = Math.max(flit.h, 6 * K);
    ev('butterfly:dodge');
    return true;
  }
  function enterWindup(){
    // Freeze the aim point once and hold the hotspot still: chasing a still-moving toy during windup
    // previously dragged the cat sideways while its body was still turning (drift/sideways walk).
    var tp = toyPoint();
    windX = clampv(tp.x, 6, WW - 6); windY = clampv(tp.y, 6, WH - 6);
    windDrift = 0; swatToy = lifeToy; lifeSit(1.0);
    lifeMode = 'windup'; lifeT = 0; windT = lrand(0.22, 0.36);
    if (lifeToy === 'bird' || lifeToy === 'butterfly') {
      // Base catch chance + pity: after consecutive dodges the next pounce is increasingly likely to connect, so
      // the player reliably sees the struggle animation without every swat succeeding.
      var baseCp = lifeToy === 'bird' ? 0.42 : 0.30;
      var cp = Math.min(0.96, baseCp + swatDodgeStreak[lifeToy] * 0.22);
      var willCatch = swatDodgeStreak[lifeToy] >= 2 || rnd() < cp;   // after 2 dodges the 3rd pounce always connects
      if (willCatch) swatDodgeStreak[lifeToy] = 0;
      else swatDodgeStreak[lifeToy] = Math.min(2, swatDodgeStreak[lifeToy] + 1);
      // Non-catch: react to the cat's crouch early, not at the moment the paw lands.
      swatPlan = { toy: lifeToy, catchIt: willCatch, dodged: false, miss: false, dodgeAt: willCatch ? 1e9 : lrand(0.04, 0.09) };
    } else swatPlan = null;
    vpInit = true; vpX = windX; vpY = windY;
    rawMove(windX, windY);
    ev('life:windup');
  }
  function doSwat(){
    swatToy = lifeToy;
    if (swatPlan && swatPlan.toy === lifeToy) {
      if (!swatPlan.catchIt) { swatPlan.miss = true; swatPlan.dodged = true; ev('life:swat-miss:' + lifeToy); }
      swatResolve = { toy: lifeToy, catchIt: swatPlan.catchIt, miss: swatPlan.miss, expireAt: simT + 0.6 };
    } else swatResolve = null;
    playLeft = Math.max(playLeft, 0.9);   // finish the 0.17s paw swing even if play time just expired
    var px = windX, py = windY, p = catPos();
    var side = (swatSide++ % 2 === 0) ? 'left' : 'right';
    var d = Math.hypot(px - p.x, py - p.y) || 1;
    autoSwatAt = simT; lastSwatContact = false; vpInit = true; vpX = px; vpY = py;
    ctrl.press(side, px, py, synT());
    lifeSit(0.36);
    lifeMode = 'watch'; lifeT = 0; watchT = lrand(0.22, 0.55);
    ev('life:swat:' + side + ' bd=' + Math.round(d) + ' st=' + frameState);
  }
  function chooseAfter(list){
    var r = rnd();
    for (var i = 0; i < list.length; i++) { if (r < list[i][1]) return list[i][0]; r -= list[i][1]; }
    return list[list.length - 1][0];
  }
  function startChase(){ lifeSit(1.0); chaseOver = 0; chaseOverCD = 0; lifeMode = 'chase'; lifeT = 0; swatPlan = null; chaseStyle = null; chaseAggro = lrand(0.90, 1.10); ev('life:chase'); }
  function startProbe(){ lifeSit(0.36); swatPlan = null; lifeMode = 'probe'; lifeT = 0; probeT = lrand(0.35, 0.95); holdTowardToy(lastDt); ev('life:probe'); }
  function startGaze(){ lifeSit(0.36); swatPlan = null; lifeMode = 'gaze'; lifeT = 0; gazeT = lrand(2.2, 4.6); holdTowardToy(lastDt); ev('life:gaze'); }
  function holdTowardToy(dt){
    dt = dt || lastDt || 0.016;
    var tp = toyPoint();
    ringPointer(tp.x, tp.y, dt, 5.2, false);
  }
  function startStalk(){
    lifeSit(0.6); swatPlan = null;
    lifeMode = 'stalk'; lifeT = 0; stalkDur = lrand(1.1, 2.9);
    holdTowardToy(lastDt);
    ev('life:stalk');
  }
  function startPause(){
    lifeSit(0.36); swatPlan = null;
    lifeMode = 'pause'; lifeT = 0; pauseT = lrand(0.7, 2.4);
    // keep the hotspot where it is: the cat settles in place and idles/sits
    ev('life:pause');
  }
  function startWander(){
    lifeSit(1.0); swatPlan = null;
    lifeMode = 'wander'; lifeT = 0; wanderLegs = 1 + (rnd() < 0.4 ? 1 : 0);
    pickWanderPoint(); ev('life:wander');
  }
  function startWanderFar(){
    lifeSit(1.0); swatPlan = null;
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
    lifeSit(1.0);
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
  function pickStrollPoint(){
    var p = catPos(), m = 110;
    for (var k = 0; k < 12; k++) {
      var a = rnd() * TAU, d = lrand(130, 320);
      var tx = clampv(p.x + Math.cos(a) * d, m, Math.max(m + 1, WW - m));
      var ty = clampv(p.y + Math.sin(a) * d, m, Math.max(m + 1, WH - m));
      if (Math.hypot(tx - p.x, ty - p.y) > 100 || k === 11) { destX = tx; destY = ty; return; }
    }
  }
  function beginStroll(){
    hideHint = true; swatPlan = null;
    if (frameState === 'sleep' || frameState === 'lieDown' || frameState === 'wake' || frameState === 'sit') {
      var p = catPos(), dx = vpX - p.x, dy = vpY - p.y, dl = Math.hypot(dx, dy), ux, uy;
      if (dl > 6) { ux = dx / dl; uy = dy / dl; }
      else { ux = Math.sin(frameYaw); uy = Math.cos(frameYaw) * GROUND_DV; var ul = Math.hypot(ux, uy) || 1; ux /= ul; uy /= ul; }
      rawMove(clampv(vpX + ux * 28, 8, WW - 8), clampv(vpY + uy * 28, 8, WH - 8));
      lifeMode = 'strollwake'; lifeT = 0; ev('life:stroll-wake'); return;
    }
    lifeMode = 'stroll'; lifeT = 0; wanderLegs = 1 + (rnd() < 0.6 ? 1 : 0);
    var p2 = catPos(); lifeHomeX = p2.x; lifeHomeY = p2.y;
    pickStrollPoint(); ev('life:stroll');
  }
  function startSleepRoutine(){
    lifeSit(0.32);
    lifeMode = 'tosleep'; lifeT = 0;
    // the hotspot stays at the chosen spot; the settled cat sits, then lies down & sleeps natively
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
    // Nudge the hotspot ~28px outward along the current cat->hotspot line (i.e. the cat's facing direction):
    // that crosses the controller's fast-wake threshold while keeping the brief wake-up lurch aligned with the
    // cat's body instead of dragging a sleeping pose sideways.
    lifeSit(1.0);
    var p = catPos(), dx = vpX - p.x, dy = vpY - p.y, dl = Math.hypot(dx, dy);
    var ux, uy;
    if (dl > 6) { ux = dx / dl; uy = dy / dl; }
    else { ux = Math.sin(frameYaw); uy = Math.cos(frameYaw) * GROUND_DV; var ul = Math.hypot(ux, uy) || 1; ux /= ul; uy /= ul; }
    rawMove(clampv(vpX + ux * 28, 8, WW - 8), clampv(vpY + uy * 28, 8, WH - 8));
    lifeMode = 'waking'; lifeT = 0; ev('life:wake');
  }
  function beginWakePlay(){
    if (disturbToy && enabledToys().indexOf(disturbToy) >= 0) { lifeToy = disturbToy; swatToy = disturbToy; attnFocus = disturbToy; disturbToy = null; ev('life:toy=' + lifeToy); }
    else if (enabledToys().length > 1 && rnd() < 0.6) { pickLifeToy(true); ev('life:toy=' + lifeToy); }
    lifeMode = 'find'; lifeT = 0; findDur = lrand(0.8, 1.5);
    playLeft = LS(lrand(LIFE.wakePlayMin, LIFE.wakePlayMax));
    ev('life:wakeplay');
  }
  function bdToToy(){ var p = catPos(), tp = toyPoint(); return Math.hypot(tp.x - p.x, tp.y - p.y); }
  function nearFlyToy(radius){
    var p = catPos(); var best = null, bd0 = 1e9;
    if (toyFlags.bird && bird && bird.state !== 'caught') { var d1 = Math.hypot(bird.x - p.x, bird.y - p.y); if (d1 < radius && d1 < bd0) { bd0 = d1; best = 'bird'; } }
    if (toyFlags.butterfly && flit && flit.state !== 'caught') { var d2 = Math.hypot(flit.x - p.x, flit.y - p.y); if (d2 < radius && d2 < bd0) { bd0 = d2; best = 'butterfly'; } }
    return best;
  }
  function lifeTick(dt){
    lastDt = dt;
    if (lastLifeFX == null) lifeFrameSpd = 0;
    else lifeFrameSpd = Math.hypot(frameX - lastLifeFX, frameY - lastLifeFY) / Math.max(dt, 0.001);
    lastLifeFX = frameX; lastLifeFY = frameY;
    if (disturbCD > 0) disturbCD -= dt;
    attnTick(dt);
    if (TUNE && TUNE0) {
      // During autonomous play/gaze/windup keep the controller focused on the toy; disable its 0.5s idle
      // look-around (which otherwise turns the seated cat's body away and makes it shuffle sideways).
      TUNE.faceAfter = (lifeMode === 'off' || lifeMode === 'return' || lifeMode === 'find') ? TUNE0.faceAfter : 1e9;
      // Scripted steering keeps the hotspot collinear with the heading itself; the controller's stand-off
      // "back" correction and pointer-velocity lead would otherwise skid the root sideways when turning.
      var scriptedLife = lifeMode !== 'off';
      if (TUNE0.back != null) TUNE.back = scriptedLife ? 0 : TUNE0.back;
      if (TUNE0.lead) TUNE.lead = scriptedLife ? [0, 0] : TUNE0.lead;
      TUNE.sitAfter = scriptedLife ? 1e9 : (hasToy() ? 1.0 : TUNE0.sitAfter);
      TUNE.sleepAfter = scriptedLife ? 1e9 : (hasToy() ? 1e9 : TUNE0.sleepAfter);
    }
    if (swatResolve && simT > swatResolve.expireAt + 0.6) { swatResolve = null; }
    if (lifeMode === 'off') {
      idleT += dt;
      if (!(YA && YA.on)) {
        if (disturbCD <= 0 && idleT > LS(observeDur) * 0.55) {
          var nearT = nearFlyToy(150 * catScale());
          if (nearT && rnd() < dt * 0.22) { disturbToy = nearT; disturbCD = 14; idleT = 0; enterLife(nearT); ev('life:disturb=' + nearT); return; }
        }
        if (idleT >= LS(observeDur)) { if (hasToy()) enterLife(); else beginStroll(); }
      }
      return;
    }
    if ((lifeToy === 'bird' && bird && bird.state === 'caught') || (lifeToy === 'butterfly' && flit && flit.state === 'caught')) return;
    lifeT += dt;
    var p = catPos(), tp = toyPoint();
    var inPlay = (lifeMode === 'find' || lifeMode === 'approach' || lifeMode === 'windup' || lifeMode === 'watch' || lifeMode === 'chase' || lifeMode === 'stalk' || lifeMode === 'wander' || lifeMode === 'pause' || lifeMode === 'probe' || lifeMode === 'gaze');
    if (inPlay) {
      if (lifeMode !== 'gaze') playLeft -= dt;
      // Only give up when an approach/chase is genuinely stuck near home — not while the cat is actively
      // playing with a toy that happens to sit close to its starting spot.
      if (lifeMode !== 'find' && (lifeMode === 'approach' || lifeMode === 'chase') && lifeFrameSpd < 6 && Math.hypot(p.x - lifeHomeX, p.y - lifeHomeY) < 190) {
        lifeStuckT += dt;
        if (lifeStuckT > LS(30)) { ev('life:leave'); goTired(); return; }
      } else lifeStuckT = 0;
      if (playLeft <= 0 && !(autoSwatAt >= 0 && simT - autoSwatAt < 0.9) && lifeMode !== 'windup' && lifeMode !== 'gaze' && lifeMode !== 'probe') {
        if ((lifeToy === 'bird' || lifeToy === 'butterfly') && bdToToy() < 760 * catScale()) { startGaze(); return; }
        if (rnd() < 0.25) { startWander(); playLeft = LS(16 + rnd() * 12); return; }
        goTired(); return;
      }
    }
    var bx = tp.x - p.x, by = tp.y - p.y, bd = Math.hypot(bx, by) || 1, bux = bx / bd, buy = by / bd;
    var rest = nativeRest(bux, buy);
    switch (lifeMode) {
      case 'find':
        // spot the toy from where we sit (hotspot untouched -> stays put)
        if (lifeT >= findDur) { lifeMode = 'approach'; lifeT = 0; }
        break;
      case 'approach':
        lifeSit(1.0);
        if (bd <= rest + 14) {
          if (!preyStill()) { startChase(); break; }
          if (closeCalm(tp.x, tp.y)) { enterWindup(); break; }
          ringPointer(tp.x, tp.y, dt);
          break;
        }
        if ((lifeToy === 'bird' || lifeToy === 'butterfly') && bd > 250 * catScale()) { startChase(); break; }
        steerTo(tp.x, tp.y, LIFE.walkV, dt);
        break;
      case 'windup': {
        var wbx = windX - p.x, wby = windY - p.y, wbd = Math.hypot(wbx, wby) || 1, wux = wbx / wbd, wuy = wby / wbd;
        var wrest = nativeRest(wux, wuy);
        var nowTp = toyPoint(), drift = Math.hypot(nowTp.x - windX, nowTp.y - windY);
        var bv = ballSpeed(), swR = wrest + (lifeToy === 'butterfly' ? 44 : 28);
        var plan = swatPlan && swatPlan.toy === lifeToy ? swatPlan : null;
        // Non-catch outcome: the prey notices the crouch/swing a moment BEFORE the paw lands and really dodges;
        // the committed paw then swats the frozen empty spot and toyHit ignores it.
        if (plan && !plan.catchIt && !plan.dodged && lifeT >= plan.dodgeAt) {
          plan.dodged = true;
          var dodged = lifeToy === 'bird' ? birdPreDodge() : flitPreDodge();
          ev('life:pre-dodge:' + lifeToy + (dodged ? '' : ':none'));
        }
        var ballFast = (lifeToy !== 'bird' && lifeToy !== 'butterfly') && (bv > 65);
        var abort = plan && !plan.catchIt && plan.dodged ? (wbd > wrest + 96) : (drift > 22 || ballFast || wbd > wrest + 96);
        if (abort) { swatPlan = null; lifeMode = 'chase'; lifeT = 0; chaseOver = 0; break; }
        // keep the frozen hotspot still AND feed pointerMove every frame (zero velocity sample)
        windX = clampv(windX, 6, WW - 6); windY = clampv(windY, 6, WH - 6);
        ringPointer(windX, windY, dt);
        var calm = lifeFrameSpd < 42 && facingDot(windX, windY) > 0.78 && frameState !== 'run';
        if (wbd <= swR) {
          if (lifeT >= windT && calm && bv < 55) { doSwat(); break; }
          if (lifeT > Math.max(windT + 0.15, 0.44)) { swatPlan = null; lifeMode = 'chase'; lifeT = 0; chaseOver = 0; break; }
        } else if (lifeT > Math.max(windT + 0.15, 0.44)) {
          swatPlan = null; lifeMode = 'chase'; lifeT = 0; chaseOver = 0;
        }
        break;
      }
      case 'watch':
        if (autoSwatAt >= 0 && simT - autoSwatAt < 1.25) break;
        autoSwatAt = -1;
        if (lifeT >= watchT) {
          var cen2 = toyPoint();
          if (Math.hypot(cen2.x - swatAnchorX, cen2.y - swatAnchorY) < 190) nearSwats++; else { swatAnchorX = cen2.x; swatAnchorY = cen2.y; nearSwats = 0; }
          if (nearSwats >= 2) { nearSwats = 0; swatAnchorX = cen2.x; swatAnchorY = cen2.y; startWanderFar(); break; }
          var preyMoving = lifeToy === 'bird' ? (bird && bird.state !== 'perch' && bird.state !== 'caught') : lifeToy === 'butterfly' ? (flit && flit.state !== 'bask' && flit.state !== 'caught') : ballSpeed() > 80;
          if (!lastSwatContact && preyMoving && rnd() < 0.86) { startChase(); break; }
          if (preyMoving && rnd() < 0.62) { startChase(); break; }
          if (maybeSwitchToy(0.06)) { startChase(); break; }
          var w = chooseAfter([['chase', 0.55], ['stalk', 0.14], ['probe', 0.08], ['wander', 0.13], ['pause', 0.10]]);
          if (w === 'chase') startChase(); else if (w === 'stalk') startStalk(); else if (w === 'probe') startProbe(); else if (w === 'wander') startWander(); else startPause();
        }
        break;
      case 'probe':
        holdTowardToy(dt);
        if (lifeT >= probeT) startChase();
        break;
      case 'gaze':
        holdTowardToy(dt);
        if (lifeT >= gazeT) goTired();
        break;
      case 'chase': {
        var chaseSpd = LIFE.runV * 0.90 * chaseAggro;
        var stillPrey = preyStill();
        if (!stillPrey) chaseStyle = null;
        else if (chaseStyle === null) { chaseStyle = rnd() < 0.62 ? 'stalk' : 'rush'; ev('life:chase-style=' + chaseStyle); }
        if (stillPrey && bd <= rest + 12) {
          if (closeCalm(tp.x, tp.y)) { enterWindup(); break; }
          // stationary target: turn in place instead of dragging the root toward an off-axis hotspot
          ringPointer(tp.x, tp.y, dt);
          break;
        }
        // Run when chasing. A moving prey is pursued at run speed and only eased near the catch; a still prey
        // gets one of two approaches picked per chase: 'rush' (full run in, prey flushes early) or 'stalk'
        // (ease down early to a slow creep so a careful pounce is possible). Avoids the old fixed slow-in and swat.
        var cs = catScale();
        var ease;
        if (!stillPrey) ease = clampv((bd - rest) / (95 * cs), 0.72, 1);
        else if (chaseStyle === 'stalk') ease = clampv((bd - rest) / (260 * cs), 0.22, 1);
        else ease = clampv((bd - rest) / (55 * cs), 0.45, 1);
        steerTo(tp.x, tp.y, chaseSpd * ease, dt);
        if (bd > 520 * catScale() && lifeT > 4.0 && enabledToys().length > 1) {
          attnSwitchT -= dt;
          if (attnSwitchT <= 0) { attnSwitchT = 2.2; if (maybeSwitchToy(0.10)) { startChase(); break; } }
        }
        if (bd > 620 * catScale() && lifeT > 7) startStalk();
        break;
      }
      case 'stalk':
        if (bd > rest + 55) steerTo(tp.x, tp.y, LIFE.slowV, dt); else holdTowardToy(dt);
        if (lifeT >= stalkDur) {
          if (nearSwats >= 2) { nearSwats = 0; var cs = toyPoint(); swatAnchorX = cs.x; swatAnchorY = cs.y; startWanderFar(); break; }
          if (maybeSwitchToy(0.05)) { startChase(); break; }
          var w2 = chooseAfter([['chase', 0.62], ['probe', 0.08], ['wander', 0.18], ['pause', 0.12]]);
          if (w2 === 'chase') startChase(); else if (w2 === 'probe') startProbe(); else if (w2 === 'wander') startWander(); else startPause();
        }
        break;
      case 'strollwake':
        if (frameState === 'idle' || frameState === 'walk' || frameState === 'sit') {
          lifeMode = 'stroll'; lifeT = 0; wanderLegs = 1 + (rnd() < 0.6 ? 1 : 0);
          var pw = catPos(); lifeHomeX = pw.x; lifeHomeY = pw.y;
          pickStrollPoint(); ev('life:stroll');
        } else if (lifeT > 5) {
          lifeMode = 'stroll'; lifeT = 0; wanderLegs = 1; pickStrollPoint(); ev('life:stroll');
        }
        break;
      case 'stroll':
        {
          var sArr = steerTo(destX, destY, LIFE.slowV, dt);
          if (sArr) {
            if (wanderLegs > 1) { wanderLegs--; pickStrollPoint(); lifeT = 0; break; }
            lifeMode = 'strollpause'; lifeT = 0; pauseT = lrand(0.8, 2.2);
          } else if (lifeT > 12) { lifeMode = 'strollpause'; lifeT = 0; pauseT = lrand(0.8, 2.2); }
        }
        break;
      case 'strollpause':
        if (lifeT >= pauseT) {
          if (hasToy()) enterLife(); else beginStroll();
        }
        break;
      case 'wander':
        {
          var wdx = destX - p.x, wdy = destY - p.y, wd = Math.hypot(wdx, wdy) || 1;
          var wr = nativeRest(wdx / wd, wdy / wd);
          var wArr = steerTo(destX, destY, LIFE.slowV, dt);
          if (wArr && wd <= wr + 16) {
            if (wanderLegs > 1) { wanderLegs--; pickWanderPoint(); break; }
            startPause(); break;
          }
          if (lifeT > 18) startPause();
        }
        break;
      case 'pause':
        if (lifeT >= pauseT) {
          if (nearSwats >= 2) { nearSwats = 0; var cp = toyPoint(); swatAnchorX = cp.x; swatAnchorY = cp.y; startWanderFar(); break; }
          if (maybeSwitchToy(0.07)) { startChase(); break; }
          var w3 = chooseAfter([['chase', 0.56], ['stalk', 0.16], ['probe', 0.06], ['wander', 0.12], ['pause', 0.10]]);
          if (w3 === 'chase') startChase(); else if (w3 === 'stalk') startStalk(); else if (w3 === 'wander') startWander(); else startPause();
        }
        break;
      case 'tired':
        {
          var tdx = destX - p.x, tdy = destY - p.y, td = Math.hypot(tdx, tdy) || 1;
          var tr = nativeRest(tdx / td, tdy / td);
          var tArr = steerTo(destX, destY, LIFE.slowV, dt);
          if (tArr && td <= tr + 16) { startSleepRoutine(); break; }
        }
        break;
      case 'tosleep':
        if (frameState === 'sleep') { enterSleep(); break; }
        if (frameState === 'lieDown') { if (TUNE && hasToy()) TUNE.sleepAfter = 1e9; break; }
        if (lifeT > 11) { enterSleep(); ev('life:sleep-fb'); }
        break;
      case 'sleep':
        if (disturbCD <= 0) {
          var nf = nearFlyToy(165 * catScale());
          if (nf && rnd() < dt * 0.42) { disturbToy = nf; disturbCD = 16; ev('life:disturb=' + nf); wakeForPlay(); break; }
        }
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
        // Wake in place first: while the cat is asleep/lieDown/waking, a fast-gliding hotspot used to drag the
        // lying wake pose sideways across the desktop. Keep the hotspot still (small wake nudge) until awake.
        if (frameState === 'sleep' || frameState === 'lieDown' || frameState === 'wake') {
          if (!returnNudged && (frameState === 'sleep' || frameState === 'lieDown')) {
            returnNudged = true;
            var pdx = vpX - p.x, pdy = vpY - p.y, pdl = Math.hypot(pdx, pdy), nux, nuy;
            if (pdl > 6) { nux = pdx / pdl; nuy = pdy / pdl; }
            else { nux = Math.sin(frameYaw); nuy = Math.cos(frameYaw) * GROUND_DV; var nul = Math.hypot(nux, nuy) || 1; nux /= nul; nuy /= nul; }
            rawMove(clampv(vpX + nux * 28, 6, WW - 6), clampv(vpY + nuy * 28, 6, WH - 6));
          }
          break;
        }
        // Once awake, glide the hotspot back at normal run pace so the cat faces its travel direction.
        var rArr = steerTo(realX, realY, LIFE.runV * 1.0, dt);
        var rdx = realX - p.x, rdy = realY - p.y, rd = Math.hypot(rdx, rdy) || 1;
        var rrest = nativeRest(rdx / rd, rdy / rd);
        if (rArr && rd <= rrest + 18) { finishReturn(); break; }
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
    attnInit(true);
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
      attnInit(true);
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
    lifeTick(dt);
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
      if (toyFlags.bird && bird) {
        // Tight sprite+shadow bounds: keeps 2x supersampling cheap even while 4 toys run at 60fps.
        var bsc = birdScreen(), bK = birdScale(), bW = Math.ceil(120 * bK);
        var bTop = Math.ceil(36 * bK), bBot = Math.ceil(Math.max(36 * bK, bird.h < 90 * bK ? bird.h + 22 * bK : 22 * bK));
        var bH = Math.ceil((bTop + bBot) / 32) * 32;
        items.push({ kind: 'bird', inFront: (bird.h > 6 || bird.y > fr.y), cx: bsc.x, cy: bsc.y, x0: Math.round(bsc.x - bW * 0.5), y0: Math.round(bsc.y - bTop), w: bW, h: bH });
      }
      if (toyFlags.butterfly && flit) {
        var fsc = flitScreen(), fK = flitScale(), fKf = fK * flit.size, fW = Math.ceil(80 * fKf);
        var fTop = Math.ceil(34 * fKf), fBot = Math.ceil(Math.max(34 * fKf, flit.h + 22 * fKf));
        var fH = Math.ceil((fTop + fBot) / 32) * 32;
        items.push({ kind: 'butterfly', inFront: (flit.h > 8 || flit.y > fr.y), cx: fsc.x, cy: fsc.y, x0: Math.round(fsc.x - fW * 0.5), y0: Math.round(fsc.y - fTop), w: fW, h: fH });
      }
      ballSink.reset();
      var groups = [];
      for (var it = 0; it < items.length; it++) {
        var item = items[it];
        var bx0 = item.x0 != null ? item.x0 : Math.round(item.cx - item.win * 0.5);
        var by0 = item.y0 != null ? item.y0 : Math.round(item.cy - item.win * 0.5);
        var iw = item.w != null ? item.w : item.win, ih = item.h != null ? item.h : item.win;
        var op0 = ballSink.count();
        ctxB.save();
        ctxB.translate(-bx0, -by0);
        drawToyKind(ctxB, item.kind);
        ctxB.restore();
        var op1 = ballSink.count();
        groups.push('toy,' + bx0 + ',' + by0 + ',' + iw + ',' + ih + ',' + (item.inFront ? 1 : 0) + ',' + (op1 - op0) + ',' + op0 + ',' + item.kind);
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

  // =================== alive 3D songbird (multi-joint rig: neck/head/tilt/jaw, 3-segment wings, fanned tail, legs) ===================
  function resetBird(place){
    var bx = place ? place.x : clampv(WW * 0.76, 120, Math.max(121, WW - 120));
    var by = place ? place.y : clampv(WH * 0.72, 140, Math.max(141, WH - 140));
    if (place && place.z != null) by = place.z * VA;
    bird = {
      x: bx, y: by, h: 0, state: 'perch', t: 0, flyT: 0, flyDur: 1,
      sx: bx, sy: by, sh: 0, tx: bx, ty: by, flyMaxH: 60, curve: 1, wob: 20, wobPh: 0,
      react: lrand(0.12, 0.28), escape: false, autoTakeoff: false, chainLeft: 0, nextFlyT: lrand(10, 22),
      dir: rnd() < .5 ? -1 : 1, yaw: 0, yawT: 0, prevYawT: 0, pitch: 0, roll: 0, flapA: 0.1, turnV: 0,
      flap: 0.06, flapPhase: 0, fold: 1, glide: 1,
      peck: 0, peckT: lrand(0.5, 1.8), peckRepeat: 0, hopT: 0, hopDur: 0.22, hopSX: bx, hopSY: by, hopTX: bx, hopTY: by,
      hopLeft: 0, hopGapT: 0, hopYaw: 0, hopPauseT: lrand(0.5, 1.5),
      lookT: lrand(1.0, 2.8), look: 0, lookTarget: 0, stepT: lrand(1.6, 3.6), stepPh: 0, stepAmt: 0,
      neck: 0.08, neckTarget: 0.08, neckT: lrand(1.2, 2.6),
      tilt: 0, tiltTarget: 0, tiltT: lrand(1.4, 3.2),
      jaw: 0.04, jawT: lrand(1.6, 4.2), chirp: 0,
      ruffle: 0, ruffleV: 0, ruffleT: lrand(4.2, 8.0),
      sweep: 0, tailWag: 0, tuck: 0,
      blinkT: lrand(1.5, 4.5), blink: 0, tail: 0, tailFan: 0.3, crest: 0,
      struggleT: 0, struggleDur: 1.4, nextFeather: 0, feathers: [],
      prevX: bx, prevY: by
    };
    if (place && place.h != null) bird.h = place.h;
    var baseYaw = rnd() < .5 ? 0 : Math.PI;
    bird.yaw = baseYaw + lrand(-0.75, 0.75);
    bird.yawT = bird.yaw; bird.prevYawT = bird.yaw;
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
  function birdScare(fromAuto){
    if (!bird || bird.state !== 'perch') return;
    bird.state = 'takeoff'; bird.t = 0; bird.react = fromAuto ? lrand(0.16, 0.32) : lrand(0.10, 0.26);
    bird.hopT = 0; bird.hopLeft = 0; bird.hopGapT = 0; bird.peck = 0; bird.glide = 1; bird.fold = 0.94; bird.flap = 0.3; bird.flapPhase = 0; bird.flapA = 0.32; bird.pitch = 0; bird.roll = 0;
    bird.autoTakeoff = !!fromAuto; bird.ruffleV = 0; bird.ruffle = 0; bird.chirp = 0;
    if (fromAuto) bird.nextFlyT = 999; else { bird.chainLeft = 0; bird.nextFlyT = lrand(8, 18); }
    ev(fromAuto ? 'bird:takeoff' : 'bird:flush');
  }
  function birdStartFly(escape){
    var K = birdScale(), auto = !escape && !!bird.autoTakeoff;
    var sx = bird.x, sy = bird.y, sh = Math.max(0, bird.h);
    var best = null, bestScore = -1e9;
    for (var k = 0; k < 24; k++) {
      var tx = lrand(64, Math.max(65, WW - 64)), ty = lrand(Math.min(150, Math.max(151, WH - 90)), Math.max(Math.min(152, WH - 89), WH - 64));
      var ds = Math.hypot(tx - sx, ty - sy);
      var dcat = Math.hypot(tx - frameX, ty - frameY);
      if (ds < (escape ? 230 : 155) * K || ds > (escape ? 840 : 660) * K) continue;
      var score;
      if (escape) score = dcat * 1.15 + rnd() * 120;
      else if (auto) score = dcat * 0.28 + rnd() * 260;
      else score = dcat * 0.85 + rnd() * 120;
      if (score > bestScore) { bestScore = score; best = { x: tx, y: ty }; }
    }
    if (!best) {
      var side = sx > WW * 0.5 ? -1 : 1;
      best = { x: clampv(sx + side * lrand(180, 380) * K, 80, Math.max(81, WW - 80)), y: clampv(sy + lrand(-120, 120), 130, Math.max(131, WH - 80)) };
    }
    bird.sx = sx; bird.sy = sy; bird.sh = sh; bird.tx = best.x; bird.ty = best.y;
    var gd = Math.hypot(best.x - sx, best.y - sy);
    var spd = escape ? lrand(520, 700) : (auto ? lrand(310, 450) : lrand(270, 420));
    bird.state = 'fly'; bird.t = 0; bird.flyT = 0; bird.escape = !!escape;
    bird.autoTakeoff = auto;
    bird.flyDur = Math.min(2.5, Math.max(0.62, gd / (spd * K)));
    bird.flyMaxH = (escape ? lrand(96, 150) : lrand(62, 118)) * K;
    bird.curve = (rnd() < .5 ? -1 : 1) * lrand(0.5, 1.35);
    bird.wob = lrand(18, 48) * K; bird.wobPh = rnd() * TAU;
    bird.glide = 1; bird.fold = 1; bird.flapPhase = 0; bird.pitch = 0; bird.roll = 0; bird.sweep = 0.08; bird.tailWag = 0; bird.tuck = 0.8;
    bird.look = 0; bird.peck = 0; bird.chirp = 0; bird.ruffleV = 0; bird.jaw = 0.04;
    bird.dir = best.x < sx ? -1 : 1;
    bird.yawT = Math.atan2((best.y - sy) / VA, best.x - sx);
    bird.prevYawT = bird.yawT;
    bird.tailFan = 0.92; bird.crest = -0.2;
    ev(escape ? 'bird:escape' : 'bird:fly');
  }
  function birdCatch(){
    if (!bird || bird.state === 'caught') return;
    bird.state = 'caught'; bird.t = 0; bird.struggleT = 0; bird.struggleDur = lrand(1.15, 1.8);
    bird.nextFeather = 0; bird.feathers.length = 0; bird.caughtFromX = bird.x; bird.caughtFromY = bird.y; bird.caughtFromH = bird.h; bird.pitch = 0; bird.fold = 0; bird.tailFan = 1;
    bird.autoTakeoff = false; bird.chainLeft = 0; bird.ruffleV = 0;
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
      if (dd < catchR && rnd() < 0.28) { birdCatch(); lastSwatContact = true; return; }
      if (dd < catchR + 46 * K) { spawnFeather(1 + Math.floor(rnd() * 2), true); lastSwatContact = true; ev('bird:dodge'); birdScare(false); }
      return;
    }
    if (bird.state === 'takeoff' || bird.state === 'fly') {
      var early = (bird.state === 'takeoff' && bird.t < 0.13) || (bird.state === 'fly' && bird.flyT < 0.20);
      if (dd < catchR && early && rnd() < 0.28) { birdCatch(); lastSwatContact = true; return; }
      if (dd < 66 * K && rnd() < 0.12) { birdCatch(); lastSwatContact = true; return; }
      if (dd < catchR + 34 * K) {
        spawnFeather(2 + Math.floor(rnd() * 3), true);
        lastSwatContact = true;
        ev('bird:dodge');
        if (bird.state === 'takeoff') { bird.h = Math.max(bird.h, 6 * K); birdStartFly(true); }
        else { bird.escape = true; }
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
    bird.prevX = bird.x;
    if (bird.state === 'perch') {
      var keepForSwat = !!(swatPlan && swatPlan.toy === 'bird' && swatPlan.catchIt && (lifeMode === 'windup' || lifeMode === 'watch'));
      if (keepForSwat) { bird.hopT = 0; bird.hopLeft = 0; bird.hopGapT = 0; bird.h = 0; bird.stepAmt = 0; bird.nextFlyT = Math.max(bird.nextFlyT, 0.9); }
      bird.peckT -= dt; bird.lookT -= dt; bird.nextFlyT -= dt;
      bird.ruffleT -= dt; bird.neckT -= dt; bird.tiltT -= dt; bird.jawT -= dt;
      var hopP = 0, moving = false;
      if (bird.hopT > 0) {
        bird.hopT -= dt; moving = true;
        hopP = Math.min(1, 1 - Math.max(0, bird.hopT) / Math.max(0.05, bird.hopDur));
        var hs = hopP * hopP * (3 - 2 * hopP);
        // both feet push off together along a short arc
        bird.x = bird.hopSX + (bird.hopTX - bird.hopSX) * hs;
        bird.y = bird.hopSY + (bird.hopTY - bird.hopSY) * hs;
        bird.h = Math.sin(hopP * Math.PI) * 4.0 * K;
        if (bird.hopT <= 0) {
          bird.x = bird.hopTX; bird.y = bird.hopTY; bird.h = 0; hopP = 0; moving = false;
          if (bird.hopLeft > 0) bird.hopGapT = lrand(0.07, 0.14);
          else bird.hopPauseT = lrand(0.8, 2.0);
        }
      } else bird.h = 0;
      if (!moving && bird.hopLeft <= 0) bird.hopPauseT -= dt;
      if (bird.peck > 0) {
        bird.peck = Math.max(0, bird.peck - dt * 3.3);
        if (bird.peck <= 0 && bird.peckRepeat > 0) { bird.peckRepeat--; bird.peck = 1; }
      }
      if (bird.peckT <= 0 && !moving && bird.peck <= 0) {
        bird.peckT = lrand(2.6, 6.0); bird.peck = 1; bird.peckRepeat = rnd() < 0.4 ? 1 : 0;
      }
      if (bird.lookT <= 0) {
        bird.lookT = lrand(2.0, 5.2); bird.lookTarget = (rnd() - 0.5) * 2;
        if (!moving && bird.hopLeft <= 0 && rnd() < 0.5) {
          if (rnd() < 0.8) {
            if (rnd() < .5) bird.yawT = lrand(-0.15, 0.75);
            else bird.yawT = Math.PI + lrand(-0.75, 0.15);
          } else bird.yawT = rnd() * TAU - Math.PI;
          bird.dir = Math.cos(bird.yawT) >= 0 ? 1 : -1;
        }
      }
      if (bird.neckT <= 0) { bird.neckT = lrand(2.6, 5.4); bird.neckTarget = rnd() < 0.25 ? lrand(0.18, 0.40) : lrand(-0.04, 0.10); }
      if (bird.tiltT <= 0) { bird.tiltT = lrand(1.8, 4.0); bird.tiltTarget = rnd() < 0.65 ? lrand(-0.34, 0.34) : lrand(-0.08, 0.08); }
      if (bird.jawT <= 0) { bird.jawT = lrand(2.2, 5.6); bird.chirp = 1; }
      if (bird.chirp > 0) bird.chirp = Math.max(0, bird.chirp - dt * 3.6);
      if (bird.ruffleT <= 0 && !moving) { bird.ruffleT = lrand(4.2, 8.0); bird.ruffleV = 1; }
      if (bird.ruffleV > 0) bird.ruffleV = Math.max(0, bird.ruffleV - dt / 0.62);
      var rEnv = bird.ruffleV > 0 ? Math.sin((1 - bird.ruffleV) * Math.PI) : 0;
      bird.ruffle = rEnv;
      bird.jaw += ((bird.chirp > 0 ? Math.sin((1 - bird.chirp) * Math.PI) * 0.95 : 0.05) - bird.jaw) * Math.min(1, dt * 20);
      bird.look += (bird.lookTarget - bird.look) * Math.min(1, dt * 3.8);
      bird.neck += (bird.neckTarget - bird.neck) * Math.min(1, dt * 3.2);
      bird.tilt += (bird.tiltTarget - bird.tilt) * Math.min(1, dt * 5);
      bird.yaw += normAngle(bird.yawT - bird.yaw) * Math.min(1, dt * (moving ? 8.0 : 5.0));
      // Birds hop in short bursts (2-5 quick hops with both feet together), then pause/look/peck; never a walk cycle.
      if (!keepForSwat && !moving) {
        if (bird.hopGapT > 0) bird.hopGapT -= dt;
        if (bird.hopGapT <= 0 && bird.hopLeft > 0) {
          var nAng = bird.hopYaw + lrand(-0.16, 0.16);
          var nLen = lrand(11, 23) * K;
          var nx2 = bird.x + Math.cos(nAng) * nLen, ny2 = bird.y + Math.sin(nAng) * nLen * VA;
          if (nx2 < 54 || nx2 > WW - 54 || ny2 < 110 || ny2 > WH - 56) {
            bird.hopLeft = 0; bird.hopPauseT = lrand(0.5, 1.1);
          } else {
            bird.hopSX = bird.x; bird.hopSY = bird.y; bird.hopTX = nx2; bird.hopTY = ny2;
            bird.hopT = bird.hopDur = lrand(0.18, 0.26);
            bird.hopYaw = nAng;
            bird.yawT = Math.atan2((ny2 - bird.y) / VA, nx2 - bird.x);
            bird.dir = Math.cos(bird.yawT) >= 0 ? 1 : -1;
            bird.hopLeft--;
            moving = true;
          }
        } else if (bird.hopLeft <= 0 && bird.hopPauseT <= 0) {
          if (rnd() < 0.78) {
            var bAng = bird.yaw + lrand(-0.95, 0.95);
            var testX = bird.x + Math.cos(bAng) * 18 * K, testY = bird.y + Math.sin(bAng) * 18 * K * VA;
            if (testX < 54 || testX > WW - 54 || testY < 110 || testY > WH - 56) bAng = rnd() * TAU - Math.PI;
            bird.hopYaw = bAng;
            bird.hopLeft = 2 + Math.floor(rnd() * 4);
            bird.hopGapT = 0;
            var sLen = lrand(11, 23) * K;
            var sx2 = bird.x + Math.cos(bAng) * sLen, sy2 = bird.y + Math.sin(bAng) * sLen * VA;
            if (sx2 > 54 && sx2 < WW - 54 && sy2 > 110 && sy2 < WH - 56) {
              bird.hopSX = bird.x; bird.hopSY = bird.y; bird.hopTX = sx2; bird.hopTY = sy2;
              bird.hopT = bird.hopDur = lrand(0.18, 0.26);
              bird.yawT = Math.atan2((sy2 - bird.y) / VA, sx2 - bird.x);
              bird.dir = Math.cos(bird.yawT) >= 0 ? 1 : -1;
              // first hop of the bout; hopLeft counts hops still to come
              bird.hopLeft--;
              moving = true;
            } else { bird.hopLeft = 0; bird.hopPauseT = lrand(0.4, 0.9); }
          } else {
            bird.hopPauseT = lrand(0.6, 1.5);
            if (bird.peckT > 0.2) bird.peckT = lrand(0.15, 0.45);
          }
        }
      }
      bird.stepAmt += ((bird.hopT > 0 ? 1 : 0) - bird.stepAmt) * Math.min(1, dt * 12);
      bird.stepPh += dt * 15 * bird.stepAmt;
      bird.flap = 0.06 + Math.sin(bird.t * 1.7) * 0.015;
      bird.fold = 1 - 0.25 * rEnv; bird.glide = 0.25 + 0.2 * rEnv;
      var peckAmt = Math.sin(Math.max(0, Math.min(1, bird.peck || 0)) * Math.PI);
      bird.tailFan = 0.26 + Math.sin(bird.t * 1.3) * 0.05 + peckAmt * 0.10 + rEnv * 0.30 + (hopP > 0 ? 0.06 : 0);
      bird.tail += ((0.04 + Math.sin(bird.t * 1.1) * 0.05 + peckAmt * 0.16 + Math.sin(hopP * Math.PI) * 0.07) - bird.tail) * Math.min(1, dt * 6);
      bird.tailWag += ((Math.sin(bird.t * 1.9) * 0.20 + Math.sin(bird.t * 0.7) * 0.08) - bird.tailWag) * Math.min(1, dt * 6);
      bird.sweep += (0 - bird.sweep) * Math.min(1, dt * 8);
      bird.tuck += (0 - bird.tuck) * Math.min(1, dt * 8);
      bird.pitch += (Math.sin(hopP * Math.PI) * 0.15 - bird.pitch) * Math.min(1, dt * 12);
      bird.roll += ((hopP > 0 ? Math.sin(hopP * Math.PI) * 0.05 * (bird.dir || 1) : 0) - bird.roll) * Math.min(1, dt * 10);
      bird.flapA = 0.07 + Math.sin(bird.t * 1.7) * 0.025 + (rEnv > 0.01 ? Math.sin(bird.t * 42) * 0.16 * rEnv : 0);
      bird.crest = Math.sin(bird.t * 2.1) * 0.12 + (bird.chirp > 0 ? 0.22 : 0);
      bird.y = clampv(bird.y, 110, Math.max(111, WH - 56));
      // A rushing cat scares it from farther away; a slow stalk can get close enough for a pounce.
      var catSpdNow = lifeFrameSpd || 0;
      var alertR = (catSpdNow > 200 ? 125 : (catSpdNow > 140 ? 88 : 46)) * sc * K;
      if (!keepForSwat && Math.hypot(frameX - bird.x, frameY - bird.y) < alertR) {
        birdScare(false); bird.react = Math.min(bird.react, 0.10); ev('bird:alert'); return;
      }
      if (!keepForSwat && bird.nextFlyT <= 0 && bird.hopT <= 0 && bird.hopLeft <= 0) {
        if (bird.chainLeft <= 0 && rnd() < 0.16) bird.chainLeft = 1;
        birdScare(true);
      }
      return;
    }
    if (bird.state === 'takeoff') {
      var tp = Math.min(1, bird.t / Math.max(0.05, bird.react));
      bird.flapPhase += dt * 32;
      var sm = tp * tp * (3 - 2 * tp);
      bird.flap = Math.sin(bird.flapPhase); bird.fold = 1 - 0.84 * sm; bird.glide = 1;
      bird.h = Math.max(bird.h, tp * 10 * K);
      bird.tailFan = 0.5 + tp * 0.45; bird.tailWag = 0;
      bird.pitch += (0.32 * tp - bird.pitch) * Math.min(1, dt * 10); bird.roll += (0 - bird.roll) * Math.min(1, dt * 8);
      bird.flapA = 0.18 + Math.sin(bird.flapPhase) * (0.55 + 0.3 * tp); bird.crest = -tp * 0.25;
      bird.sweep += (0.06 - bird.sweep) * Math.min(1, dt * 8);
      bird.tuck += (1 - bird.tuck) * Math.min(1, dt * 8);
      bird.jaw += (0.04 - bird.jaw) * Math.min(1, dt * 12);
      bird.neck += (0.18 - bird.neck) * Math.min(1, dt * 8);
      bird.tilt += (0 - bird.tilt) * Math.min(1, dt * 8);
      if (bird.t >= bird.react) birdStartFly(false);
      return;
    }
    if (bird.state === 'caught') {
      bird.struggleT += dt;
      bird.flapPhase += dt * 44;
      bird.flap = Math.sin(bird.flapPhase);
      bird.roll = Math.sin(bird.struggleT * 21) * 0.30;
      bird.pitch = Math.sin(bird.struggleT * 15) * 0.16;
      bird.fold = 0; bird.tailFan = 1; bird.escape = false; bird.look = 0; bird.flapA = 0.2 + Math.sin(bird.flapPhase) * 0.85;
      bird.sweep = 0; bird.tailWag = Math.sin(bird.struggleT * 19) * 0.3; bird.tuck += (0.35 - bird.tuck) * Math.min(1, dt * 8);
      bird.tilt = Math.sin(bird.struggleT * 13) * 0.3; bird.neck = 0.25 + Math.sin(bird.struggleT * 11) * 0.12; bird.jaw = 0.45 + 0.35 * Math.sin(bird.flapPhase * 1.3);
      bird.tail += (0.2 + Math.sin(bird.struggleT * 9) * 0.15 - bird.tail) * Math.min(1, dt * 10);
      bird.yaw += normAngle(Math.PI * 0.5 - bird.yaw) * Math.min(1, dt * 2.2);
      var fscale = frameScale || worldScale;
      var ck = Math.min(1, bird.struggleT / 0.14);
      var ck2 = ck * ck * (3 - 2 * ck);
      var hx2 = clampv(frameX + Math.sin(frameYaw) * 20 * fscale, 50, Math.max(51, WW - 50));
      var hy2 = clampv(frameY - 10, 90, Math.max(91, WH - 50));
      bird.x = bird.caughtFromX + (hx2 - bird.caughtFromX) * ck2;
      bird.y = bird.caughtFromY + (hy2 - bird.caughtFromY) * ck2;
      bird.h = Math.max(0, bird.caughtFromH * (1 - ck2)) + (24 * K + Math.abs(Math.sin(bird.struggleT * 17)) * 5 * K) * ck2;
      if (bird.struggleT >= bird.nextFeather) { bird.nextFeather = bird.struggleT + 0.12; spawnFeather(1 + Math.floor(rnd() * 2), true); }
      if (bird.struggleT >= bird.struggleDur) {
        ev('bird:free'); spawnFeather(3, true); bird.roll = 0; bird.pitch = 0;
        birdStartFly(true);
      }
      return;
    }
    if (bird.state === 'fly') {
      bird.flyT += dt;
      var ox = bird.x, oy = bird.y, oh = bird.h;
      var u = Math.min(1, bird.flyT / bird.flyDur), su = u * u * (3 - 2 * u);
      var dx = bird.tx - bird.sx, dy = bird.ty - bird.sy;
      var dl = Math.hypot(dx, dy) || 1, px = -dy / dl, py = dx / dl;
      var env = Math.sin(Math.min(1, u * 1.15) * Math.PI);
      var wob = Math.sin(u * Math.PI * 1.7 + bird.wobPh) * bird.wob * env * bird.curve;
      bird.x = clampv(bird.sx + dx * su + px * wob, 46, Math.max(47, WW - 46));
      bird.y = clampv(bird.sy + dy * su + py * wob, 96, Math.max(97, WH - 44));
      var climb = Math.sin(Math.min(1, u * 2.6) * Math.PI * 0.5);
      var land = Math.sin(Math.min(1, (1 - u) * 2.8) * Math.PI * 0.5);
      var bob = Math.sin(u * Math.PI * 2.0 + bird.wobPh) * 5.0 * K * env;
      bird.h = Math.max(0, bird.sh * (1 - Math.min(1, u * 3)) + bird.flyMaxH * climb * land + bob + Math.sin(bird.flyT * 7 + bird.wobPh) * 2.2 * K);
      bird.h = Math.min(bird.h, Math.max(0, bird.y - 30 * K));
      var glideT = (bird.flyDur > 1.0 && !bird.escape && u > 0.42 && u < 0.64) ? 0.15 : 1;
      bird.glide += (glideT - bird.glide) * Math.min(1, dt * 9);
      bird.fold += (0 - bird.fold) * Math.min(1, dt * 12);
      bird.flapPhase += dt * (bird.escape ? 36 : 30);
      bird.flap = Math.sin(bird.flapPhase) * bird.glide;
      var ivx = (bird.x - ox) / Math.max(dt, 0.004), ivy = (bird.y - oy) / Math.max(dt, 0.004), ivh = (bird.h - oh) / Math.max(dt, 0.004);
      var iwz = ivy / VA, gsp = Math.hypot(ivx, iwz);
      if (gsp > 22 * K) { bird.yawT = Math.atan2(iwz, ivx); }
      var ydiff = normAngle(bird.yawT - bird.yaw);
      bird.yaw += ydiff * Math.min(1, dt * 6.5);
      var turnRate = normAngle(bird.yawT - bird.prevYawT) / Math.max(dt, 0.004);
      bird.prevYawT = bird.yawT;
      var rollT = clampv(-turnRate * 0.15, -0.46, 0.46) + Math.sin(bird.flyT * 5.2) * 0.025;
      bird.roll += (rollT - bird.roll) * Math.min(1, dt * 5);
      var pitchT = clampv(Math.atan2(ivh, Math.max(55 * K, Math.hypot(ivx, ivy))), -0.48, 0.48);
      if (u < 0.35) pitchT += 0.10;
      bird.pitch += (pitchT - bird.pitch) * Math.min(1, dt * 7);
      bird.flapA = 0.12 + Math.sin(bird.flapPhase) * bird.glide * 1.05;
      bird.sweep += ((0.08 + clampv(Math.abs(turnRate) * 0.07, 0, 0.16)) - bird.sweep) * Math.min(1, dt * 6);
      bird.tail += ((0.18 + clampv(-bird.pitch * 0.45, -0.25, 0.35)) - bird.tail) * Math.min(1, dt * 7);
      bird.tailFan = 0.84 + Math.sin(bird.flyT * 6) * 0.10 + clampv(turnRate * 0.07, -0.1, 0.1);
      bird.tailWag += (clampv(-turnRate * 0.12, -0.55, 0.55) - bird.tailWag) * Math.min(1, dt * 7);
      bird.neck += (clampv(0.18 - pitchT * 0.35, -0.05, 0.36) - bird.neck) * Math.min(1, dt * 8);
      bird.tilt += (clampv(-rollT * 0.38, -0.2, 0.2) - bird.tilt) * Math.min(1, dt * 6);
      bird.tuck += (1 - bird.tuck) * Math.min(1, dt * 9);
      bird.jaw += (0.04 - bird.jaw) * Math.min(1, dt * 10);
      bird.crest = -0.15 + Math.sin(bird.flyT * 8) * 0.05;
      bird.dir = Math.cos(bird.yaw) >= 0 ? 1 : -1;
      if (u > 0.86) { bird.fold += (1 - bird.fold) * Math.min(1, dt * 10); bird.flap *= 0.55; bird.flapPhase += dt * 6; }
      if (u >= 1) {
        bird.state = 'perch'; bird.h = 0; bird.t = 0; bird.pitch = 0; bird.roll = 0; bird.fold = 1; bird.glide = 0; bird.flapA = 0.1;
        bird.sweep = 0; bird.tailWag = 0; bird.tuck = 0; bird.ruffleV = 0; bird.chirp = 0; bird.jaw = 0.04;
        bird.neck = 0.08; bird.neckTarget = 0.08; bird.tilt = 0; bird.tiltTarget = 0; bird.look = 0; bird.peck = 0; bird.tail = 0.04;
        bird.stepT = lrand(1.2, 3.2); bird.peckT = lrand(0.5, 1.8); bird.lookT = lrand(0.9, 2.4); bird.hopT = 0; bird.hopLeft = 0; bird.hopGapT = 0; bird.hopPauseT = lrand(0.5, 1.5);
        bird.ruffleT = lrand(3.4, 6.8); bird.jawT = lrand(1.4, 3.6); bird.neckT = lrand(1.2, 2.6); bird.tiltT = lrand(1.4, 3.2);
        if (bird.autoTakeoff) {
          bird.autoTakeoff = false;
          if (bird.chainLeft > 0) { bird.chainLeft--; bird.nextFlyT = lrand(0.45, 0.9); }
          else bird.nextFlyT = lrand(10, 24);
        } else bird.nextFlyT = lrand(10, 24);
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
  var CAMD = 230;
  function v3rot(x, y, z, yaw, pitch, roll){
    var cp = Math.cos(pitch), sp = Math.sin(pitch);
    var x1 = x * cp - y * sp, y1 = x * sp + y * cp, z1 = z;
    var cr = Math.cos(roll), sr = Math.sin(roll);
    var x2 = x1, y2 = y1 * cr - z1 * sr, z2 = y1 * sr + z1 * cr;
    var cy = Math.cos(yaw), sy = Math.sin(yaw);
    return [x2 * cy - z2 * sy, y2, x2 * sy + z2 * cy];
  }
  function rotInv(x, y, z, yaw, pitch, roll){
    var cy = Math.cos(yaw), sy = Math.sin(yaw);
    var x1 = x * cy + z * sy, y1 = y, z1 = -x * sy + z * cy;
    var cr = Math.cos(roll), sr = Math.sin(roll);
    var x2 = x1, y2 = y1 * cr + z1 * sr, z2 = -y1 * sr + z1 * cr;
    var cp = Math.cos(pitch), sp = Math.sin(pitch);
    return [x2 * cp + y2 * sp, -x2 * sp + y2 * cp, z2];
  }
  function normAngle(a){ while (a > Math.PI) a -= TAU; while (a < -Math.PI) a += TAU; return a; }
  function makeProj(cx, cy, K, yaw, pitch, roll, camD){
    camD = camD || CAMD;
    var CE = 0.938, SE = 0.347; // camera elevated ~20 deg looking slightly down: keeps 3D planes readable
    var fn = function(x, y, z){
      var r = v3rot(x, y, z, yaw, pitch, roll);
      var yc = r[1] * CE - r[2] * SE;
      var zc = r[1] * SE + r[2] * CE;
      var f = camD / Math.max(36, camD - zc);
      return { x: cx + r[0] * f * K, y: cy - yc * f * K, z: zc, f: f };
    };
    fn.m = { cx: cx, cy: cy, K: K, camD: camD, cp: Math.cos(pitch), sp: Math.sin(pitch), cr: Math.cos(roll), sr: Math.sin(roll), cy: Math.cos(yaw), sy: Math.sin(yaw), ce: CE, se: SE };
    return fn;
  }
  function makeBlade(r, t, w){
    var dx = t.x - r.x, dy = t.y - r.y, len = Math.hypot(dx, dy) || 1;
    return { r: r, t: t, w: w, dx: dx, dy: dy, len: len, nx: -dy / len, ny: dx / len };
  }
  function bladePath(c, g){
    var r = g.r, t = g.t, w = g.w, dx = g.dx, dy = g.dy, nx = g.nx, ny = g.ny;
    c.beginPath();
    c.moveTo(r.x + nx * w * 0.26, r.y + ny * w * 0.26);
    c.quadraticCurveTo(r.x + dx * 0.5 + nx * w * 0.8, r.y + dy * 0.5 + ny * w * 0.8, t.x, t.y);
    c.quadraticCurveTo(r.x + dx * 0.5 - nx * w * 0.8, r.y + dy * 0.5 - ny * w * 0.8, r.x - nx * w * 0.26, r.y - ny * w * 0.26);
    c.closePath();
  }
  function bladeWhitePass(c, list, ol){
    for (var i = 0; i < list.length; i++) {
      bladePath(c, list[i].g);
      c.strokeStyle = '#FFFFFF'; c.lineWidth = ol; c.lineJoin = 'round'; c.lineCap = 'round'; c.stroke();
      c.fillStyle = '#FFFFFF'; c.fill();
    }
  }
  function bladePaint(c, g, fill, tipCol, alpha){
    if (g.len < 0.6) return;
    bladePath(c, g);
    if (alpha != null) c.globalAlpha = alpha;
    c.fillStyle = fill; c.fill();
    if (tipCol) {
      var r = g.r, t = g.t, w = g.w * 0.72, dx = g.dx, dy = g.dy, nx = g.nx, ny = g.ny;
      var rx = r.x + dx * 0.64, ry = r.y + dy * 0.64, dx2 = t.x - rx, dy2 = t.y - ry;
      c.beginPath();
      c.moveTo(rx + nx * w * 0.26, ry + ny * w * 0.26);
      c.quadraticCurveTo(rx + dx2 * 0.5 + nx * w * 0.72, ry + dy2 * 0.5 + ny * w * 0.72, t.x, t.y);
      c.quadraticCurveTo(rx + dx2 * 0.5 - nx * w * 0.72, ry + dy2 * 0.5 - ny * w * 0.72, rx - nx * w * 0.26, ry - ny * w * 0.26);
      c.closePath(); c.fillStyle = tipCol; c.globalAlpha = 0.88 * (alpha == null ? 1 : alpha); c.fill();
    }
    c.globalAlpha = 1;
  }
  function sphereFill(c, p, r, K, col, shade){
    var rr = Math.max(0.6, r * K * p.f);
    c.beginPath(); c.arc(p.x, p.y, rr, 0, TAU); c.fillStyle = col; c.fill();
    if (shade !== false) {
      c.beginPath(); c.arc(p.x - rr * 0.18, p.y - rr * 0.22, rr * 0.78, 0, TAU); c.fillStyle = 'rgba(255,255,255,.10)'; c.fill();
      c.beginPath(); c.arc(p.x - rr * 0.34, p.y - rr * 0.38, rr * 0.30, 0, TAU); c.fillStyle = 'rgba(255,255,255,.20)'; c.fill();
    }
  }
  function drawBirdWing3D(c, K, P, b, s, open){
    var A = open ? (b.flapA || 0.15) : 0;
    var S0 = [-1.2, 3.0, s * 3.2];
    function wp(u, x){
      var y = u * Math.sin(A), z = s * u * Math.cos(A);
      return P(S0[0] + x, S0[1] + y, S0[2] + z);
    }
    var list = [];
    if (!open) {
      var fmain = s > 0 ? '#4384CE' : '#386FB8', ftip = s > 0 ? '#2C5C9E' : '#234B85';
      var r0 = P(-1.4, 3.2, s * 4.7), t0 = P(-20.5, -2.6, s * 5.1);
      var r1 = P(-1.8, 2.6, s * 4.9), t1 = P(-9.5, 1.5, s * 5.1);
      list.push({ g: makeBlade(r0, t0, 5.1 * K * ((r0.f + t0.f) * 0.5)), fill: ftip });
      for (var i = 0; i < 4; i++) {
        var rootP = P(-2.0 - i * 1.7, 3.1 - i * 1.5, s * (4.8 - i * 0.05));
        var tipP = P(-19.8 + i * 3.2, -1.0 + i * 1.6, s * (5.0 - i * 0.05));
        list.push({ g: makeBlade(rootP, tipP, 3.9 * K * ((rootP.f + tipP.f) * 0.5)), fill: i % 2 ? fmain : ftip });
      }
      list.push({ g: makeBlade(r1, t1, 4.2 * K * ((r1.f + t1.f) * 0.5)), fill: s > 0 ? '#6AA6E8' : '#4479BF' });
      bladeWhitePass(c, list, 3.0 * K);
      for (var j = 0; j < list.length; j++) bladePaint(c, list[j].g, list[j].fill, null);
      return;
    }
    var main = s > 0 ? '#3E7FCB' : '#2E64AA', main2 = s > 0 ? '#356EB8' : '#265394', tipC = s > 0 ? '#27508A' : '#1E427C';
    var bodyC = s > 0 ? '#5896DE' : '#3B6FB4';
    // secondaries
    for (var j2 = 3; j2 >= 0; j2--) {
      var fan = 1.05 + j2 * 0.16, len = (12.5 - j2 * 0.8);
      var rU = 2.2 + j2 * 1.4, rX = -0.6 - j2 * 0.2;
      var tU = rU + Math.cos(fan) * len, tX = rX - Math.sin(fan) * len;
      var rp = wp(rU, rX), tp = wp(tU, tX);
      list.push({ g: makeBlade(rp, tp, 3.9 * K * ((rp.f + tp.f) * 0.5)), fill: s > 0 ? '#4C8CD4' : '#2F62A6' });
    }
    // primaries
    var plen = [19.5, 20.5, 20.0, 18.5, 16.5, 14.0];
    for (var k = 5; k >= 0; k--) {
      var fan2 = 0.16 + k * 0.155;
      var len2 = plen[k];
      var r2U = 8.2 + (5 - k) * 0.35, r2X = -1.8 - (5 - k) * 0.3;
      var t2U = r2U + Math.cos(fan2) * len2, t2X = r2X - Math.sin(fan2) * len2;
      var rp2 = wp(r2U, r2X), tp2 = wp(t2U, t2X);
      list.push({ g: makeBlade(rp2, tp2, (4.7 - k * 0.12) * K * ((rp2.f + tp2.f) * 0.5)), fill: k % 2 ? main : main2, tip: tipC });
    }
    bladeWhitePass(c, list, 3.4 * K);
    for (var j3 = 0; j3 < list.length; j3++) bladePaint(c, list[j3].g, list[j3].fill, list[j3].tip || null);
    // arm coverts
    for (var v = 0; v < 5; v++) {
      var ap = wp(1.6 + v * 1.8, 0.2 + v * 0.15);
      c.beginPath(); c.arc(ap.x, ap.y, 2.5 * K * ap.f + 1.4 * K, 0, TAU); c.fillStyle = '#FFFFFF'; c.fill();
      sphereFill(c, ap, 2.5, K, bodyC, false);
    }
    var hp0 = wp(2.4, 1.4), hp1 = wp(8.4, 1.0);
    c.strokeStyle = 'rgba(255,255,255,.45)'; c.lineWidth = 1.6 * K; c.lineCap = 'round';
    c.beginPath(); c.moveTo(hp0.x, hp0.y); c.lineTo(hp1.x, hp1.y); c.stroke();
  }
  function drawBirdTail3D(c, K, P, b){
    var fan = b.tailFan || 0.3, lift = clampv((b.tail || 0) * 0.45, -0.28, 0.36);
    var bp = P(-10.2, 0.4, 0);
    sphereFill(c, bp, 4.6, K, '#3F7EC8', false);
    var list = [];
    for (var i = 4; i >= 0; i--) {
      var t = (i - 2) / 2;
      var ang = t * (0.16 + fan * 0.46);
      var len = (20.5 - Math.abs(t) * 2.8);
      var dX = -Math.cos(ang) * Math.cos(lift), dY = Math.sin(lift) + 0.04, dZ = Math.sin(ang);
      var root = P(-11.8, 0.6, 0);
      var tip = P(-11.8 + dX * len, 0.6 + dY * len, dZ * len);
      list.push({ g: makeBlade(root, tip, 4.4 * K * ((root.f + tip.f) * 0.5)), fill: i % 2 === 0 ? '#356FB6' : '#2D62A6', tip: '#1F437A' });
    }
    bladeWhitePass(c, list, 3.2 * K);
    for (var j = 0; j < list.length; j++) {
      bladePaint(c, list[j].g, list[j].fill, list[j].tip);
      c.strokeStyle = 'rgba(210,230,255,.5)'; c.lineWidth = 0.9 * K;
      c.beginPath(); c.moveTo(list[j].g.r.x, list[j].g.r.y); c.lineTo(list[j].g.t.x, list[j].g.t.y); c.stroke();
    }
  }
  function drawBirdLegs3D(c, K, P, b){
    var grounded = (b.state === 'perch' || (b.state === 'takeoff' && b.t < 0.08)) && b.state !== 'caught';
    if (grounded) {
      var l1 = Math.max(0, Math.sin(b.stepPh || 0)) * 2.2 * (b.stepAmt || 0);
      var l2 = Math.max(0, Math.sin((b.stepPh || 0) + Math.PI)) * 2.2 * (b.stepAmt || 0);
      for (var pass = 0; pass < 2; pass++) {
        var col = pass === 0 ? '#FFFFFF' : '#EF9C3C';
        c.strokeStyle = col; c.lineCap = 'round'; c.lineJoin = 'round';
        for (var side = -1; side <= 1; side += 2) {
          var lift = side > 0 ? l1 : l2;
          var hip = P(0.6, -6.2, side * 2.7), foot = P(2.2, -12.8 + lift * 0.5, side * 2.9);
          c.lineWidth = pass === 0 ? 4.0 * K : 1.9 * K;
          c.beginPath(); c.moveTo(hip.x, hip.y); c.lineTo(foot.x, foot.y); c.stroke();
          var tF = P(5.6, -13.2 + lift * 0.5, side * 2.9), tS = P(2.6, -13.8 + lift * 0.5, side * 4.8);
          var tB = P(-0.6, -12.8 + lift * 0.5, side * 2.6);
          c.lineWidth = pass === 0 ? 3.2 * K : 1.5 * K;
          c.beginPath(); c.moveTo(foot.x, foot.y); c.lineTo(tF.x, tF.y);
          c.moveTo(foot.x, foot.y); c.lineTo(tS.x, tS.y);
          c.moveTo(foot.x, foot.y); c.lineTo(tB.x, tB.y);
          c.stroke();
        }
      }
    } else {
      for (var pass2 = 0; pass2 < 2; pass2++) {
        c.strokeStyle = pass2 === 0 ? '#FFFFFF' : '#E8953A';
        c.lineWidth = pass2 === 0 ? 3.4 * K : 1.6 * K; c.lineCap = 'round'; c.lineJoin = 'round';
        for (var side2 = -1; side2 <= 1; side2 += 2) {
          var hp = P(0.2, -6.4, side2 * 2.2), kp = P(-3.4, -7.2, side2 * 2.3), fp = P(-5.6, -8.4, side2 * 2.2);
          c.beginPath(); c.moveTo(hp.x, hp.y); c.lineTo(kp.x, kp.y); c.lineTo(fp.x, fp.y); c.stroke();
        }
      }
    }
  }
  function drawBirdHead3D(c, K, P, b){
    var H0 = [9.8, 9.8, 0];
    var peck = Math.max(0, b.peck || 0);
    var Hc = [H0[0] + peck * 2.4, H0[1] - Math.sin(peck * Math.PI * 0.5) * 4.2, 0];
    var lookAng = (b.look || 0) * 0.28;
    var cl = Math.cos(lookAng), sl = Math.sin(lookAng);
    function hw(x, y, z){ return [Hc[0] + x * cl + z * sl, Hc[1] + y, Hc[2] - x * sl + z * cl]; }
    function hn(x, y, z){ return [x * cl + z * sl, y, -x * sl + z * cl]; }
    var Pc = P(Hc[0], Hc[1], Hc[2]);
    var yaw = b.yaw || 0, pitch = b.pitch || 0, roll = b.roll || 0;
    var crestCol = ['#4E90DA', '#3F7EC6', '#4E90DA'];
    var crestList = [];
    for (var i = 0; i < 3; i++) {
      var cR = hw(-2.2 + i * 0.9, 7.0, -0.9 + i * 0.9);
      var cT = hw(-5.4 - i * 1.1, 12.2 - i * 0.6 + (b.crest || 0) * 2, -1.4 + i * 1.4);
      var rp = P(cR[0], cR[1], cR[2]), tp = P(cT[0], cT[1], cT[2]);
      crestList.push({ g: makeBlade(rp, tp, 3.8 * K * ((rp.f + tp.f) * 0.5)), fill: crestCol[i] });
    }
    bladeWhitePass(c, crestList, 2.6 * K);
    for (var ci = 0; ci < crestList.length; ci++) bladePaint(c, crestList[ci].g, crestList[ci].fill, null);
    var hr = 7.8 * K * Pc.f;
    c.beginPath(); c.arc(Pc.x, Pc.y, hr + 2.6 * K, 0, TAU); c.fillStyle = '#FFFFFF'; c.fill();
    c.beginPath(); c.arc(Pc.x, Pc.y, hr, 0, TAU); c.fillStyle = '#58A0E8'; c.fill();
    c.beginPath(); c.arc(Pc.x - hr * 0.12, Pc.y - hr * 0.16, hr * 0.82, 0, TAU); c.fillStyle = 'rgba(68,136,214,.42)'; c.fill();
    c.beginPath(); c.arc(Pc.x + hr * 0.14, Pc.y + hr * 0.18, hr * 0.66, 0, TAU); c.fillStyle = '#7FBBF2'; c.fill();
    c.beginPath(); c.arc(Pc.x - hr * 0.32, Pc.y - hr * 0.36, hr * 0.34, 0, TAU); c.fillStyle = 'rgba(255,255,255,.30)'; c.fill();
    // bib (clipped inside head sphere, only on the camera-facing throat side)
    var nBib = v3rot(hn(0.65, -0.35, 0), yaw, pitch, roll);
    if (nBib[2] > -0.35) {
      var bib = hw(3.0, -4.9, 0); var Pb = P(bib[0], bib[1], bib[2]);
      c.save(); c.beginPath(); c.arc(Pc.x, Pc.y, hr - 0.3 * K, 0, TAU); c.clip();
      c.beginPath(); c.ellipse(Pb.x, Pb.y, 4.4 * K * Pb.f, 4.0 * K * Pb.f, 0, 0, TAU); c.fillStyle = 'rgba(241,248,255,.92)'; c.fill();
      c.restore();
    }
    // cheeks
    for (var side = -1; side <= 1; side += 2) {
      var cn = v3rot(hn(1.0, -0.4, side * 0.9), yaw, pitch, roll);
      if (cn[2] > -0.15) {
        var ch = hw(2.2, -1.6, side * 5.6); var Pch = P(ch[0], ch[1], ch[2]);
        c.beginPath(); c.arc(Pch.x, Pch.y, 2.0 * K * Pch.f, 0, TAU); c.fillStyle = 'rgba(255,180,192,.55)'; c.fill();
      }
    }
    // beak (3D cone: base diamond around local +x axis, tip projected with perspective)
    var tipL = hw(18.0, 0.5, 0), tipP = P(tipL[0], tipL[1], tipL[2]);
    var openM = 0.10 + peck * 0.16;
    var drawBeakFirst = tipP.z < Pc.z - 0.5;
    function drawBeak(){
      var bT = hw(5.8, 3.0, 0), bB = hw(5.8, -2.2, 0), bR = hw(6.0, 0.2, 3.4), bL = hw(6.0, 0.2, -3.4);
      var pt = P(bT[0], bT[1], bT[2]), pb = P(bB[0], bB[1], bB[2]), pr = P(bR[0], bR[1], bR[2]), pl = P(bL[0], bL[1], bL[2]);
      var lT = hw(14.6, -1.6 - openM * 3.0, 0); var lTp = P(lT[0], lT[1], lT[2]);
      // lower mandible first
      c.beginPath(); c.moveTo(pb.x, pb.y); c.lineTo(pl.x, pl.y); c.lineTo(lTp.x, lTp.y); c.lineTo(pr.x, pr.y); c.closePath();
      c.strokeStyle = '#FFFFFF'; c.lineWidth = 2.0 * K; c.lineJoin = 'round'; c.stroke();
      c.fillStyle = '#D9822A'; c.fill();
      // upper mandible
      c.beginPath(); c.moveTo(pt.x, pt.y);
      c.quadraticCurveTo((pt.x + tipP.x) / 2, (pt.y + tipP.y) / 2 - 1.2 * K, tipP.x, tipP.y);
      c.quadraticCurveTo((pr.x + tipP.x) / 2, (pr.y + tipP.y) / 2 + 0.6 * K, pr.x, pr.y);
      c.lineTo(pl.x, pl.y);
      c.quadraticCurveTo((pl.x + tipP.x) / 2, (pl.y + tipP.y) / 2 + 0.6 * K, tipP.x, tipP.y);
      c.quadraticCurveTo((pt.x + tipP.x) / 2, (pt.y + tipP.y) / 2 - 1.2 * K, pt.x, pt.y);
      c.closePath();
      c.strokeStyle = '#FFFFFF'; c.lineWidth = 2.2 * K; c.lineJoin = 'round'; c.stroke();
      c.fillStyle = '#F6A83E'; c.fill();
      // small top highlight
      c.beginPath(); c.moveTo(pt.x, pt.y + 0.6 * K); c.quadraticCurveTo((pt.x + tipP.x) / 2, (pt.y + tipP.y) / 2 - 0.8 * K, tipP.x, tipP.y);
      c.quadraticCurveTo((pr.x + tipP.x) / 2, (pr.y + tipP.y) / 2 - 0.6 * K, pr.x, pr.y - 0.8 * K);
      c.quadraticCurveTo((pt.x + pr.x) / 2, (pt.y + pr.y) / 2 - 0.5 * K, pt.x, pt.y + 0.6 * K);
      c.closePath(); c.fillStyle = 'rgba(255,236,178,.45)'; c.fill();
    }
    if (drawBeakFirst) drawBeak();
    if (!drawBeakFirst) drawBeak();
    for (var s2 = -1; s2 <= 1; s2 += 2) {
      var en = v3rot(hn(6.0, 1.0, s2 * 4.2), yaw, pitch, roll);
      if (en[2] > -0.12) {
        var ep = hw(6.0, 1.2, s2 * 4.2); var Pep = P(ep[0], ep[1], ep[2]);
        var er = 2.5 * K * Pep.f * (0.55 + 0.45 * Math.max(0, Math.min(1, en[2] + 0.12)));
        c.beginPath(); c.arc(Pep.x, Pep.y, er, 0, TAU); c.fillStyle = '#12203A'; c.fill();
        c.beginPath(); c.arc(Pep.x, Pep.y, er * 0.72, 0, TAU); c.fillStyle = '#4E3B2A'; c.fill();
        c.beginPath(); c.arc(Pep.x + er * 0.06, Pep.y, er * 0.54, 0, TAU); c.fillStyle = '#0E182E'; c.fill();
        c.beginPath(); c.arc(Pep.x + er * 0.28, Pep.y - er * 0.28, er * 0.32, 0, TAU); c.fillStyle = '#FFFFFF'; c.fill();
        c.beginPath(); c.arc(Pep.x - er * 0.22, Pep.y + er * 0.24, er * 0.15, 0, TAU); c.fillStyle = 'rgba(255,255,255,.75)'; c.fill();
        if ((b.blink || 0) > 0.12) {
          var lidH = Math.min(1, b.blink * 1.4) * 2.9 * K;
          c.save(); c.beginPath(); c.arc(Pep.x, Pep.y, er + 0.4 * K, 0, TAU); c.clip();
          c.beginPath();
          c.moveTo(Pep.x - er * 1.4, Pep.y - er * 1.4);
          c.lineTo(Pep.x + er * 1.4, Pep.y - er * 1.4);
          c.lineTo(Pep.x + er * 1.4, Pep.y - er + lidH);
          c.lineTo(Pep.x - er * 1.4, Pep.y - er + lidH);
          c.closePath(); c.fillStyle = '#4E93DA'; c.fill();
          c.strokeStyle = '#23456F'; c.lineWidth = 1.0 * K;
          c.beginPath(); c.moveTo(Pep.x - er, Pep.y - er + lidH); c.lineTo(Pep.x + er, Pep.y - er + lidH); c.stroke();
          c.restore();
        }
      }
    }
  }
  function drawBirdBody3D(c, K, P, b){
    var yaw = b.yaw || 0, pitch = b.pitch || 0, roll = b.roll || 0;
    var C = [-0.8, -0.4, 0], rx = 14.5, ry = 10.6, rz = 10.2;
    var pts = [], N = 40;
    for (var i = 0; i < N; i++) {
      var th = i / N * TAU;
      var d = [Math.cos(th), -Math.sin(th), 0];
      var l = rotInv(d[0], d[1], d[2], yaw, pitch, roll);
      var den = Math.sqrt(rx * rx * l[0] * l[0] + ry * ry * l[1] * l[1] + rz * rz * l[2] * l[2]) || 1;
      var pl = [C[0] + rx * rx * l[0] / den, C[1] + ry * ry * l[1] / den, C[2] + rz * rz * l[2] / den];
      pts.push(P(pl[0], pl[1], pl[2]));
    }
    function bodyPath(){
      c.beginPath(); c.moveTo(pts[0].x, pts[0].y);
      for (var j = 1; j < N; j++) c.lineTo(pts[j].x, pts[j].y);
      c.closePath();
    }
    bodyPath();
    c.strokeStyle = '#FFFFFF'; c.lineWidth = 5.2 * K; c.lineJoin = 'round'; c.stroke();
    c.fillStyle = '#4C90D8'; c.fill();
    c.save(); bodyPath(); c.clip();
    // top/back shade
    var pTop = P(C[0] - 1.6, C[1] + 4.6, 0);
    c.beginPath(); c.ellipse(pTop.x, pTop.y, rx * K * pTop.f * 1.0, ry * K * pTop.f * 0.62, -0.15, 0, TAU);
    c.fillStyle = 'rgba(59,123,196,.55)'; c.fill();
    // breast / belly patch (only when the front faces the camera)
    var nb = v3rot(0.55, -0.55, 0.25, yaw, pitch, roll);
    if (nb[2] > -0.25) {
      var al = clampv((nb[2] + 0.25) * 1.25, 0.15, 1);
      var pb = P(C[0] + 5.8, C[1] - 3.9, 0);
      for (var bi = 0; bi < 5; bi++) {
        var bt = bi / 4;
        var brx = (10.6 - bi * 1.45) * K * pb.f, bry = (9.4 - bi * 1.3) * K * pb.f;
        c.beginPath(); c.ellipse(pb.x + bi * 0.45 * K * pb.f, pb.y - bi * 0.35 * K * pb.f, brx, bry, -0.2, 0, TAU);
        c.fillStyle = 'rgba(' + Math.round(214 + 30 * bt) + ',' + Math.round(230 + 18 * bt) + ',' + Math.round(248 + 6 * bt) + ',' + ((0.16 + 0.72 * bt) * al).toFixed(2) + ')';
        c.fill();
      }
    } else {
      // back view: lighter rump patch
      var pR = P(C[0] - 9.0, C[1] + 1.0, 0);
      c.beginPath(); c.ellipse(pR.x, pR.y, 6.0 * K * pR.f, 4.6 * K * pR.f, 0.2, 0, TAU); c.fillStyle = 'rgba(63,126,200,.45)'; c.fill();
    }
    // highlight
    var hp = P(C[0] - 3.4, C[1] + 5.2, 0.8);
    c.beginPath(); c.ellipse(hp.x, hp.y, 5.6 * K * hp.f, 2.8 * K * hp.f, -0.3, 0, TAU); c.fillStyle = 'rgba(255,255,255,.22)'; c.fill();
    // soft wing shoulder underlay
    var ws = P(C[0] + 1.0, C[1] + 2.2, 0);
    c.beginPath(); c.ellipse(ws.x, ws.y, 6.4 * K * ws.f, 4.8 * K * ws.f, -0.2, 0, TAU); c.fillStyle = 'rgba(255,255,255,.10)'; c.fill();
    c.restore();
  }
  // =================== alive 3D butterfly (never caught: it flutters, basks and flees on approach) ===================
  var FLIT_PALS = [
    { top: '#86C0FF', topD: '#67A2F0', mid: '#C4E2FF', base: '#568FDE', edge: '#3E6FB2', spot: '#FFFFFF', acc: '#FFE9A8', body: '#3B466B', bodyD: '#27304F' },
    { top: '#FFB8D3', topD: '#F595BC', mid: '#FFDCEB', base: '#EC7FA9', edge: '#B55882', spot: '#FFF8FC', acc: '#FFE2A0', body: '#5A3C4B', bodyD: '#3B2733' },
    { top: '#FFE27A', topD: '#F6C95C', mid: '#FFF2B8', base: '#E8B442', edge: '#B4872E', spot: '#FFFDF2', acc: '#FFBC70', body: '#4D3D2D', bodyD: '#31271D' }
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
      tilt: 0, roll: 0, speed: lrand(62, 108), flee: 0, size: lrand(1.22, 1.46), pal: Math.floor(rnd() * 3),
      baskT: lrand(4, 9), landing: 0, dust: [], alert: 0, alertLim: lrand(0.18, 0.5),
      yaw: 0, yawT: 0, prevYawT: 0, pitchF: -0.5, rollB: 0,
      caughtT: 0, caughtDur: 1.1, caughtFromX: 0, caughtFromY: 0, caughtFromH: 0, caughtNextDust: 0
    };
    flit.yaw = rnd() * TAU - Math.PI;
    flit.yawT = flit.yaw; flit.prevYawT = flit.yaw;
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
    flit.dur = lrand(1.0, 1.9); flit.t = 0; flit.speed = lrand(280, 400); flit.flapRate = 26;
    flit.yawT = Math.atan2(((best.y - fromY) / VA), (best.x - fromX));
    if (best.x < fromX - 4) flit.dir = -1; else if (best.x > fromX + 4) flit.dir = 1;
    var fs0 = flitScreen();
    for (var i = 0; i < 5; i++) flit.dust.push({ x: flit.x + lrand(-6, 6), y: fs0.y + lrand(-6, 6), vx: lrand(-40, 40), vy: lrand(-50, 10), life: 0, max: lrand(0.35, 0.7), r: lrand(1.2, 2.6) });
    ev('butterfly:flee');
  }
  function flitCatch(){
    if (!flit || flit.state === 'caught') return;
    flit.state = 'caught'; flit.caughtT = 0; flit.caughtDur = lrand(0.9, 1.45);
    flit.caughtFromX = flit.x; flit.caughtFromY = flit.y; flit.caughtFromH = flit.h; flit.caughtNextDust = 0;
    var fsb = flitScreen(), K = flitScale();
    for (var i = 0; i < 7; i++) flit.dust.push({ x: fsb.x + lrand(-6, 6), y: fsb.y + lrand(-6, 6), vx: lrand(-50, 50), vy: lrand(-60, 20), life: 0, max: lrand(0.4, 0.8), r: lrand(1.2, 2.8) });
    ev('butterfly:caught');
  }
  function flitSwipeHit(e){
    if (!flit || flit.state === 'caught') return;
    var f0 = flitScreen(), fg = flitGround(), K = flitScale();
    var dvis = Math.hypot(f0.x - e.x, f0.y - e.y);
    var dg = Math.hypot(fg.x - e.x, fg.y - e.y);
    if (dvis < 92 * K || dg < 98 * K) {
      lastSwatContact = true;
      if (rnd() < 0.12) { flitCatch(); return; }
      flitStartFlee(); ev('butterfly:dodge');
    }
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
    var catSpdF = lifeFrameSpd || 0;
    var scareR = (catSpdF > 200 ? 118 : (catSpdF > 140 ? 85 : 44)) * sc * K;
    var keepForSwatF0 = !!(swatPlan && swatPlan.toy === 'butterfly' && swatPlan.catchIt && (lifeMode === 'windup' || lifeMode === 'watch'));
    if (flit.state !== 'flee' && flit.state !== 'caught' && !keepForSwatF0) {
      if (cd < scareR) flit.alert += dt * (catSpdF > 200 ? 4.6 : (flit.state === 'bask' ? 2.4 : 1.5));
      else flit.alert = Math.max(0, flit.alert - dt * 1.8);
      if (flit.alert > flit.alertLim) { flit.alert = 0; flitStartFlee(); ev('butterfly:alert'); }
    } else if (flit.state !== 'caught') flit.alert = Math.max(0, flit.alert - dt * 2.0);
    if (flit.state === 'caught') {
      flit.caughtT += dt;
      flit.flapPhase += dt * 42; flit.flapAmp = 1; flit.glide = 1;
      var fck = Math.min(1, flit.caughtT / 0.14), fck2 = fck * fck * (3 - 2 * fck);
      var fsc = frameScale || worldScale;
      var hx3 = clampv(frameX + Math.sin(frameYaw) * 18 * fsc, 50, Math.max(51, WW - 50));
      var hy3 = clampv(frameY - 6, 96, Math.max(97, WH - 46));
      flit.x = flit.caughtFromX + (hx3 - flit.caughtFromX) * fck2;
      flit.y = flit.caughtFromY + (hy3 - flit.caughtFromY) * fck2;
      flit.gy = flit.y;
      flit.h = flit.caughtFromH * (1 - fck2) + (34 * K + Math.abs(Math.sin(flit.caughtT * 22)) * 4 * K) * fck2;
      flit.rollB = Math.sin(flit.caughtT * 24) * 0.35;
      flit.pitchF = Math.sin(flit.caughtT * 17) * 0.18;
      flit.yaw += normAngle(0.9 - flit.yaw) * Math.min(1, dt * 4);
      if (flit.caughtT >= flit.caughtNextDust) { flit.caughtNextDust = flit.caughtT + 0.13; var fcs = flitScreen(); for (var cd2 = 0; cd2 < 2; cd2++) flit.dust.push({ x: fcs.x + lrand(-5, 5), y: fcs.y + lrand(-5, 5), vx: lrand(-40, 40), vy: lrand(-45, 5), life: 0, max: lrand(0.35, 0.7), r: lrand(1.1, 2.4) }); }
      if (flit.caughtT >= flit.caughtDur) {
        ev('butterfly:free'); flit.rollB = 0; flit.pitchF = -0.4; flit.state = 'flutter'; flit.flapAmp = 1;
        flitStartFlee();
      }
      return;
    }
    if (flit.state === 'bask') {
      flit.landing = Math.min(1, flit.landing + dt * 2.2);
      flit.h += (3 * K - flit.h) * Math.min(1, dt * 4.5);
      flit.flapPhase += dt * 2.6;
      flit.flapAmp += (0.45 - flit.flapAmp) * Math.min(1, dt * 5);
      flit.tilt = Math.sin(flit.t * 1.2) * 0.08;
      flit.yaw += normAngle(flit.yawT - flit.yaw) * Math.min(1, dt * 6);
      flit.pitchF += (-0.2 - flit.pitchF) * Math.min(1, dt * 4);
      flit.rollB += (0 - flit.rollB) * Math.min(1, dt * 5);
      var keepForSwatF = !!(swatPlan && swatPlan.toy === 'butterfly' && swatPlan.catchIt && (lifeMode === 'windup' || lifeMode === 'watch'));
      if (!keepForSwatF) flit.baskT -= dt;
      else flit.baskT = Math.max(flit.baskT, 0.8);
      if (flit.baskT <= 0) { flit.state = 'flutter'; flit.flapAmp = 1; flit.t = 0; flitPickTarget(); ev('butterfly:takeoff'); }
      return;
    }
    var dx = flit.tx - flit.x, dy = flit.ty - flit.y, dh = flit.th - flit.h;
    var dist = Math.hypot(dx, dy);
    var sp = flit.speed * (0.75 + 0.5 * K);
    if (flit.state === 'flee') sp = flit.speed * (0.95 + 0.25 * K);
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
    var hwx = flit.vx, hwz = flit.vy / VA, hsp = Math.hypot(hwx, hwz);
    if (hsp > 14 * K) flit.yawT = Math.atan2(hwz, hwx);
    flit.yaw += normAngle(flit.yawT - flit.yaw) * Math.min(1, dt * 9);
    var ftr = normAngle(flit.yawT - flit.prevYawT) / Math.max(dt, 0.004);
    flit.prevYawT = flit.yawT;
    var frollT = clampv(-ftr * 0.16, -0.45, 0.45) + Math.sin(flit.t * 6.7 + flit.ph) * 0.06;
    flit.rollB += (frollT - flit.rollB) * Math.min(1, dt * 6);
    var fleanT = -(0.5 + 0.5 * Math.min(1, hsp / (90 * K)));
    flit.pitchF += (fleanT - flit.pitchF) * Math.min(1, dt * 5);
    var rate = flit.state === 'flee' ? 26 : (14 + Math.sin(flit.t * 0.9 + flit.ph) * 2.5);
    var gl = (flit.state !== 'flee' && Math.sin(flit.t * 1.3 + flit.ph * 2) > 0.72) ? 0.35 : 1;
    flit.glide += (gl - flit.glide) * Math.min(1, dt * (gl < 1 ? 6 : 3));
    flit.flapAmp += ((flit.glide > 0.8 ? 1 : 0.55) - flit.flapAmp) * Math.min(1, dt * 4);
    flit.flapPhase += dt * rate;
    if (flit.state === 'flutter') {
      if (dist < 34 || flit.t > flit.dur) {
        if (rnd() < 0.28 && Math.hypot(frameX - flit.x, frameY - flit.y) > 210 * sc * K) {
          flit.state = 'bask'; flit.ty = clampv(flit.y + lrand(-30, 30), 140, Math.max(141, WH - 90)); flit.tx = flit.x; flit.th = 3 * K; flit.t = 0; flit.baskT = lrand(3.5, 8.5); flit.flee = 0; flit.landing = 0; flit.yawT = Math.PI * 0.5 + lrand(-0.45, 0.45);
          ev('butterfly:bask');
        } else flitPickTarget();
      }
    } else if (flit.state === 'flee') {
      if (dist < 48 || flit.t > flit.dur * 1.4) {
        flit.state = 'flutter'; flit.flee = 0; flit.t = 0; flit.flapAmp = 1; flitPickTarget();
      }
    }
  }
  function flitWingCurve(c, pts){
    var n = pts.length;
    c.beginPath();
    c.moveTo((pts[n - 1].x + pts[0].x) * 0.5, (pts[n - 1].y + pts[0].y) * 0.5);
    for (var i = 0; i < n; i++) {
      var p = pts[i], q = pts[(i + 1) % n];
      c.quadraticCurveTo(p.x, p.y, (p.x + q.x) * 0.5, (p.y + q.y) * 0.5);
    }
    c.closePath();
  }
  function drawFlitWingSide(c, Kf, pal, wp, s, flit){
    var foreUV = [[1.5, 2.2], [7, 5.6], [15, 7.0], [24, 5.4], [26.5, 1.8], [21, -0.8], [12, -2.0], [3, -1.2]];
    var hindUV = [[1.5, -0.8], [10, -1.6], [18, -2.9], [20.5, -7.2], [14.5, -11.2], [6.5, -10.6], [2, -6.6], [1.2, -3.0]];
    function mapUV(uv, sc, ou, ov){
      var r = [];
      for (var i = 0; i < uv.length; i++) r.push(wp(s, uv[i][0] * sc + (ou || 0), uv[i][1] * sc + (ov || 0)));
      return r;
    }
    function drawOne(kind, uv, fillMain, fillIn, isFore){
      var outer = mapUV(uv, 1, 0, 0);
      flitWingCurve(c, outer);
      c.strokeStyle = '#FFFFFF'; c.lineWidth = 3.6 * Kf; c.lineJoin = 'round'; c.stroke();
      c.fillStyle = fillMain; c.fill();
      c.save(); flitWingCurve(c, outer); c.clip();
      flitWingCurve(c, outer); c.strokeStyle = pal.edge; c.lineWidth = 6.2 * Kf; c.lineJoin = 'round'; c.stroke();
      flitWingCurve(c, mapUV(uv, 0.7, 0.9, 0.2)); c.fillStyle = fillIn; c.fill();
      var veins = isFore
        ? [[[2, 0.2], [24.0, 4.0]], [[2, 0.2], [25.6, 1.6]], [[2, 0.2], [21, -0.6]], [[2, 0.2], [12, -1.7]], [[2, 0.2], [8, 4.8]]]
        : [[[1.6, -0.6], [18, -3.4]], [[1.6, -0.6], [19.5, -7.8]], [[1.6, -0.6], [13, -10.2]], [[1.6, -0.6], [6, -9.4]]];
      c.strokeStyle = 'rgba(20,30,60,.32)'; c.lineWidth = 1.15 * Kf; c.lineCap = 'round';
      for (var vi = 0; vi < veins.length; vi++) {
        var a = wp(s, veins[vi][0][0], veins[vi][0][1]), b = wp(s, veins[vi][1][0], veins[vi][1][1]);
        c.beginPath(); c.moveTo(a.x, a.y); c.lineTo(b.x, b.y); c.stroke();
      }
      function spot(u, v, rad, col, col2, alpha) {
        var p = wp(s, u, v), rr = rad * Kf * p.f;
        if (alpha != null) c.globalAlpha = alpha;
        c.beginPath(); c.arc(p.x, p.y, rr, 0, TAU); c.fillStyle = col; c.fill();
        if (col2) { c.beginPath(); c.arc(p.x, p.y, rr * 0.48, 0, TAU); c.fillStyle = col2; c.fill(); }
        c.globalAlpha = 1;
      }
      if (isFore) {
        spot(16.5, 3.2, 2.9, pal.spot, pal.acc);
        spot(10.0, 4.4, 2.2, pal.spot, pal.acc);
        spot(21.5, 2.4, 1.5, '#FFFFFF', null, 0.62);
        spot(6.2, -0.2, 1.5, '#FFFFFF', null, 0.35);
      } else {
        spot(10.0, -5.2, 2.5, pal.spot, pal.acc);
        spot(15.2, -7.4, 1.7, pal.spot, pal.acc);
        spot(6.5, -8.4, 1.2, '#FFFFFF', null, 0.4);
      }
      c.restore();
    }
    drawOne('hind', hindUV, pal.topD, pal.mid, false);
    drawOne('fore', foreUV, pal.top, pal.mid, true);
  }
  function drawFlitBody3D(c, Kf, pal, P, flit){
    // legs while basking (under the thorax)
    if (flit.state === 2) {
      for (var pass = 0; pass < 2; pass++) {
        c.strokeStyle = pass === 0 ? '#FFFFFF' : pal.bodyD;
        c.lineWidth = pass === 0 ? 3.0 * Kf : 1.4 * Kf; c.lineCap = 'round'; c.lineJoin = 'round';
        for (var side = -1; side <= 1; side += 2) {
          for (var li = 0; li < 3; li++) {
            var ry = -0.2 - li * 1.7;
            var a = P(0.2, ry, side * 2.5), b = P(1.4, ry - 1.4, side * 4.8), d = P(2.4, ry - 3.4, side * 5.8);
            c.beginPath(); c.moveTo(a.x, a.y); c.lineTo(b.x, b.y); c.lineTo(d.x, d.y); c.stroke();
          }
        }
      }
    }
    var segs = [
      { x: 0, y: -10.0, z: 0, r: 2.0, col: pal.bodyD },
      { x: 0, y: -7.6, z: 0, r: 2.5, col: pal.body },
      { x: 0, y: -5.0, z: 0, r: 2.9, col: pal.bodyD },
      { x: 0, y: -2.3, z: 0, r: 3.4, col: pal.body },
      { x: 0, y: 1.4, z: 0, r: 4.7, col: pal.body },
      { x: 0, y: 8.0, z: 0, r: 3.8, col: pal.body }
    ];
    for (var i = 0; i < segs.length; i++) segs[i].p = P(segs[i].x, segs[i].y, segs[i].z);
    for (var w = 0; w < segs.length; w++) {
      var q0 = segs[w], rr0 = q0.r * Kf * q0.p.f;
      c.beginPath(); c.arc(q0.p.x, q0.p.y, rr0 + 2.3 * Kf, 0, TAU); c.fillStyle = '#FFFFFF'; c.fill();
    }
    segs.sort(function(a, b){ return a.p.z - b.p.z; });
    for (var j = 0; j < segs.length; j++) {
      var s = segs[j];
      sphereFill(c, s.p, s.r, Kf, s.col, false);
    }
    // thorax / head highlights
    var ps = segs[4].p;
    c.beginPath(); c.arc(ps.x - 1.2 * Kf, ps.y - 1.4 * Kf, 1.8 * Kf * ps.f, 0, TAU); c.fillStyle = 'rgba(255,255,255,.2)'; c.fill();
    // antennae
    var sway = Math.sin((flit.t || 0) * 2.3) * 0.6;
    for (var side2 = -1; side2 <= 1; side2 += 2) {
      var ap = [[0.2, 10.2, side2 * 1.2], [0.9, 13.8, side2 * 3.4 + sway * 0.3], [1.8, 17.0, side2 * 6.0 + sway * 0.6], [2.6, 19.2, side2 * 8.4 + sway]];
      var pp = [];
      for (var ai = 0; ai < ap.length; ai++) pp.push(P(ap[ai][0], ap[ai][1], ap[ai][2]));
      for (var pass2 = 0; pass2 < 2; pass2++) {
        c.strokeStyle = pass2 === 0 ? '#FFFFFF' : pal.bodyD;
        c.lineWidth = pass2 === 0 ? 3.0 * Kf : 1.5 * Kf; c.lineCap = 'round'; c.lineJoin = 'round';
        c.beginPath(); c.moveTo(pp[0].x, pp[0].y);
        for (var pi = 1; pi < pp.length; pi++) c.lineTo(pp[pi].x, pp[pi].y);
        c.stroke();
      }
      var tip = pp[pp.length - 1];
      c.beginPath(); c.arc(tip.x, tip.y, 1.15 * Kf * tip.f + 1.1 * Kf, 0, TAU); c.fillStyle = '#FFFFFF'; c.fill();
      c.beginPath(); c.arc(tip.x, tip.y, 1.15 * Kf * tip.f, 0, TAU); c.fillStyle = pal.bodyD; c.fill();
    }
    // eyes (front-sides of head)
    for (var side3 = -1; side3 <= 1; side3 += 2) {
      var en = v3rot(2.4, 0.3, side3 * 2.3, flit.yaw || 0, flit.pitchF || 0, flit.rollB || 0);
      if (en[2] > -0.15) {
        var ep = P(2.5, 8.4, side3 * 2.25);
        var er = 2.0 * Kf * ep.f * (0.6 + 0.4 * Math.max(0, Math.min(1, en[2] + 0.15)));
        c.beginPath(); c.arc(ep.x, ep.y, er, 0, TAU); c.fillStyle = '#101728'; c.fill();
        c.beginPath(); c.arc(ep.x + er * 0.28, ep.y - er * 0.3, er * 0.32, 0, TAU); c.fillStyle = '#FFFFFF'; c.fill();
      }
    }
  }
  // =================== skinned triangle mesh core (bones + vertex weights + lighting) ===================
  function rotAxisPt(x, y, z, piv, axis, ang){
    var px = x - piv[0], py = y - piv[1], pz = z - piv[2], c = Math.cos(ang), s = Math.sin(ang), nx = px, ny = py, nz = pz;
    if (axis === 0) { ny = py * c - pz * s; nz = py * s + pz * c; }
    else if (axis === 1) { nx = px * c + pz * s; nz = -px * s + pz * c; }
    else { nx = px * c - py * s; ny = px * s + py * c; }
    return [piv[0] + nx, piv[1] + ny, piv[2] + nz];
  }
  function mixCol(a, b, t){ t = t < 0 ? 0 : t > 1 ? 1 : t; return [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t]; }
  function addTri(mesh, a, b, c, ds){ mesh.tris.push([a, b, c, ds ? 1 : 0]); }
  function addQuad(mesh, a, b, c, d, ds){ addTri(mesh, a, b, c, ds); addTri(mesh, a, c, d, ds); }
  function meshVert(mesh, x, y, z, col, bone, w){ mesh.verts.push({ x: x, y: y, z: z, c: col, b: bone, w: w == null ? 1 : w }); return mesh.verts.length - 1; }
  function meshEllipsoid(mesh, cx, cy, cz, rx, ry, rz, lon, lat, colFn, bone, w){
    var rows = [];
    var top = meshVert(mesh, cx, cy + ry, cz, colFn(0, 1, 0), bone, w);
    for (var k = 1; k < lat; k++) {
      var th = -Math.PI / 2 + k * Math.PI / lat, row = [], y = Math.sin(th), rr = Math.cos(th);
      for (var j = 0; j < lon; j++) {
        var a = j / lon * TAU, nx = rr * Math.cos(a), nz = rr * Math.sin(a);
        row.push(meshVert(mesh, cx + nx * rx, cy + y * ry, cz + nz * rz, colFn(nx, y, nz), bone, w));
      }
      rows.push(row);
    }
    var bot = meshVert(mesh, cx, cy - ry, cz, colFn(0, -1, 0), bone, w);
    for (var j2 = 0; j2 < lon; j2++) {
      addTri(mesh, top, rows[0][j2], rows[0][(j2 + 1) % lon], false);
      var lr = rows[rows.length - 1];
      addTri(mesh, bot, lr[(j2 + 1) % lon], lr[j2], false);
    }
    for (var k2 = 0; k2 < rows.length - 1; k2++) {
      var r0 = rows[k2], r1 = rows[k2 + 1];
      for (var j3 = 0; j3 < lon; j3++) {
        var a0 = r0[j3], a1 = r0[(j3 + 1) % lon], b0 = r1[j3], b1 = r1[(j3 + 1) % lon];
        addQuad(mesh, a0, b0, b1, a1, false);
      }
    }
  }
  function meshBlade3D(mesh, r, t, wdir, w, col, tipCol, bone, wRoot, wTip, ds){
    // quad blade in 3D: root +- w*perp, tip +- w*0.45*perp
    var v0 = meshVert(mesh, r[0] + wdir[0] * w, r[1] + wdir[1] * w, r[2] + wdir[2] * w, col, bone, wRoot);
    var v1 = meshVert(mesh, r[0] - wdir[0] * w, r[1] - wdir[1] * w, r[2] - wdir[2] * w, col, bone, wRoot);
    var v2 = meshVert(mesh, t[0] - wdir[0] * w * 0.42, t[1] - wdir[1] * w * 0.42, t[2] - wdir[2] * w * 0.42, tipCol || col, bone, wTip);
    var v3 = meshVert(mesh, t[0] + wdir[0] * w * 0.42, t[1] + wdir[1] * w * 0.42, t[2] + wdir[2] * w * 0.42, tipCol || col, bone, wTip);
    addQuad(mesh, v0, v2, v3, v1, ds);
  }
  var MESH_CAMD = 230;
  function renderSkinnedMesh(c, mesh, boneFn, P, K, outlineW, lx, ly, lz){
    var nv = mesh.verts.length, sv = new Array(nv), i, j, tris = [], nt = mesh.tris.length;
    var M = P.m, mcx = M.cx, mcy = M.cy, mK = M.K, mcam = M.camD;
    var mcp = M.cp, msp = M.sp, mcr = M.cr, msr = M.sr, mcyw = M.cy, msyw = M.sy, mce = M.ce, mse = M.se;
    for (i = 0; i < nv; i++) {
      var v = mesh.verts[i], bp = boneFn(v.b, v.x, v.y, v.z), w = v.w;
      var ax = bp[0] * w + v.x * (1 - w), ay = bp[1] * w + v.y * (1 - w), az = bp[2] * w + v.z * (1 - w);
      var x1 = ax * mcp - ay * msp, y1 = ax * msp + ay * mcp;
      var y2 = y1 * mcr - az * msr, z2 = y1 * msr + az * mcr;
      var x3 = x1 * mcyw - z2 * msyw, y3 = y2, z3 = x1 * msyw + z2 * mcyw;
      var yc = y3 * mce - z3 * mse, zc = y3 * mse + z3 * mce;
      var f = mcam / Math.max(36, mcam - zc);
      sv[i] = { x: mcx + x3 * f * mK, y: mcy - yc * f * mK, z: zc, lx: ax, ly: ay, lz: az, c: v.c };
    }
    if (!mesh._lay) {
      var lay = new Array(nt);
      for (i = 0; i < nt; i++) {
        var bn = mesh.verts[mesh.tris[i][0]].b;
        lay[i] = bn === 'root' ? 'body' : (bn === 'head' || bn === 'jaw' || bn === 'crest') ? 'head'
          : bn.indexOf('wIn') === 0 || bn.indexOf('wMid') === 0 || bn.indexOf('wTip') === 0 ? (bn.charAt(bn.length - 1) === 'L' ? 'wingL' : 'wingR')
          : bn.indexOf('tail') === 0 ? 'tail' : bn.indexOf('leg') === 0 ? 'leg' : 'body';
      }
      mesh._lay = lay;
    }
    var mlay = mesh._lay;
    for (i = 0; i < nt; i++) {
      var t = mesh.tris[i], A = sv[t[0]], B = sv[t[1]], C = sv[t[2]];
      var vax = B.lx - A.lx, vay = B.ly - A.ly, vaz = B.lz - A.lz;
      var vbx = C.lx - A.lx, vby = C.ly - A.ly, vbz = C.lz - A.lz;
      var nx = vay * vbz - vaz * vby, ny = vaz * vbx - vax * vbz, nz = vax * vby - vay * vbx;
      var nl = Math.sqrt(nx * nx + ny * ny + nz * nz) || 1; nx /= nl; ny /= nl; nz /= nl;
      var r1x = nx * mcp - ny * msp, r1y = nx * msp + ny * mcp;
      var r2y = r1y * mcr - nz * msr, r2z = r1y * msr + nz * mcr;
      var r3y = r2y, r3z = r1x * msyw + r2z * mcyw;
      var rny = r3y * mce - r3z * mse, rnz = r3y * mse + r3z * mce;
      if (!t[3] && rnz < 0.0) continue;
      if (t[3] && rnz < 0) { rny = -rny; rnz = -rnz; }
      var diff = rny * 0.46 + rnz * 0.9 - 0.06;
      if (diff < 0) diff = 0;
      var shade = 0.70 + 0.46 * diff; if (shade > 1.26) shade = 1.26;
      var cr = (A.c[0] + B.c[0] + C.c[0]) * (shade / 3), cg = (A.c[1] + B.c[1] + C.c[1]) * (shade / 3), cb = (A.c[2] + B.c[2] + C.c[2]) * (shade / 3);
      if (cr > 252) cr = 252; if (cg > 252) cg = 252; if (cb > 252) cb = 252;
      var sx1 = B.x, sy1 = B.y, sx2 = C.x, sy2 = C.y;
      var sarea = (B.x - A.x) * (C.y - A.y) - (B.y - A.y) * (C.x - A.x);
      if (sarea < 0) { var tx0 = sx1; sx1 = sx2; sx2 = tx0; var ty0 = sy1; sy1 = sy2; sy2 = ty0; }
      tris.push({ p: [A.x, A.y, sx1, sy1, sx2, sy2], z: (A.z + B.z + C.z) / 3, r: cr, g: cg, b: cb, L: mlay[i] });
    }
    if (!tris.length) return;
    // 1) white sticker rim: dilated triangle union, fill-only (fast, crisp, no giant stroke path)
    var exp = outlineW * 0.52;
    c.beginPath();
    for (i = 0; i < tris.length; i++) {
      var q = tris[i].p;
      var ecx = (q[0] + q[2] + q[4]) / 3, ecy = (q[1] + q[3] + q[5]) / 3;
      var dx0 = q[0] - ecx, dy0 = q[1] - ecy, l0 = Math.sqrt(dx0 * dx0 + dy0 * dy0) || 1;
      var dx1 = q[2] - ecx, dy1 = q[3] - ecy, l1 = Math.sqrt(dx1 * dx1 + dy1 * dy1) || 1;
      var dx2 = q[4] - ecx, dy2 = q[5] - ecy, l2 = Math.sqrt(dx2 * dx2 + dy2 * dy2) || 1;
      c.moveTo(q[0] + dx0 / l0 * exp, q[1] + dy0 / l0 * exp);
      c.lineTo(q[2] + dx1 / l1 * exp, q[3] + dy1 / l1 * exp);
      c.lineTo(q[4] + dx2 / l2 * exp, q[5] + dy2 / l2 * exp);
      c.closePath();
    }
    c.fillStyle = '#FFFFFF'; c.fill();
    // 2) group by rig layer so every fill path stays in a small bounding box (keeps overdraw low), sort layers back-to-front
    var layers = {}, lkeys = [];
    for (i = 0; i < tris.length; i++) {
      var tr = tris[i], lb = layers[tr.L];
      if (!lb) { lb = layers[tr.L] = { zs: 0, n: 0, list: [] }; lkeys.push(tr.L); }
      lb.zs += tr.z; lb.n++; lb.list.push(tr);
    }
    lkeys.sort(function(a, b){ return layers[a].zs / layers[a].n - layers[b].zs / layers[b].n; });
    // Slight per-triangle dilation closes anti-aliased hairline seams between quantized color buckets without
    // needing a second full-silhouette pass (halves the per-frame op stream and raster work).
    function addTriPath(pp){
      var tx2 = (pp[0] + pp[2] + pp[4]) / 3, ty2 = (pp[1] + pp[3] + pp[5]) / 3;
      var ex0 = pp[0] - tx2, ey0 = pp[1] - ty2, el0 = Math.sqrt(ex0 * ex0 + ey0 * ey0) || 1, k0 = 1 + 0.45 / el0;
      var ex1 = pp[2] - tx2, ey1 = pp[3] - ty2, el1 = Math.sqrt(ex1 * ex1 + ey1 * ey1) || 1, k1 = 1 + 0.45 / el1;
      var ex2 = pp[4] - tx2, ey2 = pp[5] - ty2, el2 = Math.sqrt(ex2 * ex2 + ey2 * ey2) || 1, k2 = 1 + 0.45 / el2;
      c.moveTo(tx2 + ex0 * k0, ty2 + ey0 * k0); c.lineTo(tx2 + ex1 * k1, ty2 + ey1 * k1); c.lineTo(tx2 + ex2 * k2, ty2 + ey2 * k2); c.closePath();
    }
    for (var lk = 0; lk < lkeys.length; lk++) {
      var ldat = layers[lkeys[lk]], list = ldat.list, minZ = 1e9, maxZ = -1e9;
      for (i = 0; i < list.length; i++) { var z0 = list[i].z; if (z0 < minZ) minZ = z0; if (z0 > maxZ) maxZ = z0; }
      var zr = Math.max(0.001, maxZ - minZ), bandN = list.length > 24 ? 3 : 1;
      var buckets = [], keys = [];
      for (i = 0; i < list.length; i++) {
        var t2 = list[i];
        var band = bandN > 1 ? Math.floor((t2.z - minZ) / zr * bandN) : 0; if (band >= bandN) band = bandN - 1;
        var ir = Math.round(t2.r / 26), ig = Math.round(t2.g / 26), ib = Math.round(t2.b / 26);
        if (ir > 9) ir = 9; if (ig > 9) ig = 9; if (ib > 9) ib = 9;
        var key = (band * 1000 + ir * 100 + ig * 10 + ib), bk = buckets[key];
        if (!bk) { bk = buckets[key] = { band: band, zs: 0, n: 0, rgb: 'rgb(' + Math.min(242, ir * 26) + ',' + Math.min(242, ig * 26) + ',' + Math.min(242, ib * 26) + ')', list: [] }; keys.push(key); }
        bk.zs += t2.z; bk.n++; bk.list.push(t2.p);
      }
      keys.sort(function(a, b){ var A2 = buckets[a], B2 = buckets[b]; return A2.band !== B2.band ? A2.band - B2.band : A2.zs / A2.n - B2.zs / B2.n; });
      for (j = 0; j < keys.length; j++) {
        var grp = buckets[keys[j]];
        c.beginPath(); for (i = 0; i < grp.list.length; i++) addTriPath(grp.list[i]);
        c.fillStyle = grp.rgb; c.fill();
      }
    }
  }
  function meshFeather3D(mesh, r, t, wRoot, col, tipCol, bone, lift, taper){
    var dx = t[0] - r[0], dy = t[1] - r[1], dz = t[2] - r[2];
    var len = Math.hypot(dx, dz) || 0.001;
    var px = -dz / len, pz = dx / len;
    var ts = taper || [1, 0.9, 0.72, 0.16];
    var rows = [];
    for (var k = 0; k < 3; k++) {
      var s = k / 2;
      var cx = r[0] + dx * s, cy = r[1] + dy * s + (lift || 0) * Math.sin(s * Math.PI), cz = r[2] + dz * s;
      var hw = wRoot * ts[Math.min(ts.length - 1, Math.round(s * (ts.length - 1)))];
      var cc = col;
      if (tipCol) cc = k === 2 ? tipCol : (k === 1 ? mixCol(col, tipCol, 0.34) : col);
      rows.push([
        meshVert(mesh, cx + px * hw, cy, cz + pz * hw, cc, bone, 1),
        meshVert(mesh, cx - px * hw, cy, cz - pz * hw, cc, bone, 1)
      ]);
    }
    for (var q = 0; q < 2; q++) {
      var a0 = rows[q][0], a1 = rows[q][1], b0 = rows[q + 1][0], b1 = rows[q + 1][1];
      addQuad(mesh, a0, b0, b1, a1, true);
    }
  }
  // ---- bird skinned mesh ----
  var birdMeshCache = null;
  function getBirdMesh(){
    if (birdMeshCache) return birdMeshCache;
    var m = { verts: [], tris: [] };
    var blue = [76, 144, 216], darkB = [59, 123, 196], lightB = [107, 168, 232], cream = [238, 246, 255], whiteC = [248, 251, 255];
    // body (denser ellipsoid for a smooth silhouette)
    meshEllipsoid(m, -0.8, -0.4, 0, 14.5, 10.6, 10.2, 10, 5, function(nx, ny, nz){
      var belly = Math.max(0, (nx * 0.45 - ny * 0.62)) * 1.25; belly = Math.min(1, belly);
      var col = mixCol(blue, cream, belly);
      col = mixCol(col, darkB, Math.max(0, ny) * 0.42);
      return col;
    }, 'root', 1);
    // head
    meshEllipsoid(m, 9.8, 9.8, 0, 7.8, 7.8, 7.8, 10, 5, function(nx, ny, nz){
      var col = mixCol([88, 160, 232], [107, 187, 242], Math.max(0, -ny * 0.6 + nz * 0.2));
      col = mixCol(col, [68, 136, 214], Math.max(0, ny) * 0.45 + Math.max(0, -nx) * 0.25);
      var bib = Math.max(0, nx * 0.65 - ny * 0.5) * 1.15; return mixCol(col, whiteC, Math.min(1, bib));
    }, 'head', 1);
    // upper beak (4-sided cone pointing +X)
    var b0 = meshVert(m, 15.8, 12.0, 0, [246, 172, 74], 'head', 1);
    var b1 = meshVert(m, 15.8, 8.8, 0, [221, 138, 52], 'head', 1);
    var b2 = meshVert(m, 15.8, 10.2, 3.1, [244, 166, 64], 'head', 1);
    var b3 = meshVert(m, 15.8, 10.2, -3.1, [228, 146, 56], 'head', 1);
    var tip = meshVert(m, 28.0, 10.2, 0, [248, 180, 82], 'head', 1);
    addTri(m, b0, b2, tip, false); addTri(m, b2, b1, tip, false); addTri(m, b1, b3, tip, false); addTri(m, b3, b0, tip, false);
    // lower beak (hinged jaw bone)
    var lb0 = meshVert(m, 15.4, 9.2, 0, [206, 122, 42], 'jaw', 1);
    var lb1 = meshVert(m, 15.4, 7.9, 0, [192, 110, 36], 'jaw', 1);
    var lb2 = meshVert(m, 15.5, 8.5, 2.5, [208, 126, 44], 'jaw', 1);
    var lb3 = meshVert(m, 15.5, 8.5, -2.5, [198, 116, 38], 'jaw', 1);
    var ltip = meshVert(m, 24.2, 6.7, 0, [224, 142, 52], 'jaw', 1);
    addTri(m, lb0, ltip, lb2, false); addTri(m, lb2, ltip, lb1, false); addTri(m, lb1, ltip, lb3, false); addTri(m, lb3, ltip, lb0, false);
    // crest feathers (crest bone)
    for (var ci = 0; ci < 3; ci++) {
      var cr0 = [7.8 - ci * 0.8, 16.4, -1.0 + ci * 1.0];
      var cr1 = [3.2 - ci * 1.1, 23.0 - ci * 0.7, -1.6 + ci * 1.6];
      meshBlade3D(m, cr0, cr1, [0, 0, 1], 1.7, ci === 1 ? [78, 144, 218] : [63, 126, 198], [53, 110, 182], 'crest', 1, 1, true);
    }
    // tail feathers (5 separate bones for fan and side wag)
    for (var ti = 0; ti < 5; ti++) {
      var tt = (ti - 2) / 2, ang = tt * 0.24, len = 21.0 - Math.abs(tt) * 2.4;
      var root = [-11.6, 0.8, tt * 1.2];
      var tip2 = [-11.6 - Math.cos(ang) * len, 1.0 + 0.03 * len, tt * 1.2 + Math.sin(ang) * len];
      meshFeather3D(m, root, tip2, 2.35, ti % 2 ? [53, 111, 182] : [45, 98, 166], [31, 67, 122], 'tail' + ti, 0.55);
    }
    // wings: inner arm+secondaries (shoulder bone), mid hand primaries (wrist bone), outer hand primaries (hand-tip bone)
    for (var s = -1; s <= 1; s += 2) {
      var sn = s < 0 ? 'L' : 'R';
      var sh = [-1.2, 3.0, s * 3.2];
      var wIn = 'wIn' + sn, wMid = 'wMid' + sn, wTip = 'wTip' + sn;
      // arm strip
      meshFeather3D(m, [sh[0] + 0.3, sh[1], sh[2] + s * 0.2], [sh[0] - 1.1, sh[1], sh[2] + s * 9.0], 2.55, [88, 150, 222], [78, 142, 214], wIn, 0.18, [0.92, 1.0, 0.96, 0.84]);
      // secondaries
      for (var j2 = 3; j2 >= 0; j2--) {
        var fan = 1.02 + j2 * 0.14, lenS = 10.8 - j2 * 0.65;
        var rU = 3.2 + j2 * 1.42, rX = -0.55 - j2 * 0.24;
        var tU = rU + Math.cos(fan) * lenS, tX = rX - Math.sin(fan) * lenS;
        meshFeather3D(m, [sh[0] + rX, sh[1], sh[2] + s * rU], [sh[0] + tX, sh[1], sh[2] + s * tU], 3.05, j2 % 2 ? [78, 142, 214] : [68, 131, 204], [50, 104, 172], wIn, 0.22);
      }
      // primaries along a swept hand line; inner 3 on wrist bone, outer 3 on hand-tip bone
      for (var k = 0; k < 6; k++) {
        var rU2 = 8.9 + k * 1.22, rX2 = -1.55 - k * 0.32;
        var fan2 = 0.96 - k * 0.148;
        var len2 = 8.4 + k * 1.52;
        var tU2 = rU2 + Math.cos(fan2) * len2, tX2 = rX2 - Math.sin(fan2) * len2;
        var bName = k < 3 ? wMid : wTip;
        var c0 = k % 2 ? [62, 127, 203] : [53, 110, 184];
        var wRoot = 2.85 - k * 0.08;
        meshFeather3D(m, [sh[0] + rX2, sh[1], sh[2] + s * rU2], [sh[0] + tX2, sh[1], sh[2] + s * tU2], wRoot, c0, [39, 80, 138], bName, 0.30);
      }
    }
    // legs: upper/lower segments + toes on the lower bone
    for (var ls = -1; ls <= 1; ls += 2) {
      var ln = ls < 0 ? 'L' : 'R';
      var bu = 'legU_' + ln, bl = 'legD_' + ln;
      var hip = [0.3, -5.8, ls * 2.6], knee = [0.9, -9.2, ls * 2.8], foot = [1.9, -12.8, ls * 2.9];
      var legC = [239, 156, 60], legD = [214, 132, 44];
      // crossed ribbon sticks for upper & lower leg
      for (var ax = 0; ax < 2; ax++) {
        var wd = ax === 0 ? [1, 0, 0] : [0, 0, 1];
        meshBlade3D(m, hip, knee, wd, 0.86, legC, legD, bu, 1, 1, true);
        meshBlade3D(m, knee, foot, wd, 0.72, legC, legD, bl, 1, 1, true);
      }
      // toes
      meshBlade3D(m, foot, [5.5, -13.1, ls * 2.95], [0, 1, 0], 0.62, legC, legD, bl, 1, 1, true);
      meshBlade3D(m, foot, [0.3, -13.6, ls * 4.7], [1, 0, 0], 0.58, legC, legD, bl, 1, 1, true);
      meshBlade3D(m, foot, [-1.2, -12.9, ls * 2.8], [0, 1, 0], 0.55, legC, legD, bl, 1, 1, true);
    }
    birdMeshCache = m; return m;
  }
  function birdBoneFn(b, x, y, z){
    var fold = bird.fold == null ? 0 : bird.fold, A = bird.flapA || 0.1;
    var ph = bird.flapPhase || 0, amp = (bird.glide == null ? 1 : bird.glide);
    if (b === 'root') return [x, y, z];
    if (b === 'head' || b === 'jaw' || b === 'crest') {
      var q = [x, y, z];
      if (b === 'jaw') q = rotAxisPt(q[0], q[1], q[2], [15.4, 8.2, 0], 2, -Math.max(0, bird.jaw || 0) * 0.34);
      if (b === 'crest') q = rotAxisPt(q[0], q[1], q[2], [8.0, 16.0, 0], 2, -(bird.crest || 0) * 0.28);
      var pkS = Math.max(0, Math.min(1, bird.peck || 0)), pk = Math.sin(pkS * Math.PI);
      // real ground peck: bow the neck ~58deg and lower the head until the beak tip reaches foot level (y~-13)
      // while cancelling the idle look/tilt offsets
      var lk = (bird.look || 0) * (1 - 0.85 * pk), tl = (bird.tilt || 0) * (1 - 0.75 * pk), nk = (bird.neck || 0) * (1 - 0.6 * pk);
      var pivH = [7.2, 6.4, 0];
      q = rotAxisPt(q[0], q[1], q[2], pivH, 0, tl * 0.42 - (bird.roll || 0) * 0.35);
      q = rotAxisPt(q[0], q[1], q[2], pivH, 1, lk * 0.36);
      q = rotAxisPt(q[0], q[1], q[2], pivH, 2, nk * 0.34 - pk * 1.02 - (bird.pitch || 0) * 0.28);
      q[1] -= pk * 3.9; q[0] -= pk * 0.5;
      return q;
    }
    if (b.indexOf('tail') === 0) {
      var ti = parseInt(b.slice(4), 10) || 0, tt = (ti - 2) / 2, pivT = [-11.0, 0.8, 0];
      var qt = rotAxisPt(x, y, z, pivT, 0, tt * (bird.roll || 0) * 0.22);
      qt = rotAxisPt(qt[0], qt[1], qt[2], pivT, 1, tt * (0.05 + (bird.tailFan || 0.3) * 0.54) + (bird.tailWag || 0) * 0.55);
      qt = rotAxisPt(qt[0], qt[1], qt[2], pivT, 2, -(0.10 + (bird.tail || 0) * 0.72));
      return qt;
    }
    var ws = 0, wl = -1;
    if (b === 'wInL') { ws = -1; wl = 0; } else if (b === 'wInR') { ws = 1; wl = 0; }
    else if (b === 'wMidL') { ws = -1; wl = 1; } else if (b === 'wMidR') { ws = 1; wl = 1; }
    else if (b === 'wTipL') { ws = -1; wl = 2; } else if (b === 'wTipR') { ws = 1; wl = 2; }
    if (wl >= 0) {
      var s = ws, gw = [x, y, z];
      var lag1 = Math.sin(ph - 0.85) * 0.20 * (0.35 + 0.65 * amp);
      var lag2 = Math.sin(ph - 1.55) * 0.22 * (0.35 + 0.65 * amp);
      var A0 = A * 0.62, A1 = A * 0.25 + lag1, A2 = A * 0.13 + lag2;
      var sweepV = bird.sweep || 0;
      var pivS = [-1.2, 3.0, s * 3.2], pivW = [-2.4, 3.0, s * 11.0], pivT2 = [-4.2, 3.0, s * 16.2];
      if (wl >= 2) {
        gw = rotAxisPt(gw[0], gw[1], gw[2], pivT2, 1, -s * (fold * 0.20 + 0.015));
        gw = rotAxisPt(gw[0], gw[1], gw[2], pivT2, 0, -s * A2);
      }
      if (wl >= 1) {
        gw = rotAxisPt(gw[0], gw[1], gw[2], pivW, 1, -s * (fold * 0.34 + sweepV));
        gw = rotAxisPt(gw[0], gw[1], gw[2], pivW, 0, -s * A1);
      }
      gw = rotAxisPt(gw[0], gw[1], gw[2], pivS, 1, -s * (fold * 1.02 + sweepV * 0.55));
      gw = rotAxisPt(gw[0], gw[1], gw[2], pivS, 0, -s * A0);
      return gw;
    }
    if (b.indexOf('leg') === 0) {
      var s2 = b.charAt(b.length - 1) === 'R' ? 1 : -1;
      var lower = b.charAt(3) === 'D';
      var grounded = bird.state === 'perch' || (bird.state === 'takeoff' && bird.t < 0.10);
      var tuck = grounded ? 0 : (bird.tuck == null ? 0.8 : bird.tuck);
      var hopP2 = (grounded && bird.state === 'perch' && bird.hopT > 0) ? Math.sin(Math.max(0, Math.min(1, 1 - bird.hopT / Math.max(0.05, bird.hopDur))) * Math.PI) : 0;
      var lift = hopP2 * (bird.stepAmt || 0) * (1 - tuck);
      var hipP = [0.3, -5.8, s2 * 2.6], kneeP = [0.9, -9.2, s2 * 2.8];
      var ql = [x, y, z];
      if (lower) ql = rotAxisPt(ql[0], ql[1], ql[2], kneeP, 2, tuck * 1.50 + lift * 0.30);
      ql = rotAxisPt(ql[0], ql[1], ql[2], hipP, 2, -tuck * 1.12 + lift * 0.42);
      return ql;
    }
    return [x, y, z];
  }
  function drawBirdToy(c) {
    if (!bird) resetBird(null);
    var K = birdScale(), U = { x: bird.x, y: bird.y - bird.h - 8 * K };
    if (bird.h < 90 * K) {
      var sh = Math.max(0, 1 - bird.h / (90 * K));
      c.fillStyle = 'rgba(0,0,0,' + (0.09 * sh).toFixed(3) + ')';
      for (var si = 0; si < 4; si++) { var sr = (9 + si * 2.8) * K * (0.45 + 0.55 * sh); c.beginPath(); c.ellipse(bird.x + si * 0.6, bird.y + 2 * K, sr, sr * .34, 0, 0, TAU); c.fill(); }
    }
    drawFeathers(c, K, bird.feathers);
    c.save(); c.translate(U.x, U.y);
    var yaw = bird.yaw || 0, pitch = bird.pitch || 0, roll = bird.roll || 0;
    var P = makeProj(0, 0, K, yaw, pitch, roll);
    renderSkinnedMesh(c, getBirdMesh(), birdBoneFn, P, K, 2.4 * K, yaw, pitch, roll);
    // eyes projected through the same head bone (surface details on the skinned head)
    for (var s2 = -1; s2 <= 1; s2 += 2) {
      var en0 = [6.0, 1.0, s2 * 4.2];
      var ebone = birdBoneFn('head', 9.8 + en0[0], 9.8 + en0[1], s2 * 4.2);
      var rn = v3rot(en0[0], en0[1], en0[2], yaw, pitch, roll);
      if (rn[2] > -0.12) {
        var ep = P(ebone[0], ebone[1], ebone[2]);
        var er = 2.45 * K * ep.f * (0.58 + 0.42 * Math.max(0, Math.min(1, rn[2] + 0.12)));
        c.beginPath(); c.arc(ep.x, ep.y, er + 1.0 * K, 0, TAU); c.fillStyle = '#FFFFFF'; c.fill();
        c.beginPath(); c.arc(ep.x, ep.y, er, 0, TAU); c.fillStyle = '#12203A'; c.fill();
        c.beginPath(); c.arc(ep.x, ep.y, er * 0.72, 0, TAU); c.fillStyle = '#4E3B2A'; c.fill();
        c.beginPath(); c.arc(ep.x + er * 0.06, ep.y, er * 0.54, 0, TAU); c.fillStyle = '#0E182E'; c.fill();
        c.beginPath(); c.arc(ep.x + er * 0.28, ep.y - er * 0.28, er * 0.32, 0, TAU); c.fillStyle = '#FFFFFF'; c.fill();
        if ((bird.blink || 0) > 0.12) { c.save(); c.beginPath(); c.arc(ep.x, ep.y, er + 0.3 * K, 0, TAU); c.clip(); c.beginPath(); c.moveTo(ep.x - er * 1.4, ep.y - er * 1.4); c.lineTo(ep.x + er * 1.4, ep.y - er * 1.4); c.lineTo(ep.x + er * 1.4, ep.y - er + Math.min(1, bird.blink * 1.4) * 2.9 * K); c.lineTo(ep.x - er * 1.4, ep.y - er + Math.min(1, bird.blink * 1.4) * 2.9 * K); c.closePath(); c.fillStyle = '#4E93DA'; c.fill(); c.restore(); }
      }
    }
    c.restore();
  }

  // =================== butterfly skinned mesh ===================
  var flitMeshCache = [null, null, null];
  function getFlitMesh(palIdx){
    if (flitMeshCache[palIdx]) return flitMeshCache[palIdx];
    var pal = FLIT_PALS[palIdx % 3];
    function hex(h){ return [parseInt(h.slice(1,3),16), parseInt(h.slice(3,5),16), parseInt(h.slice(5,7),16)]; }
    var cBody = hex(pal.body), cBodyD = hex(pal.bodyD), cTop = hex(pal.top), cTopD = hex(pal.topD), cMid = hex(pal.mid), cEdge = hex(pal.edge), cSpot = hex(pal.spot), cAcc = hex(pal.acc);
    var m = { verts: [], tris: [] };
    // body tube along Y (10 rings x 6 sides) for a rounder, cleaner body silhouette
    var ys = [10.8, 9.6, 8.0, 6.2, 4.0, 1.5, -1.2, -4.2, -7.2, -10.0, -12.0];
    var rs = [0.8, 2.5, 3.6, 4.7, 4.5, 3.8, 3.3, 2.8, 2.2, 1.5, 0.4];
    var rows = [], sides = 6;
    for (var k = 0; k < ys.length; k++) {
      var row = [];
      var col = k <= 2 ? mixCol(cBody, [255, 255, 255], 0.14) : (k % 2 ? cBodyD : cBody);
      for (var j = 0; j < sides; j++) {
        var a = j / sides * TAU;
        row.push(meshVert(m, Math.cos(a) * rs[k], ys[k], Math.sin(a) * rs[k], col, 'root', 1));
      }
      rows.push(row);
    }
    for (var k2 = 0; k2 < rows.length - 1; k2++) for (var j2 = 0; j2 < sides; j2++) {
      var a0 = rows[k2][j2], a1 = rows[k2][(j2 + 1) % sides], b0 = rows[k2 + 1][j2], b1 = rows[k2 + 1][(j2 + 1) % sides];
      if (k2 === 0) addTri(m, a0, b0, b1, false);
      else if (k2 === rows.length - 2) addTri(m, a0, b0, a1, false);
      else addQuad(m, a0, b0, b1, a1, false);
    }
    var topC = meshVert(m, 0, 11.4, 0, mixCol(cBody, [255, 255, 255], 0.25), 'root', 1), botC = meshVert(m, 0, -12.7, 0, cBodyD, 'root', 1);
    for (var j3 = 0; j3 < sides; j3++) { addTri(m, topC, rows[0][(j3 + 1) % sides], rows[0][j3], false); addTri(m, botC, rows[rows.length - 1][j3], rows[rows.length - 1][(j3 + 1) % sides], false); }
    // smoother 12-point wing outlines (fore + hind)
    var foreUV = [[1.4, 2.0], [5.0, 4.8], [10.5, 6.4], [16.5, 7.0], [22.0, 6.2], [25.8, 4.4], [27.0, 1.8], [24.8, -0.4], [20.0, -1.2], [14.0, -1.8], [8.0, -1.8], [3.6, -1.1]];
    var hindUV = [[1.4, -0.6], [6.0, -1.2], [11.0, -1.9], [16.0, -2.7], [19.6, -4.6], [20.4, -7.8], [18.4, -10.5], [14.4, -11.8], [9.6, -11.2], [5.8, -9.4], [3.2, -6.6], [1.8, -3.4]];
    var spots = [[16.5, 3.2, 2.9, cSpot, cAcc], [10.0, 4.4, 2.2, cSpot, cAcc], [10.0, -5.2, 2.5, cSpot, cAcc], [15.2, -7.4, 1.7, cSpot, cAcc], [22.2, 3.0, 1.25, cSpot, null], [6.8, -8.2, 1.05, cSpot, null]];
    function wingCol(u, v, outer){
      var col = mixCol(cMid, cTop, Math.max(0, Math.min(1, (u - 3.5) / 15)));
      col = mixCol(col, cTopD, Math.max(0, Math.min(1, outer * 0.55)));
      col = mixCol(col, cEdge, Math.max(0, Math.min(1, (outer - 0.78) / 0.22) * 0.92));
      for (var si2 = 0; si2 < spots.length; si2++) {
        var sp = spots[si2], dd = Math.hypot(u - sp[0], v - sp[1]);
        if (dd < sp[2]) col = mixCol(col, sp[3], Math.max(0, 1 - dd / sp[2]) * 0.92);
        if (sp[4] && dd < sp[2] * 0.44) col = mixCol(col, sp[4], 0.9);
      }
      return col;
    }
    function addWing(uv, s, bn){
      var ru = 1.8, rv = 0.2, n = uv.length;
      var cIdx = meshVert(m, rv, 0, s * ru, wingCol(ru, rv, 0), bn, 0.55);
      var params = [0.50, 0.82, 1.0], rings = [];
      for (var r = 0; r < params.length; r++) {
        var fr = params[r], rg = [];
        for (var i = 0; i < n; i++) {
          var u = ru + (uv[i][0] - ru) * fr, v = rv + (uv[i][1] - rv) * fr;
          rg.push(meshVert(m, v, 0, s * u, wingCol(u, v, fr), bn, r === 0 ? 0.72 : (r === 1 ? 0.88 : 1)));
        }
        rings.push(rg);
      }
      for (var j = 0; j < n; j++) {
        var k3 = (j + 1) % n;
        addTri(m, cIdx, rings[0][j], rings[0][k3], true);
        for (var rr = 0; rr < rings.length - 1; rr++) addQuad(m, rings[rr][j], rings[rr + 1][j], rings[rr + 1][k3], rings[rr][k3], true);
      }
    }
    for (var s = -1; s <= 1; s += 2) { var bn = s < 0 ? 'wingL' : 'wingR'; addWing(foreUV, s, bn); addWing(hindUV, s, bn); }
    flitMeshCache[palIdx] = m; return m;
  }
  function flitBoneFn(b, x, y, z){
    var A;
    if (flit.state === 'bask') A = 1.02 + 0.22 * Math.sin(flit.flapPhase * 0.9);
    else if (flit.state === 'caught') A = 0.25 + (0.5 + 0.5 * Math.sin(flit.flapPhase)) * 1.0;
    else A = 0.12 + (0.5 + 0.5 * Math.sin(flit.flapPhase)) * 1.05 * (0.5 + 0.5 * flit.flapAmp);
    if (b === 'root') return [x, y, z];
    if (b === 'wingL' || b === 'wingR') {
      var s = b === 'wingL' ? -1 : 1;
      return rotAxisPt(x, y, z, [0, 1.5, 0], 0, -s * A);
    }
    return [x, y, z];
  }
  function drawFlitToy(c) {
    if (!flit) resetFlit(null);
    var K = flitScale(), Kf = K * flit.size, palIdx = flit.pal % 3, U = flitScreen();
    var shA = 0.09 * Math.max(0.15, 1 - flit.h / (150 * K));
    c.fillStyle = 'rgba(0,0,0,' + shA.toFixed(3) + ')';
    for (var si = 0; si < 3; si++) { var sr = (7 + si * 3) * K; c.beginPath(); c.ellipse(flit.x + si * 0.8, flit.gy + 3 * K, sr, sr * 0.36, 0, 0, TAU); c.fill(); }
    for (var di = 0; di < flit.dust.length; di++) { var d = flit.dust[di], al = Math.max(0, 1 - d.life / d.max); c.fillStyle = 'rgba(255,246,214,' + (0.75 * al).toFixed(3) + ')'; c.beginPath(); c.arc(d.x, d.y, d.r * K * (0.6 + 0.4 * al), 0, TAU); c.fill(); }
    c.save(); c.translate(U.x, U.y);
    var yaw = flit.yaw || 0, pitch = flit.pitchF || 0, roll = flit.rollB || 0;
    var P = makeProj(0, 0, Kf, yaw, pitch, roll, 130);
    renderSkinnedMesh(c, getFlitMesh(palIdx), flitBoneFn, P, Kf, 1.7 * Kf, yaw, pitch, roll);
    // crisp wing veins attached to the wing bones (kept subtle so the pastel palette stays airy)
    c.strokeStyle = 'rgba(34,44,88,.34)'; c.lineWidth = Math.max(0.55, 0.52 * Kf); c.lineCap = 'round'; c.lineJoin = 'round';
    c.beginPath();
    for (var sv = -1; sv <= 1; sv += 2) {
      var bnV = sv < 0 ? 'wingL' : 'wingR';
      var veins = [
        [[4.0, 2.0], [12.0, 5.4], [21.0, 4.8], [25.2, 1.8]],
        [[5.0, 0.8], [15.5, 2.6], [22.0, 1.6]],
        [[5.0, 3.2], [11.0, 5.8], [16.5, 6.3]],
        [[4.0, -1.2], [10.0, -4.2], [16.8, -5.2]],
        [[7.0, -2.4], [13.0, -7.0], [17.8, -8.8]]
      ];
      for (var vi = 0; vi < veins.length; vi++) {
        for (var pi = 0; pi < veins[vi].length; pi++) {
          var uu = veins[vi][pi][0], vv = veins[vi][pi][1];
          var bw = flitBoneFn(bnV, vv, 0, sv * uu);
          var pp = P(bw[0], bw[1], bw[2]);
          if (pi === 0) c.moveTo(pp.x, pp.y); else c.lineTo(pp.x, pp.y);
        }
      }
    }
    c.stroke();
    // antennae + eyes + legs as rig-attached surface details
    var pal = FLIT_PALS[palIdx];
    var sway = Math.sin((flit.t || 0) * 2.3) * 0.6;
    for (var pass = 0; pass < 2; pass++) {
      c.strokeStyle = pass === 0 ? '#FFFFFF' : pal.bodyD; c.lineWidth = pass === 0 ? 2.5 * Kf : 1.35 * Kf; c.lineCap = 'round'; c.lineJoin = 'round';
      c.beginPath();
      for (var side = -1; side <= 1; side += 2) {
        var ap = [[0.2, 10.2, side * 1.2], [0.9, 13.8, side * 3.4 + sway * 0.3], [1.8, 17.0, side * 6.0 + sway * 0.6], [2.6, 19.2, side * 8.4 + sway]];
        for (var ai = 0; ai < 4; ai++) { var pa = P(ap[ai][0], ap[ai][1], ap[ai][2]); if (ai === 0) c.moveTo(pa.x, pa.y); else c.lineTo(pa.x, pa.y); }
      }
      c.stroke();
    }
    for (var side = -1; side <= 1; side += 2) {
      var apT = [2.6, 19.2, side * 8.4 + sway], tip = P(apT[0], apT[1], apT[2]);
      c.beginPath(); c.arc(tip.x, tip.y, 1.15 * Kf * tip.f + 0.95 * Kf, 0, TAU); c.fillStyle = '#FFFFFF'; c.fill();
      c.beginPath(); c.arc(tip.x, tip.y, 1.15 * Kf * tip.f, 0, TAU); c.fillStyle = pal.bodyD; c.fill();
    }
    for (var side2 = -1; side2 <= 1; side2 += 2) {
      var en = v3rot(2.4, 0.3, side2 * 2.3, yaw, pitch, roll);
      if (en[2] > -0.15) {
        var ep = P(2.5, 8.4, side2 * 2.25);
        var er = 2.15 * Kf * ep.f * (0.6 + 0.4 * Math.max(0, Math.min(1, en[2] + 0.15)));
        c.beginPath(); c.arc(ep.x, ep.y, er + 0.9 * Kf, 0, TAU); c.fillStyle = '#FFFFFF'; c.fill();
        c.beginPath(); c.arc(ep.x, ep.y, er, 0, TAU); c.fillStyle = '#101728'; c.fill();
        c.beginPath(); c.arc(ep.x + er * 0.28, ep.y - er * 0.3, er * 0.32, 0, TAU); c.fillStyle = '#FFFFFF'; c.fill();
      }
    }
    if (flit.state === 'bask' || flit.state === 'caught') {
      for (var pass2 = 0; pass2 < 2; pass2++) {
        c.strokeStyle = pass2 === 0 ? '#FFFFFF' : pal.bodyD; c.lineWidth = pass2 === 0 ? 2.5 * Kf : 1.25 * Kf; c.lineCap = 'round'; c.lineJoin = 'round';
        c.beginPath();
        for (var side3 = -1; side3 <= 1; side3 += 2) for (var li = 0; li < 3; li++) {
          var ry = -0.2 - li * 1.7;
          var a = P(0.2, ry, side3 * 2.5), b = P(1.4, ry - 1.4, side3 * 4.8), dd3 = P(2.4, ry - 3.4, side3 * 5.8);
          c.moveTo(a.x, a.y); c.lineTo(b.x, b.y); c.lineTo(dd3.x, dd3.y);
        }
        c.stroke();
      }
    }
    c.restore();
  }
  // =================== crumpled paper ball: white creased paper, uneven silhouette, bob & uneven rolling speed ===================
  var PAPER = null;
  function smooth01(x){ x = x < 0 ? 0 : x > 1 ? 1 : x; return x * x * (3 - 2 * x); }
  function paperShape(ang){
    var a = ((ang % TAU) + TAU) % TAU;
    var flat = 1.0 + 0.018 * Math.sin(a * 3.0 + 0.4) + 0.009 * Math.sin(a * 5.0 + 2.1) + 0.005 * Math.sin(a * 7.0 + 0.8);
    if (a > 4.15 && a < 6.283) {
      var w = smooth01((a - 4.15) / 0.42) * smooth01((6.283 - a) / 0.36);
      if (w > 0.001) {
        var u = (a - 4.15) / 2.133;
        // compressed fold side: still visibly uneven rolling (about 15% smaller radius), but reads as a flattened crumple rather than a bite
        var steep = 1.0 - 0.13 * Math.sin(u * Math.PI) + 0.040 * Math.sin(u * Math.PI * 5.0 + 0.4) + 0.018 * Math.sin(u * Math.PI * 11.0);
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
      var w = spd / Math.max(5, rpx);   // rolling without slipping: arc length == travelled distance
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
    var seed = 20261228; var rr = function(){ seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; };
    var sph = function(){ var z = rr() * 2 - 1, a = rr() * Math.PI * 2, r = Math.sqrt(Math.max(0, 1 - z * z)); return [r * Math.cos(a), z, r * Math.sin(a)]; };
    function norm(v){ var l = Math.hypot(v[0], v[1], v[2]) || 1; return [v[0] / l, v[1] / l, v[2] / l]; }
    function basis(c){
      var up = Math.abs(c[1]) < 0.9 ? [0, 1, 0] : [1, 0, 0];
      var u = norm([up[1] * c[2] - up[2] * c[1], up[2] * c[0] - up[0] * c[2], up[0] * c[1] - up[1] * c[0]]);
      var v = [c[1] * u[2] - c[2] * u[1], c[2] * u[0] - c[0] * u[2], c[0] * u[1] - c[1] * u[0]];
      return [u, v];
    }
    // evenly distributed local crumple facets (Fibonacci centers + 3 crease vertices each)
    var facets = [], NF = 26, GA = 2.399963229728653;
    for (var i = 0; i < NF; i++) {
      var zz = 1 - 2 * (i + 0.5) / NF, rxy = Math.sqrt(Math.max(0, 1 - zz * zz)), th = i * GA;
      var c = [rxy * Math.cos(th), zz, rxy * Math.sin(th)], bs = basis(c);
      var pts = [], a0 = rr() * TAU;
      for (var k = 0; k < 3; k++) {
        var ang = a0 + k * 2.0944 + (rr() - 0.5) * 0.55, rad = 0.45 + rr() * 0.52;
        pts.push(norm([c[0] + (bs[0][0] * Math.cos(ang) + bs[1][0] * Math.sin(ang)) * rad,
                       c[1] + (bs[0][1] * Math.cos(ang) + bs[1][1] * Math.sin(ang)) * rad,
                       c[2] + (bs[0][2] * Math.cos(ang) + bs[1][2] * Math.sin(ang)) * rad]));
      }
      facets.push(pts);
    }
    // prominent sharp crease polylines
    var lines = [];
    for (var li = 0; li < 22; li++) {
      var n = 2 + Math.floor(rr() * 3), seg = [], q = sph();
      for (var lk = 0; lk < n; lk++) {
        if (lk > 0) {
          var pr = seg[seg.length - 1]; q = sph();
          if (pr[0] * q[0] + pr[1] * q[1] + pr[2] * q[2] < 0) q = [-q[0], -q[1], -q[2]];
          q = norm([pr[0] * 0.58 + q[0] * 0.42, pr[1] * 0.58 + q[1] * 0.42, pr[2] * 0.58 + q[2] * 0.42]);
        }
        seg.push(q);
      }
      lines.push(seg);
    }
    // fine paper fibres / grain (short tangent strokes)
    var fibers = [];
    for (var fi = 0; fi < 44; fi++) {
      var p = sph(), bs2 = basis(p), an = rr() * TAU, ln = 0.055 + rr() * 0.11;
      var d = [bs2[0][0] * Math.cos(an) + bs2[1][0] * Math.sin(an), bs2[0][1] * Math.cos(an) + bs2[1][1] * Math.sin(an), bs2[0][2] * Math.cos(an) + bs2[1][2] * Math.sin(an)];
      fibers.push([p, norm([p[0] + d[0] * ln, p[1] + d[1] * ln, p[2] + d[2] * ln])]);
    }
    PAPER = { facets: facets, lines: lines, fibers: fibers };
  }
  function drawPaperToy(c){
    ensurePaper();
    var A = ballPaper.b, r = A.r;
    var cen = ballPaper.center();
    var bob = paperSim.bob || 0, sq = paperSim.sq || 0;
    var cx = cen.x, cy = cen.y - bob;
    var gx = A.x, gy = A.z * VA + r * 0.06;
    var lift = Math.max(0, A.y + bob * 0.6);
    var shA = 0.10 * Math.max(0.25, 1 - lift / (r * 3.2));
    c.fillStyle = 'rgba(0,0,0,' + shA.toFixed(3) + ')';
    for (var si = 0; si < 5; si++) {
      var su = r * (1.12 - si * 0.12) * (1 + sq * 0.5);
      c.beginPath(); c.ellipse(gx + r * 0.28, gy, su, su * VA, 0, 0, TAU); c.fill();
    }
    c.save();
    c.lineCap = c.lineJoin = 'round';
    var roll = paperSim.roll || 0;
    var syS = 1 - sq * 0.9, sxS = 1 + sq * 0.65;
    var m = A.m;
    function outlinePath(scale){
      var N = 72;
      c.beginPath();
      for (var i = 0; i <= N; i++) {
        var a = i / N * TAU;
        var rr = r * paperShape(a - roll) * scale;
        var px = Math.cos(a) * rr * sxS, py = Math.sin(a) * rr * syS;
        if (i === 0) c.moveTo(cx + px, cy + py); else c.lineTo(cx + px, cy + py);
      }
      c.closePath();
    }
    function projV(f){
      var vx = m[0] * f[0] + m[1] * f[1] + m[2] * f[2];
      var vy = m[3] * f[0] + m[4] * f[1] + m[5] * f[2];
      var vz = m[6] * f[0] + m[7] * f[1] + m[8] * f[2];
      return { x: cx + vx * r * 0.94 * sxS, y: cy + (vz * VA - vy * COZ) * r * 0.94 * syS, d: vz * COZ + vy * VA, vx: vx, vy: vy, vz: vz };
    }
    // white sticker border + bright paper base
    outlinePath(1.0);
    c.strokeStyle = '#FFFFFF'; c.lineWidth = r * 0.15 + 4.5; c.stroke();
    c.fillStyle = '#F7F5EF'; c.fill();
    c.save(); outlinePath(1.0); c.clip();
    // soft volume: light upper-left, cool shadow lower-right
    c.save(); c.translate(cx - r * 0.24, cy - r * 0.28); c.rotate(-0.55);
    c.beginPath(); c.ellipse(0, 0, r * 0.82 * sxS, r * 0.6 * syS, 0, 0, TAU); c.fillStyle = 'rgba(255,254,250,.82)'; c.fill(); c.restore();
    c.save(); c.translate(cx + r * 0.28, cy + r * 0.34); c.rotate(0.5);
    c.beginPath(); c.ellipse(0, 0, r * 0.88, r * 0.54, 0, 0, TAU); c.fillStyle = 'rgba(138,145,162,.22)'; c.fill(); c.restore();
    // rotating crumpled facets, lit from upper-left-front (sorted back to front)
    var fList = [], bright = [255, 255, 251], midC = [233, 232, 226], darkC = [160, 168, 184];
    for (var i = 0; i < PAPER.facets.length; i++) {
      var f = PAPER.facets[i], p0 = projV(f[0]), p1 = projV(f[1]), p2 = projV(f[2]);
      var cxm = (p0.x + p1.x + p2.x) / 3, cym = (p0.y + p1.y + p2.y) / 3;
      var vx = (f[0][0] + f[1][0] + f[2][0]) / 3, vy = (f[0][1] + f[1][1] + f[2][1]) / 3, vz = (f[0][2] + f[1][2] + f[2][2]) / 3;
      var cvz = m[6] * vx + m[7] * vy + m[8] * vz, cvy = m[3] * vx + m[4] * vy + m[5] * vz;
      var cdepth = cvz * COZ + cvy * VA;
      if (cdepth <= 0.0) continue;
      // outward face normal in local space
      var ax = f[1][0] - f[0][0], ay = f[1][1] - f[0][1], az = f[1][2] - f[0][2];
      var bx = f[2][0] - f[0][0], by = f[2][1] - f[0][1], bz = f[2][2] - f[0][2];
      var nx = ay * bz - az * by, ny = az * bx - ax * bz, nz = ax * by - ay * bx;
      if (nx * vx + ny * vy + nz * vz < 0) { nx = -nx; ny = -ny; nz = -nz; }
      var nl = Math.hypot(nx, ny, nz) || 1; nx /= nl; ny /= nl; nz /= nl;
      var rvx = m[0] * nx + m[1] * ny + m[2] * nz, rvy = m[3] * nx + m[4] * ny + m[5] * nz, rvz = m[6] * nx + m[7] * ny + m[8] * nz;
      var upN = rvz * VA - rvy * COZ, depN = rvz * COZ + rvy * VA;
      var lum = 0.5 + 0.62 * (-rvx * 0.42 + upN * 0.60 + depN * 0.42);
      lum = Math.max(0, Math.min(1, lum));
      var col = lum >= 0.5 ? mixCol(midC, bright, (lum - 0.5) * 2) : mixCol(darkC, midC, lum * 2);
      fList.push({ z: cdepth, p0: p0, p1: p1, p2: p2, rgb: [Math.round(col[0]), Math.round(col[1]), Math.round(col[2])] });
    }
    // batch facets into a handful of paths by depth band + quantized lit colour (far fewer raster calls)
    var fBuckets = {}, fKeys = [];
    fList.sort(function(a, b){ return a.z - b.z; });
    var fzMin = fList.length ? fList[0].z : 0, fzMax = fList.length ? fList[fList.length - 1].z : 1, fzr = Math.max(0.001, fzMax - fzMin);
    for (var fi = 0; fi < fList.length; fi++) {
      var qf = fList[fi], bandF = Math.min(1, Math.floor((qf.z - fzMin) / fzr * 2));
      var qr = Math.max(0, Math.min(240, Math.round(qf.rgb[0] / 24) * 24)), qg = Math.max(0, Math.min(240, Math.round(qf.rgb[1] / 24) * 24)), qb = Math.max(0, Math.min(240, Math.round(qf.rgb[2] / 24) * 24));
      var fk = bandF + '_' + qr + '_' + qg + '_' + qb, fb2 = fBuckets[fk];
      if (!fb2) { fb2 = fBuckets[fk] = { band: bandF, zs: 0, n: 0, col: qr + ',' + qg + ',' + qb, list: [] }; fKeys.push(fk); }
      fb2.zs += qf.z; fb2.n++; fb2.list.push(qf);
    }
    fKeys.sort(function(a, b){ var A2 = fBuckets[a], B2 = fBuckets[b]; return A2.band !== B2.band ? A2.band - B2.band : A2.zs / A2.n - B2.zs / B2.n; });
    for (var fbi = 0; fbi < fKeys.length; fbi++) {
      var fg = fBuckets[fKeys[fbi]];
      c.beginPath();
      for (var fpi = 0; fpi < fg.list.length; fpi++) { var tq = fg.list[fpi]; c.moveTo(tq.p0.x, tq.p0.y); c.lineTo(tq.p1.x, tq.p1.y); c.lineTo(tq.p2.x, tq.p2.y); c.closePath(); }
      c.fillStyle = 'rgb(' + fg.col + ')'; c.fill();
    }
    // paper fibres / grain: two combined paths (light + dark)
    var fibL = [], fibD = [];
    for (var gi = 0; gi < PAPER.fibers.length; gi++) {
      var fb = PAPER.fibers[gi], fa = projV(fb[0]), fz = projV(fb[1]);
      if (fa.d < 0.04 || fz.d < 0.04) continue;
      (gi % 2 ? fibD : fibL).push([fa.x, fa.y, fz.x, fz.y]);
    }
    function strokeSegs(list, style, lw){
      if (!list.length) return;
      c.beginPath();
      for (var si = 0; si < list.length; si++) { var sg = list[si]; c.moveTo(sg[0], sg[1]); c.lineTo(sg[2], sg[3]); }
      c.strokeStyle = style; c.lineWidth = lw; c.stroke();
    }
    strokeSegs(fibL, 'rgba(255,255,255,.55)', Math.max(0.65, r * 0.020));
    strokeSegs(fibD, 'rgba(112,116,128,.28)', Math.max(0.65, r * 0.020));
    // sharp crease lines: combined ridge + shadow paths for heavy and light creases
    var rHeavy = [], rLight = [], dHeavy = [], dLight = [];
    for (var j = 0; j < PAPER.lines.length; j++) {
      var ln = PAPER.lines[j], pts = [], ok = true;
      for (var k = 0; k < ln.length; k++) { var pp = projV(ln[k]); if (pp.d < 0.03) { ok = false; break; } pts.push(pp); }
      if (!ok || pts.length < 2) continue;
      var heavy = j % 3 === 0, arrR = heavy ? rHeavy : rLight, arrD = heavy ? dHeavy : dLight;
      for (var k2 = 0; k2 < pts.length - 1; k2++) {
        arrR.push([pts[k2].x, pts[k2].y, pts[k2 + 1].x, pts[k2 + 1].y]);
        arrD.push([pts[k2].x - 0.5, pts[k2].y - 0.6, pts[k2 + 1].x - 0.5, pts[k2 + 1].y - 0.6]);
      }
    }
    strokeSegs(rHeavy, 'rgba(255,255,255,.62)', Math.max(1.0, r * 0.060));
    strokeSegs(rLight, 'rgba(255,255,255,.62)', Math.max(1.0, r * 0.044));
    strokeSegs(dHeavy, 'rgba(82,86,102,.72)', Math.max(0.9, r * 0.045));
    strokeSegs(dLight, 'rgba(110,114,130,.50)', Math.max(0.9, r * 0.030));
    // soft inner rim shadow
    outlinePath(0.92);
    c.strokeStyle = 'rgba(104,110,128,.11)'; c.lineWidth = r * 0.18; c.stroke();
    c.restore();
    // crisp folded edge (no thick beige cookie rim)
    outlinePath(0.985);
    c.strokeStyle = 'rgba(112,116,126,.62)'; c.lineWidth = Math.max(1.1, r * 0.045); c.stroke();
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
      vp: [Math.round(vpX), Math.round(vpY)], cat: [Math.round(frameX), Math.round(frameY)], yaw: Math.round(frameYaw*1000)/1000, style: chaseStyle, lfs: Math.round(lifeFrameSpd) };
    o.attn = { yarn: Math.round((attn.yarn || 0) * 1000) / 1000, paper: Math.round((attn.paper || 0) * 1000) / 1000, bird: Math.round((attn.bird || 0) * 1000) / 1000, butterfly: Math.round((attn.butterfly || 0) * 1000) / 1000 };
    if (toyFlags.yarn && ballYarn) { var cy = ballYarn.center(); o.yarn = { x: Math.round(ballYarn.b.x), z: Math.round(ballYarn.b.z), y: Math.round(ballYarn.b.y), vx: Math.round(ballYarn.b.vx), vz: Math.round(ballYarn.b.vz), cx: Math.round(cy.x), cy: Math.round(cy.y) }; }
    if (toyFlags.paper && ballPaper) { var cp = ballPaper.center(); o.paper = { x: Math.round(ballPaper.b.x), z: Math.round(ballPaper.b.z), y: Math.round(ballPaper.b.y), vx: Math.round(ballPaper.b.vx), vz: Math.round(ballPaper.b.vz), cx: Math.round(cp.x), cy: Math.round(cp.y), roll: Math.round(paperSim.roll * 100) / 100, bob: Math.round(paperSim.bob * 10) / 10 }; }
    if (toyFlags.bird && bird) { o.bird = bird.state; o.bx = Math.round(bird.x); o.by = Math.round(bird.y); o.bh = Math.round(bird.h); o.bdir = bird.dir; o.feathers = bird.feathers.length; o.bwalk = 0; o.bhop = bird.hopT > 0 ? 1 : 0; o.bhopLeft = bird.hopLeft || 0; o.bstep = Math.round((bird.stepAmt || 0) * 100) / 100; }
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
    _ctrl: function(){ return ctrl; },
    _toys: toyFlags,
    _bird: function(){ return bird; },
    _flit: function(){ return flit; },
    _paper: paperSim
  };
})();
