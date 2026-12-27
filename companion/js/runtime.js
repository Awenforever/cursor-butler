// runtime.js — Canvas2D shim + original CatController driver + original site yarn-ball toy
// for JadeCursorCompanion (mini original runtime).
// Loaded after engine.js (CatPose/CatRig/CatClips/CatController).
(function(){
  var W = 400, H = 400;
  var TAU = Math.PI * 2;
  var VA = Math.sin(CatRig.ELEVATION), COZ = Math.cos(CatRig.ELEVATION);
  var WW = 1200, WH = 800, worldScale = 1.15;
  var toy = 'none', YA = null, prevCat = null;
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
  function hasToy(){ return toy !== 'none'; }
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
  var ballSink = makeSink(new Float32Array(1 << 15));
  var ctx = catSink.ctx;
  var ctxB = ballSink.ctx;

  // ---------------- Original site yarn ball (verbatim port of oA from cat-cursor app.js) ----------------
  var oA = (function(){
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
  })();

  // ---------------- yarn interaction logic (ported from site Play loop/handlers) ----------------
  function toyHit(e) {
    if (!hasToy()) return;
    var sc = frameScale || worldScale;
    var h = oA.b;
    var cen = oA.center();
    var dpx = Math.hypot(cen.x - e.x, cen.y - e.y);
    if (dpx > h.r + 26 * sc) { if (lifeMode !== 'off' && lifeMode !== 'return' && autoSwatAt >= 0) ev('life:miss dpx=' + Math.round(dpx) + ' e=' + Math.round(e.x) + ',' + Math.round(e.y) + ' ball=' + Math.round(cen.x) + ',' + Math.round(cen.y) + ' vp=' + Math.round(vpX) + ',' + Math.round(vpY) + ' cat=' + Math.round(frameX) + ',' + Math.round(frameY) + ' mode=' + lifeMode + ' side=' + e.side); return; }
    if (autoSwatAt >= 0 && simT - autoSwatAt < 1.2 && lifeMode !== 'off' && lifeMode !== 'return') {
      autoSwatAt = -1;
      var sideK = e.side === 'left' ? -0.22 : (e.side === 'right' ? 0.22 : 0);
      var ang = frameYaw + sideK + lrand(-0.9, 0.9);
      var sp = lrand(330, 1040);
      h.vx = 0; h.vz = 0;
      oA.push(Math.sin(ang) * sp, Math.cos(ang) * sp, lrand(70, 240));
      ev('life:push sp=' + Math.round(sp) + ' ang=' + Math.round(ang * 57.3));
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
    oA.push(i / E * S, I / E * S, 210);
  }
  function toyDribble(dt) {
    var a = frameScale || worldScale, c = oA.b, h = frameYaw, p = frameY / VA;
    var T = frameX + Math.sin(h) * 6 * a, R = p + Math.cos(h) * 6 * a;
    var iA = prevCat ? (frameX - prevCat.x) / dt : 0, Wd = prevCat ? (p - prevCat.z) / dt : 0;
    prevCat = { x: frameX, z: p };
    if (c.y > c.r * 1.5) return;
    var b = c.x - T, qA = c.z - R, d = Math.hypot(b, qA) || 1, I = 13 * a + c.r;
    if (d >= I) return;
    var E = b / d, S = qA / d, U = (iA - c.vx) * E + (Wd - c.vz) * S;
    c.x += E * (I - d); c.z += S * (I - d);
    if (U > 0) oA.push(E * U * 1.12, S * U * 1.12, U > 500 ? 90 : 0);
  }
  function yarnHitTest(x, y) {
    var cen = oA.center(), st = oA.b;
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
    var r = oA.b.r, sc = frameScale || worldScale || 1.15;
    var ok = ctrl.grab({ height: r * 1.45 / sc, dy: r * COZ });
    if (ok) { YA.on = true; YA.ct = 0; } else { YA = null; }
  }
  function pointerDown(x, y, t) {
    if (!hasToy()) return '';
    if (YA) return 'toy';
    if (!yarnHitTest(x, y)) return '';
    YA = { on: false, x: x, y: y, px: x, py: y, t: 0, ct: 0 };
    return 'toy';
  }
  function pointerUp(x, y, t) {
    if (!YA) return '';
    var e = YA; YA = null;
    if (e.on) {
      ctrl.drop();
      var a = oA.b;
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
  function ballCen(){ return oA.center(); }
  function ballReach(){ return (oA.b.r || 24) + LIFE.reachPad; }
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
    var p = catPos(), m = 120;
    for (var k = 0; k < 14; k++) {
      var tx = lrand(m, Math.max(m + 1, WW - m)), ty = lrand(m, Math.max(m + 1, WH - m));
      if (Math.hypot(tx - p.x, ty - p.y) > 190 || k === 13) { destX = tx; destY = ty; break; }
    }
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
    lifeT += dt;
    var p = catPos(), cen = ballCen();
    var inPlay = (lifeMode === 'find' || lifeMode === 'approach' || lifeMode === 'windup' || lifeMode === 'watch' || lifeMode === 'chase' || lifeMode === 'stalk' || lifeMode === 'wander' || lifeMode === 'pause');
    if (inPlay) {
      playLeft -= dt;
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
        moveToward(bux, buy, LIFE.walkV);
        break;
      case 'windup':
        if (bd > ballReach() + 70) { lifeMode = 'approach'; lifeT = 0; break; }
        setTarget(fixX, fixY);
        if (lifeT >= windT) {
          var bv = Math.hypot(oA.b.vx || 0, oA.b.vz || 0);
          if (bd <= 112) { if (bv < 170) doSwat(); }         // swipe only when the toy is within paw reach & slowing
          else if (bv < 80) { lifeMode = 'approach'; lifeT = 0; } // toy rolled away and stopped -> walk closer first
        }
        break;
      case 'watch':
        if (autoSwatAt >= 0) break; // keep the target on the ball until the paw lands (hit uses the target coords)
        setTarget(fixX, fixY);      // stay put and watch the toy roll away
        if (lifeT >= watchT) {
          autoSwatAt = -1;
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
    applyTune();
    ctrl.on('state', function(e){ events.push('state:' + e.state); if (events.length > 80) events.shift(); });
    ctrl.on('hit', function(e){ events.push('hit:' + e.side); if (events.length > 80) events.shift(); toyHit(e); });
    ctrl.on('meow', function(e){ events.push('meow:' + e.loud); if (events.length > 80) events.shift(); });
    if (hasToy()) { oA.bounds(0, WW, 0, WH, worldScale, true); ballWin = Math.ceil(oA.b.r * 6.5 + 40); prevCat = null; }
    return 'init-ok';
  }
  function resize(w, h, scale){
    W = w; H = h;
    ctx.canvas.width = W; ctx.canvas.height = H;
    if (ctrl && scale > 0) ctrl.setScale(scale);
    if (scale > 0) worldScale = scale;
    if (hasToy()) { oA.bounds(0, WW, 0, WH, worldScale, false); ballWin = Math.ceil(oA.b.r * 6.5 + 40); }
    return 'ok';
  }
  function setToy(id){
    if (id !== 'yarn' && id !== 'mouse' && id !== 'paper') id = 'none';
    if (id === toy) return toy;
    resetLife(); idleT = 0;
    if (YA && YA.on) { try { ctrl.drop(); } catch (e) {} }
    var wasNone = (toy === 'none');
    YA = null; prevCat = null;
    toy = id;
    applyTune();
    if (hasToy()) {
      if (wasNone) oA.bounds(0, WW, 0, WH, worldScale, true);
      ballWin = Math.ceil(oA.b.r * 6.5 + 40);
    }
    return toy;
  }
  function next(dt, draw){
    simT += dt;
    if (hasToy()) lifeTick(dt);
    var fr = ctrl.update(dt);
    frameScale = fr.scale; frameYaw = fr.pose.root.yaw; frameX = fr.x; frameY = fr.y; frameState = fr.state;
    if (draw === false) {
      if (hasToy() && !(YA && YA.on)) { oA.step(dt, false); }
      return 'skip';
    }
    if (hasToy()) {
      if (YA && !YA.on) { YA.t += dt; if (YA.t > 0.22) tryGrabYarn(); }
      var held = !!(YA && YA.on);
      if (held) {
        YA.ct = (YA.ct || 0) + dt;
        var iA = oA.b;
        var Wg = fr.grip ? fr.grip.g : 0, b = fr.hotspot.x, qA = fr.hotspot.y + iA.r * COZ;
        var inner = Math.max(1 - Math.exp(-dt / .035), Math.min(1, YA.ct / .3));
        var Iy = fr.pose.root.yaw;
        var E = fr.grip ? fr.grip.x + Math.sin(Iy) * iA.r * .85 : 0;
        var S = fr.grip ? fr.grip.y + Math.cos(Iy) * iA.r * .85 * VA : 0;
        var U = b + (E - b) * Wg, m = qA + (S - qA) * Wg;
        oA.carry(iA.x + (U - iA.x) * inner, iA.z + (m / VA - iA.z) * inner, dt);
        oA.step(dt, true);
        prevCat = null;
      } else if (!YA) {
        oA.step(dt, false);
        toyDribble(dt);
        toyExtras(dt);
      } else {
        oA.step(dt, false);
        prevCat = null;
      }
    }
    var ox = previewMode ? 0 : Math.round(fr.x - W * 0.5);
    var oy = previewMode ? 0 : Math.round(fr.y - H * 0.66);
    catSink.reset();
    CatRig.draw(ctx, fr.pose, { x: fr.x - ox, y: fr.y - oy, scale: fr.scale, view: [0, 0, W, H] });
    var nCat = catSink.count();
    var toyFields = 'none,0,0,0,0,0,0';
    if (hasToy()) {
      var heldNow = !!(YA && YA.on);
      var inFront = !heldNow && (oA.b.z * VA > fr.y);
      var cen = oA.center();
      var bx0 = Math.round(cen.x - ballWin * 0.5), by0 = Math.round(cen.y - ballWin * 0.5);
      ballSink.reset();
      ctxB.translate(-bx0, -by0);
      drawToy(ctxB);
      var nBall = ballSink.count();
      toyFields = 'toy,' + bx0 + ',' + by0 + ',' + ballWin + ',' + ballWin + ',' + (inFront ? 1 : 0) + ',' + nBall;
    }
    var hs = fr.hotspot || { x: 0, y: 0 };
    return fr.state + '|' + Math.round(fr.x) + '|' + Math.round(fr.y) + '|' + Math.round(fr.scale * 1000) / 1000 + '|' + Math.round((hs.x || 0)) + '|' + Math.round((hs.y || 0)) + '|' + ox + '|' + oy + '|' + W + '|' + H + '|' + nCat + '|' + toyFields + '|' + (hideHint ? 'nh' : '');
  }
  var squeakT = 1.5;
  function toyExtras(dt) {
    if (toy !== 'mouse') return;
    squeakT -= dt;
    if (squeakT > 0) return;
    squeakT = 1.6 + Math.random() * 2.4;
    var st = oA.b;
    if (Math.hypot(st.vx, st.vz) > 30) return;
    var cen = oA.center();
    var dx = cen.x - frameX, dy = cen.y - frameY, d = Math.hypot(dx, dy) || 1;
    if (d > 280) return;
    var ang = Math.atan2(dy / VA, dx) + (Math.random() - 0.5) * 1.1;
    var sp = 360 + Math.random() * 220;
    oA.push(Math.cos(ang) * sp, Math.sin(ang) * sp, 50);
  }
  function drawToyShadow(c, A, r, VA2, COZ2) {
    var U = A.x + r * .5 + A.y * .34, V = A.z * VA2 + r * .1 + A.y * .08;
    c.fillStyle = 'rgba(0,0,0,.03)';
    for (var i = 0; i < 5; i++) { var u = r * (1.2 - i * .13); c.beginPath(); c.ellipse(U, V, u, u * VA2, 0, 0, TAU); c.fill(); }
  }
  function drawMouseToy(c) {
    var A = oA.b, r = A.r, cen = oA.center();
    c.save();
    c.lineCap = c.lineJoin = 'round';
    drawToyShadow(c, A, r, VA, COZ);
    // pink tail along the toy tail-chain
    var pts = [{ x: cen.x, y: cen.y + r * .12 }];
    for (var i = 0; i < A.tail.length; i++) pts.push({ x: A.tail[i].x, y: A.tail[i].z * VA - 1.0 });
    c.beginPath();
    c.moveTo(pts[0].x, pts[0].y);
    for (var j = 1; j < pts.length - 1; j++) c.quadraticCurveTo(pts[j].x, pts[j].y, (pts[j].x + pts[j + 1].x) / 2, (pts[j].y + pts[j + 1].y) / 2);
    c.lineTo(pts[pts.length - 1].x, pts[pts.length - 1].y);
    c.strokeStyle = '#F5A7B8'; c.lineWidth = Math.max(2.2, r * .16); c.stroke();
    // orient body with rear toward tail[2]
    var t0 = A.tail[Math.min(2, A.tail.length - 1)] || { x: A.x + r * 2, z: A.z };
    var ang = Math.atan2(t0.z * VA - cen.y, t0.x - cen.x);
    c.save();
    c.translate(cen.x, cen.y);
    c.rotate(ang);
    // local +x = rear, -x = head
    c.fillStyle = '#F2B8C4';
    c.beginPath(); c.ellipse(-r * .34, r * .70, r * .30, r * .17, 0, 0, TAU); c.fill();
    c.beginPath(); c.ellipse(r * .36, r * .70, r * .30, r * .17, 0, 0, TAU); c.fill();
    c.beginPath(); c.ellipse(r * .05, 0, r * 1.16, r * .84, 0, 0, TAU); c.fillStyle = '#9AA4B2'; c.fill();
    c.beginPath(); c.ellipse(r * .05, r * .18, r * .98, r * .58, 0, 0, TAU); c.fillStyle = '#CCD3DE'; c.fill();
    // ears (far then near)
    c.beginPath(); c.arc(r * .44, -r * .70, r * .46, 0, TAU); c.fillStyle = '#8B95A3'; c.fill();
    c.beginPath(); c.arc(r * .44, -r * .70, r * .30, 0, TAU); c.fillStyle = '#F5A7B8'; c.fill();
    c.beginPath(); c.arc(-r * .18, -r * .68, r * .50, 0, TAU); c.fillStyle = '#9AA4B2'; c.fill();
    c.beginPath(); c.arc(-r * .18, -r * .68, r * .32, 0, TAU); c.fillStyle = '#F5A7B8'; c.fill();
    // eye + nose + whiskers
    c.beginPath(); c.arc(-r * .56, -r * .06, r * .17, 0, TAU); c.fillStyle = '#1F2937'; c.fill();
    c.beginPath(); c.arc(-r * .61, -r * .12, r * .06, 0, TAU); c.fillStyle = '#FFFFFF'; c.fill();
    c.beginPath(); c.arc(-r * 1.12, r * .12, r * .17, 0, TAU); c.fillStyle = '#F27D98'; c.fill();
    c.strokeStyle = 'rgba(255,255,255,.85)'; c.lineWidth = Math.max(1.1, r * .05);
    c.beginPath();
    c.moveTo(-r * .95, r * .18); c.lineTo(-r * 1.55, r * .04);
    c.moveTo(-r * .95, r * .30); c.lineTo(-r * 1.55, r * .44);
    c.stroke();
    c.restore();
    c.restore();
  }
  function drawPaperToy(c) {
    var A = oA.b, r = A.r, cen = oA.center();
    c.save();
    c.lineCap = c.lineJoin = 'round';
    drawToyShadow(c, A, r * .95, VA, COZ);
    var R = r * .96;
    var pts = [[1.0,0.0],[0.72,0.62],[0.12,0.98],[-0.55,0.82],[-0.98,0.25],[-0.92,-0.42],[-0.35,-0.92],[0.38,-0.88],[0.86,-0.5]];
    c.beginPath();
    for (var k = 0; k < pts.length; k++) {
      var px = cen.x + pts[k][0] * R, py = cen.y + pts[k][1] * R * .92;
      if (k === 0) c.moveTo(px, py); else c.lineTo(px, py);
    }
    c.closePath();
    c.fillStyle = '#F4F1EA'; c.fill();
    c.strokeStyle = '#CBC3B4'; c.lineWidth = Math.max(1.3, r * .10); c.stroke();
    c.strokeStyle = 'rgba(160,150,132,.65)'; c.lineWidth = Math.max(1.0, r * .07);
    c.beginPath();
    c.moveTo(cen.x - R * .45, cen.y - R * .35); c.lineTo(cen.x + R * .05, cen.y - R * .02); c.lineTo(cen.x + R * .5, cen.y - R * .28);
    c.moveTo(cen.x - R * .15, cen.y + R * .12); c.lineTo(cen.x + R * .32, cen.y + R * .42);
    c.moveTo(cen.x - R * .55, cen.y + R * .22); c.lineTo(cen.x - R * .18, cen.y + R * .5);
    c.stroke();
    c.restore();
  }
  function drawToy(c) {
    if (toy === 'mouse') drawMouseToy(c);
    else if (toy === 'paper') drawPaperToy(c);
    else oA.draw(c);
  }
  function pollEvents(){ var s = events.join(','); events.length = 0; return s; }
  function toyInfo(){
    var o = { toy: toy, held: !!(YA && YA.on), dragging: !!YA, r: oA.b.r, x: oA.b.x, z: oA.b.z, y: oA.b.y, vx: oA.b.vx, vz: oA.b.vz };
    var cen = oA.center(); o.cx = cen.x; o.cy = cen.y;
    o.life = lifeMode; o.hint = hideHint ? 0 : 1; o.vp = [Math.round(vpX), Math.round(vpY)]; o.cat = [Math.round(frameX), Math.round(frameY)];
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
      realX = x; realY = y; idleT = 0;
      if (lifeMode === 'off') { vpInit = true; vpX = x; vpY = y; ctrl.pointerMove(x, y, t); }
      else if (lifeMode !== 'return') exitLife();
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
    _oA: oA
  };
})();
