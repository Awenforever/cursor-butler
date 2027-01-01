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
  var windX = 0, windY = 0, windDrift = 0, lastLifeFX = null, lastLifeFY = null, lifeFrameSpd = 0, lifeFrameVX = 0, lifeFrameVY = 0, returnNudged = false;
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
  var sessionDone = false, coolT = 0, coolPhase = 'follow', coolFollowDur = 1.8, coolWatchDur = 3.5, coolEndNext = 'tired', coolReengaged = false;
  var coolLookCur = 0, coolLookTarget = 0, coolLookT = 0, coolAlignT = 0;
  var destX = 0, destY = 0, fixX = 0, fixY = 0;
  var lifeHomeX = 0, lifeHomeY = 0, lifeStuckT = 0, swatAnchorX = 0, swatAnchorY = 0, nearSwats = 0;
  // cat appearance / testing
  var catCoat = 'black', calmMode = false;
  var heartFxT = -1, heartFxDur = 2.1, sitT = 0;
  var preyCatchHold = false, preyHoldT = 0;
  var lifeFaceYaw = -0.9, sleepOrientDone = false;
  // passive environmental awareness, settled front-facing & comfort moments
  var noticeCD = 0, catGlance = null, lifeNotice = null;
  var sitHomeYaw = -0.9, glanceReturn = false, prevFrameState = 'idle';
  var offPurrT = 12, offMeowT = 40, offStretchT = 60;
  var lifePurrCD = 0, lifeMeowCD = 0, lifeStretchCD = 0;
  var pickPrevToy = '', pickStreak = 0;
  var wakeStretch = 0, wakeStretchT = 0;
  // pointer-follow (lifeMode 'off'): facing-locked native follow + in-place settle at a 3/4-front resting slot
  var offSettling = false, offSettleX = 0, offSettleY = 0, offSettleYaw = -0.9;
  var offPtrMoveT = -9, offPtrVX = 0, offPtrVY = 0, offPtrLastT = null, offPtrLastX = 0, offPtrLastY = 0, offNativeT = -9;
  var offPetting = false, offPettingT = -9, offRevT = -9, offRevN = 0, offPrevMoveX = 0, offPrevMoveY = 0, offStrokeLen = 0;
  var catGrabbed = false;
  // head-only look (toward nearby flyers / watched toy) so the body keeps facing the viewer
  var headLookCur = 0, headLookTarget = 0;
  var TUNE = (typeof CatController !== 'undefined' && CatController.TUNE) ? CatController.TUNE : null;
  // Native idle faceAfter walks the root around a stationary pointer to reach its 3/4 pose (sideways orbit).
  // runtime owns idle facing now (in-place turn), so keep the native idle face turn disabled.
  var TUNE0 = TUNE ? { sitAfter: TUNE.sitAfter, sleepAfter: TUNE.sleepAfter, faceAfter: 1e9, back: TUNE.back, lead: TUNE.lead ? TUNE.lead.slice() : null } : null;
  var LIFE = {
    observeMin: 6, observeMax: 12,
    playMin: 150, playMax: 300,
    wakePlayMin: 26, wakePlayMax: 55,
    sleepQuietMin: 45, sleepQuietMax: 140, wakeChance: 0.62,
    walkV: 122, slowV: 88, runV: 430, reachPad: 92, arrivePad: 16
  };
  function synT(){ return simT * 1000; }
  function relT(t){
    if (t == null || !isFinite(t)) return simT * 1000;
    if (tBase == null) tBase = t - simT * 1000;
    return t - tBase;
  }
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
    // keep the CatController's original tuning untouched (faceAfter / sitAfter / sleepAfter / back / lead)
    TUNE.sitAfter = TUNE0.sitAfter; TUNE.sleepAfter = TUNE0.sleepAfter; TUNE.faceAfter = TUNE0.faceAfter;
    if (TUNE0.back != null) TUNE.back = TUNE0.back;
    if (TUNE0.lead) TUNE.lead = TUNE0.lead;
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
    var bbMinX = 0, bbMinY = 0, bbMaxX = 0, bbMaxY = 0, bbHas = false;
    function touch(x, y){
      if (!isFinite(x) || !isFinite(y)) return;
      if (!bbHas) { bbMinX = bbMaxX = x; bbMinY = bbMaxY = y; bbHas = true; }
      else { if (x < bbMinX) bbMinX = x; if (x > bbMaxX) bbMaxX = x; if (y < bbMinY) bbMinY = y; if (y > bbMaxY) bbMaxY = y; }
    }
    function emitMove(x, y){
      var dx = ctm.a * x + ctm.c * y + ctm.e, dy = ctm.b * x + ctm.d * y + ctm.f;
      buf[n++] = 1; buf[n++] = dx; buf[n++] = dy; touch(dx, dy);
      curX = dx; curY = dy; hasCur = true; subX = dx; subY = dy; hasSub = true;
    }
    function lineToDev(dx, dy){ buf[n++] = 2; buf[n++] = dx; buf[n++] = dy; touch(dx, dy); curX = dx; curY = dy; hasCur = true; }
    function bezToDev(p1x, p1y, p2x, p2y, dx, dy){ buf[n++] = 4; buf[n++] = p1x; buf[n++] = p1y; buf[n++] = p2x; buf[n++] = p2y; buf[n++] = dx; buf[n++] = dy; touch(p1x, p1y); touch(p2x, p2y); touch(dx, dy); curX = dx; curY = dy; hasCur = true; }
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
      bbox: function(){ return bbHas ? [bbMinX, bbMinY, bbMaxX, bbMaxY] : null; },
      reset: function(){
        n = 0; stack.length = 0; state = baseState(); ctm = identity();
        curX = curY = subX = subY = 0; hasCur = hasSub = false; bbHas = false;
        ctx.canvas.width = W; ctx.canvas.height = H;
      }
    };
  }
  var catSink = makeSink(new Float32Array(1 << 17));
  var ballSink = makeSink(new Float32Array(1 << 17));
  var ctx = catSink.ctx;
  var ctxB = ballSink.ctx;

  // ---------------- Yarn ball controller (verbatim port, factory so paper shares the same rolling physics) ----------------
  function makeBall(opt){
    opt = opt || {};
    var feather = opt.kind === 'feather';
    var A = { x:0, z:0, y:0, vx:0, vz:0, vy:0, r:20, tail:[], m:[.8,.36,.48,-.6,.48,.64,0,-.8,.6], squash:0, squashV:0, _bounce:0, _wallBounce:0 };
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
      if (u3) { a = false; A.tail = []; A.vx = A.vz = A.vy = A.y = 0; A.squash = 0; A.squashV = 0; A._bounce = 0; A._wallBounce = 0; }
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
      var m5 = Math.hypot(A.vx, A.vz), D5 = feather ? 1650 : 1500;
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
        var f8;
        if (feather) {
          var onGround = A.y <= 0.8;
          f8 = Math.max(0, U7 * Math.exp(-(onGround ? 0.82 : 0.07) * E7) - (onGround ? 30 : 5) * E7);
        } else f8 = Math.max(0, U7 * Math.exp(-1.05 * E7) - 46 * E7);
        var v8 = f8 / U7;
        A.vx *= v8; A.vz *= v8;
        var BA8 = A.vx * E7, uA8 = A.vz * E7;
        A.x += BA8; A.z += uA8; p(BA8, uA8);
        var wb = feather ? .78 : .72;
        if (A.x < e.x0 && A.vx < 0) { A.x = e.x0; A.vx = Math.abs(A.vx) * wb; if (feather) A._wallBounce = Math.max(A._wallBounce, Math.abs(A.vx)); }
        if (A.x > e.x1 && A.vx > 0) { A.x = e.x1; A.vx = -Math.abs(A.vx) * wb; if (feather) A._wallBounce = Math.max(A._wallBounce, Math.abs(A.vx)); }
        if (A.z < e.z0 && A.vz < 0) { A.z = e.z0; A.vz = Math.abs(A.vz) * wb; if (feather) A._wallBounce = Math.max(A._wallBounce, Math.abs(A.vz)); }
        if (A.z > e.z1 && A.vz > 0) { A.z = e.z1; A.vz = -Math.abs(A.vz) * wb; if (feather) A._wallBounce = Math.max(A._wallBounce, Math.abs(A.vz)); }
      }
      if (A.y > 0 || A.vy > 0) {
        A.vy -= (feather ? 1850 : 1500) * E7; A.y += A.vy * E7;
        if (A.y <= 0) {
          A.y = 0;
          if (feather) {
            if (A.vy < -55) { var imp = -A.vy; A.vy = imp * 0.72; A._bounce = Math.max(A._bounce, imp); }
            else A.vy = 0;
          } else A.vy = A.vy < -90 ? -A.vy * .42 : 0;
        }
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
    return { b: A, box: e, bounds: h, push: T4, step: iA, carry: R4, center: b10, draw: i10, box2: I14, kind: feather ? 'feather' : 'yarn' };
  }

  var ballYarn = makeBall();
  var ballPaper = makeBall({ kind: 'feather' });
  function placeBall(ball, sx, sy, resetRoll){
    var A = ball.b;
    A.x = clampv(sx, ball.box.x0, ball.box.x1);
    A.z = clampv(sy / VA, ball.box.z0, ball.box.z1);
    A.vx = A.vz = A.vy = 0; A.y = 0;
    A.tail = [];
    for (var f2 = 0; f2 < 15; f2++) A.tail.push({ x: A.x + A.r * .2 + f2 * A.r * .2, z: A.z + A.r * .5 + Math.sin(f2 * .62) * A.r * .42 });
    if (resetRoll) { paperSim.inited = false; paperSim.feathers = null; paperSim.sq = 0; paperSim.sqV = 0; A.squash = 0; A.squashV = 0; A._bounce = 0; A._wallBounce = 0; }
  }

  // ---------------- toy interaction logic (nearest enabled toy owns the paw hit) ----------------
  function nearestToyTo(x, y){
    var best = '', bestD = 1e9;
    if (toyFlags.yarn && ballYarn) { var c = ballYarn.center(); var d = Math.hypot(c.x - x, c.y - y) / (ballYarn.b.r + 26); if (d < bestD) { bestD = d; best = 'yarn'; } }
    if (toyFlags.paper && ballPaper) { var c2 = ballPaper.center(); var d2 = Math.hypot(c2.x - x, c2.y - y) / (ballPaper.b.r + 26); if (d2 < bestD) { bestD = d2; best = 'paper'; } }
    if (toyFlags.bird && bird && bird.state !== 'gone' && !(bird.entering && (bird.x < -20 || bird.x > WW + 20 || bird.y < -20 || bird.y > WH + 20))) { var bs = birdScreen(); var d3 = Math.hypot(bs.x - x, bs.y - y) / (96 * birdScale()); if (d3 < bestD) { bestD = d3; best = 'bird'; } }
    if (toyFlags.butterfly && flit && flit.state !== 'away' && !(flit.entering && (flit.x < -20 || flit.x > WW + 20 || flit.y < -20 || flit.y > WH + 20))) { var f0 = flitScreen(); var d4 = Math.hypot(f0.x - x, f0.y - y) / (86 * flitScale()); if (d4 < bestD) { bestD = d4; best = 'butterfly'; } }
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
      // Real hit distance / random struggle chance is decided in birdSwipeHit / flitSwipeHit below.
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
      ball.push(Math.sin(ang) * sp, Math.cos(ang) * sp, ball.kind === 'feather' ? lrand(170, 430) : lrand(70, 240));
      depleteToy(target, 0.06);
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
    ball.push(i / E * S, I / E * S, ball.kind === 'feather' ? 320 : 210);
    depleteToy(target, 0.06);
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
    idleT = 0; catGlance = null; lifeNotice = null; glanceReturn = false; noticeCD = 0; wakeStretch = 0;
    heartFxT = -1; sitT = 0; lifeFaceYaw = -0.9; sleepOrientDone = false;
    sessionDone = false; coolT = 0; coolPhase = 'follow'; coolReengaged = false; coolLookCur = 0; coolLookTarget = 0; coolLookT = 0; coolAlignT = 0;
    offPurrT = lrand(10, 18); offMeowT = lrand(30, 55); offStretchT = lrand(45, 80);
    lifePurrCD = lrand(4, 8); lifeMeowCD = lrand(22, 44); lifeStretchCD = 30;
    offSettling = false; offPtrMoveT = -9; offPtrVX = 0; offPtrVY = 0; offPtrLastT = null;
    offPetting = false; offPettingT = -9; offRevT = -9; offRevN = 0; offPrevMoveX = 0; offPrevMoveY = 0; offStrokeLen = 0;
    catGrabbed = false; headLookCur = 0; headLookTarget = 0;
    applyTune();
  }
  function rawMove(x, y){
    x = clampv(x, 6, WW - 6); y = clampv(y, 6, WH - 6);
    vpX = x; vpY = y; vpInit = true;
    ctrl.pointerMove(x, y, synT());
    // automated life steering must not be mistaken for the user's petting strokes (hard strokes trigger spinFall)
    if (lifeMode !== 'off' && typeof ctrl.pointerLeave === 'function') ctrl.pointerLeave();
  }
  // synthetic pointer move while the real cursor is stationary (idle settle / in-place turn): never feeds stroke detection
  function rawAutoMove(x, y){
    x = clampv(x, 6, WW - 6); y = clampv(y, 6, WH - 6);
    vpX = x; vpY = y; vpInit = true;
    ctrl.pointerMove(x, y, synT());
    if (typeof ctrl.pointerLeave === 'function') ctrl.pointerLeave();
  }
  function dirF(ux, uy){ return Math.sqrt(ux * ux + (uy / GROUND_DV) * (uy / GROUND_DV)); }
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
  function scriptedDrive(tx, ty, speed, dt, stopDist, turnRate, minAlign){
    tx = clampv(tx, 6, WW - 6); ty = clampv(ty, 6, WH - 6);
    dt = Math.max(dt || lastDt || 0.016, 0.001);
    var p = catPos(), dx = tx - p.x, dy = ty - p.y, d = Math.hypot(dx, dy) || 1;
    var tYaw = Math.atan2(dx, dy / GROUND_DV);
    var err = normAngle(tYaw - frameYaw), absErr = Math.abs(err);
    var maxTurn = turnRate || 8.2;
    var ny = frameYaw + clampv(err, -maxTurn * dt, maxTurn * dt);
    setCtrlYaw(ny);
    var arrived = stopDist != null && d <= stopDist;
    var spd = 0;
    if (!arrived && speed > 0) {
      // slow down in sharp turns so the body pivots toward the target before sprinting off
      var a0 = minAlign == null ? 0.16 : minAlign;
      var align = 0.5 + 0.5 * Math.cos(err);
      align = a0 + (1 - a0) * align * align;
      spd = speed * clampv(align, a0, 1);
    }
    var sc = catScale(), ex = 0;
    if (spd > 1) {
      var k = sc * 0.81 * (1 - Math.exp(-dt / 0.026)) / dt;
      ex = clampv(spd / Math.max(1, k), 0, 18);
    }
    var D = 41.8 + ex;
    var px = frameX + Math.sin(ny) * D * sc;
    var py = frameY + Math.cos(ny) * D * sc * GROUND_DV;
    rawAutoMove(px, py);
    return arrived;
  }
  // ---- pointer-follow (lifeMode 'off') facing control ----
  // Native pointer tow pulls the root straight at the cursor regardless of body yaw, so fast direction changes
  // made the cat slide sideways/backwards for the whole native turn. runtime locks body yaw onto the cursor
  // direction at a high turn rate while the native controller still owns gait/speed/petting.
  function pickIdleFaceYaw(){
    var sc = catScale(), R = 41.8 * sc;
    var px = realX == null ? frameX : realX, py = realY == null ? frameY : realY;
    var best = -0.9, bestScore = 1e9;
    for (var i = 0; i <= 20; i++) {
      var yw = -1.45 + i * 0.145;
      var rx = px - Math.sin(yw) * R, ry = py - Math.cos(yw) * R * GROUND_DV;
      var edge = 0;
      if (rx < 34 || rx > WW - 34) edge += Math.min(3.0, (Math.max(34 - rx, rx - (WW - 34)) / 36 + 0.7));
      if (ry < 34 || ry > WH - 34) edge += Math.min(3.0, (Math.max(34 - ry, ry - (WH - 34)) / 36 + 0.7));
      var turn = Math.abs(normAngle(yw - frameYaw));
      // prefer a clear 3/4-front view (face visible) over a profile/straight-on pose
      var absY = Math.abs(yw);
      var pose = absY < 0.35 ? 0.25 : (absY > 1.12 ? 1.0 + (absY - 1.12) * 4 : 0);
      var score = turn * 0.35 + edge + pose;
      if (score < bestScore) { bestScore = score; best = yw; }
    }
    return best;
  }
  function offFaceTurn(dt, yawT, rate){
    var err = normAngle(yawT - frameYaw), ae = Math.abs(err);
    if (ae > 0.02) setCtrlYaw(frameYaw + clampv(err, -rate * dt, rate * dt));
    var sc = catScale(), D = 41.8 * sc;
    rawAutoMove(frameX + Math.sin(frameYaw) * D, frameY + Math.cos(frameYaw) * D * GROUND_DV);
    return ae <= 0.025;
  }
  function offFollowTick(dt){
    if (realX == null) return;
    if (catGrabbed || (YA && YA.on)) { offSettling = false; return; }
    // near the cat the real pointer is fed natively so petting strokes (purr360/spinFall) still work
    if (offPetting && simT - offPtrMoveT > 0.3) offPetting = false;
    if (offPetting || simT - offNativeT < 0.18) { offSettling = false; return; }
    var dx = realX - frameX, dy = realY - frameY, d = Math.hypot(dx, dy) || 1;
    var rest = nativeRest(dx / d, dy / d);
    var idleAge = simT - offPtrMoveT;
    if (idleAge > 0.12) { offPtrVX = 0; offPtrVY = 0; }
    var pspd = Math.hypot(offPtrVX, offPtrVY);
    var special = frameState === 'purr360' || frameState === 'stretch' || frameState === 'meow' || frameState === 'roll' || frameState === 'spinFall' || frameState === 'pawLeft' || frameState === 'pawRight' || frameState === 'pawBoth';
    var settled = !special && d <= rest + 10 && idleAge > 0.16 && pspd < 90 && frameState !== 'run' && frameState !== 'wake' && frameState !== 'lieDown' && frameState !== 'sleep';
    if (!settled) {
      offSettling = false;
      if (special) return;
      // scripted, facing-locked follow: body always faces where it moves (native pointer tow/hold is bypassed here)
      var far = d - rest, speed = 0;
      if (d > rest + 6) {
        if (pspd > 220 || far > 120) speed = LIFE.runV * 1.30;
        else if (pspd > 80 || far > 45) speed = LIFE.walkV * 1.9;
        else speed = LIFE.slowV * 1.6;
        speed = Math.max(speed, Math.min(620, pspd * 1.25 + 40));
        speed = Math.min(speed, 620);
      }
      scriptedDrive(realX, realY, speed, dt, rest + 6, 22.0, 0.04);
      return;
    }
    if (!offSettling) {
      offSettling = true;
      offSettleYaw = pickIdleFaceYaw();
      var sc0 = catScale(), R0 = 41.8 * sc0;
      offSettleX = clampv(realX - Math.sin(offSettleYaw) * R0, 6, WW - 6);
      offSettleY = clampv(realY - Math.cos(offSettleYaw) * R0 * GROUND_DV, 6, WH - 6);
    }
    var sd = Math.hypot(offSettleX - frameX, offSettleY - frameY);
    if (sd > 8) { scriptedDrive(offSettleX, offSettleY, LIFE.slowV * 2.2, dt, 5, 9.5, 0.10); return; }
    offFaceTurn(dt, offSettleYaw, 4.4);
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
      for (var a = 0; a < l.length; a++) { var ka = l[a]; if (w[ka] > 0.46) w[ka] = 0.46; else if (w[ka] < 0.08) w[ka] = 0.08; }
      var tot = 0; for (var b = 0; b < l.length; b++) tot += w[l[b]];
      var diff = 1 - tot;
      if (Math.abs(diff) < 1e-8) break;
      var room = 0;
      for (var c = 0; c < l.length; c++) { var kc = l[c]; room += diff > 0 ? Math.max(0, 0.46 - w[kc]) : Math.max(0, w[kc] - 0.08); }
      if (room < 1e-9) break;
      for (var d2 = 0; d2 < l.length; d2++) {
        var kd = l[d2];
        var cap = diff > 0 ? Math.max(0, 0.46 - w[kd]) : Math.max(0, w[kd] - 0.08);
        if (cap <= 0) continue;
        w[kd] += diff * (cap / room);
        w[kd] = Math.max(0.08, Math.min(0.46, w[kd]));
      }
    }
    return w;
  }
  function toyDistCat(k){
    var p = catPos(), tx = 400, ty = 400;
    if (k === 'bird' && bird) { tx = bird.x; ty = bird.y - bird.h - 8 * birdScale(); if (bird.state === 'gone') return 9999; }
    else if (k === 'butterfly' && flit) { tx = flit.x; ty = flit.y - flit.h - 6 * flitScale(); if (flit.state === 'away') return 9999; }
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
      // mild proximity bias only: a flyer passing close should not triple a toy's pull by itself
      var prox = 1.25 - 0.50 * clampv(dist / (520 * sc), 0, 1);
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
      for (var i = 0; i < l.length; i++) { attnBase[l[i]] = lrand(0.58, 1.0); attnDecay[l[i]] = lrand(0.86, 1.0); }
      pickPrevToy = ''; pickStreak = 0;
    }
    for (var j = 0; j < l.length; j++) if (!attnBase[l[j]]) { attnBase[l[j]] = lrand(0.58, 1.0); attnDecay[l[j]] = 1; }
    attnRecalc();
  }
  function depleteToy(k, amt){
    if (!k || !hasToy()) return;
    if (!attnDecay) attnInit(true);
    if (attnDecay[k] == null) attnDecay[k] = 1;
    attnDecay[k] = clampv(attnDecay[k] - amt, 0.10, 1);
  }
  function attnTick(dt){
    if (!hasToy()) return;
    var l = enabledToys(); if (!l.length) return;
    if (!attnBase) attnInit(true);
    attnJitT -= dt;
    if (attnJitT <= 0) {
      attnJitT = lrand(4.5, 8.0);
      for (var i = 0; i < l.length; i++) { var k = l[i]; attnBase[k] = clampv(attnBase[k] + lrand(-0.06, 0.06), 0.42, 1.05); }
    }
    var active = lifeMode !== 'off' && lifeMode !== 'return';
    for (var j = 0; j < l.length; j++) {
      var k2 = l[j];
      if (active && k2 === attnFocus) attnDecay[k2] = Math.max(0.10, attnDecay[k2] - dt * 0.011);
      else attnDecay[k2] = Math.min(1, attnDecay[k2] + dt * 0.020);
    }
    attnRecalc();
  }
  function setLifeToy(k, quiet){
    lifeToy = k; swatToy = k; attnFocus = k;
    if (pickPrevToy === k) pickStreak++; else { pickPrevToy = k; pickStreak = 1; }
    attnDecay[k] = Math.min(attnDecay[k] == null ? 1 : attnDecay[k], 0.88);
    nearSwats = 0; var c = ballCen(); swatAnchorX = c.x; swatAnchorY = c.y;
    if (!quiet) ev('life:toy=' + k);
  }
  function attnPick(avoidRepeat){
    var l = enabledToys(); if (!l.length) { lifeToy = 'yarn'; return lifeToy; }
    if (l.length === 1) { setLifeToy(l[0], true); return lifeToy; }
    attnRecalc();
    var w = {}, total = 0;
    for (var i = 0; i < l.length; i++) { var k = l[i]; w[k] = Math.max(0.001, attn[k] || 0); }
    if (avoidRepeat && attnFocus && w[attnFocus] != null) w[attnFocus] *= 0.55;
    if (pickStreak > 0 && pickPrevToy && w[pickPrevToy] != null) w[pickPrevToy] *= Math.max(0.30, 0.72 - 0.14 * (pickStreak - 1));
    for (var a = 0; a < l.length; a++) total += w[l[a]];
    var r = rnd() * total, acc = 0, pick = l[l.length - 1];
    for (var j = 0; j < l.length; j++) { acc += w[l[j]]; if (r <= acc) { pick = l[j]; break; } }
    setLifeToy(pick, true);
    return pick;
  }
  function pickLifeToy(preferDifferent){
    if (!enabledToys().length) { lifeToy = 'yarn'; return lifeToy; }
    if (!attnBase) attnInit(true);
    return attnPick(!!preferDifferent);
  }
  function maybeSwitchToy(p){
    var l = enabledToys();
    if (l.length < 2) return false;
    attnRecalc();
    var others = l.filter(function(k){ return k !== lifeToy; });
    if (!others.length) return false;
    var curW = Math.max(0.01, attn[lifeToy] || 0.01), bestO = 0, total = 0;
    for (var i = 0; i < others.length; i++) { var w = Math.max(0, attn[others[i]] || 0); total += w; if (w > bestO) bestO = w; }
    if (total <= 0) return false;
    var ratio = bestO / curW;
    var chance = ratio > 1.05 ? p * (1 + Math.min(4.0, (ratio - 1) * 2.0)) : p * Math.max(0.2, ratio / 1.05);
    if (attnDecay[lifeToy] < 0.42 && ratio > 1.2) chance = Math.max(chance, 0.55);
    if (rnd() >= clampv(chance, 0, 0.92)) return false;
    var r = rnd() * total, acc = 0, pick = others[others.length - 1];
    for (var j = 0; j < others.length; j++) { acc += Math.max(0, attn[others[j]] || 0); if (r <= acc) { pick = others[j]; break; } }
    setLifeToy(pick, false);
    chaseOver = 0;
    return true;
  }
  function exitLife(){
    if (lifeMode === 'off' || lifeMode === 'return') return;
    lifeMode = 'return'; hideHint = false; autoSwatAt = -9; returnNudged = false; swatPlan = null; swatResolve = null;
    lifeNotice = null; catGlance = null; glanceReturn = false; coolLookCur = 0; coolLookTarget = 0;
    offSettling = false; headLookCur = 0; headLookTarget = 0;
    ev('life:return');
  }
  function finishReturn(){
    lifeMode = 'off'; hideHint = false; lifeT = 0; autoSwatAt = -9; returnNudged = false; steerPivot = false; steerRingAng = null; swatPlan = null; swatResolve = null;
    coolLookCur = 0; coolLookTarget = 0;
    vpInit = true; vpX = realX == null ? vpX : realX; vpY = realY == null ? vpY : realY;
    if (realX != null) rawMove(vpX, vpY);
    observeDur = lrand(LIFE.observeMin, LIFE.observeMax);
    idleT = 0; catGlance = null; lifeNotice = null; glanceReturn = false;
    offSettling = false; offPtrMoveT = simT - 0.5; headLookCur = 0; headLookTarget = 0;
    offPurrT = lrand(4, 10); offMeowT = lrand(22, 40); offStretchT = lrand(30, 60);
    ev('life:arrived');
  }
  function enterLife(forceToy){
    if (!hasToy() || (YA && YA.on)) return;
    if (realX != null) { vpX = realX; vpY = realY; vpInit = true; }
    swatPlan = null; swatResolve = null; catGlance = null; lifeNotice = null; glanceReturn = false; wakeStretch = 0;
    offSettling = false; headLookCur = 0; headLookTarget = 0; lifeFaceYaw = pickLifeFaceYaw();
    var p0 = catPos();
    lifeHomeX = p0.x; lifeHomeY = p0.y; lifeStuckT = 0; nearSwats = 0;
    if (forceToy && enabledToys().indexOf(forceToy) >= 0) { setLifeToy(forceToy, true); attnDecay[forceToy] = Math.min(attnDecay[forceToy], 0.75); }
    else pickLifeToy(false);
    var c0 = ballCen();
    swatAnchorX = c0.x; swatAnchorY = c0.y;
    steerPivot = false; steerRingAng = null;
    lifeMode = 'find'; hideHint = true; lifeT = 0; findDur = lrand(0.9, 1.8);
    playLeft = LS(lrand(LIFE.playMin, LIFE.playMax));
    sessionDone = false; coolReengaged = false; coolLookCur = 0; coolLookTarget = 0; coolLookT = 0;
    lifePurrCD = lrand(4, 8); lifeMeowCD = lrand(20, 38); lifeStretchCD = 24;
    swatSide = rnd() < 0.5 ? 0 : 1;
    ev('life:start');
    // if the cat fell asleep during the idle observation (native sleepAfter), wake it naturally first
    if (frameState === 'sleep' || frameState === 'lieDown') wakeForPlay();
  }
  function birdPreDodge(){
    if (!bird || bird.state !== 'perch') return false;
    birdStartFly(true);         // instant flush: white wings snap open and it is well clear before the paw lands
    bird.tuck = 0; birdStress(0.14); depleteToy('bird', 0.06);
    spawnFeather(1 + (rnd() < 0.5 ? 1 : 0), true);
    ev('bird:dodge');
    return true;
  }
  function flitPreDodge(){
    if (!flit || flit.state === 'caught' || flit.state === 'away') return false;
    flit.stress = Math.min(1, (flit.stress || 0) + 0.10); depleteToy('butterfly', 0.06);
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
    windDrift = 0; swatToy = lifeToy;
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
      if (!swatPlan.catchIt) {
        if (!swatPlan.dodged && (lifeToy === 'bird' || lifeToy === 'butterfly')) {
          swatPlan.dodged = true;
          var dodged = lifeToy === 'bird' ? birdPreDodge() : flitPreDodge();
          ev('life:pre-dodge:' + lifeToy + (dodged ? '' : ':none'));
        }
        swatPlan.miss = true; swatPlan.dodged = true; ev('life:swat-miss:' + lifeToy);
      }
      swatResolve = { toy: lifeToy, catchIt: swatPlan.catchIt, miss: swatPlan.miss, expireAt: simT + 0.6 };
    } else swatResolve = null;
    depleteToy(lifeToy, (swatPlan && swatPlan.catchIt) ? 0.16 : 0.10);
    playLeft = Math.max(playLeft, 0.9);   // finish the 0.17s paw swing even if play time just expired
    var px = windX, py = windY, p = catPos();
    var side = (swatSide++ % 2 === 0) ? 'left' : 'right';
    var d = Math.hypot(px - p.x, py - p.y) || 1;
    autoSwatAt = simT; lastSwatContact = false; vpInit = true; vpX = px; vpY = py;
    ctrl.press(side, px, py, synT());
    lifeMode = 'watch'; lifeT = 0; watchT = lrand(0.22, 0.55);
    ev('life:swat:' + side + ' bd=' + Math.round(d) + ' st=' + frameState);
  }
  function chooseAfter(list){
    var r = rnd();
    for (var i = 0; i < list.length; i++) { if (r < list[i][1]) return list[i][0]; r -= list[i][1]; }
    return list[list.length - 1][0];
  }
  function startChase(){ chaseOver = 0; chaseOverCD = 0; lifeMode = 'chase'; lifeT = 0; swatPlan = null; chaseStyle = 'rush'; chaseAggro = lrand(0.95, 1.05); ev('life:chase'); }
  function swatReachPx(rest){ return Math.max(rest + 12, 60 * speedK()); }
  function startProbe(){ swatPlan = null; lifeMode = 'probe'; lifeT = 0; probeT = lrand(0.35, 0.95); ev('life:probe'); }
  function startGaze(){ swatPlan = null; lifeMode = 'gaze'; lifeT = 0; gazeT = lrand(2.4, 4.0); lifeFaceYaw = pickLifeFaceYaw(); ev('life:gaze'); }
  function holdTowardToy(dt){
    dt = dt || lastDt || 0.016;
    var tp = toyPoint();
    ringPointer(tp.x, tp.y, dt, 5.2, false);
  }
  function startStalk(){
    swatPlan = null;
    lifeMode = 'stalk'; lifeT = 0; stalkDur = lrand(1.1, 2.9);
    holdTowardToy(lastDt);
    ev('life:stalk');
  }
  function startPause(){
    swatPlan = null;
    lifeMode = 'pause'; lifeT = 0; pauseT = lrand(3.2, 5.8);
    lifeFaceYaw = pickLifeFaceYaw();
    ev('life:pause');
  }
  // Play -> not-playing taper: gentle trot after the toy, stop & watch (sitting, looking around), then stroll off / get tired.
  function startCool(nextMode, endsSession){
    swatPlan = null;
    lifeMode = 'cool'; lifeT = 0; coolT = 0; coolPhase = 'follow';
    lifeFaceYaw = pickLifeFaceYaw();
    coolEndNext = nextMode === 'wander' ? 'wander' : 'tired';
    coolFollowDur = (lifeToy === 'bird' || lifeToy === 'butterfly') ? lrand(0.8, 1.5) : lrand(1.3, 2.4);
    coolWatchDur = lrand(4.0, 5.8);
    coolReengaged = false; coolLookCur = 0; coolLookTarget = 0; coolLookT = 0; coolAlignT = 0;
    if (endsSession) sessionDone = true;
    ev('life:cool:' + coolEndNext);
  }
  function startWander(){
    swatPlan = null;
    lifeMode = 'wander'; lifeT = 0; wanderLegs = 1 + (rnd() < 0.4 ? 1 : 0);
    pickWanderPoint(); ev('life:wander');
  }
  function startWanderFar(){
    swatPlan = null;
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
    lifeMode = 'tired'; lifeT = 0; lifeNotice = null;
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
    lifeMode = 'tosleep'; lifeT = 0; sleepOrientDone = false; lifeFaceYaw = pickLifeFaceYaw();
    // orient first, then let the original controller settle, sit, lie down & sleep on its own
    ev('life:tosleep');
  }
  function enterSleep(){
    lifeMode = 'sleep'; lifeT = 0;
    wakeAt = simT + LS(lrand(LIFE.sleepQuietMin, LIFE.sleepQuietMax));
    ev('life:sleep');
  }
  function wakeForPlay(){
    // Nudge the hotspot ~28px outward along the current cat->hotspot line (i.e. the cat's facing direction):
    // that crosses the controller's fast-wake threshold while keeping the brief wake-up lurch aligned with the
    // cat's body instead of dragging a sleeping pose sideways.
    var p = catPos(), dx = vpX - p.x, dy = vpY - p.y, dl = Math.hypot(dx, dy);
    var ux, uy;
    if (dl > 6) { ux = dx / dl; uy = dy / dl; }
    else { ux = Math.sin(frameYaw); uy = Math.cos(frameYaw) * GROUND_DV; var ul = Math.hypot(ux, uy) || 1; ux /= ul; uy /= ul; }
    rawMove(clampv(vpX + ux * 28, 8, WW - 8), clampv(vpY + uy * 28, 8, WH - 8));
    lifeMode = 'waking'; lifeT = 0; wakeStretch = 0;
    ev('life:wake');
  }
  function beginWakePlay(){
    if (disturbToy && enabledToys().indexOf(disturbToy) >= 0) {
      var dtoy = disturbToy; disturbToy = null;
      if ((attnDecay[dtoy] || 0.8) > 0.38 && rnd() < 0.55) { setLifeToy(dtoy, false); }
      else { pickLifeToy(true); ev('life:toy=' + lifeToy); }
    } else if (enabledToys().length > 1 && rnd() < 0.65) { pickLifeToy(true); ev('life:toy=' + lifeToy); }
    lifeMode = 'find'; lifeT = 0; findDur = lrand(0.8, 1.5);
    playLeft = LS(lrand(LIFE.wakePlayMin, LIFE.wakePlayMax));
    sessionDone = false; coolReengaged = false; coolLookCur = 0; coolLookTarget = 0; coolLookT = 0;
    lifePurrCD = lrand(4, 8); lifeMeowCD = lrand(20, 38); lifeStretchCD = 24;
    ev('life:wakeplay');
  }
  function bdToToy(){ var p = catPos(), tp = toyPoint(); return Math.hypot(tp.x - p.x, tp.y - p.y); }
  function nearFlyToy(radius){
    var p = catPos(); var best = null, bd0 = 1e9;
    if (toyFlags.bird && bird && bird.state !== 'caught' && bird.state !== 'gone') { var d1 = Math.hypot(bird.x - p.x, bird.y - p.y); if (d1 < radius && d1 < bd0) { bd0 = d1; best = 'bird'; } }
    if (toyFlags.butterfly && flit && flit.state !== 'caught' && flit.state !== 'away') { var d2 = Math.hypot(flit.x - p.x, flit.y - p.y); if (d2 < radius && d2 < bd0) { bd0 = d2; best = 'butterfly'; } }
    return best;
  }
  // ---------------- passive environmental awareness + settled facing ----------------
  function toyPresent(k){
    if (k === 'bird') return !!(bird && bird.state !== 'gone' && !(bird.entering && (bird.x < -20 || bird.x > WW + 20 || bird.y < -20 || bird.y > WH + 20)) && !(bird.state === 'fly' && bird.leaving && (bird.x < -20 || bird.x > WW + 20 || bird.y < -20 || bird.y > WH + 20)));
    if (k === 'butterfly') return !!(flit && flit.state !== 'away' && !(flit.entering && (flit.x < -20 || flit.x > WW + 20 || flit.y < -20 || flit.y > WH + 20)) && !(flit.state === 'flee' && flit.leaving && (flit.x < -20 || flit.x > WW + 20 || flit.y < -20 || flit.y > WH + 20)));
    return enabledToys().indexOf(k) >= 0;
  }
  function isPreyGone(k){
    if (k === 'bird') return !bird || bird.state === 'gone' || ((bird.leaving || bird.entering) && (bird.x < -30 || bird.x > WW + 30 || bird.y < -30 || bird.y > WH + 30));
    if (k === 'butterfly') return !flit || flit.state === 'away' || ((flit.leaving || flit.entering) && (flit.x < -30 || flit.x > WW + 30 || flit.y < -30 || flit.y > WH + 30));
    return false;
  }
  function isToyFlying(k){
    if (k === 'bird' && bird) return bird.state === 'takeoff' || bird.state === 'fly';
    if (k === 'butterfly' && flit) return flit.state === 'flutter' || flit.state === 'flee';
    return false;
  }
  function flyingToyScreen(k){
    if (k === 'bird' && bird) return { x: bird.x, y: bird.y - bird.h - 8 * birdScale() };
    if (k === 'butterfly' && flit) return { x: flit.x, y: flit.y - flit.h - 6 * flitScale() };
    return null;
  }
  function yawToScreen(tx, ty){ return Math.atan2(tx - frameX, (ty - frameY) / GROUND_DV); }
  function holdFacing(yawT, dt){
    dt = dt || lastDt || 0.016;
    if (frameState === 'purr360' || frameState === 'stretch' || frameState === 'meow' || frameState === 'roll' || frameState === 'spinFall' || frameState === 'pawLeft' || frameState === 'pawRight' || frameState === 'pawBoth') return;
    var tx = frameX + Math.sin(yawT) * 220, ty = frameY + Math.cos(yawT) * 220 * GROUND_DV;
    scriptedDrive(tx, ty, 0, dt, null);
  }
  function faceYawToward(yawT, dt, rate){
    if (!ctrl) return;
    var err = normAngle(yawT - frameYaw);
    if (Math.abs(err) < 0.004) return;
    setCtrlYaw(frameYaw + clampv(err, -(rate || 3.0) * dt, (rate || 3.0) * dt));
  }
  function startHearts(){ heartFxT = 0; heartFxDur = 2.1; }
  function pickLifeFaceYaw(){
    var cy = normAngle(frameYaw);
    if (cy >= -1.45 && cy <= -0.4) return cy;
    return -0.9 + lrand(-0.32, 0.32);
  }
  // Turn to the chosen 3/4-front heading while keeping the hidden hotspot on the facing ray at the native
  // stand-off, so the controller turns/keeps still instead of orbiting a blank stationary hotspot.
  function orientLifeFace(dt, yawT){
    if (!ctrl) return true;
    if (frameState === 'purr360' || frameState === 'stretch' || frameState === 'meow' || frameState === 'roll' || frameState === 'spinFall' || frameState === 'pawLeft' || frameState === 'pawRight' || frameState === 'pawBoth' || frameState === 'wake') return false;
    var err = normAngle(yawT - frameYaw), rate = 3.6, ae = Math.abs(err);
    if (ae >= 0.035) setCtrlYaw(frameYaw + clampv(err, -rate * dt, rate * dt));
    var sc = catScale(), D = 41.8 * sc;
    rawMove(frameX + Math.sin(frameYaw) * D, frameY + Math.cos(frameYaw) * D * GROUND_DV);
    return ae < 0.035;
  }
  function finishLifeNotice(){
    var n = lifeNotice; lifeNotice = null;
    if (!n) return false;
    if (n.toy !== lifeToy && toyPresent(n.toy) && rnd() < (n.switchP || 0)) {
      setLifeToy(n.toy, false);
      lifeMode = 'find'; lifeT = 0; findDur = lrand(0.6, 1.1);
      playLeft = Math.max(playLeft, LS(lrand(70, 150))); sessionDone = false;
      ev('life:notice-chase');
      return true;
    }
    return false;
  }
  function updateLifeNoticeFacing(dt){
    if (!lifeNotice) return false;
    var n = lifeNotice, s = flyingToyScreen(n.toy);
    if (simT >= n.until || !toyPresent(n.toy) || !isToyFlying(n.toy)) return finishLifeNotice();
    // only the head tracks a passing flyer; the body keeps its viewer-facing pose (never spins its back to the user)
    if (s) headLookTarget = clampv(normAngle(yawToScreen(s.x, s.y) - frameYaw), -0.8, 0.8);
    return false;
  }
  function envNoticeTick(dt){
    if (noticeCD > 0) noticeCD -= dt;
    if (noticeCD > 0 || (YA && YA.on)) return;
    if (lifeMode === 'sleep' || lifeMode === 'tosleep' || lifeMode === 'waking') return;
    var p = catPos(), sc = catScale(), cand = null;
    for (var ci = 0; ci < 2; ci++) {
      var k = ci === 0 ? 'bird' : 'butterfly';
      if (!toyFlags[k] || !isToyFlying(k) || !toyPresent(k)) continue;
      var s = flyingToyScreen(k); if (!s) continue;
      var d = Math.hypot(s.x - p.x, s.y - p.y);
      var R = (k === 'bird' ? 340 : 270) * sc;
      if (d < R) { var st = 1 - d / R; if (!cand || st > cand.strength) cand = { toy: k, x: s.x, y: s.y, strength: st }; }
    }
    if (!cand) return;
    var rate = 0.10 + cand.strength * 0.35;
    if (rnd() >= rate * dt) return;
    noticeCD = lrand(6, 12);
    // passing flyer sparks a little curiosity (not full fixation)
    attnBase[cand.toy] = clampv((attnBase[cand.toy] || 0.6) + 0.05, 0.42, 1.05);
    attnDecay[cand.toy] = Math.min(1, (attnDecay[cand.toy] || 1) + 0.06);
    ev('notice:' + cand.toy);
    if (lifeMode === 'off') {
      if (idleT > 0.8 && (frameState === 'sit' || frameState === 'idle')) {
        catGlance = { toy: cand.toy, until: simT + lrand(1.2, 2.2), yaw: null };
        glanceReturn = false;
      }
    } else if (lifeMode === 'pause' || lifeMode === 'gaze' || lifeMode === 'strollpause' || lifeMode === 'find') {
      var swP = clampv(0.28 + 0.45 * cand.strength * (attnDecay[cand.toy] || 0.5), 0.15, 0.85);
      lifeNotice = { toy: cand.toy, until: simT + lrand(1.1, 1.9), switchP: swP };
      ev('life:glance=' + cand.toy);
    } else if (lifeToy !== cand.toy && lifeMode !== 'windup' && lifeMode !== 'watch' && lifeMode !== 'probe' && (attnDecay[cand.toy] || 0) > 0.55 && rnd() < 0.30) {
      ev('life:notice=' + cand.toy);
    }
  }
  function offIdleSocial(dt){
    if (YA && YA.on) { catGlance = null; glanceReturn = false; return; }
    if (idleT < 0.4) { catGlance = null; glanceReturn = false; }
    if (idleT <= 0.85) return;
    if (catGlance) {
      var gs = flyingToyScreen(catGlance.toy);
      if (simT >= catGlance.until || !gs || !isToyFlying(catGlance.toy) || !toyPresent(catGlance.toy)) { catGlance = null; glanceReturn = true; }
      else {
        catGlance.yaw = yawToScreen(gs.x, gs.y);
        // head-only glance: the seated body keeps facing the cursor/viewer
        headLookTarget = clampv(normAngle(catGlance.yaw - frameYaw), -0.8, 0.8);
        return;
      }
    }
    if (glanceReturn) { glanceReturn = false; }
    // occasional original content clips while sitting calmly (hearts / meow / stretch).
    // timers only advance while settled in sit/idle (not while asleep or walking): otherwise they went negative
    // during every nap and fired the moment the cat next sat down, making it look like hearts cause sleep.
    if (frameState === 'sit' || frameState === 'idle') {
      offPurrT -= dt; offMeowT -= dt; offStretchT -= dt;
      if (offPurrT <= 0 && sitT > 0.8) { offPurrT = lrand(16, 32); ev('cat:purr'); startHearts(); }
      else if (offMeowT <= 0 && sitT > 0.7) { offMeowT = lrand(36, 72); if (rnd() < 0.5) { ev('cat:meow'); ctrl.meow(1); } }
      else if (offStretchT <= 0 && sitT > 0.7) { offStretchT = lrand(45, 90); if (rnd() < 0.4) { ev('cat:stretch'); ctrl.trigger('stretch'); } }
    }
  }
  function lifeTick(dt){
    lastDt = dt;
    headLookTarget = 0;
    if (lastLifeFX == null) { lifeFrameSpd = 0; lifeFrameVX = 0; lifeFrameVY = 0; }
    else {
      lifeFrameVX = (frameX - lastLifeFX) / Math.max(dt, 0.001);
      lifeFrameVY = (frameY - lastLifeFY) / Math.max(dt, 0.001);
      lifeFrameSpd = Math.hypot(lifeFrameVX, lifeFrameVY);
    }
    lastLifeFX = frameX; lastLifeFY = frameY;
    if (disturbCD > 0) disturbCD -= dt;
    attnTick(dt);
    envNoticeTick(dt);
    var lifeCalmSit = (lifeMode === 'pause' || lifeMode === 'strollpause' || lifeMode === 'gaze' || lifeMode === 'find');
    if (frameState === 'sit' && lifeCalmSit) {
      if (lifePurrCD > 0) lifePurrCD -= dt;
      if (lifeMeowCD > 0) lifeMeowCD -= dt;
      if (lifeStretchCD > 0) lifeStretchCD -= dt;
    }
    if (TUNE && TUNE0) {
      // Keep original CatController tuning (sitAfter, sleepAfter, back, lead). The native idle faceAfter orbit is
      // disabled globally: runtime handles idle facing with in-place turns (see offFollowTick / orientLifeFace).
      TUNE.faceAfter = 1e9;
      // after catching bird/butterfly, keep the native 1s idle-sit from firing during the struggle or in the brief
      // watch beat before the chase resumes (otherwise the cat sits down and pops back up as the catch ends)
      var preyCaughtNow = (typeof bird !== 'undefined' && bird && bird.state === 'caught') || (typeof flit !== 'undefined' && flit && flit.state === 'caught');
      if (preyCaughtNow) { preyCatchHold = true; preyHoldT = 0; }
      else if (preyCatchHold) {
        // release only once the cat really moves (native idle timer resets on movement) so the sit doesn't
        // fire one frame before the resumed chase starts; while life stays active wait for the chase, else grace 0.8s
        if (lifeFrameSpd > 14) preyCatchHold = false;
        else {
          preyHoldT += dt;
          var holdLifeActive = (lifeMode !== 'off' && lifeMode !== 'return' && lifeMode !== 'sleep' && lifeMode !== 'tosleep' && lifeMode !== 'waking' && lifeMode !== 'tired');
          if ((!holdLifeActive && preyHoldT > 0.8) || preyHoldT > 2.4) preyCatchHold = false;
        }
      }
      TUNE.sitAfter = (preyCaughtNow || preyCatchHold) ? 1e9 : TUNE0.sitAfter;
      // a passive glance turns in place without moving the pointer; let it finish and turn back to the
      // sit-home heading before the original sleepAfter nap timer fires, otherwise the cat can doze off facing away
      // life pauses keep the cat seated instead of folding into a nap mid-pause (longer sitting)
      var lifeSitHold = (lifeMode === 'pause' || lifeMode === 'gaze' || lifeMode === 'strollpause' || lifeMode === 'find' || lifeMode === 'cool');
      TUNE.sleepAfter = (catGlance || glanceReturn || lifeSitHold || heartFxT >= 0) ? 1e9 : TUNE0.sleepAfter;
      // native pointer-lead / push-back belong to the old native pointer tow; scripted steering keeps the hidden
      // hotspot collinear with the heading so those must stay off (they flung the root sideways while turning)
      var nativeTow = lifeMode === 'off' && (catGrabbed || (YA && YA.on) || offPetting || simT - offNativeT < 0.18);
      if (TUNE0.back != null) TUNE.back = nativeTow ? TUNE0.back : 0;
      if (TUNE0.lead) TUNE.lead = nativeTow ? TUNE0.lead : [0, 0];
    }
    if (swatResolve && simT > swatResolve.expireAt + 0.6) { swatResolve = null; }
    if (lifeMode === 'off') {
      idleT += dt;
      offFollowTick(dt);
      if (!calmMode && !(YA && YA.on)) {
        if (disturbCD <= 0 && idleT > LS(observeDur) * 0.55) {
          var nearT = nearFlyToy(160 * catScale());
          if (nearT && rnd() < dt * 0.16) {
            disturbCD = 14; idleT = 0;
            if ((attnDecay[nearT] || 0.8) > 0.45 && rnd() < 0.55) enterLife(nearT); else enterLife(null);
            ev('life:disturb=' + nearT); return;
          }
        }
        if (idleT >= LS(observeDur)) { if (hasToy()) enterLife(); else beginStroll(); }
      }
      offIdleSocial(dt);
      return;
    }
    if ((lifeToy === 'bird' && bird && bird.state === 'caught') || (lifeToy === 'butterfly' && flit && flit.state === 'caught')) return;
    // prey escaped off-screen: stop chasing empty air, rest / switch to another toy
    if (lifeMode !== 'return' && lifeMode !== 'tired' && lifeMode !== 'tosleep' && lifeMode !== 'sleep' && lifeMode !== 'waking' && isPreyGone(lifeToy)) {
      ev('life:prey-gone:' + lifeToy);
      lifeNotice = null;
      if (maybeSwitchToy(0.9)) { lifeMode = 'find'; lifeT = 0; findDur = lrand(0.5, 1.0); }
      else goTired();
      return;
    }
    lifeT += dt;
    // occasional original content clip while sitting during life pauses (natively driven sit)
    if (frameState === 'sit' && !lifeNotice && !catGlance && !glanceReturn && lifeCalmSit) {
      // spontaneous social moments only during relaxed pauses (never while settling to sleep / cool observation)
      if (lifePurrCD <= 0 && sitT > 0.5 && !sessionDone && rnd() < dt * 0.30) { lifePurrCD = lrand(14, 24); ev('cat:purr'); startHearts(); }
      else if (lifeMeowCD <= 0 && sitT > 0.35 && rnd() < dt * 0.20) { lifeMeowCD = lrand(28, 48); ev('cat:meow'); ctrl.meow(1); }
    }
    var p = catPos(), tp = toyPoint();
    var inPlay = (lifeMode === 'find' || lifeMode === 'approach' || lifeMode === 'windup' || lifeMode === 'watch' || lifeMode === 'chase' || lifeMode === 'stalk' || lifeMode === 'wander' || lifeMode === 'pause' || lifeMode === 'probe' || lifeMode === 'gaze');
    if (inPlay) {
      if (lifeMode !== 'gaze') { playLeft -= dt; if (playLeft <= 0) sessionDone = true; }
      // Only give up when an approach/chase is genuinely stuck near home — not while the cat is actively
      // playing with a toy that happens to sit close to its starting spot.
      if (lifeMode !== 'find' && (lifeMode === 'approach' || lifeMode === 'chase') && lifeFrameSpd < 6 && Math.hypot(p.x - lifeHomeX, p.y - lifeHomeY) < 190) {
        lifeStuckT += dt;
        if (lifeStuckT > LS(30)) { ev('life:leave'); goTired(); return; }
      } else lifeStuckT = 0;
    }
    var bx = tp.x - p.x, by = tp.y - p.y, bd = Math.hypot(bx, by) || 1, bux = bx / bd, buy = by / bd;
    var rest = nativeRest(bux, buy);
    switch (lifeMode) {
      case 'find':
        if (lifeNotice) {
          if (updateLifeNoticeFacing(dt)) break;
        }
        // settle into the viewer-facing 3/4 pose while locating the toy (head-only glance at flyers)
        if (lifeT < 0.55) orientLifeFace(dt, lifeFaceYaw);
        if (lifeT >= findDur) { lifeNotice = null; lifeMode = 'approach'; lifeT = 0; }
        break;
      case 'approach':
        if (bd <= swatReachPx(rest)) {
          if ((lifeToy === 'bird' || lifeToy === 'butterfly') && !preyStill()) { startChase(); break; }
          if (facingDot(tp.x, tp.y) > 0.66) { enterWindup(); doSwat(); break; }
          ringPointer(tp.x, tp.y, dt);
          break;
        }
        if ((lifeToy === 'bird' || lifeToy === 'butterfly') && bd > 220 * catScale()) { startChase(); break; }
        if (sessionDone && lifeT > 1.6) { startCool('tired', true); break; }
        steerTo(tp.x, tp.y, LIFE.runV * 0.90, dt);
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
          if (nearSwats >= 2) { nearSwats = 0; swatAnchorX = cen2.x; swatAnchorY = cen2.y; startCool('wander', true); break; }
          if (sessionDone) { startCool('tired', true); break; }
          var preyMoving = lifeToy === 'bird' ? (bird && bird.state !== 'perch' && bird.state !== 'caught') : lifeToy === 'butterfly' ? (flit && flit.state !== 'bask' && flit.state !== 'caught') : ballSpeed() > 80;
          if (preyMoving) {
            if (rnd() < 0.86) { startChase(); break; }
            startCool('wander', false); break;
          }
          if (maybeSwitchToy(0.09)) { startChase(); break; }
          var w = chooseAfter([['chase', 0.62], ['cool', 0.22], ['wander', 0.08], ['pause', 0.08]]);
          if (w === 'chase') startChase(); else if (w === 'cool') startCool('wander', false); else if (w === 'wander') startWander(); else startPause();
        }
        break;
      case 'cool': {
        var cspeed = ballSpeed();
        var cmoving = lifeToy === 'bird' ? (bird && bird.state !== 'perch' && bird.state !== 'caught' && bird.state !== 'gone') : lifeToy === 'butterfly' ? (flit && flit.state !== 'bask' && flit.state !== 'caught' && flit.state !== 'away') : cspeed > 22;
        if (coolPhase === 'follow') {
          coolT += dt;
          if (lifeNotice) { if (updateLifeNoticeFacing(dt)) break; }
          if (bd <= swatReachPx(rest) + 16 || (!cmoving && bd < 190 * catScale()) || coolT >= coolFollowDur) {
            coolPhase = 'watch'; lifeT = 0; coolLookT = 0; coolAlignT = 0;
            lifeFaceYaw = pickLifeFaceYaw();
            break;
          }
          steerTo(tp.x, tp.y, LIFE.slowV * 1.45, dt);
          break;
        }
        lifeT += dt;
        if (lifeNotice) { if (updateLifeNoticeFacing(dt)) break; }
        if (!coolReengaged && bd < swatReachPx(rest) + 26 && cmoving && lifeT > 0.35) {
          coolReengaged = true; sessionDone = false; coolLookCur = 0; coolLookTarget = 0;
          playLeft = Math.max(playLeft, LS(lrand(12, 26)));
          ev('life:reengage:' + lifeToy);
          startChase(); break;
        }
        // watching beat: body sits in the viewer-facing 3/4 pose; only the head follows the toy
        var tyaw = yawToScreen(tp.x, tp.y);
        orientLifeFace(dt, lifeFaceYaw);
        if (!lifeNotice && (frameState === 'sit' || frameState === 'idle')) {
          var trel = normAngle(tyaw - frameYaw);
          if (cmoving) headLookTarget = clampv(trel, -0.8, 0.8);
          else if (Math.abs(trel) > 2.2) {
            // toy is behind the cat: look around gently instead of staring straight back
            coolLookT -= dt;
            if (coolLookT <= 0) { coolLookT = lrand(1.1, 2.2); coolLookTarget = lrand(-0.55, 0.55); }
            headLookTarget = coolLookTarget;
          } else {
            coolLookT -= dt;
            if (coolLookT <= 0) { coolLookT = lrand(1.4, 2.8); coolLookCur = lrand(-0.18, 0.18); }
            headLookTarget = clampv(trel, -0.55, 0.55) + coolLookCur;
          }
          headLookTarget = clampv(headLookTarget, -0.85, 0.85);
        }
        if (lifeT >= coolWatchDur) {
          coolLookCur = 0; coolLookTarget = 0;
          if (coolEndNext === 'wander') startWander();
          else if (maybeSwitchToy(0.55)) { lifeMode = 'find'; lifeT = 0; findDur = lrand(0.9, 1.6); playLeft = LS(lrand(90, 180)); sessionDone = false; coolLookCur = 0; ev('life:resume'); }
          else goTired();
          break;
        }
        break;
      }
      case 'probe':
        if (lifeT >= probeT) startChase();
        break;
      case 'gaze':
        if (lifeNotice) { if (updateLifeNoticeFacing(dt)) break; }
        orientLifeFace(dt, lifeFaceYaw);
        if (lifeT >= gazeT && !lifeNotice) {
          if (!sessionDone && maybeSwitchToy(0.55)) { lifeMode = 'find'; lifeT = 0; findDur = lrand(0.7, 1.3); playLeft = Math.max(playLeft, LS(lrand(90, 180))); ev('life:resume'); }
          else goTired();
        }
        break;
      case 'chase': {
        // Full-speed chase. As soon as the toy is in paw reach, swing immediately while still moving: no slow-in,
        // no calm/facing pause, no windup wait. Prey flees on its own alert timer (never frozen for a catch plan).
        var chaseSpd = LIFE.runV * 0.94 * chaseAggro;
        if (bd <= swatReachPx(rest)) {
          if (facingDot(tp.x, tp.y) > 0.66) { enterWindup(); doSwat(); break; }
          ringPointer(tp.x, tp.y, dt);
          break;
        }
        if (sessionDone && lifeT > 1.8) { startCool('tired', true); break; }
        steerTo(tp.x, tp.y, chaseSpd, dt);
        if (bd > 520 * catScale() && lifeT > 4.0 && enabledToys().length > 1) {
          attnSwitchT -= dt;
          if (attnSwitchT <= 0) { attnSwitchT = 2.2; if (maybeSwitchToy(0.16)) { startChase(); break; } }
        }
        break;
      }
      case 'stalk':
        if (bd > rest + 55) steerTo(tp.x, tp.y, LIFE.slowV, dt); else holdTowardToy(dt);
        if (lifeT >= stalkDur) {
          if (nearSwats >= 2) { nearSwats = 0; var cs = toyPoint(); swatAnchorX = cs.x; swatAnchorY = cs.y; startCool('wander', true); break; }
          if (sessionDone) { startCool('tired', true); break; }
          if (maybeSwitchToy(0.16)) { startChase(); break; }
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
            lifeMode = 'strollpause'; lifeT = 0; pauseT = lrand(3.0, 4.8); lifeFaceYaw = pickLifeFaceYaw();
          } else if (lifeT > 12) { lifeMode = 'strollpause'; lifeT = 0; pauseT = lrand(3.0, 4.8); lifeFaceYaw = pickLifeFaceYaw(); }
        }
        break;
      case 'strollpause':
        if (lifeNotice) { if (updateLifeNoticeFacing(dt)) break; }
        orientLifeFace(dt, lifeFaceYaw);
        if (lifeT >= pauseT && !lifeNotice) {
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
        if (lifeNotice) { if (updateLifeNoticeFacing(dt)) break; }
        orientLifeFace(dt, lifeFaceYaw);
        if (lifeT >= pauseT && !lifeNotice) {
          if (nearSwats >= 2) { nearSwats = 0; var cp = toyPoint(); swatAnchorX = cp.x; swatAnchorY = cp.y; startCool('wander', true); break; }
          if (sessionDone) { goTired(); break; }
          if (maybeSwitchToy(0.24)) { startChase(); break; }
          var w3 = chooseAfter([['chase', 0.68], ['probe', 0.06], ['wander', 0.16], ['pause', 0.10]]);
          if (w3 === 'chase') startChase(); else if (w3 === 'wander') startWander(); else if (w3 === 'probe') startProbe(); else startPause();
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
        if (!sleepOrientDone) {
          if (orientLifeFace(dt, lifeFaceYaw) || lifeT > 1.6) sleepOrientDone = true;
          break;
        }
        if (frameState === 'sleep') { enterSleep(); break; }
        if (frameState === 'lieDown') { break; }
        if (lifeT > 11) { enterSleep(); ev('life:sleep-fb'); }
        break;
      case 'sleep':
        if (disturbCD <= 0) {
          var nf = nearFlyToy(190 * catScale());
          if (nf && rnd() < dt * 0.35 && (attnDecay[nf] || 0.8) > 0.35) { disturbToy = nf; disturbCD = 16; ev('life:disturb=' + nf); wakeForPlay(); break; }
        }
        if (simT >= wakeAt) {
          if (rnd() < LIFE.wakeChance) wakeForPlay();
          else wakeAt = simT + LS(lrand(LIFE.sleepQuietMin, LIFE.sleepQuietMax));
        }
        break;
      case 'waking':
        if (wakeStretch === 0) {
          if (frameState === 'idle' || frameState === 'walk' || frameState === 'sit') {
            if (rnd() < 0.6 && enabledToys().length && lifeStretchCD <= 0) {
              wakeStretch = 1; wakeStretchT = simT + 3.0; lifeStretchCD = 25;
              ctrl.trigger('stretch'); ev('cat:stretch');
            } else beginWakePlay();
          } else if (lifeT > 6) beginWakePlay();
        } else {
          if (simT >= wakeStretchT || (simT > wakeStretchT - 1.8 && (frameState === 'idle' || frameState === 'sit'))) { wakeStretch = 0; beginWakePlay(); }
        }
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
    idleT = 0; catGlance = null; lifeNotice = null; glanceReturn = false; noticeCD = 0; wakeStretch = 0; sitHomeYaw = -0.9; prevFrameState = 'idle';
    heartFxT = -1; sitT = 0; lifeFaceYaw = -0.9; sleepOrientDone = false;
    sessionDone = false; coolT = 0; coolPhase = 'follow'; coolReengaged = false; coolLookCur = 0; coolLookTarget = 0; coolLookT = 0; coolAlignT = 0;
    tBase = null; realX = null; realY = null;
    offSettling = false; offPtrMoveT = -9; offPtrVX = 0; offPtrVY = 0; offPtrLastT = null; offNativeT = -9;
    offPetting = false; offPettingT = -9; offRevT = -9; offRevN = 0; offPrevMoveX = 0; offPrevMoveY = 0; offStrokeLen = 0;
    catGrabbed = false; headLookCur = 0; headLookTarget = 0;
    offPurrT = lrand(10, 18); offMeowT = lrand(30, 55); offStretchT = lrand(45, 80);
    lifePurrCD = lrand(4, 8); lifeMeowCD = lrand(22, 44); lifeStretchCD = 30;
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
    sitT = frameState === 'sit' ? sitT + dt : 0;
    var hlOn = (frameState === 'sit' || frameState === 'idle');
    headLookCur += ((hlOn ? headLookTarget : 0) - headLookCur) * Math.min(1, dt * 7.0);
    if (Math.abs(headLookCur) < 0.003) headLookCur = 0;
    if (Math.abs(headLookCur) > 0.004 && fr.pose && fr.pose.head) {
      fr.pose.head.yaw = (fr.pose.head.yaw || 0) + headLookCur;
    }
    if (heartFxT >= 0) {
      heartFxT += dt;
      var hq = heartFxT / heartFxDur;
      if (hq >= 1 || (frameState !== 'sit' && frameState !== 'idle' && frameState !== 'lieDown')) heartFxT = -1;
      else if (fr.pose && fr.pose.fx) {
        var hE = Math.min(1, hq / 0.16) * Math.min(1, (1 - hq) / 0.22);
        fr.pose.fx.hearts = 0.95 * hE;
        fr.pose.fx.phase = (hq * 2) % 1;
        if (fr.pose.eyes) fr.pose.eyes.happy = Math.max(fr.pose.eyes.happy || 0, 0.8 * hE);
      }
    }
    if (frameState === 'sit' && prevFrameState !== 'sit' && !catGlance && !glanceReturn) {
      var syN = normAngle(frameYaw);
      sitHomeYaw = (syN >= -1.4 && syN <= -0.45) ? syN : -0.9;
    }
    if (lifeMode === 'off' && (prevFrameState === 'sleep' || prevFrameState === 'lieDown' || prevFrameState === 'wake') && (frameState === 'idle' || frameState === 'sit' || frameState === 'walk')) {
      if (offPurrT < 4) offPurrT = lrand(12, 26);
      if (offMeowT < 4) offMeowT = lrand(22, 48);
      if (offStretchT < 6) offStretchT = lrand(35, 70);
    }
    prevFrameState = frameState;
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
    CatRig.draw(ctx, fr.pose, { x: fr.x - ox, y: fr.y - oy, scale: fr.scale, view: [0, 0, W, H], coat: catCoat });
    var nCat = catSink.count();
    var winOx = ox, winOy = oy;
    if (!previewMode) {
      // keep the whole drawn cat (incl. sticker outline/shadow) on screen: shift the companion window inward
      var cb = catSink.bbox();
      if (cb) {
        var padC = 4, dxC = 0, dyC = 0;
        if (ox + cb[0] < padC) dxC = padC - (ox + cb[0]);
        else if (ox + cb[2] > WW - padC) dxC = (WW - padC) - (ox + cb[2]);
        if (oy + cb[1] < padC) dyC = padC - (oy + cb[1]);
        else if (oy + cb[3] > WH - padC) dyC = (WH - padC) - (oy + cb[3]);
        winOx = ox + Math.round(dxC); winOy = oy + Math.round(dyC);
      }
    }
    var toyFields = 'none,0,0,0,0,0,0';
    if (hasToy()) {
      var items = [];
      if (toyFlags.yarn) { var yc = ballYarn.center(); items.push({ kind: 'yarn', inFront: !(held && YA.kind === 'yarn') && ballYarn.b.z * VA > fr.y, cx: yc.x, cy: yc.y, win: Math.ceil(ballYarn.b.r * 6.5 + 48) }); }
      if (toyFlags.paper) { var pc = ballPaper.center(); items.push({ kind: 'paper', inFront: !(held && YA.kind === 'paper') && ballPaper.b.z * VA > fr.y, cx: pc.x, cy: pc.y, win: Math.ceil(ballPaper.b.r * 8.2 + 56) }); }
      if (toyFlags.bird && bird && bird.state !== 'gone' && !(bird.entering && (bird.x < -30 || bird.x > WW + 30 || bird.y < -30 || bird.y > WH + 30))) {
        // Tight sprite+shadow bounds: keeps 2x supersampling cheap even while 4 toys run at 60fps.
        var bsc = birdScreen(), bK = birdScale(), bW = Math.ceil(120 * bK);
        var bTop = Math.ceil(52 * bK);
        // fixed-height canvas (covers max flight altitude) so the layered window never resizes per frame
        var bH = Math.ceil((bTop + Math.ceil(224 * bK)) / 32) * 32;
        items.push({ kind: 'bird', inFront: (bird.h > 6 || bird.y > fr.y), cx: bsc.x, cy: bsc.y, x0: Math.round(bsc.x - bW * 0.5), y0: Math.round(bsc.y - bTop), w: bW, h: bH });
      }
      if (toyFlags.butterfly && flit && flit.state !== 'away' && !(flit.entering && (flit.x < -30 || flit.x > WW + 30 || flit.y < -30 || flit.y > WH + 30))) {
        var fsc = flitScreen(), fK = flitScale(), fKf = fK * flit.size, fW = Math.ceil(136 * fKf);
        var fTop = Math.ceil(42 * fKf);
        var fH = Math.ceil((fTop + Math.ceil(230 * fKf)) / 32) * 32;
        items.push({ kind: 'butterfly', inFront: (flit.h > 8 || flit.y > fr.y), cx: fsc.x, cy: fsc.y, x0: Math.round(fsc.x - fW * 0.5), y0: Math.round(fsc.y - fTop), w: fW, h: fH });
      }
      ballSink.reset();
      var groups = [];
      for (var it = 0; it < items.length; it++) {
        var item = items[it];
        var bx0 = item.x0 != null ? item.x0 : Math.round(item.cx - item.win * 0.5);
        var by0 = item.y0 != null ? item.y0 : Math.round(item.cy - item.win * 0.5);
        var iw = item.w != null ? item.w : item.win, ih = item.h != null ? item.h : item.win;
        // clamp every overlay window on-screen and keep the drawn sprite fully inside its fixed canvas:
        // - balls shift inward only as much as needed to keep feathers/tail in-screen (margin inside fixed canvas)
        // - butterfly shifts inward horizontally the same minimal way; vertically it stays at its original position
        // - bird stays at its original position (body already fits the fixed canvas with margin)
        var isBall = (item.kind === 'yarn' || item.kind === 'paper');
        var isFlit = item.kind === 'butterfly';
        var wbx = previewMode ? bx0 : Math.round(clampv(bx0, 0, Math.max(0, WW - iw)));
        var wby = previewMode ? by0 : Math.round(clampv(by0, 0, Math.max(0, WH - ih)));
        var tx = -bx0, ty = -by0;
        if (!previewMode) {
          if (isBall) {
            var bm = item.kind === 'paper' ? 75 : 94;
            var bdx = clampv(item.cx, bm, Math.max(bm, WW - bm)) - item.cx;
            var bdy = clampv(item.cy, bm, Math.max(bm, WH - bm)) - item.cy;
            tx = bdx - wbx; ty = bdy - wby;
          } else if (isFlit) {
            var fm = 82;
            var fdx = clampv(item.cx, fm, Math.max(fm, WW - fm)) - item.cx;
            tx = fdx - wbx; ty = -wby;
          } else {
            tx = -wbx; ty = -wby;
          }
        }
        var op0 = ballSink.count();
        ctxB.save();
        ctxB.translate(tx, ty);
        drawToyKind(ctxB, item.kind);
        ctxB.restore();
        var op1 = ballSink.count();
        groups.push('toy,' + wbx + ',' + wby + ',' + iw + ',' + ih + ',' + (item.inFront ? 1 : 0) + ',' + (op1 - op0) + ',' + op0 + ',' + item.kind);
      }
      if (groups.length) toyFields = groups.join(';');
    }
    var hs = fr.hotspot || { x: 0, y: 0 };
    return fr.state + '|' + Math.round(fr.x) + '|' + Math.round(fr.y) + '|' + Math.round(fr.scale * 1000) / 1000 + '|' + Math.round((hs.x || 0)) + '|' + Math.round((hs.y || 0)) + '|' + winOx + '|' + winOy + '|' + W + '|' + H + '|' + nCat + '|' + toyFields + '|' + (hideHint ? 'nh' : '') + '|' + (toysBusy() ? '1' : '0');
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

  // =================== songbird: 2.5D vector rig (neck/head/tilt/jaw, wings, tail, legs) ===================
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
      hopAntT: 0, hopAntDur: 0.07, hopANTTX: bx, hopANTTY: by, hopANTYaw: 0, hopANTFace: 0, hopANTDir: 1, antCrouch: 0,
      squash: 0, squashV: 0, headLag: 0, headLagV: 0, tailLag: 0, tailLagV: 0, wingLag: 0, lastX: bx, lastY: by, lastH: 0,
      sPitch: 0, sRoll: 0, sLook: 0, sNeck: 0.08, sTilt: 0, sPeck: 0, sJaw: 0.04, sFold: 1, sFlapA: 0.1, sTailFan: 0.3, sTail: 0.04, sTailWag: 0, sCrouch: 0, sCrest: 0, sTuck: 0, sSweep: 0, sWingLag: 0, sBlink: 0, sGlide: 1,
      lookT: lrand(1.0, 2.8), look: 0, lookTarget: 0, stepT: lrand(1.6, 3.6), stepPh: 0, stepAmt: 0,
      neck: 0.08, neckTarget: 0.08, neckT: lrand(1.2, 2.6),
      tilt: 0, tiltTarget: 0, tiltT: lrand(1.4, 3.2),
      jaw: 0.04, jawT: lrand(1.6, 4.2), chirp: 0,
      ruffle: 0, ruffleV: 0, ruffleT: lrand(4.2, 8.0),
      sweep: 0, tailWag: 0, tuck: 0,
      blinkT: lrand(1.5, 4.5), blink: 0, tail: 0, tailFan: 0.3, crest: 0,
      struggleT: 0, struggleDur: 1.4, nextFeather: 0, feathers: [],
      act: 'idle', actT: 0, actDur: 0, actSide: 1, actVar: 0, nextActT: lrand(2.2, 4.8), actE: 0,
      tPreYaw: 0, tPrePitch: 0, tPreRoll: 0, tPreOX: 0, tPreOY: 0, tPreOZ: 0,
      sPreYaw: 0, sPrePitch: 0, sPreRoll: 0, sPreOX: 0, sPreOY: 0, sPreOZ: 0,
      tWL: 0, tWR: 0, tWAL: 0, tWAR: 0, sWingL: 0, sWingR: 0, sWingAL: 0, sWingAR: 0,
      tScratch: 0, sScratch: 0, scratchSide: 1, scratchPh: 0,
      tRest: 0, sRest: 0, restSide: 1,
      tStretch: 0, sStretch: 0, tStretchLeg: 0, sStretchLeg: 0, stretchSide: 1,
      tPuff: 0, sPuff: 0, tFluff: 0, sFluff: 0, tShake: 0, sShake: 0,
      hopYaw0: 0, hopYaw1: 0,
      stress: 0, leaving: false, entering: false, flyChain: 0, goneT: 0,
      mode: 'leg', orbitT: 0, orbitDur: 2, orbitCx: bx, orbitCy: by, orbitRx: 180, orbitRy: 100, orbitAng: 0, orbitDir: 1, orbitSpd: 2.4, orbitH: 70, orbitH0: 70,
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
    bird.hopT = 0; bird.hopLeft = 0; bird.hopGapT = 0; bird.hopAntT = 0; bird.antCrouch = 0; bird.squashV -= 0.8; bird.peck = 0; bird.glide = 1; bird.fold = 0.94; bird.flap = 0.3; bird.flapPhase = 0; bird.flapA = 0.32; bird.pitch = 0; bird.roll = 0;
    bird.act = 'idle'; bird.actT = 0; bird.chirp = 0;
    bird.autoTakeoff = !!fromAuto; bird.ruffleV = 0; bird.ruffle = 0;
    if (!fromAuto) bird.stress = Math.min(1, bird.stress + 0.10);
    if (fromAuto) bird.nextFlyT = 999; else { bird.chainLeft = 0; bird.nextFlyT = lrand(8, 18); }
    ev(fromAuto ? 'bird:takeoff' : 'bird:flush');
  }
  function birdStress(a){
    if (!bird) return;
    bird.stress = clampv((bird.stress || 0) + a, 0, 1);
    // escaping the screen is triggered by actual harassment (swipes/grabs raising stress), independent of orbiting
    if (bird.state === 'fly' && !bird.leaving && bird.stress > 0.84) birdFlyOut();
  }
  function birdStartFly(escape, keepAir){
    var K = birdScale(), auto = !escape && !!bird.autoTakeoff;
    var sx = bird.x, sy = bird.y, sh = Math.max(0, bird.h);
    if (keepAir) sh = Math.max(sh, 22 * K);
    var best = null, bestScore = -1e9;
    for (var k = 0; k < 24; k++) {
      var tx = lrand(64, Math.max(65, WW - 64)), ty = lrand(Math.min(150, Math.max(151, WH - 90)), Math.max(Math.min(152, WH - 89), WH - 64));
      var ds = Math.hypot(tx - sx, ty - sy);
      var dcat = Math.hypot(tx - frameX, ty - frameY);
      if (ds < (escape ? 280 : 190) * K || ds > (escape ? 980 : 800) * K) continue;
      var score;
      if (escape) score = dcat * 1.15 + rnd() * 120;
      else if (auto) score = dcat * 0.28 + rnd() * 260;
      else score = dcat * 0.85 + rnd() * 120;
      if (score > bestScore) { bestScore = score; best = { x: tx, y: ty }; }
    }
    if (!best) {
      var side = sx > WW * 0.5 ? -1 : 1;
      best = { x: clampv(sx + side * lrand(240, 520) * K, 70, Math.max(71, WW - 70)), y: clampv(sy + lrand(-160, 160), 120, Math.max(121, WH - 70)) };
    }
    bird.sx = sx; bird.sy = sy; bird.sh = sh; bird.tx = best.x; bird.ty = best.y;
    var gd = Math.hypot(best.x - sx, best.y - sy);
    var spd = escape ? lrand(560, 760) : (auto ? lrand(340, 500) : lrand(300, 470));
    bird.mode = 'leg'; bird.state = 'fly'; bird.t = 0; bird.flyT = 0; bird.escape = !!escape; bird.leaving = false; bird.squashV -= 0.75;
    bird.autoTakeoff = auto;
    if (!keepAir) bird.flyChain = 0;
    bird.flyDur = Math.min(3.6, Math.max(0.9, gd / (spd * K)));
    bird.flyMaxH = (escape ? lrand(110, 170) : lrand(72, 135)) * K;
    bird.curve = (rnd() < .5 ? -1 : 1) * lrand(0.5, 1.35);
    bird.wob = lrand(18, 48) * K; bird.wobPh = rnd() * TAU;
    bird.glide = 1; bird.fold = 0; bird.pitch = 0; bird.roll = 0; bird.sweep = 0.08; bird.tailWag = 0; bird.tuck = 0.8;
    bird.look = 0; bird.peck = 0; bird.chirp = 0; bird.ruffleV = 0; bird.jaw = 0.04;
    bird.act = 'idle'; bird.actT = 0;
    bird.dir = best.x < sx ? -1 : 1;
    bird.yawT = Math.atan2((best.y - sy) / VA, best.x - sx);
    bird.prevYawT = bird.yawT;
    bird.tailFan = 0.92; bird.crest = -0.2;
    ev(keepAir ? 'bird:chain' : (escape ? 'bird:escape' : 'bird:fly'));
  }
  function birdFlyOut(){
    var K = birdScale();
    var side = frameX < bird.x ? 1 : -1;
    bird.sx = bird.x; bird.sy = bird.y; bird.sh = Math.max(0, bird.h);
    bird.tx = side > 0 ? WW + 200 * K : -200 * K;
    bird.ty = clampv(bird.y + lrand(-110, 110), 100, Math.max(110, WH - 70));
    var gd = Math.hypot(bird.tx - bird.sx, bird.ty - bird.sy);
    bird.mode = 'leg'; bird.state = 'fly'; bird.t = 0; bird.flyT = 0; bird.escape = true; bird.leaving = true; bird.flyChain = 0; bird.autoTakeoff = false;
    bird.flyDur = Math.max(1.0, Math.min(3.2, gd / (lrand(560, 720) * K)));
    bird.flyMaxH = lrand(90, 140) * K;
    bird.curve = (rnd() < .5 ? -1 : 1) * lrand(0.35, 0.9); bird.wob = lrand(18, 40) * K; bird.wobPh = rnd() * TAU;
    bird.glide = 1; bird.fold = 0; bird.pitch = 0; bird.roll = 0; bird.sweep = 0.08; bird.tailWag = 0; bird.tuck = 0.8;
    bird.look = 0; bird.peck = 0; bird.chirp = 0; bird.ruffleV = 0; bird.jaw = 0.04; bird.act = 'idle'; bird.actT = 0;
    bird.dir = side; bird.yawT = Math.atan2((bird.ty - bird.sy) / VA, bird.tx - bird.sx); bird.prevYawT = bird.yawT;
    bird.tailFan = 0.92; bird.crest = -0.2;
    ev('bird:leave');
  }
  function birdReturnFly(){
    var K = birdScale();
    var side = rnd() < 0.5 ? -1 : 1;
    bird.x = side > 0 ? -120 * K : WW + 120 * K;
    bird.y = clampv(lrand(140, Math.max(141, WH - 110)), 110, Math.max(111, WH - 70));
    var best = null, bestD = -1;
    for (var k = 0; k < 24; k++) {
      var tx = lrand(90, Math.max(91, WW - 90)), ty = lrand(Math.min(140, Math.max(141, WH - 100)), Math.max(Math.min(141, WH - 99), WH - 90));
      var dc = Math.hypot(tx - frameX, ty - frameY);
      if (dc < 210 * K) continue;
      if (dc > bestD) { bestD = dc; best = { x: tx, y: ty }; }
    }
    if (!best) best = { x: clampv(WW * 0.5 + (side > 0 ? WW * 0.25 : -WW * 0.25), 80, Math.max(81, WW - 80)), y: WH * 0.42 };
    bird.sx = bird.x; bird.sy = bird.y; bird.sh = lrand(10, 24) * K; bird.tx = best.x; bird.ty = best.y;
    var gd = Math.hypot(best.x - bird.x, best.y - bird.y);
    bird.mode = 'leg'; bird.state = 'fly'; bird.t = 0; bird.flyT = 0; bird.escape = false; bird.autoTakeoff = false; bird.leaving = false; bird.entering = true; bird.flyChain = 1;
    bird.flyDur = Math.min(3.4, Math.max(1.2, gd / (lrand(300, 430) * K)));
    bird.flyMaxH = lrand(70, 120) * K; bird.curve = (rnd() < .5 ? -1 : 1) * lrand(0.4, 1.1); bird.wob = lrand(18, 44) * K; bird.wobPh = rnd() * TAU;
    bird.glide = 1; bird.fold = 0; bird.pitch = 0; bird.roll = 0; bird.sweep = 0.08; bird.tailWag = 0; bird.tuck = 0.8;
    bird.look = 0; bird.peck = 0; bird.chirp = 0; bird.jaw = 0.04; bird.act = 'idle'; bird.actT = 0;
    bird.dir = best.x < bird.x ? 1 : -1;
    bird.yawT = Math.atan2((best.y - bird.y) / VA, best.x - bird.x); bird.prevYawT = bird.yawT;
    bird.tailFan = 0.9; bird.crest = -0.1;
    bird.stress = Math.min(bird.stress || 0, 0.3);
    ev('bird:return');
  }
  function birdCatch(){
    if (!bird || bird.state === 'caught') return;
    bird.state = 'caught'; bird.t = 0; bird.struggleT = 0; bird.struggleDur = lrand(1.15, 1.8);
    bird.nextFeather = 0; bird.feathers.length = 0; bird.caughtFromX = bird.x; bird.caughtFromY = bird.y; bird.caughtFromH = bird.h; bird.pitch = 0; bird.fold = 0; bird.tailFan = 1;
    bird.autoTakeoff = false; bird.chainLeft = 0; bird.ruffleV = 0; bird.act = 'idle'; bird.actT = 0; bird.leaving = false; bird.flyChain = 0;
    birdStress(0.35);
    spawnFeather(12 + Math.floor(rnd() * 7), true);
    ev('bird:caught');
  }
  function birdSwipeHit(e){
    if (!bird) return;
    if (bird.state === 'caught' || bird.state === 'gone') return;
    var K = birdScale(), bs = birdScreen();
    var dd = Math.hypot(bs.x - e.x, bs.y - e.y);
    var catchR = 106 * K;
    if (bird.state === 'perch') {
      if (dd < catchR && rnd() < 0.34) { birdCatch(); lastSwatContact = true; return; }
      if (dd < catchR + 46 * K) { spawnFeather(1 + Math.floor(rnd() * 2), true); lastSwatContact = true; ev('bird:dodge'); birdStress(0.06); birdScare(false); }
      return;
    }
    if (bird.state === 'takeoff' || bird.state === 'fly') {
      var early = (bird.state === 'takeoff' && bird.t < 0.13) || (bird.state === 'fly' && bird.flyT < 0.20);
      if (dd < catchR && early && rnd() < 0.32) { birdCatch(); lastSwatContact = true; return; }
      if (dd < 72 * K && rnd() < 0.20) { birdCatch(); lastSwatContact = true; return; }
      if (dd < catchR + 34 * K) {
        spawnFeather(2 + Math.floor(rnd() * 3), true);
        lastSwatContact = true;
        ev('bird:dodge'); birdStress(0.16);
        if (bird.state === 'takeoff') { bird.h = Math.max(bird.h, 6 * K); birdStartFly(true); }
        else { bird.escape = true; }
      } else if (bird.state === 'fly' && dd < 92 * K) { spawnFeather(1, false); ev('bird:graze'); birdStress(0.08); }
      return;
    }
  }
  function birdSecondary(dt){
    dt = Math.min(dt, 0.05);
    var vx = (bird.x - bird.lastX) / Math.max(dt, 0.001), vy = (bird.y - bird.lastY) / Math.max(dt, 0.001), vh = (bird.h - bird.lastH) / Math.max(dt, 0.001);
    bird.lastX = bird.x; bird.lastY = bird.y; bird.lastH = bird.h;
    var headT = clampv(-vh * 0.007 - bird.pitch * 0.40, -0.85, 0.85);
    bird.headLagV += ((headT - bird.headLag) * 100 - bird.headLagV * 12) * dt;
    bird.headLag += bird.headLagV * dt;
    var tailT = clampv(-vh * 0.006 - bird.pitch * 0.55 + (bird.roll || 0) * 0.30, -1, 1);
    bird.tailLagV += ((tailT - bird.tailLag) * 85 - bird.tailLagV * 10) * dt;
    bird.tailLag += bird.tailLagV * dt;
    bird.squash += bird.squashV * dt;
    bird.squashV += (-bird.squash * 190 - bird.squashV * 15) * dt;
    bird.squash = clampv(bird.squash, -0.55, 0.85);
    bird.wingLag += ((bird.flap || 0) * 0.5 - bird.wingLag) * Math.min(1, dt * 10);
    var sm = function(k, target, rate){ bird[k] += (target - bird[k]) * Math.min(1, dt * rate); };
    sm('sPitch', bird.pitch || 0, 12);
    sm('sRoll', bird.roll || 0, 12);
    sm('sLook', bird.look || 0, 10);
    sm('sNeck', bird.neck == null ? 0.08 : bird.neck, 10);
    sm('sTilt', bird.tilt || 0, 10);
    sm('sPeck', bird.peck || 0, 18);
    sm('sJaw', bird.jaw == null ? 0.04 : bird.jaw, 22);
    sm('sFold', bird.fold == null ? 1 : bird.fold, 9);
    sm('sFlapA', bird.flapA == null ? 0.1 : bird.flapA, 16);
    sm('sTailFan', bird.tailFan == null ? 0.3 : bird.tailFan, 9);
    sm('sTail', bird.tail || 0, 9);
    sm('sTailWag', bird.tailWag || 0, 8);
    sm('sCrouch', bird.antCrouch || 0, 24);
    sm('sCrest', bird.crest || 0, 9);
    sm('sTuck', bird.tuck == null ? 0 : bird.tuck, 10);
    sm('sSweep', bird.sweep || 0, 8);
    sm('sWingLag', bird.wingLag || 0, 12);
    sm('sBlink', bird.blink || 0, 16);
    sm('sGlide', bird.glide == null ? 1 : bird.glide, 9);
    sm('sPreYaw', bird.tPreYaw || 0, 14);
    sm('sPrePitch', bird.tPrePitch || 0, 14);
    sm('sPreRoll', bird.tPreRoll || 0, 14);
    sm('sPreOX', bird.tPreOX || 0, 12);
    sm('sPreOY', bird.tPreOY || 0, 12);
    sm('sPreOZ', bird.tPreOZ || 0, 12);
    sm('sWingL', bird.tWL || 0, 10);
    sm('sWingR', bird.tWR || 0, 10);
    sm('sWingAL', bird.tWAL || 0, 10);
    sm('sWingAR', bird.tWAR || 0, 10);
    sm('sScratch', bird.tScratch || 0, 13);
    sm('sRest', bird.tRest || 0, 9);
    sm('sStretch', bird.tStretch || 0, 9);
    sm('sStretchLeg', bird.tStretchLeg || 0, 11);
    sm('sPuff', bird.tPuff || 0, 9);
    sm('sFluff', bird.tFluff || 0, 11);
    sm('sShake', bird.tShake || 0, 18);
  }
  function birdChased(){
    if (!bird) return false;
    if (lifeMode === 'off' || lifeMode === 'sleep' || lifeMode === 'tosleep' || lifeMode === 'waking') return false;
    var K = birdScale(), p = catPos();
    var d = Math.hypot(bird.x - p.x, bird.y - p.y);
    var cm = lifeMode === 'chase' || lifeMode === 'approach' || lifeMode === 'windup' || lifeMode === 'watch';
    var targeting = cm && lifeToy === 'bird' && d < 620 * K;
    return targeting || ((lifeFrameSpd || 0) > 170 && d < 440 * K);
  }
  function birdStartOrbit(){
    var K = birdScale();
    // larger, gentler circle; pick center so the CURRENT position lies exactly on the ellipse (no teleport at start)
    var rx = Math.min(lrand(175, 300) * K, Math.max(70 * K, WW * 0.25));
    var ry = Math.min(lrand(95, 165) * K, Math.max(50 * K, WH * 0.20));
    var px0 = bird.x, py0 = bird.y;
    var loX = 46 + rx, hiX = Math.max(loX + 1, WW - 46 - rx);
    var loY = 96 + ry, hiY = Math.max(loY + 1, WH - 44 - ry);
    var aStart = rnd() * TAU, chosenA = aStart, chosenCx = px0, chosenCy = py0, found = false;
    var bestScore = -1e9, bestA = aStart, bestCx = px0, bestCy = py0;
    for (var t = 0; t < 24; t++) {
      var a = aStart + t * TAU / 24;
      var cx0 = px0 - Math.cos(a) * rx, cy0 = py0 - Math.sin(a) * ry;
      var margin = Math.min(cx0 - loX, hiX - cx0, cy0 - loY, hiY - cy0);
      if (margin > bestScore) { bestScore = margin; bestA = a; bestCx = cx0; bestCy = cy0; }
      if (margin >= 0) { chosenA = a; chosenCx = cx0; chosenCy = cy0; found = true; break; }
    }
    if (!found) { chosenA = bestA; chosenCx = bestCx; chosenCy = bestCy; }
    bird.mode = 'orbit'; bird.state = 'fly'; bird.t = 0; bird.flyT = 0;
    bird.escape = false; bird.leaving = false; bird.entering = false; bird.autoTakeoff = false;
    bird.orbitRx = rx; bird.orbitRy = ry;
    bird.orbitCx = chosenCx; bird.orbitCy = chosenCy; bird.orbitAng = chosenA;
    bird.orbitDir = rnd() < 0.5 ? -1 : 1;
    bird.orbitDur = lrand(2.2, 4.2); bird.orbitT = 0;
    // 0.85–1.2 revolutions over orbitDur: speed scales with radius so big circles stay graceful
    bird.orbitSpd = (lrand(0.85, 1.2) * TAU / bird.orbitDur) * bird.orbitDir;
    bird.orbitH0 = Math.max(0, bird.h);
    bird.orbitH = Math.max(60 * K, Math.min(lrand(72, 118) * K, bird.y - 34 * K));
    bird.flyDur = bird.orbitDur; bird.flyMaxH = bird.orbitH;
    bird.fold = 0; bird.glide = 1; bird.tuck = 0.8; bird.act = 'idle'; bird.actT = 0;
    bird.ruffleV = 0; bird.chirp = 0; bird.jaw = 0.04; bird.sweep = 0.08; bird.tailWag = 0; bird.crest = -0.15; bird.tailFan = 0.9;
    bird.pitch = 0; bird.roll = 0; bird.squashV += 0.4;
    ev('bird:soar');
  }
  function birdLand(){
    var wasChain = bird.flyChain; bird.flyChain = 0; bird.mode = 'leg';
    bird.squashV += 2.2; bird.antCrouch = 0;
    bird.state = 'perch'; bird.h = 0; bird.t = 0; bird.pitch = 0; bird.roll = 0; bird.fold = 1; bird.glide = 0; bird.flapA = 0.1;
    bird.sweep = 0; bird.tailWag = 0; bird.tuck = 0; bird.ruffleV = 0; bird.chirp = 0; bird.jaw = 0.04;
    bird.neck = 0.08; bird.neckTarget = 0.08; bird.tilt = 0; bird.tiltTarget = 0; bird.look = 0; bird.peck = 0; bird.tail = 0.04;
    bird.act = 'idle'; bird.actT = 0; bird.nextActT = lrand(1.4, 3.2); bird.hopYaw0 = bird.yaw; bird.hopYaw1 = bird.yaw; bird.yawT = bird.yaw;
    bird.stepT = lrand(1.2, 3.2); bird.peckT = lrand(0.5, 1.8); bird.lookT = lrand(0.9, 2.4); bird.hopT = 0; bird.hopLeft = 0; bird.hopGapT = 0; bird.hopPauseT = lrand(0.5, 1.5);
    bird.ruffleT = lrand(3.4, 6.8); bird.jawT = lrand(1.4, 3.6); bird.neckT = lrand(1.2, 2.6); bird.tiltT = lrand(1.4, 3.2);
    if (bird.autoTakeoff) {
      bird.autoTakeoff = false;
      if (bird.chainLeft > 0) { bird.chainLeft--; bird.nextFlyT = lrand(0.45, 0.9); }
      else bird.nextFlyT = (bird.stress || 0) > 0.35 || wasChain > 0 ? lrand(1.5, 4.5) : lrand(10, 24);
    } else bird.nextFlyT = (bird.stress || 0) > 0.35 || wasChain > 0 ? lrand(1.5, 4.5) : lrand(10, 24);
    ev('bird:perch');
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
    birdSecondary(dt);
    // comfort pose targets are rebuilt each frame by the perch activity controller (zero in other states -> smooth release)
    bird.tPreYaw = 0; bird.tPrePitch = 0; bird.tPreRoll = 0; bird.tPreOX = 0; bird.tPreOY = 0; bird.tPreOZ = 0;
    bird.tWL = 0; bird.tWR = 0; bird.tWAL = 0; bird.tWAR = 0;
    bird.tScratch = 0; bird.tRest = 0; bird.tStretch = 0; bird.tStretchLeg = 0;
    bird.tPuff = 0; bird.tFluff = 0; bird.tShake = 0;
    bird.prevX = bird.x;
    bird.stress = Math.max(0, (bird.stress || 0) - dt * ((bird.state === 'fly' || bird.state === 'takeoff') ? 0.012 : 0.020));
    if (bird.state === 'gone') {
      bird.goneT -= dt;
      if (bird.goneT <= 0) birdReturnFly();
      return;
    }
    if (bird.state === 'perch') {
      bird.peckT -= dt; bird.lookT -= dt; bird.nextFlyT -= dt;
      bird.ruffleT -= dt; bird.neckT -= dt; bird.tiltT -= dt; bird.jawT -= dt;
      var hopP = 0, moving = false;
      if (bird.hopT > 0) {
        bird.hopT -= dt; moving = true;
        hopP = Math.min(1, 1 - Math.max(0, bird.hopT) / Math.max(0.05, bird.hopDur));
        var hs = hopP * hopP * (3 - 2 * hopP);
        // both feet push off together along a short arc; facing rotates only while airborne
        bird.x = bird.hopSX + (bird.hopTX - bird.hopSX) * hs;
        bird.y = bird.hopSY + (bird.hopTY - bird.hopSY) * hs;
        bird.h = Math.sin(hopP * Math.PI) * 4.0 * K;
        var yawP = Math.min(1, Math.max(0, (hopP - 0.06) / 0.82)); yawP = yawP * yawP * (3 - 2 * yawP);
        bird.yaw = bird.hopYaw0 + normAngle(bird.hopYaw1 - bird.hopYaw0) * yawP;
        if (bird.hopT <= 0) {
          bird.x = bird.hopTX; bird.y = bird.hopTY; bird.h = 0; hopP = 0; moving = false;
          bird.yaw = bird.hopYaw0 + normAngle(bird.hopYaw1 - bird.hopYaw0); bird.yawT = bird.yaw;
          bird.squashV += 1.7;
          if (bird.hopLeft > 0) bird.hopGapT = lrand(0.03, 0.075);
          else bird.hopPauseT = lrand(0.9, 2.2);
        }
      } else bird.h = 0;
      if (bird.hopAntT > 0) {
        bird.hopAntT -= dt; moving = true;
        var ap = 1 - Math.max(0, bird.hopAntT) / Math.max(0.03, bird.hopAntDur);
        bird.antCrouch = Math.sin(Math.min(1, ap) * Math.PI * 0.5);
        if (bird.hopAntT <= 0) {
          bird.hopSX = bird.x; bird.hopSY = bird.y; bird.hopTX = bird.hopANTTX; bird.hopTY = bird.hopANTTY;
          bird.hopT = bird.hopDur = lrand(0.18, 0.26);
          bird.hopYaw = bird.hopANTYaw;
          bird.hopYaw0 = bird.yaw; bird.hopYaw1 = bird.hopANTFace;
          bird.yawT = bird.hopANTFace; bird.dir = bird.hopANTDir;
          bird.hopLeft = Math.max(0, bird.hopLeft - 1);
          bird.squashV -= 1.25;
          bird.antCrouch = 0;
        }
      } else {
        bird.antCrouch += (0 - bird.antCrouch) * Math.min(1, dt * 16);
      }
      if (!moving && bird.hopLeft <= 0) bird.hopPauseT -= dt;
      if (bird.peck > 0) {
        bird.peck = Math.max(0, bird.peck - dt * 3.3);
        if (bird.peck <= 0 && bird.peckRepeat > 0) { bird.peckRepeat--; bird.peck = 1; }
      }
      // ---- comfort activities: preening (breast / flank with wing held open / tail / back), wing+leg stretch,
      // ---- behind-the-wing head scratch, feather shake, singing, single-leg rest
      var actE = 0, jawTgt = 0.05, tailFanAdd = 0, tailAdd = 0, crestAdd = 0;
      if (moving) {
        if (bird.act !== 'idle') { bird.act = 'idle'; bird.actT = 0; bird.nextActT = lrand(1.2, 3.0); }
      } else if (bird.act !== 'idle') {
        bird.actT += dt;
        var at = bird.actT, ad = bird.actDur, sd = bird.actSide || 1;
        var erin = Math.min(1, at / 0.17), erout = Math.min(1, Math.max(0, ad - at) / 0.22);
        var e = Math.min(erin, erout); e = e * e * (3 - 2 * e);
        actE = e;
        var nib = 0, sw = 0;
        if (bird.act === 'preenBreast') {
          sw = Math.sin(at * 4.6); nib = Math.max(0, Math.sin(at * 15.5 + 0.6));
          bird.tPreYaw = sd * (0.14 + 0.10 * sw) * e; bird.tPrePitch = (-0.80 + 0.07 * Math.sin(at * 9)) * e;
          bird.tPreRoll = (-sd * 0.08 + 0.05 * Math.sin(at * 11)) * e;
          bird.tPreOX = sd * 0.2 * e; bird.tPreOY = -0.6 * e; bird.tPreOZ = (-6.8 + 0.5 * sw) * e;
          jawTgt = 0.06 + 0.34 * nib * e; bird.tFluff = 0.10 * e;
        } else if (bird.act === 'preenFlank') {
          // one wing is held half open and lifted so the bill can work along the flank/flight feathers
          sw = Math.sin(at * 7.2); nib = Math.max(0, Math.sin(at * 16.5));
          if (sd > 0) { bird.tWR = 0.44 * e; bird.tWAR = 0.14 * e; } else { bird.tWL = 0.44 * e; bird.tWAL = 0.14 * e; }
          bird.tPreYaw = sd * (2.40 + 0.10 * sw) * e;
          bird.tPrePitch = (-0.12 + 0.07 * sw) * e;
          bird.tPreRoll = -sd * (0.40 + 0.06 * Math.sin(at * 14)) * e;
          bird.tPreOX = -sd * 1.0 * e; bird.tPreOY = (-3.0 + 0.25 * sw) * e; bird.tPreOZ = (0.2 + 0.8 * sw) * e;
          jawTgt = 0.06 + 0.38 * nib * e;
          tailFanAdd = 0.10 * e; tailAdd = 0.03 + 0.02 * sw * e;
        } else if (bird.act === 'preenTail') {
          sw = Math.sin(at * 7.6); nib = Math.max(0, Math.sin(at * 16));
          bird.tPreYaw = sd * (3.00 + 0.07 * sw) * e;
          bird.tPrePitch = (-0.40 + 0.06 * sw) * e; bird.tPreRoll = -sd * 0.40 * e;
          bird.tPreOX = sd * 1.0 * e; bird.tPreOY = -2.5 * e; bird.tPreOZ = (-2.0 + 0.8 * sw) * e;
          tailFanAdd = 0.45 * e; tailAdd = 0.16 * e + 0.03 * sw * e;
          jawTgt = 0.06 + 0.36 * nib * e; bird.tFluff = 0.12 * e;
        } else if (bird.act === 'preenBack') {
          sw = Math.sin(at * 7.8); nib = Math.max(0, Math.sin(at * 16.2));
          bird.tPreYaw = sd * (2.70 + 0.08 * sw) * e;
          bird.tPrePitch = (0.20 + 0.06 * sw) * e; bird.tPreRoll = -sd * 0.30 * e;
          bird.tPreOX = -sd * 1.0 * e; bird.tPreOY = -4.0 * e; bird.tPreOZ = (1.0 + 0.5 * sw) * e;
          jawTgt = 0.06 + 0.36 * nib * e; bird.tFluff = 0.18 * e;
        } else if (bird.act === 'stretch') {
          if (bird.actVar === 0) {
            // both wings lifted high + yawn
            sw = Math.sin(at * 3.0);
            bird.tWL = bird.tWR = 0.85 * e; bird.tWAL = bird.tWAR = 0.42 * e + 0.05 * sw * e;
            bird.tStretch = e; bird.tPuff = 0.25 * e;
            bird.tPrePitch = 0.20 * e; bird.tPreOY = 0.5 * e;
            tailFanAdd = 0.35 * e; tailAdd = 0.10 * e;
            jawTgt = 0.06 + 0.32 * Math.sin(Math.min(1, at / 0.5) * Math.PI) * e;
            bird.tFluff = 0.12 * e;
          } else {
            // wing-and-leg stretch: same-side wing out and leg extended back, tail fanned
            if (sd > 0) { bird.tWR = 0.88 * e; bird.tWAR = 0.22 * e; } else { bird.tWL = 0.88 * e; bird.tWAL = 0.22 * e; }
            bird.tStretchLeg = e; bird.stretchSide = sd; bird.tStretch = 0.7 * e;
            bird.tPreYaw = -sd * 0.22 * e; bird.tPrePitch = 0.10 * e;
            tailFanAdd = 0.28 * e; tailAdd = 0.06 * e;
            jawTgt = 0.06 + 0.20 * e;
          }
        } else if (bird.act === 'scratch') {
          bird.scratchSide = sd; bird.scratchPh += dt * 27;
          bird.tScratch = e;
          bird.tPreRoll = sd * 0.68 * e; bird.tPreYaw = sd * 0.42 * e; bird.tPrePitch = -0.10 * e;
          bird.tPreOX = -sd * 0.2 * e;
          if (sd > 0) { bird.tWR = 0.18 * e; bird.tWAR = 0.26 * e; } else { bird.tWL = 0.18 * e; bird.tWAL = 0.26 * e; }
          bird.tFluff = 0.15 * e; jawTgt = 0.06;
        } else if (bird.act === 'shake') {
          bird.tShake = e; bird.tFluff = e; bird.tPuff = 0.15 * e;
          bird.tWL = bird.tWR = 0.10 * e; bird.tWAL = bird.tWAR = 0.16 * e;
          tailFanAdd = 0.30 * e; bird.tPrePitch = -0.06 * e; jawTgt = 0.06;
        } else if (bird.act === 'sing') {
          var pulse = Math.pow(Math.max(0, Math.sin(at * 11.5)), 2);
          jawTgt = 0.06 + 0.72 * pulse * e;
          bird.tPrePitch = 0.24 * e; bird.tPreOY = 0.4 * e;
          bird.tPuff = (0.25 + 0.12 * pulse) * e;
          crestAdd = 0.28 * e; tailFanAdd = 0.20 * e + 0.08 * Math.sin(at * 11) * e;
          tailAdd = 0.05 + 0.05 * Math.sin(at * 5.5) * e; bird.tFluff = 0.10 * e;
        } else if (bird.act === 'rest') {
          bird.restSide = sd; bird.tRest = e;
          bird.tPuff = 0.12 * e; bird.tFluff = 0.15 * e; bird.tPrePitch = 0.02 * e; jawTgt = 0.05;
        }
        if (bird.actT >= ad) { bird.act = 'idle'; bird.actT = 0; bird.nextActT = lrand(1.6, 4.2); actE = 0; }
      } else {
        if (bird.peck <= 0) bird.nextActT -= dt;
        if (bird.nextActT <= 0 && bird.peck <= 0 && bird.hopAntT <= 0 && bird.hopT <= 0) {
          var rAct = rnd(), side = rnd() < .5 ? 1 : -1, nm = 'preenFlank';
          if (rAct < 0.27) { nm = 'preenFlank'; bird.actDur = lrand(2.3, 3.4); }
          else if (rAct < 0.42) { nm = 'preenBreast'; bird.actDur = lrand(1.5, 2.5); }
          else if (rAct < 0.52) { nm = 'preenTail'; bird.actDur = lrand(1.5, 2.4); }
          else if (rAct < 0.60) { nm = 'preenBack'; bird.actDur = lrand(1.3, 2.1); }
          else if (rAct < 0.73) { nm = 'stretch'; bird.actDur = lrand(1.2, 1.8); bird.actVar = rnd() < 0.45 ? 0 : 1; }
          else if (rAct < 0.81) { nm = 'scratch'; bird.actDur = lrand(1.1, 1.7); bird.scratchPh = lrand(0, 6); }
          else if (rAct < 0.86) { nm = 'shake'; bird.actDur = lrand(0.5, 0.75); }
          else if (rAct < 0.92) { nm = 'sing'; bird.actDur = lrand(1.1, 1.9); }
          else { nm = 'rest'; bird.actDur = lrand(4.5, 8.0); }
          bird.act = nm; bird.actT = 0; bird.actE = 0; bird.actSide = side;
          ev('bird:' + nm);
        }
      }
      if (bird.peckT <= 0 && !moving && bird.peck <= 0 && bird.act === 'idle') {
        bird.peckT = lrand(2.6, 6.0); bird.peck = 1; bird.peckRepeat = rnd() < 0.4 ? 1 : 0;
      }
      if (bird.lookT <= 0) {
        bird.lookT = lrand(2.0, 5.2); bird.lookTarget = (rnd() - 0.5) * 2.4;
      }
      if (bird.neckT <= 0) { bird.neckT = lrand(2.6, 5.4); bird.neckTarget = rnd() < 0.25 ? lrand(0.18, 0.40) : lrand(-0.04, 0.10); }
      if (bird.tiltT <= 0) { bird.tiltT = lrand(1.8, 4.0); bird.tiltTarget = rnd() < 0.65 ? lrand(-0.34, 0.34) : lrand(-0.08, 0.08); }
      if (bird.jawT <= 0 && bird.act === 'idle' && bird.chirp <= 0) { bird.jawT = lrand(2.2, 5.6); bird.chirp = 1; }
      if (bird.chirp > 0) bird.chirp = Math.max(0, bird.chirp - dt * 3.6);
      if (bird.ruffleT <= 0 && !moving && bird.act === 'idle') { bird.ruffleT = lrand(4.2, 8.0); bird.ruffleV = 1; }
      if (bird.ruffleV > 0) bird.ruffleV = Math.max(0, bird.ruffleV - dt / 0.62);
      var rEnv = bird.ruffleV > 0 ? Math.sin((1 - bird.ruffleV) * Math.PI) : 0;
      bird.ruffle = rEnv;
      bird.jaw += ((bird.act !== 'idle' ? jawTgt : (bird.chirp > 0 ? Math.sin((1 - bird.chirp) * Math.PI) * 0.95 : 0.05)) - bird.jaw) * Math.min(1, dt * 20);
      bird.look += (bird.lookTarget * (1 - actE) - bird.look) * Math.min(1, dt * 3.8);
      bird.neck += (((bird.neckTarget * (1 - actE)) + 0.08 * actE) - bird.neck) * Math.min(1, dt * 3.2);
      bird.tilt += (bird.tiltTarget * (1 - actE) - bird.tilt) * Math.min(1, dt * 5);
      // Birds hop in short bursts (2-5 quick hops with both feet together), turn only by little jump-turns, then pause/groom; never a walk cycle or in-place spin on planted feet.
      if (!moving) {
        if (bird.hopGapT > 0) bird.hopGapT -= dt;
        if (bird.hopGapT <= 0 && bird.hopLeft > 0) {
          var nAng = bird.hopYaw + lrand(-0.16, 0.16);
          var nLen = lrand(11, 23) * K;
          var nx2 = bird.x + Math.cos(nAng) * nLen, ny2 = bird.y + Math.sin(nAng) * nLen * VA;
          if (nx2 < 54 || nx2 > WW - 54 || ny2 < 110 || ny2 > WH - 56) {
            bird.hopLeft = 0; bird.hopPauseT = lrand(0.5, 1.1);
          } else {
            bird.hopAntT = bird.hopAntDur = lrand(0.055, 0.085);
            bird.hopANTTX = nx2; bird.hopANTTY = ny2; bird.hopANTYaw = nAng;
            bird.hopANTFace = Math.atan2((ny2 - bird.y) / VA, nx2 - bird.x);
            bird.hopANTDir = Math.cos(bird.hopANTFace) >= 0 ? 1 : -1;
            moving = true;
          }
        } else if (bird.hopLeft <= 0 && bird.hopPauseT <= 0) {
          if (bird.act !== 'idle') {
            // finish the current grooming bout before moving off
          } else if (rnd() < 0.22) {
            // in-place jump-turn: leaves the ground, rotates in the air, lands facing the new direction
            var tAng = bird.yaw + (rnd() < .5 ? -1 : 1) * lrand(0.65, 2.5);
            var pLen = lrand(0, 4) * K;
            bird.hopYaw = tAng; bird.hopLeft = 0; bird.hopGapT = 0;
            bird.hopAntT = bird.hopAntDur = lrand(0.06, 0.09);
            bird.hopANTTX = clampv(bird.x + Math.cos(tAng) * pLen, 54, Math.max(55, WW - 54));
            bird.hopANTTY = clampv(bird.y + Math.sin(tAng) * pLen * VA, 110, Math.max(111, WH - 56));
            bird.hopANTYaw = tAng; bird.hopANTFace = tAng;
            bird.hopANTDir = Math.cos(tAng) >= 0 ? 1 : -1;
            ev('bird:turn');
            moving = true;
          } else if (rnd() < 0.78) {
            var bAng = bird.yaw + lrand(-0.95, 0.95);
            var testX = bird.x + Math.cos(bAng) * 18 * K, testY = bird.y + Math.sin(bAng) * 18 * K * VA;
            if (testX < 54 || testX > WW - 54 || testY < 110 || testY > WH - 56) bAng = rnd() * TAU - Math.PI;
            bird.hopYaw = bAng;
            bird.hopLeft = 2 + Math.floor(rnd() * 4);
            bird.hopGapT = 0;
            var sLen = lrand(11, 23) * K;
            var sx2 = bird.x + Math.cos(bAng) * sLen, sy2 = bird.y + Math.sin(bAng) * sLen * VA;
            if (sx2 > 54 && sx2 < WW - 54 && sy2 > 110 && sy2 < WH - 56) {
              bird.hopAntT = bird.hopAntDur = lrand(0.055, 0.085);
              bird.hopANTTX = sx2; bird.hopANTTY = sy2; bird.hopANTYaw = bAng;
              bird.hopANTFace = Math.atan2((sy2 - bird.y) / VA, sx2 - bird.x);
              bird.hopANTDir = Math.cos(bird.hopANTFace) >= 0 ? 1 : -1;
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
      bird.tailFan = 0.26 + Math.sin(bird.t * 1.3) * 0.05 + peckAmt * 0.10 + rEnv * 0.30 + (hopP > 0 ? 0.06 : 0) + tailFanAdd;
      bird.tail += ((0.04 + Math.sin(bird.t * 1.1) * 0.05 + peckAmt * 0.16 + Math.sin(hopP * Math.PI) * 0.07 + tailAdd) - bird.tail) * Math.min(1, dt * 6);
      bird.tailWag += ((Math.sin(bird.t * 1.9) * 0.20 + Math.sin(bird.t * 0.7) * 0.08) - bird.tailWag) * Math.min(1, dt * 6);
      bird.sweep += (0 - bird.sweep) * Math.min(1, dt * 8);
      bird.tuck += (0 - bird.tuck) * Math.min(1, dt * 8);
      bird.pitch += (Math.sin(hopP * Math.PI) * 0.15 - bird.pitch) * Math.min(1, dt * 12);
      bird.roll += ((hopP > 0 ? Math.sin(hopP * Math.PI) * 0.05 * (bird.dir || 1) : 0) - bird.roll) * Math.min(1, dt * 10);
      bird.flapA = 0.07 + Math.sin(bird.t * 1.7) * 0.025 + (rEnv > 0.01 ? Math.sin(bird.t * 42) * 0.16 * rEnv : 0);
      bird.crest = Math.sin(bird.t * 2.1) * 0.12 + (bird.chirp > 0 ? 0.22 : 0) + crestAdd;
      bird.y = clampv(bird.y, 110, Math.max(111, WH - 56));
      // A rushing cat scares it from farther away; a slow stalk can get close enough for a pounce.
      var catSpdNow = lifeFrameSpd || 0;
      var alertR = (catSpdNow > 180 ? 130 : (catSpdNow > 85 ? 100 : 72)) * sc * K * (1 + (bird.stress || 0) * 0.35);
      if (Math.hypot(frameX - bird.x, frameY - bird.y) < alertR) {
        birdScare(false); bird.react = Math.min(bird.react, 0.10); ev('bird:alert'); return;
      }
      if (bird.nextFlyT <= 0 && bird.hopT <= 0 && bird.hopLeft <= 0 && bird.hopAntT <= 0) {
        if (bird.chainLeft <= 0 && rnd() < 0.16) bird.chainLeft = 1;
        birdScare(true);
      }
      return;
    }
    if (bird.state === 'takeoff') {
      var tp = Math.min(1, bird.t / Math.max(0.05, bird.react));
      bird.flapPhase += dt * 32;
      var sm = tp * tp * (3 - 2 * tp);
      bird.antCrouch = Math.sin(Math.min(1, tp / 0.85) * Math.PI) * 0.55;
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
      var orbitNow = bird.mode === 'orbit';
      var u, env;
      if (orbitNow) {
        bird.orbitT += dt;
        bird.orbitAng += bird.orbitSpd * dt;
        bird.x = clampv(bird.orbitCx + Math.cos(bird.orbitAng) * bird.orbitRx, 46, Math.max(47, WW - 46));
        bird.y = clampv(bird.orbitCy + Math.sin(bird.orbitAng) * bird.orbitRy, 96, Math.max(97, WH - 44));
        u = Math.min(1, bird.orbitT / bird.orbitDur);
        env = 0.7 + 0.3 * Math.sin(Math.min(1, u * 6) * Math.PI * 0.5);
        var hBl = Math.min(1, bird.orbitT / 0.35); hBl = hBl * hBl * (3 - 2 * hBl);
        bird.h = Math.max(16 * K, bird.orbitH0 + (bird.orbitH - bird.orbitH0) * hBl + Math.sin(bird.orbitT * 3.1 + bird.wobPh) * 7 * K * hBl);
        bird.h = Math.min(bird.h, Math.max(0, bird.y - 30 * K));
        bird.glide += ((u > 0.55 && u < 0.82 ? 0.25 : 1) - bird.glide) * Math.min(1, dt * 7);
        bird.fold += (0 - bird.fold) * Math.min(1, dt * 12);
        bird.flapPhase += dt * 33;
        bird.flap = Math.sin(bird.flapPhase) * bird.glide;
      } else {
        u = Math.min(1, bird.flyT / bird.flyDur);
        var su = u * u * (3 - 2 * u);
        var dx = bird.tx - bird.sx, dy = bird.ty - bird.sy;
        var dl = Math.hypot(dx, dy) || 1, px = -dy / dl, py = dx / dl;
        env = Math.sin(Math.min(1, u * 1.15) * Math.PI);
        var wob = Math.sin(u * Math.PI * 1.7 + bird.wobPh) * bird.wob * env * bird.curve;
        var nx1 = bird.sx + dx * su + px * wob, ny1 = bird.sy + dy * su + py * wob;
        if (!bird.leaving && !bird.entering) { nx1 = clampv(nx1, 46, Math.max(47, WW - 46)); ny1 = clampv(ny1, 96, Math.max(97, WH - 44)); }
        bird.x = nx1; bird.y = ny1;
        if (bird.entering && bird.x > 46 && bird.x < WW - 46 && bird.y > 96 && bird.y < WH - 44) bird.entering = false;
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
      }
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
      if (orbitNow) {
        if (u >= 1) {
          // orbiting does not force leaving the screen; only continued chasing extends the flight
          if (birdChased() && bird.flyChain < 8) {
            bird.flyChain++;
            if (rnd() < 0.35) { birdStartOrbit(); return; }
            birdStartFly(false, true); return;
          }
          birdLand();
          return;
        }
        return;
      }
      if (u > 0.86) { bird.fold += (1 - bird.fold) * Math.min(1, dt * 10); bird.flap *= 0.55; bird.flapPhase += dt * 6; }
      if (u >= 1) {
        if (bird.leaving) {
          bird.state = 'gone'; bird.t = 0; bird.goneT = lrand(8, 16); bird.leaving = false; bird.h = 0; bird.flyChain = 0;
          bird.stress = Math.min(bird.stress || 0, 0.45);
          ev('bird:gone');
          return;
        }
        // Harassed / chased bird stays airborne: soar in circles or take another flight leg before tiring to perch.
        // Screen escape is decoupled: only actual harassment (birdStress > 0.84 on swipes) triggers birdFlyOut.
        var chased = birdChased(), stNow = bird.stress || 0;
        if ((chased || stNow > 0.55) && bird.flyChain < 8) {
          bird.flyChain++;
          bird.squashV += 0.5;
          if (chased && !bird.entering && rnd() < 0.58) { birdStartOrbit(); return; }
          birdStartFly(chased ? false : stNow > 0.55, true);
          return;
        }
        birdLand();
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
  // =================== butterfly: 2.5D vector rig (never caught: flutters, basks and flees on approach) ===================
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
      stress: 0, leaving: false, entering: false, awayT: 0,
      x: x, y: gy, gy: gy, h: h, tx: x, ty: gy, th: h,
      vx: 0, vy: 0, vh: 0,
      state: 'flutter', t: 0, dur: 1, ph: rnd() * TAU, dir: rnd() < .5 ? -1 : 1,
      flapPhase: rnd() * TAU, flapAmp: 1, flapRate: 15, glide: 1,
      tilt: 0, roll: 0, speed: lrand(62, 108), flee: 0, size: lrand(1.22, 1.46), pal: Math.floor(rnd() * 3),
      baskT: lrand(4, 9), landing: 0, dust: [], alert: 0, alertLim: lrand(0.18, 0.5),
      yaw: 0, yawT: 0, prevYawT: 0, pitchF: -0.5, rollB: 0,
      caughtT: 0, caughtDur: 1.1, caughtFromX: 0, caughtFromY: 0, caughtFromH: 0, caughtNextDust: 0,
      antLag: 0, antLagV: 0, antLag2: 0, antLag2V: 0, abdLag: 0, abdLagV: 0, abdLag2: 0, abdLag2V: 0, bodyBob: 0, bodyBobV: 0, landSquash: 0, landSquashV: 0, wingSway: 0, pvx: 0, pvy: 0,
      wingA: 0.44, wingAV: 0, hindA: 0.40, hindAV: 0, wBask: 0, wCatch: 0, headLag: 0, headLagV: 0, blink: 0, blinkT: lrand(1.8, 4.4),
      sPitchF: -0.5, sRollB: 0, legVis: 0, gact: 'sun', gactT: 0, gactDur: 4, prob: 0, sFeed: 0, probPh: rnd() * 6
    };
    flit.yaw = rnd() * TAU - Math.PI;
    flit.yawT = flit.yaw; flit.prevYawT = flit.yaw;
  }
  function flitGround(){ return { x: flit.x, y: flit.gy }; }
  function flitScreen(){ var K = flitScale(); return { x: flit.x, y: flit.y - flit.h - 6 * K }; }
  // ground activities: sun-basking (wings open, slow breathing), feeding/puddling (proboscis probing, wings raised fanning), roost (wings folded upright, still)
  function flitPickGact(){
    var r = rnd();
    if (r < 0.42) { flit.gact = 'sun'; flit.gactDur = lrand(4.0, 8.5); }
    else if (r < 0.76) { flit.gact = 'feed'; flit.gactDur = lrand(4.5, 9.0); }
    else { flit.gact = 'roost'; flit.gactDur = lrand(5.0, 10.0); }
    flit.gactT = 0; flit.probPh = rnd() * 6;
    ev('butterfly:' + flit.gact);
  }
  function flitPickTarget(){
    var best = null, sc = scK(), K = flitScale();
    for (var k = 0; k < 12; k++) {
      var ang = rnd() * TAU, d = lrand(230, 580);
      var tx = clampv(flit.x + Math.cos(ang) * d, 70, Math.max(71, WW - 70));
      var ty = clampv(flit.y + Math.sin(ang) * d * 0.7, 130, Math.max(131, WH - 90));
      if (Math.hypot(tx - frameX, ty - frameY) < ((flit.stress || 0) > 0.5 ? 200 : 130) * sc * K) continue;
      best = { x: tx, y: ty, h: lrand(34, 120) * (0.7 + K * 0.3) };
      break;
    }
    if (!best) best = { x: clampv(flit.x + (rnd() < .5 ? -1 : 1) * 260, 70, Math.max(71, WW - 70)), y: clampv(flit.y + lrand(-90, 90), 130, Math.max(131, WH - 90)), h: lrand(40, 110) };
    flit.tx = best.x; flit.ty = best.y; flit.th = best.h;
    flit.dur = lrand(1.7, 3.3) / Math.max(0.7, K);
    flit.t = 0; flit.alert = 0;
  }
  function flitStartFlee(){
    if (!flit) return;
    var fromX = flit.x, fromY = flit.y, best = null, bestScore = -1e9, K = flitScale();
    for (var k = 0; k < 16; k++) {
      var ang = rnd() * TAU, d = lrand(340, 820);
      var tx = clampv(fromX + Math.cos(ang) * d, 70, Math.max(71, WW - 70));
      var ty = clampv(fromY + Math.sin(ang) * d * 0.75, 130, Math.max(131, WH - 90));
      var dc = Math.hypot(tx - frameX, ty - frameY);
      if (dc < 230) continue;
      var score = dc + rnd() * 120;
      if (score > bestScore) { bestScore = score; best = { x: tx, y: ty }; }
    }
    if (!best) { var s = fromX > WW * 0.5 ? -1 : 1; best = { x: clampv(fromX + s * 380, 70, Math.max(71, WW - 70)), y: clampv(fromY - 100, 130, Math.max(131, WH - 90)) }; }
    flit.state = 'flee'; flit.alert = 0; flit.tx = best.x; flit.ty = best.y; flit.th = lrand(110, 175) * K;
    flit.dur = lrand(1.5, 2.8); flit.t = 0; flit.speed = lrand(300, 430); flit.flapRate = 26; flit.landSquashV -= 1.0; flit.leaving = false;
    flit.yawT = Math.atan2(((best.y - fromY) / VA), (best.x - fromX));
    if (best.x < fromX - 4) flit.dir = -1; else if (best.x > fromX + 4) flit.dir = 1;
    var fs0 = flitScreen();
    for (var i = 0; i < 5; i++) flit.dust.push({ x: flit.x + lrand(-6, 6), y: fs0.y + lrand(-6, 6), vx: lrand(-40, 40), vy: lrand(-50, 10), life: 0, max: lrand(0.35, 0.7), r: lrand(1.2, 2.6) });
    ev('butterfly:flee');
    if ((flit.stress || 0) >= 0.80) flitFlyOut();
  }
  function flitFlyOut(){
    var K = flitScale();
    var side = frameX < flit.x ? 1 : -1;
    flit.state = 'flee'; flit.alert = 0;
    flit.tx = side > 0 ? WW + 180 * K : -180 * K;
    flit.ty = clampv(flit.y + lrand(-130, 130), 130, Math.max(131, WH - 80));
    flit.th = lrand(120, 175) * K;
    flit.dur = Math.max(1.5, Math.min(3.2, Math.hypot(flit.tx - flit.x, flit.ty - flit.y) / (lrand(300, 430) * (0.95 + 0.25 * K))));
    flit.t = 0; flit.speed = lrand(300, 430); flit.flapRate = 26; flit.landSquashV -= 1.0;
    flit.leaving = true; flit.entering = false;
    flit.yawT = Math.atan2((flit.ty - flit.y) / VA, flit.tx - flit.x); flit.prevYawT = flit.yawT;
    flit.dir = side > 0 ? 1 : -1;
    ev('butterfly:leave');
  }
  function flitReturn(){
    var K = flitScale(), sc = scK();
    var side = rnd() < 0.5 ? -1 : 1;
    flit.x = side > 0 ? -100 * K : WW + 100 * K;
    flit.y = clampv(lrand(160, Math.max(161, WH - 120)), 130, Math.max(131, WH - 90));
    flit.gy = flit.y; flit.h = lrand(50, 100) * K;
    var best = null, bestD = -1;
    for (var k = 0; k < 20; k++) {
      var ang = rnd() * TAU, d = lrand(180, 480);
      var tx = clampv(WW * 0.5 + Math.cos(ang) * d * 0.5, 80, Math.max(81, WW - 80));
      var ty = clampv(WH * 0.45 + Math.sin(ang) * d * 0.35, 140, Math.max(141, WH - 100));
      var dc = Math.hypot(tx - frameX, ty - frameY);
      if (dc < 220 * sc * K) continue;
      if (dc > bestD) { bestD = dc; best = { x: tx, y: ty }; }
    }
    if (!best) best = { x: clampv(side > 0 ? WW * 0.7 : WW * 0.3, 80, Math.max(81, WW - 80)), y: WH * 0.4 };
    flit.state = 'flutter'; flit.t = 0; flit.dur = lrand(1.8, 3.2) / Math.max(0.7, K);
    flit.tx = best.x; flit.ty = best.y; flit.th = lrand(50, 120) * K;
    flit.vx = (side > 0 ? 1 : -1) * flit.speed * (0.75 + 0.5 * K); flit.vy = 0; flit.vh = lrand(30, 80) * K;
    flit.leaving = false; flit.entering = true; flit.flee = 0; flit.alert = 0; flit.flapAmp = 1; flit.wBask = 0;
    flit.yawT = Math.atan2((best.y - flit.y) / VA, best.x - flit.x); flit.prevYawT = flit.yawT;
    flit.dir = side > 0 ? 1 : -1;
    flit.stress = Math.min(flit.stress || 0, 0.3);
    ev('butterfly:return');
  }
  function flitCatch(){
    if (!flit || flit.state === 'caught') return;
    flit.state = 'caught'; flit.caughtT = 0; flit.caughtDur = lrand(0.9, 1.45); flit.leaving = false; flit.entering = false;
    flit.caughtFromX = flit.x; flit.caughtFromY = flit.y; flit.caughtFromH = flit.h; flit.caughtNextDust = 0; flit.landSquashV += 0.9;
    flit.stress = Math.min(1, (flit.stress || 0) + 0.32);
    var fsb = flitScreen(), K = flitScale();
    for (var i = 0; i < 7; i++) flit.dust.push({ x: fsb.x + lrand(-6, 6), y: fsb.y + lrand(-6, 6), vx: lrand(-50, 50), vy: lrand(-60, 20), life: 0, max: lrand(0.4, 0.8), r: lrand(1.2, 2.8) });
    ev('butterfly:caught');
  }
  function flitSwipeHit(e){
    if (!flit || flit.state === 'caught' || flit.state === 'away') return;
    var f0 = flitScreen(), fg = flitGround(), K = flitScale();
    var dvis = Math.hypot(f0.x - e.x, f0.y - e.y);
    var dg = Math.hypot(fg.x - e.x, fg.y - e.y);
    if (dvis < 92 * K || dg < 98 * K) {
      lastSwatContact = true;
      if (rnd() < 0.20) { flitCatch(); return; }
      flit.stress = Math.min(1, (flit.stress || 0) + 0.14);
      flitStartFlee(); ev('butterfly:dodge');
    }
  }
  function flitSecondary(dt){
    dt = Math.min(dt, 0.05);
    var idle = flit.state === 'bask' || flit.state === 'caught';
    var vx = idle ? 0 : (flit.vx || 0), vy = idle ? 0 : (flit.vy || 0);
    var ax = (vx - (flit.pvx || vx)) / Math.max(dt, 0.001), ay = (vy - (flit.pvy || vy)) / Math.max(dt, 0.001);
    var antT = clampv(-vx * 0.004 - ax * 0.0035, -0.9, 0.9);
    flit.antLagV += ((antT - flit.antLag) * 110 - flit.antLagV * 12) * dt;
    flit.antLag += flit.antLagV * dt;
    var abdT = clampv(-vy * 0.0035 + (flit.rollB || 0) * 0.35 - ay * 0.002, -0.8, 0.8);
    flit.abdLagV += ((abdT - flit.abdLag) * 95 - flit.abdLagV * 11) * dt;
    flit.abdLag += flit.abdLagV * dt;
    var bobT = flit.state === 'bask' ? 0 : Math.sin((flit.t || 0) * 5.1 + (flit.ph || 0)) * 0.6;
    flit.bodyBobV += ((bobT - flit.bodyBob) * 140 - flit.bodyBobV * 13) * dt;
    flit.bodyBob += flit.bodyBobV * dt;
    flit.landSquash += flit.landSquashV * dt;
    flit.landSquashV += (-flit.landSquash * 180 - flit.landSquashV * 15) * dt;
    flit.landSquash = clampv(flit.landSquash, -0.55, 0.9);
    var swayT = clampv(((flit.flapAmp == null ? 1 : flit.flapAmp) * 0.06) + (flit.tilt || 0) * 0.15, -0.3, 0.3);
    flit.wingSway += (swayT - flit.wingSway) * Math.min(1, dt * 9);
    if (flit.state === 'bask') flit.gactT += dt;
    // continuous wing pose: state blend + angular springs so basking/flee/catch never snap
    var baskT = flit.state === 'bask' ? 1 : 0, catchT = flit.state === 'caught' ? 1 : 0;
    flit.wBask += (baskT - flit.wBask) * Math.min(1, dt * 6.5);
    flit.wCatch += (catchT - flit.wCatch) * Math.min(1, dt * 8.5);
    var wB = clampv(flit.wBask, 0, 1), wC = clampv(flit.wCatch, 0, 1), wF = Math.max(0, 1 - wB - wC);
    var wPh = flit.flapPhase || 0, wAmp = clampv(flit.flapAmp == null ? 1 : flit.flapAmp, 0, 1.35);
    var flyA = 0.44 + Math.sin(wPh) * 0.50 * (0.35 + 0.65 * wAmp);
    var flyAh = 0.44 + Math.sin(wPh - 0.42) * 0.50 * (0.35 + 0.65 * wAmp);
    var baskA, baskAh;
    if (flit.gact === 'feed') {
      baskA = 0.88 + 0.15 * Math.sin(wPh * 1.15) + 0.04 * Math.sin(wPh * 3.1);
      baskAh = 0.84 + 0.13 * Math.sin(wPh * 1.15 - 0.3);
    } else if (flit.gact === 'roost') {
      baskA = 1.40 + 0.025 * Math.sin(wPh * 0.45);
      baskAh = 1.38 + 0.02 * Math.sin(wPh * 0.45 - 0.2);
    } else {
      baskA = 0.46 + 0.17 * Math.sin(wPh * 0.55) + 0.03 * Math.sin(wPh * 1.3);
      baskAh = 0.42 + 0.15 * Math.sin(wPh * 0.55 - 0.35);
    }
    if (flit.state === 'bask' && flit.gact !== 'roost' && flit.baskT < 0.8) {
      // shiver / fan wings just before take-off
      var qw = (1 - flit.baskT / 0.8) * Math.sin((flit.t || 0) * 30) * 0.07;
      baskA += qw; baskAh += qw * 0.8;
    }
    var catchA = 0.46 + Math.sin(wPh) * 0.58;
    var catchAh = 0.46 + Math.sin(wPh - 0.35) * 0.58;
    var targetA = flyA * wF + baskA * wB + catchA * wC + (flit.wingSway || 0) * 0.35;
    var targetAh = flyAh * wF + baskAh * wB + catchAh * wC + (flit.wingSway || 0) * 0.35;
    flit.wingAV += ((targetA - flit.wingA) * 135 - flit.wingAV * 11) * dt;
    flit.wingA += flit.wingAV * dt;
    flit.hindAV += ((targetAh - flit.hindA) * 122 - flit.hindAV * 11) * dt;
    flit.hindA += flit.hindAV * dt;
    // feeding posture + unrolling proboscis cycle (extend -> probe -> coil)
    var feedTgt = (flit.state === 'bask' && flit.gact === 'feed') ? 1 : 0;
    flit.sFeed += (feedTgt - flit.sFeed) * Math.min(1, dt * 5.5);
    var probTgt = 0;
    if (feedTgt > 0.5) {
      var pcyc = flit.gactT % 3.4;
      probTgt = (pcyc > 0.45 && pcyc < 2.85) ? 1 : 0;
    }
    flit.prob += (probTgt - flit.prob) * Math.min(1, dt * (probTgt > flit.prob ? 7 : 9));
    // head bob / second-order abdomen & antenna tip lag / blink
    var headT = clampv(-ay * 0.0022 - vy * 0.0011, -0.5, 0.5);
    flit.headLagV += ((headT - flit.headLag) * 120 - flit.headLagV * 12) * dt;
    flit.headLag += flit.headLagV * dt;
    flit.abdLag2V += ((flit.abdLag - flit.abdLag2) * 75 - flit.abdLag2V * 9) * dt;
    flit.abdLag2 += flit.abdLag2V * dt;
    flit.antLag2V += ((flit.antLag - flit.antLag2) * 85 - flit.antLag2V * 10) * dt;
    flit.antLag2 += flit.antLag2V * dt;
    flit.blinkT -= dt;
    if (flit.blinkT <= 0) { flit.blinkT = 2.0 + Math.abs(Math.sin((flit.t || 0) * 0.77 + (flit.ph || 0))) * 2.6; flit.blink = 1; }
    if (flit.blink > 0) flit.blink = Math.max(0, flit.blink - dt * 8.5);
    var smf = function(k, target, rate){ flit[k] += (target - flit[k]) * Math.min(1, dt * rate); };
    smf('sPitchF', flit.pitchF || 0, 18);
    smf('sRollB', flit.rollB || 0, 18);
    smf('legVis', flit.state === 'caught' ? 1 : ((flit.state === 'bask' && flit.gact !== 'roost') ? 1 : 0), 9);
    flit.pvx = vx; flit.pvy = vy;
  }
  function flitStep(dt){
    if (!flit) resetFlit(null);
    var K = flitScale(), sc = scK();
    flit.t += dt;
    flitSecondary(dt);
    flit.stress = Math.max(0, (flit.stress || 0) - dt * (flit.state === 'bask' ? 0.022 : 0.015));
    for (var di = flit.dust.length - 1; di >= 0; di--) {
      var d = flit.dust[di]; d.life += dt;
      if (d.life > d.max) { flit.dust.splice(di, 1); continue; }
      d.x += d.vx * dt; d.y += d.vy * dt; d.vy += 26 * dt;
    }
    if (flit.state === 'away') {
      flit.awayT -= dt;
      if (flit.awayT <= 0) flitReturn();
      return;
    }
    if (!flit.leaving && !flit.entering) {
      flit.x = clampv(flit.x, 54, Math.max(55, WW - 54));
      flit.y = clampv(flit.y, 122, Math.max(123, WH - 70));
    }
    flit.gy = flit.y;
    var cd = Math.hypot(frameX - flit.x, frameY - flit.gy);
    var catSpdF = lifeFrameSpd || 0;
    var scareR = (catSpdF > 180 ? 122 : (catSpdF > 85 ? 94 : 66)) * sc * K * (1 + (flit.stress || 0) * 0.30);
    if (flit.state !== 'flee' && flit.state !== 'caught') {
      if (cd < scareR) flit.alert += dt * (catSpdF > 180 ? 5.2 : (cd < scareR * 0.62 ? 6.0 : (flit.state === 'bask' ? 3.2 : 2.2)));
      else flit.alert = Math.max(0, flit.alert - dt * 1.8);
      if (flit.alert > flit.alertLim) { flit.alert = 0; flit.stress = Math.min(1, (flit.stress || 0) + 0.08); flitStartFlee(); ev('butterfly:alert'); }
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
        ev('butterfly:free'); flit.rollB = 0; flit.pitchF = -0.4; flit.state = 'flutter'; flit.flapAmp = 1; flit.landSquashV -= 0.8;
        flit.stress = Math.min(1, (flit.stress || 0) + 0.25);
        flitStartFlee();
      }
      return;
    }
    if (flit.state === 'bask') {
      flit.landing = Math.min(1, flit.landing + dt * 2.2);
      flit.h += (3 * K - flit.h) * Math.min(1, dt * 4.5);
      flit.flapPhase += dt * (flit.gact === 'feed' ? 3.4 : 2.2);
      flit.flapAmp += (0.45 - flit.flapAmp) * Math.min(1, dt * 5);
      flit.tilt = Math.sin(flit.t * 1.2) * 0.08;
      // grounded: no free body spin on planted legs (re-orientation happens in the air via take-off / flutter)
      flit.pitchF += ((-0.2 - (flit.gact === 'feed' ? 0.16 : 0)) - flit.pitchF) * Math.min(1, dt * 4);
      flit.rollB += (0 - flit.rollB) * Math.min(1, dt * 5);
      if (flit.gactT >= flit.gactDur) { if (flit.baskT > 1.2) flitPickGact(); else flit.gactT = 0; }
      flit.baskT -= dt;
      if (flit.baskT <= 0) { flit.state = 'flutter'; flit.flapAmp = 1; flit.t = 0; flit.landSquashV -= 1.5; flitPickTarget(); ev('butterfly:takeoff'); }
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
    var nxF = flit.x + flit.vx * dt, nyF = flit.y + flit.vy * dt;
    if (!flit.leaving && !flit.entering) { nxF = clampv(nxF, 60, Math.max(61, WW - 60)); nyF = clampv(nyF, 122, Math.max(123, WH - 76)); }
    flit.x = nxF; flit.y = nyF;
    if (flit.entering && flit.x > 60 && flit.x < WW - 60 && flit.y > 122 && flit.y < WH - 76) flit.entering = false;
    if (flit.leaving && (flit.x < -28 || flit.x > WW + 28 || flit.y < -28 || flit.y > WH + 28)) {
      flit.state = 'away'; flit.awayT = lrand(8, 16); flit.leaving = false; flit.vx = 0; flit.vy = 0;
      flit.stress = Math.min(flit.stress || 0, 0.4);
      ev('butterfly:gone');
      return;
    }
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
        if (rnd() < ((flit.stress || 0) > 0.5 ? 0.08 : 0.28) && Math.hypot(frameX - flit.x, frameY - flit.y) > 210 * sc * K) {
          flit.state = 'bask'; flit.ty = clampv(flit.y + lrand(-30, 30), 140, Math.max(141, WH - 90)); flit.tx = flit.x; flit.th = 3 * K; flit.t = 0; flit.baskT = (flit.stress || 0) > 0.45 ? lrand(2.5, 5.0) : lrand(4.5, 10.5); flit.flee = 0; flit.landing = 0; flit.vx = 0; flit.vy = 0; flit.landSquashV += 1.35; flit.bodyBobV += 0.6;
          ev('butterfly:bask'); flitPickGact();
        } else flitPickTarget();
      }
    } else if (flit.state === 'flee') {
      if (dist < 48 || flit.t > flit.dur * 1.4) {
        if (flit.leaving) {
          flit.state = 'away'; flit.awayT = lrand(8, 16); flit.leaving = false; flit.vx = 0; flit.vy = 0;
          flit.stress = Math.min(flit.stress || 0, 0.4);
          ev('butterfly:gone');
          return;
        }
        flit.state = 'flutter'; flit.flee = 0; flit.t = 0; flit.flapAmp = 1; flitPickTarget();
      }
    }
  }
  // =================== shared 2.5D rig helpers ===================
  function mixCol(a, b, t){ t = t < 0 ? 0 : t > 1 ? 1 : t; return [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t]; }
  function rotAxisPt(x, y, z, piv, axis, ang){
    var px = x - piv[0], py = y - piv[1], pz = z - piv[2], c = Math.cos(ang), s = Math.sin(ang), nx = px, ny = py, nz = pz;
    if (axis === 0) { ny = py * c - pz * s; nz = py * s + pz * c; }
    else if (axis === 1) { nx = px * c + pz * s; nz = -px * s + pz * c; }
    else { nx = px * c - py * s; ny = px * s + py * c; }
    return [piv[0] + nx, piv[1] + ny, piv[2] + nz];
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
      qt = rotAxisPt(qt[0], qt[1], qt[2], pivT, 2, -(0.10 + (bird.tail || 0) * 0.72 + (bird.tailLag || 0) * 0.14));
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
  function projEllParams(P, cx, cy, cz, rx, ry, rz){
    var o = P(cx, cy, cz);
    var px = P(cx + 1, cy, cz), nx = P(cx - 1, cy, cz);
    var py = P(cx, cy + 1, cz), ny = P(cx, cy - 1, cz);
    var pz = P(cx, cy, cz + 1), nz = P(cx, cy, cz - 1);
    var ax = (px.x - nx.x) * 0.5, ay = (px.y - nx.y) * 0.5;
    var bx = (py.x - ny.x) * 0.5, by = (py.y - ny.y) * 0.5;
    var dx = (pz.x - nz.x) * 0.5, dy = (pz.y - nz.y) * 0.5;
    var rxx = rx * rx, ryy = ry * ry, rzz = rz * rz;
    var m11 = rxx * ax * ax + ryy * bx * bx + rzz * dx * dx;
    var m22 = rxx * ay * ay + ryy * by * by + rzz * dy * dy;
    var m12 = rxx * ax * ay + ryy * bx * by + rzz * dx * dy;
    var tr = (m11 + m22) * 0.5, dd = Math.sqrt((m11 - m22) * (m11 - m22) * 0.25 + m12 * m12);
    return { x: o.x, y: o.y, rx: Math.sqrt(Math.max(0.01, tr + dd)), ry: Math.sqrt(Math.max(0.01, tr - dd)), ang: 0.5 * Math.atan2(2 * m12, m11 - m22), f: o.f };
  }
  function ellPath(c, e){ c.beginPath(); c.ellipse(e.x, e.y, e.rx, e.ry, e.ang, 0, TAU); }
  function whiteEll(c, e, pad){ c.beginPath(); c.ellipse(e.x, e.y, e.rx + pad, e.ry + pad, e.ang, 0, TAU); c.fillStyle = '#FFFFFF'; c.fill(); }
  function smoothClosedPts(c, pts){
    var n = pts.length;
    c.beginPath();
    c.moveTo((pts[n - 1].x + pts[0].x) * 0.5, (pts[n - 1].y + pts[0].y) * 0.5);
    for (var i = 0; i < n; i++) {
      var p = pts[i], q = pts[(i + 1) % n];
      c.quadraticCurveTo(p.x, p.y, (p.x + q.x) * 0.5, (p.y + q.y) * 0.5);
    }
    c.closePath();
  }
  function whiteShapePts(c, pts, rim){
    smoothClosedPts(c, pts);
    c.fillStyle = '#FFFFFF'; c.strokeStyle = '#FFFFFF'; c.lineWidth = rim * 2; c.lineJoin = 'round'; c.lineCap = 'round';
    c.fill(); c.stroke();
  }
  function pBlade(c, r, t, w){
    var dx = t.x - r.x, dy = t.y - r.y, len = Math.sqrt(dx * dx + dy * dy) || 1, nx = -dy / len, ny = dx / len;
    c.beginPath();
    c.moveTo(r.x + nx * w * 0.25, r.y + ny * w * 0.25);
    c.quadraticCurveTo(r.x + dx * 0.48 + nx * w * 0.92, r.y + dy * 0.48 + ny * w * 0.92, t.x, t.y);
    c.quadraticCurveTo(r.x + dx * 0.48 - nx * w * 0.92, r.y + dy * 0.48 - ny * w * 0.92, r.x - nx * w * 0.25, r.y - ny * w * 0.25);
    c.closePath();
  }
  function drawBladeCol(c, r, t, w, fill, tipCol){
    if (w < 0.4) return;
    pBlade(c, r, t, w); c.fillStyle = fill; c.fill();
    if (tipCol) {
      var rx2 = r.x + (t.x - r.x) * 0.62, ry2 = r.y + (t.y - r.y) * 0.62;
      pBlade(c, { x: rx2, y: ry2 }, t, w * 0.74);
      c.globalAlpha = 0.82; c.fillStyle = tipCol; c.fill(); c.globalAlpha = 1;
    }
  }
  // =================== 2.5D projected-blob rig toolkit (same idea as CatRig: 3D bones -> projected implicit union -> smooth vector) ===================
  function rigVec(x, y, z){ return [x, y, z]; }
  function rigAdd(a, b, k){ k = k == null ? 1 : k; return [a[0] + b[0] * k, a[1] + b[1] * k, a[2] + b[2] * k]; }
  function rigSub(a, b){ return [a[0] - b[0], a[1] - b[1], a[2] - b[2]]; }
  function rigMul(a, k){ return [a[0] * k, a[1] * k, a[2] * k]; }
  function rigDot(a, b){ return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]; }
  function rigCross(a, b){ return [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]]; }
  function rigNorm(a){ var l = Math.sqrt(rigDot(a, a)) || 1; return [a[0] / l, a[1] / l, a[2] / l]; }
  function rigLerp(a, b, t){ return [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t]; }
  function rigMat(yaw, pitch, roll){
    var cy = Math.cos(yaw), sy = Math.sin(yaw), cp = Math.cos(pitch), sp = Math.sin(pitch), cr = Math.cos(roll), sr = Math.sin(roll);
    return function(x, y, z){
      // roll around local forward z, pitch around local x (positive = nose up for +z), yaw around y (yaw 90deg: +z -> +x)
      var x1 = x * cr - y * sr, y1 = x * sr + y * cr;
      var y2 = y1 * cp + z * sp, z2 = -y1 * sp + z * cp;
      return [x1 * cy + z2 * sy, y2, -x1 * sy + z2 * cy];
    };
  }
  function rigCam(yaw, pitch, roll, scale, ox, oy){
    var R = rigMat(yaw, pitch, roll);
    return {
      R: R,
      p: function(x, y, z){ var q = R(x, y, z); return { x: ox + q[0] * scale, y: oy + (q[2] * VA - q[1] * COZ) * scale, d: (q[2] * COZ + q[1] * VA) * scale }; },
      v: function(x, y, z){ var q = R(x, y, z); return [q[0] * scale, (q[2] * VA - q[1] * COZ) * scale]; },
      dn: function(x, y, z){ var q = R(x, y, z); return q[1] * VA + q[2] * COZ; }
    };
  }
  function rigBlob(c, r, ax){ return { c: c, r: r, ax: ax || null }; }
  function rigEll(cam, blob){
    var c = blob.c, r = blob.r, ax = blob.ax;
    var p = cam.p(c[0], c[1], c[2]);
    var a0 = ax ? ax[0] : [1, 0, 0], a1 = ax ? ax[1] : [0, 1, 0], a2 = ax ? ax[2] : [0, 0, 1];
    var v0 = cam.v(a0[0], a0[1], a0[2]), v1 = cam.v(a1[0], a1[1], a1[2]), v2 = cam.v(a2[0], a2[1], a2[2]);
    var r0 = r[0], r1 = r[1], r2 = r[2];
    var m11 = r0 * r0 * v0[0] * v0[0] + r1 * r1 * v1[0] * v1[0] + r2 * r2 * v2[0] * v2[0];
    var m22 = r0 * r0 * v0[1] * v0[1] + r1 * r1 * v1[1] * v1[1] + r2 * r2 * v2[1] * v2[1];
    var m12 = r0 * r0 * v0[0] * v0[1] + r1 * r1 * v1[0] * v1[1] + r2 * r2 * v2[0] * v2[1];
    var det = m11 * m22 - m12 * m12; if (det < 1e-4) det = 1e-4;
    var tr = (m11 + m22) * 0.5, dd = Math.sqrt((m11 - m22) * (m11 - m22) * 0.25 + m12 * m12);
    return { x: p.x, y: p.y, d: p.d, q11: m22 / det, q12: -m12 / det, q22: m11 / det, rx: Math.sqrt(Math.max(0.01, tr + dd)), ry: Math.sqrt(Math.max(0.01, tr - dd)), ang: 0.5 * Math.atan2(2 * m12, m11 - m22) };
  }
  function rigContour(cam, blobs, N, k){
    var ells = [], i, j;
    for (i = 0; i < blobs.length; i++) ells.push(rigEll(cam, blobs[i]));
    var cx = ells[0].x, cy = ells[0].y, pts = [];
    for (i = 0; i < N; i++) {
      var a = i / N * TAU, ux = Math.cos(a), uy = Math.sin(a), mx = -1e9, vals = [];
      for (j = 0; j < ells.length; j++) {
        var e = ells[j], ex = cx - e.x, ey = cy - e.y;
        var aa = ux * ux * e.q11 + 2 * ux * uy * e.q12 + uy * uy * e.q22;
        if (aa <= 1e-9) continue;
        var bb = 2 * (ex * ux * e.q11 + (ex * uy + ey * ux) * e.q12 + ey * uy * e.q22);
        var cc = ex * ex * e.q11 + 2 * ex * ey * e.q12 + ey * ey * e.q22 - 1;
        var disc = bb * bb - 4 * aa * cc;
        if (disc < 0) continue;
        var root = (-bb + Math.sqrt(disc)) / (2 * aa);
        if (root > 0) { vals.push(root); if (root > mx) mx = root; }
      }
      var rr = vals.length ? mx : 1;
      if (vals.length > 1 && k) {
        var sum = 0;
        for (j = 0; j < vals.length; j++) sum += Math.exp(k * (vals[j] - mx));
        rr = mx + Math.log(sum) / k;
      }
      pts.push({ x: cx + ux * rr, y: cy + uy * rr });
    }
    var np = new Array(N);
    for (i = 0; i < N; i++) {
      var p0 = pts[(i - 1 + N) % N], p1 = pts[i], p2 = pts[(i + 1) % N];
      np[i] = { x: (p0.x + 2 * p1.x + p2.x) * 0.25, y: (p0.y + 2 * p1.y + p2.y) * 0.25 };
    }
    return { pts: np, ells: ells, cx: cx, cy: cy };
  }
  function rigFillEll(c, e, fill, alpha){
    c.beginPath(); c.ellipse(e.x, e.y, Math.max(0.1, e.rx), Math.max(0.1, e.ry), e.ang, 0, TAU);
    if (alpha != null) c.globalAlpha = alpha;
    c.fillStyle = fill; c.fill(); c.globalAlpha = 1;
  }
  function rigWhiteContour(c, pts, rim){
    smoothClosedPts(c, pts); c.fillStyle = '#FFFFFF'; c.strokeStyle = '#FFFFFF'; c.lineWidth = rim * 2; c.lineJoin = 'round'; c.lineCap = 'round'; c.fill(); c.stroke();
  }
  function rigPath(c, pts){ smoothClosedPts(c, pts); }
  function rigFillContour(c, pts, fill){ smoothClosedPts(c, pts); c.fillStyle = fill; c.fill(); }
  function rigClipContour(c, pts){ smoothClosedPts(c, pts); c.clip(); }
  function rigLine3(c, cam, pts3, style, width){
    c.beginPath();
    for (var i = 0; i < pts3.length; i++) { var q = cam.p(pts3[i][0], pts3[i][1], pts3[i][2]); if (i === 0) c.moveTo(q.x, q.y); else c.lineTo(q.x, q.y); }
    c.strokeStyle = style; c.lineWidth = width; c.lineCap = 'round'; c.lineJoin = 'round'; c.stroke();
  }
  function rigBlobAxes(u, chordRef){
    u = rigNorm(u);
    var ref = chordRef || [0, 0, 1];
    var v = rigSub(ref, rigMul(u, rigDot(ref, u)));
    if (rigDot(v, v) < 1e-4) { ref = Math.abs(u[1]) < 0.8 ? [0, 1, 0] : [1, 0, 0]; v = rigSub(ref, rigMul(u, rigDot(ref, u))); }
    v = rigNorm(v);
    var w = rigNorm(rigCross(u, v));
    return [u, v, w];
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
    c.lineCap = c.lineJoin = 'round';
    var OW = 1.75 * K;
    var sq = bird.squash || 0, crouch = bird.sCrouch || 0, drop = crouch * 1.5;
    var breath = 1 + Math.sin((bird.t || 0) * 1.55) * 0.012;
    var puff = bird.sPuff || 0, fluff = clampv(bird.sFluff || 0, 0, 1), stretch = clampv(bird.sStretch || 0, 0, 1), restAmt = clampv(bird.sRest || 0, 0, 1);
    var sx = (1 + sq * 0.10) * breath * (1 + 0.05 * puff + 0.05 * fluff - 0.015 * stretch);
    var sy = (1 - sq * 0.18) / breath * (1 + 0.03 * puff + 0.04 * fluff + 0.06 * stretch);
    var rigYaw = Math.PI * 0.5 - (bird.yaw || 0);
    var rigPitch = (bird.sPitch || 0) * 0.80;
    var shk = Math.sin((bird.t || 0) * 54) * (bird.sShake || 0);
    var rigRoll = -(bird.sRoll || 0) * 0.85 + shk * 0.06 - restAmt * (bird.restSide || 1) * 0.045;
    var cam = rigCam(rigYaw, rigPitch, rigRoll, K, 0, 0);
    function fmtP(p){ return [p[0] * sx, (p[1] + 1) * sy - 1 - drop, p[2] * sx]; }
    function fmtAt(x, y, z, dr){ return [x * sx, (y + 1) * sy - 1 - dr, z * sx]; }
    // head bone (neck pivot; look / tilt / peck / lag + comfort preening offsets)
    var pkS = Math.max(0, Math.min(1, bird.sPeck || 0)), pk = Math.sin(pkS * Math.PI);
    var neckPivot = [0, 5.0, 4.0];
    var preOX = bird.sPreOX || 0, preOY = bird.sPreOY || 0, preOZ = bird.sPreOZ || 0;
    var hYaw = (bird.sLook || 0) * 0.55 + (bird.sPreYaw || 0) + shk * 0.05;
    var hPitch = (bird.sNeck || 0) * 0.52 - pk * 0.96 + (bird.headLag || 0) * 0.34 + (bird.sPrePitch || 0);
    var hRoll = (bird.sTilt || 0) * 0.75 + (bird.sRoll || 0) * 0.25 + (bird.sPreRoll || 0);
    var hM = rigMat(hYaw, hPitch, hRoll);
    function headLocal(x, y, z){ var q = rigAdd(neckPivot, hM(x - neckPivot[0], y - neckPivot[1], z - neckPivot[2])); return [q[0] + preOX, q[1] + preOY, q[2] + preOZ]; }
    function headFmt(x, y, z){ return fmtP(headLocal(x, y, z)); }
    var hAx = [hM(1, 0, 0), hM(0, 1, 0), hM(0, 0, 1)];
    // jaw bone
    var jawAngle = -(bird.sJaw || 0) * 0.62, jawPivot = [0, 9.0, 15.3];
    var jM = rigMat(0, jawAngle, 0);
    function jawLocal(x, y, z){ return rigAdd(jawPivot, jM(x - jawPivot[0], y - jawPivot[1], z - jawPivot[2])); }
    function jawFmt(x, y, z){ var p = jawLocal(x, y, z); return headFmt(p[0], p[1], p[2]); }
    function jawAxes(){ return [hM(jM(1,0,0)), hM(jM(0,1,0)), hM(jM(0,0,1))]; }
    // body + head (smooth projected ellipsoid union; yaw/pitch/roll deform every outline continuously)
    var hlC = headLocal(0, 9.8, 9.8);
    var neckMid = [hlC[0] * 0.42, 5.0 + (hlC[1] - 5.0) * 0.50, 6.6 + (hlC[2] - 6.6) * 0.50];
    var bodyBlobs = [
      rigBlob(fmtP([0, -0.4, -0.8]), [10.2 * sx, 10.6 * sy, 14.5 * sx]),
      rigBlob(fmtP([0, 0.8, 4.2]), [9.6 * sx, 9.4 * sy, 9.0 * sx]),
      rigBlob(fmtP([0, 5.0, 6.6]), [7.2 * sx, 7.0 * sy, 7.2 * sx]),
      rigBlob(fmtP(neckMid), [5.9 * sx, 5.8 * sy, 5.9 * sx]),
      rigBlob(headFmt(0, 9.8, 9.8), [7.8 * sx, 7.8 * sy, 7.5 * sx], hAx),
      rigBlob(headFmt(0, 16.4, 6.4), [2.6, 4.4, 3.0], hAx)
    ];
    var bodyC = rigContour(cam, bodyBlobs, 46, 0.45);
    var hc0 = fmtP(hlC);
    var headDepth = cam.p(hc0[0], hc0[1], hc0[2]).d;
    // color patches (3D blobs clipped to continuous silhouette; move with turn)
    var patchBack = rigEll(cam, rigBlob(fmtP([0, 5.4, -2.8]), [9.6 * sx, 5.4 * sy, 11.4 * sx]));
    var patchBackHead = rigEll(cam, rigBlob(headFmt(0, 13.4, 7.6), [6.0, 4.1, 5.2], hAx));
    var patchHi = rigEll(cam, rigBlob(headFmt(0, 14.0, 7.2), [4.2, 2.2, 3.4], hAx));
    var patchBelly = rigEll(cam, rigBlob(fmtP([0, -5.2, 2.6]), [9.0 * sx, 6.6 * sy, 11.6 * sx]));
    var patchBelly2 = rigEll(cam, rigBlob(fmtP([0, -5.9, 4.4]), [5.8 * sx, 4.0 * sy, 7.4 * sx]));
    // tail fan (5 feathers in 3D)
    var fan = 0.60 + 0.55 * (bird.sTailFan == null ? 0.3 : bird.sTailFan);
    var tailLift = clampv((bird.sTail || 0) * 0.55 + (bird.tailLag || 0) * 0.25, -0.55, 0.55);
    var tailSide = (bird.sTailWag || 0) * 0.35;
    var tailRoot = [0, 0.5, -12.0];
    var tailBlobs = [], tailFeathers = [];
    var tiOrder = [2, 1, 3, 0, 4];
    for (var oi = 0; oi < 5; oi++) {
      var ti = tiOrder[oi], tt = (ti - 2) / 2;
      var fFlut = Math.sin((bird.t || 0) * 2.4 + ti * 1.15) * 0.028 + (bird.tailLag || 0) * 0.06 * (0.4 + Math.abs(tt) * 0.6);
      var dirT = rigNorm([tt * 0.66 * fan + tailSide * 0.5 + Math.sin((bird.t || 0) * 1.3 + ti * 0.8) * 0.025, tailLift + 0.03 + tt * 0.04 + fFlut, -1]);
      var lenT = 21.5 - Math.abs(tt) * 1.9;
      var rr0 = [tailRoot[0] + tt * 0.6, tailRoot[1], tailRoot[2]];
      var rr1 = [rr0[0] + dirT[0] * lenT, rr0[1] + dirT[1] * lenT, rr0[2] + dirT[2] * lenT];
      var rf = fmtP(rr0), tf = fmtP(rr1);
      var mid = rigMul(rigAdd(rf, tf), 0.5), uT = rigNorm(rigSub(tf, rf));
      var axT = rigBlobAxes(uT, [1, 0, 0]);
      var wT = 2.05 * fan * (oi === 0 ? 1 : 0.94), thT = 1.45;
      var hLen = Math.sqrt(rigDot(rigSub(tf, rf), rigSub(tf, rf))) * 0.5;
      tailBlobs.push(rigBlob(mid, [hLen + 1.0, wT, thT], axT));
      tailFeathers.push({ r: rf, t: tf, mid: mid, ax: axT, hLen: hLen });
    }
    var tailC = rigContour(cam, tailBlobs, 36, 0.78);
    var tailTipBlob = rigBlob(tailFeathers[0].mid, [tailFeathers[0].hLen * 0.34, 2.1 * fan, 1.8], tailFeathers[0].ax);
    var tailTipEll = rigEll(cam, tailTipBlob);
    // wings (3D chain blended between folded body side and open flapping wing; every angle turns naturally)
    var of = clampv(1 - (bird.sFold == null ? 1 : bird.sFold), 0, 1);
    var A = 0.38 + ((bird.sFlapA == null ? 0.12 : bird.sFlapA) - 0.12) * 0.72 + (bird.sWingLag || 0) * 0.2;
    var sweep = bird.sSweep || 0, wingPhase = bird.flapPhase || 0, glide = (bird.sGlide == null ? (bird.glide == null ? 1 : bird.glide) : bird.sGlide);
    var wingSegs = {};
    function buildWing(s) {
      var ofW = clampv(of + (s > 0 ? (bird.sWingR || 0) : (bird.sWingL || 0)), 0, 1);
      var AW = Math.max(-0.30, A + (s > 0 ? (bird.sWingAR || 0) : (bird.sWingAL || 0)));
      var S = [3.2 * s, 3.0, -1.2];
      var lagG = 0.35 + 0.65 * glide;
      var A0 = AW * 0.46, A1 = AW * 0.68 + Math.sin(wingPhase - 0.55) * 0.11 * lagG, A2 = AW * 0.88 + Math.sin(wingPhase - 1.15) * 0.17 * lagG, A3 = AW * 1.05 + Math.sin(wingPhase - 1.75) * 0.22 * lagG;
      var bk = 0.10 + sweep * 0.45;
      function wdir(a){ return rigNorm([s * Math.cos(a), Math.sin(a), -(0.08 + bk * 0.5)]); }
      var o1 = rigAdd(S, rigMul(wdir(A0), 6.4));
      var o2 = rigAdd(o1, rigMul(wdir(A1), 7.2));
      var o3 = rigAdd(o2, rigMul(wdir(A2), 8.0));
      var o4 = rigAdd(o3, rigMul(wdir(A3), 8.4));
      var f1 = rigAdd(S, [s * 4.2, -1.8, -6.2]);
      var f2 = rigAdd(f1, [s * 0.7, -1.95, -6.8]);
      var f3 = rigAdd(f2, [s * 0.1, -1.9, -7.0]);
      var f4 = rigAdd(f3, [s * -0.8, -1.35, -6.8]);
      function blend(a, b){ return rigLerp(a, b, ofW); }
      var Sf = fmtP(S), P1 = fmtP(blend(f1, o1)), P2 = fmtP(blend(f2, o2)), P3 = fmtP(blend(f3, o3)), P4 = fmtP(blend(f4, o4));
      var pts = [Sf, P1, P2, P3, P4];
      var blobs = [];
      var chords = [4.0 + 2.0 * ofW, 4.5 + 2.1 * ofW, 4.8 + 2.2 * ofW, 4.6 + 1.9 * ofW];
      var thks = [2.55 - 0.9 * ofW, 2.25 - 0.8 * ofW, 2.0 - 0.65 * ofW, 1.75 - 0.45 * ofW];
      var segs = [[Sf, P1, chords[0], thks[0]], [P1, P2, chords[1], thks[1]], [P2, P3, chords[2], thks[2]], [P3, P4, chords[3], thks[3]]];
      var refChord = rigNorm([0, 1 - ofW * 0.8, ofW * 0.8]);
      for (var k = 0; k < 4; k++) {
        var a = segs[k][0], b = segs[k][1];
        var dv = rigSub(b, a), dl = Math.sqrt(rigDot(dv, dv)) || 1;
        var u = rigNorm(dv), mid = rigMul(rigAdd(a, b), 0.5);
        blobs.push(rigBlob(mid, [dl * 0.5 + 1.4, segs[k][2], segs[k][3]], rigBlobAxes(u, refChord)));
      }
      // extra primary tip feathers (blended smoothly between folded and open so no pop-in)
      var e1o = rigAdd(o3, rigMul(wdir(A3 + 0.19), 8.0)), e2o = rigAdd(o3, rigMul(wdir(A3 - 0.16), 7.4));
      var fe1 = rigAdd(f3, [s * 0.5, -1.7, -5.0]), fe2 = rigAdd(f3, [s * -0.2, -1.25, -4.6]);
      var E1 = fmtP(blend(fe1, e1o)), E2 = fmtP(blend(fe2, e2o));
      var m1 = rigMul(rigAdd(P3, E1), 0.5), m2 = rigMul(rigAdd(P3, E2), 0.5);
      var u1 = rigNorm(rigSub(E1, P3)), u2 = rigNorm(rigSub(E2, P3));
      var l1 = Math.sqrt(rigDot(rigSub(E1, P3), rigSub(E1, P3))) * 0.5, l2 = Math.sqrt(rigDot(rigSub(E2, P3), rigSub(E2, P3))) * 0.5;
      blobs.push(rigBlob(m1, [0.8 + l1 * 0.92 * ofW, 0.7 + 2.3 * ofW, 0.9 + 0.55 * ofW], rigBlobAxes(u1, refChord)));
      blobs.push(rigBlob(m2, [0.8 + l2 * 0.92 * ofW, 0.7 + 2.0 * ofW, 0.85 + 0.5 * ofW], rigBlobAxes(u2, refChord)));
      var ctr = rigContour(cam, blobs, 34, 0.46);
      var dep = cam.p(P2[0], P2[1], P2[2]).d;
      var l4 = Math.sqrt(rigDot(rigSub(P4, P3), rigSub(P4, P3))) * 0.5;
      var tipBlob = rigBlob(rigMul(rigAdd(P3, P4), 0.5), [Math.max(2.0, l4 * 0.40), 3.1 * (0.68 + 0.32 * ofW), 1.75], rigBlobAxes(rigNorm(rigSub(P4, P3)), refChord));
      var tipEll = rigEll(cam, tipBlob);
      return { s: s, contour: ctr, pts: pts, blobs: blobs, dep: dep, tipEll: tipEll, refChord: refChord };
    }
    var wingL = buildWing(-1), wingR = buildWing(1);
    var bodyDepth = cam.p(bodyBlobs[0].c[0], bodyBlobs[0].c[1], bodyBlobs[0].c[2]).d;
    var farW = wingL.dep < wingR.dep ? wingL : wingR;
    var nearW = wingL.dep < wingR.dep ? wingR : wingL;
    // beak blobs (upper / lower jaw)
    function tweakBeak(list, lower){
      var out = [];
      for (var i = 0; i < list.length; i++) {
        var b = list[i];
        var c = lower ? jawFmt(b.c[0], b.c[1], b.c[2]) : headFmt(b.c[0], b.c[1], b.c[2]);
        var ax = lower ? jawAxes() : hAx;
        out.push(rigBlob(c, b.r, ax));
      }
      return out;
    }
    var beakBase = { c: [0, 10.6, 19.4], r: [3.0, 2.4, 5.0] };
    var beakTip = { c: [0, 10.2, 25.6], r: [1.35, 1.25, 3.3] };
    var uppBlobs = tweakBeak([beakBase, beakTip], false);
    var lowBlobs = tweakBeak([{ c: [0, 8.8, 18.8], r: [2.6, 1.65, 4.4] }, { c: [0, 8.2, 23.4], r: [1.2, 1.0, 2.8] }], true);
    var uppC = rigContour(cam, uppBlobs, 22, 0.55);
    var lowC = rigContour(cam, lowBlobs, 20, 0.55);
    var beakD = cam.p(uppBlobs[1].c[0], uppBlobs[1].c[1], uppBlobs[1].c[2]).d;
    var beakAfter = beakD >= headDepth - 0.2 * K;
    // legs (3D two-segment + toes; blend grounded/crouch/hop/flight + scratch / rest / stretch poses)
    var hopP = 0;
    if (bird.hopT > 0) hopP = Math.sin(Math.min(1, 1 - Math.max(0, bird.hopT) / Math.max(0.05, bird.hopDur)) * Math.PI);
    var legTuck = bird.sTuck == null ? (bird.tuck == null ? 0.8 : bird.tuck) : bird.sTuck;
    var scratchAmt = clampv(bird.sScratch || 0, 0, 1), scratchSide = bird.scratchSide || 1, scrPh = bird.scratchPh || 0;
    var scratchNear = (scratchSide * cam.dn(1, 0, 0)) > -0.05;
    var restLegSide = bird.restSide || 1;
    var stretchLegAmt = clampv(bird.sStretchLeg || 0, 0, 1), stretchLegSide = bird.stretchSide || 1;
    var legs = [];
    for (var ls = -1; ls <= 1; ls += 2) {
      var gh = [ls * 2.6, -6.0, 0.4], gk = [ls * 2.8, -9.2 + hopP * 0.7, 0.9], gf = [ls * 2.9, -12.8 + hopP * 2.3, 2.0];
      var fh = [ls * 2.2, -6.2, -0.4], fk = [ls * 2.2, -7.4, -5.0], ff = [ls * 2.1, -8.2 - (1 - legTuck) * 1.5, -9.2];
      var hipL = rigLerp(gh, fh, of), knL = rigLerp(gk, fk, of), ftL = rigLerp(gf, ff, of);
      var legFront = (ls === scratchSide && scratchAmt > 0.02 && scratchNear);
      if (ls === restLegSide && restAmt > 0.001) {
        hipL = rigLerp(hipL, [ls * 2.1, -5.6, 0.2], restAmt);
        knL = rigLerp(knL, [ls * 1.5, -3.2, 1.7], restAmt);
        ftL = rigLerp(ftL, [ls * 1.0, -1.9, 2.5], restAmt);
      }
      if (ls === stretchLegSide && stretchLegAmt > 0.001) {
        hipL = rigLerp(hipL, [ls * 2.7, -6.2, -0.4], stretchLegAmt);
        knL = rigLerp(knL, [ls * 2.9, -8.6, -4.2], stretchLegAmt);
        ftL = rigLerp(ftL, [ls * 2.8, -10.2, -8.2], stretchLegAmt);
      }
      if (ls === scratchSide && scratchAmt > 0.001) {
        var sOsc = Math.sin(scrPh) * (0.85 + 0.35 * scratchAmt);
        var scKnee = [ls * 4.3, -1.2, 5.8];
        var scFoot = [ls * 5.6 + Math.sin(scrPh * 1.3) * 0.3, 8.0 + sOsc, 8.6 + Math.cos(scrPh * 0.9) * 0.3];
        hipL = rigLerp(hipL, [ls * 2.6, -6.0, 0.4], scratchAmt);
        knL = rigLerp(knL, scKnee, scratchAmt);
        ftL = rigLerp(ftL, scFoot, scratchAmt);
      }
      var hpF = fmtAt(hipL[0], hipL[1], hipL[2], drop);
      var hip = cam.p(hpF[0], hpF[1], hpF[2]);
      var knF = fmtAt(knL[0], knL[1], knL[2], drop * (0.45 + 0.55 * of));
      var knee = cam.p(knF[0], knF[1], knF[2]);
      var ftF = fmtAt(ftL[0], ftL[1], ftL[2], drop * of);
      var foot = cam.p(ftF[0], ftF[1], ftF[2]);
      var toes = [];
      var toeFade = clampv(1 - of / 0.62, 0, 1);
      if (ls === restLegSide) toeFade *= (1 - restAmt);
      if (ls === stretchLegSide) toeFade *= (1 - 0.65 * stretchLegAmt);
      if (toeFade > 0.02) {
        var tpts = [[0.0, -0.4, 4.6 * toeFade], [ls * 1.9, -0.4, 2.3 * toeFade], [-ls * 0.4, -0.3, -1.1 * toeFade]];
        for (var tj = 0; tj < tpts.length; tj++) {
          var tL = [ftL[0] + tpts[tj][0], ftL[1] + tpts[tj][1], ftL[2] + tpts[tj][2]];
          var tpF = fmtAt(tL[0], tL[1], tL[2], drop * of);
          toes.push(cam.p(tpF[0], tpF[1], tpF[2]));
        }
      }
      legs.push({ hip: hip, knee: knee, foot: foot, toes: toes, front: legFront });
    }
    function legsStroke(c, toesOnly, style, width, sel) {
      c.beginPath();
      for (var i = 0; i < legs.length; i++) {
        var lg = legs[i];
        if (sel === 'front' && !lg.front) continue;
        if (sel === 'back' && lg.front) continue;
        if (!toesOnly) { c.moveTo(lg.hip.x, lg.hip.y); c.lineTo(lg.knee.x, lg.knee.y); c.lineTo(lg.foot.x, lg.foot.y); }
        if (lg.toes.length) for (var j = 0; j < lg.toes.length; j++) { c.moveTo(lg.foot.x, lg.foot.y); c.lineTo(lg.toes[j].x, lg.toes[j].y); }
      }
      c.strokeStyle = style; c.lineWidth = width; c.stroke();
    }
    // ===== white sticker underlay (union of every piece) =====
    rigWhiteContour(c, tailC.pts, OW * 0.75);
    rigWhiteContour(c, farW.contour.pts, OW);
    rigWhiteContour(c, nearW.contour.pts, OW);
    rigWhiteContour(c, bodyC.pts, OW);
    rigWhiteContour(c, lowC.pts, OW * 0.7); rigWhiteContour(c, uppC.pts, OW * 0.7);
    legsStroke(c, false, '#FFFFFF', 3.4 * K + OW * 0.8, 'back');
    legsStroke(c, true, '#FFFFFF', 2.6 * K + OW * 0.8, 'back');
    // ===== colored pass =====
    // tail (drawn before the body when it is on the far side; after the body when the camera sees the back)
    var tailNear = tailC.ells[0].d > bodyDepth;
    function drawTailCol() {
      rigFillContour(c, tailC.pts, '#3876C2');
      c.save(); rigClipContour(c, tailC.pts);
      rigFillEll(c, tailTipEll, 'rgba(28,70,132,.52)');
      for (var tf = 0; tf < tailFeathers.length; tf++) {
        var tfd = tailFeathers[tf];
        c.strokeStyle = 'rgba(20,58,112,.40)'; c.lineWidth = 0.9 * K;
        c.beginPath(); c.moveTo(tfd.r[0], tfd.r[1]); c.lineTo(tfd.t[0], tfd.t[1]); c.stroke();
      }
      c.restore();
    }
    if (!tailNear) drawTailCol();
    // wing helper
    function drawWingCol(w) {
      rigFillContour(c, w.contour.pts, w === nearW ? '#4487D2' : '#376FBA');
      c.save(); rigClipContour(c, w.contour.pts);
      rigFillEll(c, w.tipEll, 'rgba(28,72,138,.48)');
      c.restore();
      // leading edge highlight + feather lines (projected 3D bone/axis -> rotate with turn)
      c.beginPath();
      var lp = null;
      for (var i = 0; i < w.pts.length; i++) { var q = cam.p(w.pts[i][0], w.pts[i][1], w.pts[i][2]); if (i === 0) c.moveTo(q.x, q.y); else c.lineTo(q.x, q.y); }
      c.strokeStyle = w === nearW ? 'rgba(204,232,255,.50)' : 'rgba(180,212,245,.32)'; c.lineWidth = 1.5 * K; c.stroke();
      c.save(); rigClipContour(c, w.contour.pts);
      c.strokeStyle = 'rgba(22,60,118,.42)'; c.lineWidth = 0.85 * K;
      for (var fi = 1; fi <= 4; fi++) {
        c.beginPath();
        for (var k = 1; k <= 4; k++) {
          var pt = w.pts[k];
          var off = rigMul(w.refChord, (fi - 2) * 2.6);
          var q2 = cam.p(pt[0] + off[0], pt[1] + off[1], pt[2] + off[2]);
          if (k === 1) c.moveTo(q2.x, q2.y); else c.lineTo(q2.x, q2.y);
        }
        c.stroke();
      }
      c.restore();
    }
    drawWingCol(farW);
    if (!beakAfter) { rigFillContour(c, lowC.pts, '#D77E28'); rigFillContour(c, uppC.pts, '#F5A63B'); }
    // legs
    legsStroke(c, false, '#EF9C3C', 1.5 * K, 'back');
    legsStroke(c, true, '#F4A748', 1.15 * K, 'back');
    // body + continuous clipped 3D markings
    rigFillContour(c, bodyC.pts, '#4E93DB');
    c.save(); rigClipContour(c, bodyC.pts);
    rigFillEll(c, patchBack, '#3B7AC6');
    rigFillEll(c, patchBackHead, '#4283CB');
    var bellyVis = cam.dn(0, -0.18, 0.98);
    var bellyA = clampv((bellyVis + 0.35) / 0.25, 0, 1);
    if (bellyA > 0.02) {
      c.globalAlpha = bellyA;
      rigFillEll(c, patchBelly, '#EAF3FF');
      rigFillEll(c, patchBelly2, '#FCFDFF');
      c.globalAlpha = 1;
    }
    rigFillEll(c, patchHi, 'rgba(255,255,255,.24)');
    c.restore();
    if (tailNear) drawTailCol();
    drawWingCol(nearW);
    if (beakAfter) { rigFillContour(c, lowC.pts, '#D77E28'); rigFillContour(c, uppC.pts, '#F5A63B'); }
    // raised scratching leg is drawn in front of body/wing (songbirds scratch the head from behind the wing)
    if (legs[0].front || legs[1].front) {
      legsStroke(c, false, '#FFFFFF', 3.4 * K + OW * 0.8, 'front');
      legsStroke(c, true, '#FFFFFF', 2.6 * K + OW * 0.8, 'front');
      legsStroke(c, false, '#EF9C3C', 1.5 * K, 'front');
      legsStroke(c, true, '#F4A748', 1.15 * K, 'front');
    }
    // glossy eyes on head surface: projected 3D disc decals so they foreshorten naturally with turn/look
    var blink = bird.sBlink || 0;
    var blinkK = Math.max(0, Math.min(1, (blink - 0.05) * 1.2));
    var eyeOpen = 1 - blinkK * 0.9;
    for (var es = -1; es <= 1; es += 2) {
      var enL = rigNorm([es * 0.64, 0.12, 0.76]);
      var enM = hM(enL[0], enL[1], enL[2]);
      var facing = cam.dn(enM[0], enM[1], enM[2]);
      var eyeVis = clampv((facing - 0.02) / 0.24, 0, 1);
      if (eyeVis > 0.02) {
        var t1L = rigNorm(rigCross(enL, [0, 1, 0]));
        var t2L = rigNorm(rigCross(enL, t1L));
        var ecF = fmtP(headLocal(enL[0] * 6.6, 9.8 + enL[1] * 6.6, 9.8 + enL[2] * 6.6));
        var eyeR = 3.45;
        var ee = rigEll(cam, rigBlob(ecF, [eyeR, Math.max(0.2, eyeR * eyeOpen), 0.15], [hM(t1L[0], t1L[1], t1L[2]), hM(t2L[0], t2L[1], t2L[2]), hM(enL[0], enL[1], enL[2])]));
        c.save(); c.globalAlpha = eyeVis;
        c.beginPath(); c.ellipse(ee.x, ee.y, ee.rx + 0.32 * K, Math.max(0.3, ee.ry + 0.32 * K), ee.ang, 0, TAU); c.fillStyle = '#F4FAFF'; c.fill();
        c.beginPath(); c.ellipse(ee.x, ee.y, ee.rx, Math.max(0.18, ee.ry), ee.ang, 0, TAU); c.fillStyle = '#0E1A30'; c.fill();
        if (eyeOpen > 0.38) {
          c.beginPath(); c.ellipse(ee.x, ee.y, ee.rx * 0.80, Math.max(0.15, ee.ry * 0.80), ee.ang, 0, TAU); c.fillStyle = '#5E4029'; c.fill();
          c.beginPath(); c.ellipse(ee.x, ee.y, ee.rx * 0.60, Math.max(0.12, ee.ry * 0.60), ee.ang, 0, TAU); c.fillStyle = '#10192C'; c.fill();
          c.beginPath(); c.arc(ee.x + ee.rx * 0.28, ee.y - ee.ry * 0.34, Math.max(0.12, Math.min(ee.rx, ee.ry) * 0.30), 0, TAU); c.fillStyle = '#FFFFFF'; c.fill();
        }
        if (blinkK > 0.08) {
          c.strokeStyle = '#2D64A8'; c.lineWidth = 0.9 * K;
          var ldx = Math.cos(ee.ang) * ee.rx * 0.95, ldy = Math.sin(ee.ang) * ee.rx * 0.95;
          c.beginPath(); c.moveTo(ee.x - ldx, ee.y - ldy); c.lineTo(ee.x + ldx, ee.y + ldy); c.stroke();
        }
        c.restore();
      }
    }
    c.restore();
  }

  function drawFlitToy(c) {
    if (!flit) resetFlit(null);
    var K = flitScale(), Kf = K * flit.size, palIdx = flit.pal % 3, pal = FLIT_PALS[palIdx], U = flitScreen();
    var shA = 0.09 * Math.max(0.15, 1 - flit.h / (150 * K));
    c.fillStyle = 'rgba(0,0,0,' + shA.toFixed(3) + ')';
    for (var si = 0; si < 3; si++) { var sr = (7 + si * 3) * K; c.beginPath(); c.ellipse(flit.x + si * 0.8, flit.gy + 3 * K, sr, sr * 0.36, 0, 0, TAU); c.fill(); }
    for (var di = 0; di < flit.dust.length; di++) { var d = flit.dust[di], al = Math.max(0, 1 - d.life / d.max); c.fillStyle = 'rgba(255,246,214,' + (0.75 * al).toFixed(3) + ')'; c.beginPath(); c.arc(d.x, d.y, d.r * K * (0.6 + 0.4 * al), 0, TAU); c.fill(); }
    c.save(); c.translate(U.x, U.y);
    c.lineCap = c.lineJoin = 'round';
    var OW = 1.35 * Kf;
    var sq = flit.landSquash || 0;
    var bobPx = ((flit.bodyBob || 0) * 0.8 + sq * 1.1) * Kf;
    var rigYaw = Math.PI * 0.5 - (flit.yaw || 0);
    var feed = clampv(flit.sFeed || 0, 0, 1), prob = clampv(flit.prob || 0, 0, 1);
    var rigPitch = (flit.sPitchF == null ? (flit.pitchF || 0) : flit.sPitchF) * 0.85 - feed * 0.10;
    var rigRoll = -(flit.sRollB == null ? (flit.rollB || 0) : flit.sRollB) * 0.85;
    var cam = rigCam(rigYaw, rigPitch, rigRoll, Kf, 0, bobPx);
    var phase = flit.flapPhase || 0, amp = flit.flapAmp == null ? 1 : flit.flapAmp;
    var A = (flit.wingA == null ? 0.44 : flit.wingA) + (flit.wingSway || 0) * 0.25;
    var Ah = (flit.hindA == null ? 0.40 : flit.hindA) + (flit.wingSway || 0) * 0.25;
    var ho = flit.headLag || 0, abd = flit.abdLag || 0, abd2 = flit.abdLag2 || 0;
    var breath = 1 + Math.sin((flit.t || 0) * 2.7 + (flit.ph || 0)) * 0.025;
    // body: thorax + head (spring bob) + tapered abdomen (multi-segment lag)
    var bodyBlobs = [
      rigBlob([0, 0, 0], [2.9 * breath, 3.1 * breath, 4.2 * breath]),
      rigBlob([0, 0.7 + ho * 0.55 - feed * 0.3, 4.8 + ho * 0.25 + feed * 0.15], [2.45, 2.45, 2.55]),
      rigBlob([abd * 0.5, -0.15, -3.2], [2.3, 2.3, 3.0]),
      rigBlob([abd * 1.5 + abd2 * 0.25, -0.4, -6.3], [1.75, 1.75, 2.5]),
      rigBlob([abd * 2.5 + abd2 * 0.85, -0.6, -9.2], [1.0, 1.0, 1.7])
    ];
    var bodyC = rigContour(cam, bodyBlobs, 32, 0.42);
    // wings: 3D lobes on span/chord plane per side, flapping dihedral + tip lag
    function buildWing(s) {
      var H = [s * 2.8, 0.4, 1.0];
      var AfOut = A + Math.sin(phase - 0.62) * 0.075 * amp + (flit.wingAV || 0) * 0.022;
      var AhOut = Ah + Math.sin(phase - 0.98) * 0.085 * amp + (flit.hindAV || 0) * 0.024;
      function axesAt(a){
        var span = rigNorm([s * Math.cos(a), Math.sin(a), 0]);
        var chord = [0, 0, 1];
        var nrm = rigNorm(rigCross(span, chord));
        return { span: span, chord: chord, nrm: nrm, ax: [span, chord, nrm] };
      }
      var axIn = axesAt(A), axOut = axesAt(AfOut), axHin = axesAt(Ah), axHout = axesAt(AhOut);
      function wp(a, u, v){ var b = a.span, ch = a.chord; return [H[0] + b[0] * u + ch[0] * v, H[1] + b[1] * u + ch[1] * v, H[2] + b[2] * u + ch[2] * v]; }
      var blobs = [
        rigBlob(wp(axIn, 7.2, 2.6), [6.9, 4.9, 0.82], axIn.ax),
        rigBlob(wp(axIn, 12.2, 4.5), [7.4, 5.0, 0.76], axIn.ax),
        rigBlob(wp(axOut, 17.8, 6.5), [6.1, 3.9, 0.62], axOut.ax),
        rigBlob(wp(axHin, 6.2, -3.4), [5.9, 3.7, 0.80], axHin.ax),
        rigBlob(wp(axHin, 10.2, -6.2), [6.6, 4.1, 0.72], axHin.ax),
        rigBlob(wp(axHout, 14.3, -9.2), [5.5, 3.1, 0.60], axHout.ax)
      ];
      var ctr = rigContour(cam, blobs, 30, 0.55);
      var c0 = cam.p(wp(axIn, 11.0, 1.5)[0], wp(axIn, 11.0, 1.5)[1], wp(axIn, 11.0, 1.5)[2]).d;
      function decal(u, v, rU, rV, a){ return rigEll(cam, rigBlob(wp(a, u, v), [rU, rV, 0.15], a.ax)); }
      var spots = [
        { e: decal(14.6, 5.0, 2.1, 2.0, axIn), acc: true },
        { e: decal(19.2, 6.8, 1.35, 1.3, axOut), acc: false },
        { e: decal(8.8, 2.4, 1.2, 1.15, axIn), acc: false },
        { e: decal(9.5, -5.7, 1.65, 1.55, axHin), acc: true },
        { e: decal(13.8, -8.8, 1.15, 1.1, axHout), acc: false }
      ];
      var innerE = decal(11.4, 1.0, 7.4, 5.9, axIn);
      var hindE = decal(10.4, -6.4, 5.9, 4.2, axHin);
      var veins3 = [
        [wp(axIn, 2.4, 0.6), wp(axIn, 11.5, 4.8), wp(axOut, 23.8, 8.4)],
        [wp(axIn, 2.4, 1.4), wp(axIn, 11.0, 1.8), wp(axOut, 22.6, 2.6)],
        [wp(axHin, 2.4, 0.0), wp(axHin, 8.4, -4.2), wp(axHout, 18.0, -10.6)]
      ];
      return { s: s, contour: ctr, dep: c0, spots: spots, innerE: innerE, hindE: hindE, veins: veins3, axIn: axIn };
    }
    var wingL = buildWing(-1), wingR = buildWing(1);
    // antennae 4-joint 3D curves with progressive tip lag (+ tapping forward-down while feeding)
    var aLag1 = flit.antLag || 0, aLag2 = flit.antLag2 || 0;
    var sway1 = Math.sin((flit.t || 0) * 2.3) * 0.42 + aLag1 * 1.05;
    var sway2 = Math.sin((flit.t || 0) * 2.9 + 0.7) * 0.35 + aLag2 * 1.4;
    var antTap = feed * Math.sin((flit.t || 0) * 8.5 + 0.5) * 0.22;
    var antPts = [];
    for (var as = -1; as <= 1; as += 2) {
      var p0 = cam.p(as * 0.9, 2.6 + ho * 0.45 - feed * 0.15, 6.2 + ho * 0.2 + feed * 0.1);
      var p1 = cam.p(as * (1.7 + sway1 * 0.10), 5.1 + aLag1 * 0.18 + ho * 0.3 - feed * 0.25 + antTap * 0.3, 7.9 + feed * 0.2);
      var p2 = cam.p(as * (3.3 + sway1 * 0.55 + sway2 * 0.25), 8.2 + aLag1 * 0.5 + aLag2 * 0.25 + ho * 0.15 - feed * 0.45 + antTap * 0.6, 9.9 + feed * 0.4);
      var p3 = cam.p(as * (5.1 + sway1 * 0.95 + sway2 * 0.85), 11.8 + aLag1 * 0.75 + aLag2 * 0.65 - feed * 0.6 + antTap, 11.7 + feed * 0.6);
      antPts.push([p0, p1, p2, p3]);
    }
    function antStroke(c, style, w){
      c.beginPath();
      for (var i = 0; i < 2; i++) {
        var a = antPts[i];
        c.moveTo(a[0].x, a[0].y);
        c.quadraticCurveTo(a[1].x, a[1].y, (a[1].x + a[2].x) * 0.5, (a[1].y + a[2].y) * 0.5);
        c.quadraticCurveTo(a[2].x, a[2].y, a[3].x, a[3].y);
      }
      c.strokeStyle = style; c.lineWidth = w; c.stroke();
    }
    // legs while basking/caught (alpha follows smoothed legVis so state changes don't pop)
    var legVis = flit.legVis == null ? 0 : flit.legVis;
    var legPts = [];
    var lzs = [2.0, 0.0, -2.0];
    for (var ls = -1; ls <= 1; ls += 2) for (var li = 0; li < 3; li++) {
      var hz = lzs[li];
      legPts.push([cam.p(ls * 1.4, -1.8, hz), cam.p(ls * 3.2, -3.9, hz + 0.5), cam.p(ls * 4.4, -5.5, hz + 1.0)]);
    }
    function legsStroke(c, style, w, alpha){
      if (alpha != null) c.globalAlpha = alpha;
      c.beginPath();
      for (var i = 0; i < legPts.length; i++) { var a = legPts[i]; c.moveTo(a[0].x, a[0].y); c.quadraticCurveTo(a[1].x, a[1].y, a[2].x, a[2].y); }
      c.strokeStyle = style; c.lineWidth = w; c.stroke();
      if (alpha != null) c.globalAlpha = 1;
    }
    // eye decals on head surface (projected 3D discs so they foreshorten naturally with turn)
    var eyes = [];
    for (var es = -1; es <= 1; es += 2) {
      var en = rigNorm([es * 0.60, 0.28, 0.75]);
      var facing = cam.dn(en[0], en[1], en[2]);
      if (facing > 0.01) {
        var ec = [en[0] * 2.05, 0.7 + ho * 0.55 + en[1] * 2.05, 4.8 + ho * 0.25 + en[2] * 2.05];
        var et1 = rigNorm(rigCross(en, [0, 1, 0]));
        var et2 = rigNorm(rigCross(en, et1));
        eyes.push({ e: rigEll(cam, rigBlob(ec, [2.25, 2.25, 0.12], [et1, et2, en])), d: facing });
      }
    }
    // ===== white sticker underlay =====
    rigWhiteContour(c, wingL.contour.pts, OW * 0.9);
    rigWhiteContour(c, wingR.contour.pts, OW * 0.9);
    rigWhiteContour(c, bodyC.pts, OW * 0.85);
    antStroke(c, '#FFFFFF', 0.68 * Kf + OW * 1.55);
    for (var k2 = 0; k2 < 2; k2++) { var tp2 = antPts[k2][3]; c.beginPath(); c.arc(tp2.x, tp2.y, 0.80 * Kf + OW, 0, TAU); c.fillStyle = '#FFFFFF'; c.fill(); }
    if (legVis > 0.02) legsStroke(c, '#FFFFFF', 0.8 * Kf + OW * 1.6, legVis);
    // ===== colored pass =====
    if (legVis > 0.02) legsStroke(c, pal.bodyD, 0.78 * Kf, legVis);
    function drawWingCol(w) {
      rigFillContour(c, w.contour.pts, pal.top);
      c.save(); rigClipContour(c, w.contour.pts);
      rigFillEll(c, w.hindE, pal.topD, 0.62);
      rigFillEll(c, w.innerE, pal.mid, 0.72);
      smoothClosedPts(c, w.contour.pts); c.strokeStyle = pal.edge; c.globalAlpha = 0.38; c.lineWidth = 3.2 * Kf; c.stroke(); c.globalAlpha = 1;
      for (var vi = 0; vi < w.veins.length; vi++) rigLine3(c, cam, w.veins[vi], 'rgba(34,44,88,.30)', 0.55 * Kf);
      for (var i = 0; i < w.spots.length; i++) {
        var sp = w.spots[i];
        rigFillEll(c, sp.e, pal.spot, 0.80);
        if (sp.acc) rigFillEll(c, { x: sp.e.x, y: sp.e.y, rx: sp.e.rx * 0.42, ry: sp.e.ry * 0.42, ang: sp.e.ang }, pal.acc, 0.55);
      }
      c.restore();
    }
    var parts = [{ d: bodyC.ells[0].d, kind: 'body' }, { d: wingL.dep, kind: 'w', obj: wingL }, { d: wingR.dep, kind: 'w', obj: wingR }];
    parts.sort(function(a, b){ return a.d - b.d; });
    for (var pi2 = 0; pi2 < parts.length; pi2++) {
      var pt = parts[pi2];
      if (pt.kind === 'w') drawWingCol(pt.obj);
      else {
        rigFillContour(c, bodyC.pts, pal.body);
        c.save(); rigClipContour(c, bodyC.pts);
        var thE = rigEll(cam, rigBlob([0, 0.8, 0.6], [1.9, 1.6, 3.2]));
        rigFillEll(c, thE, '#FFFFFF', 0.12);
        var hdE = rigEll(cam, rigBlob([0, 0.8, 5.0], [1.4, 1.4, 1.5]));
        rigFillEll(c, hdE, '#FFFFFF', 0.10);
        for (var sgi = 0; sgi < 3; sgi++) {
          var sz = -2.7 - sgi * 2.4, sxp = abd * (0.6 + sgi * 0.7);
          var sg = rigEll(cam, rigBlob([sxp, -0.3 - sgi * 0.15, sz], [1.55 - sgi * 0.25, 1.55 - sgi * 0.25, 0.4]));
          rigFillEll(c, sg, pal.bodyD, 0.55);
        }
        c.restore();
      }
    }
    antStroke(c, pal.bodyD, 0.68 * Kf);
    for (var k3 = 0; k3 < 2; k3++) { var tp3 = antPts[k3][3]; c.beginPath(); c.arc(tp3.x, tp3.y, 0.80 * Kf, 0, TAU); c.fillStyle = pal.bodyD; c.fill(); }
    // proboscis: unrolled from under the head to the ground while feeding/puddling, tip probing with small arcs
    if (prob > 0.03) {
      var gT0 = flit.gactT || 0, pph = flit.probPh || 0, tt0 = flit.t || 0;
      var prX = Math.sin(gT0 * 4.6 + pph) * 0.85 * prob;
      var prZ = Math.cos(gT0 * 3.7 + pph) * 0.45 * prob;
      var q0 = cam.p(0, -0.7 - feed * 0.3 + ho * 0.2, 6.3 + feed * 0.1 + ho * 0.1);
      var q1 = cam.p(prX * 0.35, -2.9 - feed * 0.2, 7.4 + prZ * 0.3);
      var q2 = cam.p(prX + Math.sin(tt0 * 6.8) * 0.42 * prob, -4.7 + Math.sin(tt0 * 9.2) * 0.25 * prob, 7.9 + prZ + Math.cos(tt0 * 7.4) * 0.3 * prob);
      c.save(); c.globalAlpha = prob; c.lineCap = 'round';
      c.beginPath(); c.moveTo(q0.x, q0.y); c.quadraticCurveTo(q1.x, q1.y, q2.x, q2.y);
      c.strokeStyle = '#FFFFFF'; c.lineWidth = 0.60 * Kf + OW * 0.8; c.stroke();
      c.strokeStyle = pal.bodyD; c.lineWidth = 0.52 * Kf; c.stroke();
      c.restore();
    }
    var blk = flit.blink || 0;
    var blkK = Math.max(0, Math.min(1, (blk - 0.05) * 1.25));
    var eyeOpen = 1 - blkK * 0.9;
    for (var ei = 0; ei < eyes.length; ei++) {
      var ey = eyes[ei];
      var eVis = clampv((ey.d - 0.02) / 0.22, 0, 1);
      if (eVis <= 0.02) continue;
      var erx = ey.e.rx, ery = Math.max(0.25, ey.e.ry * eyeOpen);
      c.save(); c.globalAlpha = eVis;
      c.beginPath(); c.ellipse(ey.e.x, ey.e.y, erx + 0.55 * Kf, ery + 0.55 * Kf, ey.e.ang, 0, TAU); c.fillStyle = pal.spot; c.fill();
      c.beginPath(); c.ellipse(ey.e.x, ey.e.y, erx, ery, ey.e.ang, 0, TAU); c.fillStyle = '#101728'; c.fill();
      if (eyeOpen > 0.4) {
        c.beginPath(); c.ellipse(ey.e.x, ey.e.y, erx * 0.74, ery * 0.74, ey.e.ang, 0, TAU); c.fillStyle = '#6B4A2E'; c.fill();
        c.beginPath(); c.ellipse(ey.e.x, ey.e.y, erx * 0.55, ery * 0.55, ey.e.ang, 0, TAU); c.fillStyle = '#0E1628'; c.fill();
        c.beginPath(); c.arc(ey.e.x + erx * 0.30, ey.e.y - ery * 0.34, Math.max(0.15, Math.min(erx, ery) * 0.34), 0, TAU); c.fillStyle = '#FFFFFF'; c.fill();
      }
      if (blkK > 0.08) {
        c.strokeStyle = pal.bodyD; c.lineWidth = 0.7 * Kf;
        var ldx2 = Math.cos(ey.e.ang) * erx * 0.9, ldy2 = Math.sin(ey.e.ang) * erx * 0.9;
        c.beginPath(); c.moveTo(ey.e.x - ldx2, ey.e.y - ldy2); c.lineTo(ey.e.x + ldx2, ey.e.y + ldy2); c.stroke();
      }
      c.restore();
    }
    c.restore();
  }

  // =================== crumpled paper ball: white creased paper, uneven silhouette, bob & uneven rolling speed ===================
  // =================== feathered bouncy ball: elastic rubber ball + fluffy down collar + 3 spring-tracking feathers ===================
  function featherBallInit(A){
    if (paperSim.inited && paperSim.feathers) return;
    paperSim.inited = true; paperSim.t = 0; paperSim.sq = 0; paperSim.sqV = 0;
    paperSim.feathers = [
      { len: 1.52, wid: 0.36, off: -0.44, ang: -Math.PI / 2 - 0.44, angV: 0, ph: 0.7, freq: 1.15, col: '#FFF6E6', tip: '#EBD5AF' },
      { len: 1.80, wid: 0.42, off: 0.03, ang: -Math.PI / 2 + 0.03, angV: 0, ph: 2.3, freq: 0.95, col: '#FFFAEE', tip: '#F0DAB4' },
      { len: 1.20, wid: 0.32, off: 0.47, ang: -Math.PI / 2 + 0.47, angV: 0, ph: 4.1, freq: 1.38, col: '#FBEDD5', tip: '#E3C79B' }
    ];
    var m0 = A.m;
    paperSim.capLocal = [m0[3], m0[4], m0[5]];
    paperSim.sq = 0; paperSim.sqV = 0;
    A.squash = 0; A.squashV = 0;
  }
  function featherGeom(A){
    var m = A.m, cl = paperSim.capLocal || [m[3], m[4], m[5]];
    var wx = m[0] * cl[0] + m[1] * cl[1] + m[2] * cl[2];
    var wy = m[3] * cl[0] + m[4] * cl[1] + m[5] * cl[2];
    var wz = m[6] * cl[0] + m[7] * cl[1] + m[8] * cl[2];
    var nx = wx, ny = wz * VA - wy * COZ, nl = Math.sqrt(nx * nx + ny * ny) || 1;
    return { nx: nx / nl, ny: ny / nl };
  }
  function paperUpdate(dt, ball){
    if (!ball) return;
    dt = Math.min(dt || 1 / 60, 0.05);
    var A = ball.b;
    featherBallInit(A);
    paperSim.t += dt;
    var g = featherGeom(A);
    var svx = A.vx, svy = A.vz * VA - A.vy * COZ;
    var sp = Math.sqrt(svx * svx + svy * svy) || 1;
    var hsp = Math.sqrt(A.vx * A.vx + A.vz * A.vz);
    var dragK = Math.min(1.2, hsp / 360) + Math.min(0.38, Math.abs(A.vy) / 800);
    var tx = g.nx * 0.40 - svx / sp * dragK * 0.95;
    var ty = g.ny * 0.40 - svy / sp * dragK * 0.95 - 0.72;
    var tl = Math.sqrt(tx * tx + ty * ty) || 1;
    var baseAng = Math.atan2(ty / tl, tx / tl);
    if (A._bounce) {
      var imp = A._bounce; A._bounce = 0;
      paperSim.sqV += Math.min(11, imp / 38);
      // tangential friction on each ground contact so bounces lose horizontal pace like a real rubber ball
      A.vx *= 0.90; A.vz *= 0.90;
      for (var bi = 0; bi < paperSim.feathers.length; bi++) {
        var fb = paperSim.feathers[bi];
        fb.angV += (Math.sin(fb.ph) * 0.8 + fb.off * 0.9) * Math.min(3.2, imp / 240);
      }
    }
    if (A._wallBounce) {
      var wimp = A._wallBounce; A._wallBounce = 0;
      for (var wi = 0; wi < paperSim.feathers.length; wi++) paperSim.feathers[wi].angV += Math.sin(paperSim.feathers[wi].ph + 1.1) * Math.min(2.2, wimp / 320) * 0.7;
    }
    paperSim.sq += paperSim.sqV * dt;
    paperSim.sqV += (-paperSim.sq * 210 - paperSim.sqV * 12.5) * dt;
    paperSim.sq = clampv(paperSim.sq, -0.32, 0.62);
    A.squash = paperSim.sq;
    var speedN = Math.min(1, hsp / 360 + Math.abs(A.vy) / 620);
    for (var i = 0; i < paperSim.feathers.length; i++) {
      var f = paperSim.feathers[i];
      var flut = Math.sin(paperSim.t * (2.6 + f.freq * 2.2) + f.ph) * (0.06 + 0.17 * speedN) + Math.sin(paperSim.t * 1.7 + f.ph * 1.9) * 0.035;
      var target = baseAng + f.off + flut;
      var diff = normAngle(target - f.ang);
      f.angV += (diff * 145 - f.angV * 12.5) * dt;
      f.ang += f.angV * dt;
      if (f.angV > 22) f.angV = 22; else if (f.angV < -22) f.angV = -22;
    }
  }
  function drawPaperToy(c){
    var A = ballPaper.b, R = A.r, K = R / 24.65, OW = Math.max(1.5, R * 0.075);
    if (!paperSim.inited || !paperSim.feathers) featherBallInit(A);
    var cen = ballPaper.center(), cx = cen.x, cy = cen.y;
    var sq = clampv(paperSim.sq || 0, -0.32, 0.62);
    var stretch = A.y > 1 ? clampv(Math.abs(A.vy) / 2200, 0, 0.12) : 0;
    var sxS = (1 + sq * 0.42) * (1 - stretch * 0.55), syS = (1 - sq * 0.42) * (1 + stretch);
    var cyB = cy + R * COZ * (1 - syS);
    // ground shadow (shrinks with bounce height)
    var gy = A.z * VA, sh = Math.max(0.22, 1 - Math.max(0, A.y) / (R * 3.2));
    c.fillStyle = 'rgba(0,0,0,' + (0.12 * sh).toFixed(3) + ')';
    for (var si = 0; si < 4; si++) {
      var su = R * (1.02 - si * 0.16) * (0.5 + 0.5 * sh);
      c.beginPath(); c.ellipse(A.x + R * 0.16 * sh, gy, su, su * VA * 0.9, 0, 0, TAU); c.fill();
    }
    var g = featherGeom(A), m = A.m;
    var gxS = cx + g.nx * R * 0.86 * sxS, gyS = cyB + g.ny * R * 0.86 * syS;
    var groundY = A.z * VA - 1.5 * K;
    // feather vanes (curved quadratic spine + asymmetric barbs)
    var feats = [];
    for (var fi = 0; fi < paperSim.feathers.length; fi++) {
      var f = paperSim.feathers[fi], len = R * f.len, wid = R * f.wid;
      var dx = Math.cos(f.ang), dy = Math.sin(f.ang), nxD = -dy, nyD = dx;
      var curl = clampv(f.angV * 0.085, -0.55, 0.55);
      var p0 = { x: gxS, y: gyS };
      var p1 = { x: gxS + dx * len * 0.5 + nxD * curl * len * 0.18, y: gyS + dy * len * 0.5 + nyD * curl * len * 0.18 };
      var p2 = { x: gxS + Math.cos(f.ang + curl * 0.65) * len, y: gyS + Math.sin(f.ang + curl * 0.65) * len };
      p1.y = Math.min(p1.y, groundY - 1); p2.y = Math.min(p2.y, groundY);
      var left = [], right = [], spine = [];
      var ts = [0.10, 0.32, 0.58, 0.82, 1.0], wp = [0.40, 0.96, 1.0, 0.72, 0.10];
      for (var k = 0; k < 5; k++) {
        var t = ts[k], a = (1 - t) * (1 - t), b = 2 * (1 - t) * t, cc = t * t;
        var px = a * p0.x + b * p1.x + cc * p2.x, py = a * p0.y + b * p1.y + cc * p2.y;
        var tx2 = 2 * (1 - t) * (p1.x - p0.x) + 2 * t * (p2.x - p1.x);
        var ty2 = 2 * (1 - t) * (p1.y - p0.y) + 2 * t * (p2.y - p1.y);
        var tl = Math.sqrt(tx2 * tx2 + ty2 * ty2) || 1, nxk = -ty2 / tl, nyk = tx2 / tl;
        var ww = wp[k] * wid;
        left.push({ x: px + nxk * ww, y: Math.min(groundY, py + nyk * ww) });
        right.push({ x: px - nxk * ww * 0.84, y: Math.min(groundY, py - nyk * ww * 0.84) });
        spine.push({ x: px, y: Math.min(groundY, py) });
      }
      var tipP = { x: (left[4].x + right[4].x) * 0.5, y: (left[4].y + right[4].y) * 0.5 };
      var loop = [p0, left[0], left[1], left[2], left[3], tipP, right[3], right[2], right[1], right[0]];
      feats.push({ loop: loop, left: left, right: right, spine: spine, col: f.col, tip: f.tip });
    }
    // fluffy down collar around the attachment point
    var na = Math.atan2(g.ny, g.nx), puffs = [];
    for (var pi2 = 0; pi2 < 7; pi2++) {
      var off = (pi2 - 3) * 0.44, angP = na + off, rad = R * (0.07 + (pi2 % 2) * 0.045);
      puffs.push({ x: gxS + Math.cos(angP) * rad, y: gyS + Math.sin(angP) * rad, r: R * (0.105 + (pi2 % 3) * 0.022) });
    }
    puffs.push({ x: gxS + g.nx * R * 0.04, y: gyS + g.ny * R * 0.04, r: R * 0.16 });
    // ===== white sticker underlay =====
    for (var wf = 0; wf < feats.length; wf++) {
      smoothClosedPts(c, feats[wf].loop);
      c.fillStyle = '#FFFFFF'; c.strokeStyle = '#FFFFFF'; c.lineWidth = OW * 1.9; c.lineJoin = 'round'; c.lineCap = 'round'; c.fill(); c.stroke();
    }
    for (var wp2 = 0; wp2 < puffs.length; wp2++) {
      var pf = puffs[wp2];
      c.beginPath(); c.arc(pf.x, pf.y, pf.r + OW, 0, TAU); c.fillStyle = '#FFFFFF'; c.fill();
    }
    c.beginPath(); c.ellipse(cx, cyB, R * sxS + OW, R * syS + OW, 0, 0, TAU); c.fillStyle = '#FFFFFF'; c.fill();
    // ===== colored feathers =====
    for (var cf = 0; cf < feats.length; cf++) {
      var ft = feats[cf];
      smoothClosedPts(c, ft.loop); c.fillStyle = ft.col; c.fill();
      var tipLoop = [ft.spine[2], ft.left[2], ft.left[3], { x: (ft.left[4].x + ft.right[4].x) * 0.5, y: (ft.left[4].y + ft.right[4].y) * 0.5 }, ft.right[3], ft.right[2], ft.spine[3]];
      smoothClosedPts(c, tipLoop); c.globalAlpha = 0.55; c.fillStyle = ft.tip; c.fill(); c.globalAlpha = 1;
      c.strokeStyle = 'rgba(160,124,78,.52)'; c.lineWidth = 1.0 * K; c.lineCap = 'round';
      c.beginPath(); c.moveTo(ft.spine[0].x, ft.spine[0].y);
      for (var sk = 1; sk < ft.spine.length; sk++) c.lineTo(ft.spine[sk].x, ft.spine[sk].y);
      c.stroke();
      c.strokeStyle = 'rgba(186,150,102,.36)'; c.lineWidth = 0.75 * K;
      c.beginPath();
      for (var bk = 1; bk <= 3; bk++) {
        c.moveTo(ft.spine[bk].x, ft.spine[bk].y); c.lineTo(ft.left[bk].x * 0.94 + ft.spine[bk].x * 0.06, ft.left[bk].y * 0.94 + ft.spine[bk].y * 0.06);
        c.moveTo(ft.spine[bk].x, ft.spine[bk].y); c.lineTo(ft.right[bk].x * 0.94 + ft.spine[bk].x * 0.06, ft.right[bk].y * 0.94 + ft.spine[bk].y * 0.06);
      }
      c.stroke();
    }
    // ===== colored rubber ball + spinning bands =====
    c.save();
    c.beginPath(); c.ellipse(cx, cyB, R * sxS, R * syS, 0, 0, TAU); c.clip();
    c.fillStyle = '#FF8B6B'; c.fill();
    c.beginPath(); c.ellipse(cx + R * 0.28 * sxS, cyB + R * 0.32 * syS, R * 0.88 * sxS, R * 0.78 * syS, -0.35, 0, TAU); c.fillStyle = 'rgba(205,72,46,.28)'; c.fill();
    function bp(fx, fy, fz){
      var vx = m[0] * fx + m[1] * fy + m[2] * fz;
      var vy = m[3] * fx + m[4] * fy + m[5] * fz;
      var vz = m[6] * fx + m[7] * fy + m[8] * fz;
      return { x: cx + vx * R * sxS, y: cyB + (vz * VA - vy * COZ) * R * syS, d: vz * COZ + vy * VA };
    }
    function drawBand(u, v, style, w){
      c.strokeStyle = style; c.lineWidth = w; c.lineCap = 'round'; c.lineJoin = 'round';
      c.beginPath();
      var started = false;
      for (var t = 0; t <= TAU + 0.01; t += 0.16) {
        var ct = Math.cos(t), st = Math.sin(t);
        var q = bp(u[0] * ct + v[0] * st, u[1] * ct + v[1] * st, u[2] * ct + v[2] * st);
        if (q.d > 0.03) { if (started) c.lineTo(q.x, q.y); else { c.moveTo(q.x, q.y); started = true; } }
        else started = false;
      }
      c.stroke();
    }
    drawBand([1, 0, 0], [0, 1, 0], '#FFF1E4', Math.max(2.2, R * 0.105));
    drawBand([0.38, 0, 0.925], [0, 1, 0], '#FFE2D2', Math.max(1.9, R * 0.082));
    c.beginPath(); c.ellipse(cx - R * 0.34 * sxS, cyB - R * 0.38 * syS, R * 0.32 * sxS, R * 0.22 * syS, -0.55, 0, TAU); c.fillStyle = 'rgba(255,255,255,.48)'; c.fill();
    c.beginPath(); c.arc(cx - R * 0.46 * sxS, cyB - R * 0.2 * syS, R * 0.09 * sxS, 0, TAU); c.fillStyle = 'rgba(255,255,255,.55)'; c.fill();
    c.restore();
    c.beginPath(); c.ellipse(cx, cyB, R * sxS, R * syS, 0, 0, TAU); c.strokeStyle = 'rgba(186,66,42,.42)'; c.lineWidth = Math.max(1.1, R * 0.05); c.stroke();
    // ===== fluffy collar over feather roots =====
    for (var cf2 = 0; cf2 < puffs.length; cf2++) {
      var pu = puffs[cf2];
      c.beginPath(); c.arc(pu.x, pu.y, pu.r, 0, TAU); c.fillStyle = cf2 === puffs.length - 1 ? '#FFFBF2' : '#FFF3E0'; c.fill();
      c.beginPath(); c.arc(pu.x - pu.r * 0.22, pu.y - pu.r * 0.24, pu.r * 0.55, 0, TAU); c.fillStyle = 'rgba(255,255,255,.72)'; c.fill();
      c.beginPath(); c.arc(pu.x + pu.r * 0.24, pu.y + pu.r * 0.25, pu.r * 0.45, 0, TAU); c.fillStyle = 'rgba(222,196,156,.32)'; c.fill();
    }
  }

  function drawToyKind(c, kind) {
    if (kind === 'bird') drawBirdToy(c);
    else if (kind === 'butterfly') drawFlitToy(c);
    else if (kind === 'paper') drawPaperToy(c);
    else if (ballYarn) ballYarn.draw(c);
  }
  function toysBusy(){
    if (!hasToy()) return false;
    if (YA && YA.on) return true;
    if (toyFlags.yarn && ballYarn) { var yb = ballYarn.b; if (Math.hypot(yb.vx || 0, yb.vz || 0) > 8 || (yb.y || 0) > 0.5 || Math.abs(yb.squash || 0) > 0.03) return true; }
    if (toyFlags.paper && ballPaper) { var pb = ballPaper.b; if (Math.hypot(pb.vx || 0, pb.vz || 0) > 8 || (pb.y || 0) > 0.5 || Math.abs(paperSim.sq || 0) > 0.03) return true; }
    if (toyFlags.bird && bird) {
      if (bird.state === 'fly' || bird.state === 'takeoff' || bird.state === 'caught') return true;
      if (bird.hopT > 0 || bird.hopAntT > 0 || bird.act !== 'idle' || (bird.feathers && bird.feathers.length)) return true;
    }
    if (toyFlags.butterfly && flit) {
      if (flit.state === 'flutter' || flit.state === 'flee' || flit.state === 'caught') return true;
      if (flit.dust && flit.dust.length) return true;
    }
    return false;
  }
  function pollEvents(){ var s = events.join(','); events.length = 0; return s; }
  function toyInfo(){
    var l = enabledToys();
    var o = { toy: l.length ? l.join(',') : 'none', toys: l, lifeToy: lifeToy, held: !!(YA && YA.on), dragging: !!YA, life: lifeMode, hint: hideHint ? 0 : 1,
      vp: [Math.round(vpX), Math.round(vpY)], cat: [Math.round(frameX), Math.round(frameY)], yaw: Math.round(frameYaw*1000)/1000, style: chaseStyle, lfs: Math.round(lifeFrameSpd), settle: offSettling ? 1 : 0, pet: offPetting ? 1 : 0 };
    o.attn = { yarn: Math.round((attn.yarn || 0) * 1000) / 1000, paper: Math.round((attn.paper || 0) * 1000) / 1000, bird: Math.round((attn.bird || 0) * 1000) / 1000, butterfly: Math.round((attn.butterfly || 0) * 1000) / 1000 };
    if (toyFlags.yarn && ballYarn) { var cy = ballYarn.center(); o.yarn = { x: Math.round(ballYarn.b.x), z: Math.round(ballYarn.b.z), y: Math.round(ballYarn.b.y), vx: Math.round(ballYarn.b.vx), vz: Math.round(ballYarn.b.vz), cx: Math.round(cy.x), cy: Math.round(cy.y) }; }
    if (toyFlags.paper && ballPaper) { var cp = ballPaper.center(); o.paper = { x: Math.round(ballPaper.b.x), z: Math.round(ballPaper.b.z), y: Math.round(ballPaper.b.y), vx: Math.round(ballPaper.b.vx), vz: Math.round(ballPaper.b.vz), vy: Math.round(ballPaper.b.vy), cx: Math.round(cp.x), cy: Math.round(cp.y), squash: Math.round((paperSim.sq || 0) * 100) / 100, roll: 0, bob: 0 }; }
    if (toyFlags.bird && bird) { o.bird = bird.state; o.bmode = bird.mode || 'leg'; o.bact = bird.act || 'idle'; o.byaw = Math.round((bird.yaw || 0) * 1000) / 1000; o.bstress = Math.round((bird.stress || 0) * 100) / 100; o.bx = Math.round(bird.x); o.by = Math.round(bird.y); o.bh = Math.round(bird.h); o.bdir = bird.dir; o.feathers = bird.feathers.length; o.bwalk = 0; o.bhop = bird.hopT > 0 ? 1 : 0; o.bhopLeft = bird.hopLeft || 0; o.bstep = Math.round((bird.stepAmt || 0) * 100) / 100; }
    if (toyFlags.butterfly && flit) { o.butterfly = flit.state; o.fgact = flit.gact || 'sun'; o.fyaw = Math.round((flit.yaw || 0) * 1000) / 1000; o.fstress = Math.round((flit.stress || 0) * 100) / 100; o.fprob = Math.round((flit.prob || 0) * 100) / 100; o.fx = Math.round(flit.x); o.fy = Math.round(flit.y); o.fh = Math.round(flit.h); o.fdir = flit.dir; o.fpal = flit.pal; }
    var b0 = lifeToyBall();
    if (b0) { o.r = b0.b.r; o.x = b0.b.x; o.z = b0.b.z; o.y = b0.b.y; o.vx = b0.b.vx; o.vz = b0.b.vz; var c0 = b0.center(); o.cx = c0.x; o.cy = c0.y; }
    return JSON.stringify(o);
  }
  function applyCatClip(nm){
    if (!ctrl) return false;
    nm = String(nm || '').toLowerCase();
    if (nm === 'meow') { ctrl.meow(1); ev('cat:meow'); return true; }
    if (nm === 'hearts') { startHearts(); ev('cat:hearts'); return true; }
    if (nm === 'purr360' || nm === 'stretch' || nm === 'roll' || nm === 'spinfall' || nm === 'sit' || nm === 'idle') { ctrl.trigger(nm === 'spinfall' ? 'spinFall' : nm); ev('cat:' + nm); return true; }
    if (nm === 'walk' || nm === 'run') { ctrl.trigger(nm); return true; }
    return false;
  }
  globalThis.__rt = {
    f32buf: catSink.buf.buffer,
    btoybuf: ballSink.buf.buffer,
    init: init, resize: resize, next: next, setToy: setToy,
    setSetting: function(k, v){
      if (k === 'lifeFast') {
        var n = parseInt(v, 10) || 0;
        if (n > 1) { lifeScale = n; lifeRngState = 123456789; observeDur = lrand(LIFE.observeMin, LIFE.observeMax); ev('life:fast=' + n); }
      } else if (k === 'coat') {
        var c = String(v || '').toLowerCase();
        if (CatRig && CatRig.COATS && CatRig.COATS[c]) catCoat = c;
      } else if (k === 'calm') {
        calmMode = !!v && String(v) !== '0' && String(v) !== 'false';
        if (calmMode) { if (lifeMode !== 'off') { lifeMode = 'off'; } idleT = 0; catGlance = null; lifeNotice = null; }
      } else if (k === 'catClip') {
        applyCatClip(String(v || ''));
      }
    },
    move: function(x, y, t){
      var jd = realX == null ? 1e9 : Math.hypot(x - realX, y - realY);
      var mdx = realX == null ? 0 : x - realX, mdy = realY == null ? 0 : y - realY;
      if (offPtrLastT != null) {
        var dtp = simT - offPtrLastT;
        if (dtp > 0.002) {
          var ivx = (x - offPtrLastX) / dtp, ivy = (y - offPtrLastY) / dtp;
          var pa = Math.min(1, Math.max(0.12, dtp / 0.045));
          offPtrVX += (ivx - offPtrVX) * pa; offPtrVY += (ivy - offPtrVY) * pa;
        }
      }
      offPtrLastT = simT; offPtrLastX = x; offPtrLastY = y;
      if (jd >= 0.5) offPtrMoveT = simT;
      // back-and-forth strokes near the cat switch to native pointer feed so the controller's own
      // purr360 / spinFall petting detection still works (chasing itself is scripted for clean facing)
      if (lifeMode === 'off' && jd >= 2) {
        var ml = Math.hypot(mdx, mdy) || 1, ux = mdx / ml, uy = mdy / ml;
        offStrokeLen += ml;
        var nearCat = Math.hypot(x - frameX, y - frameY) < 95 * catScale();
        if (nearCat && lifeFrameSpd < 120 && offPrevMoveX * ux + offPrevMoveY * uy < -0.5 && offStrokeLen >= 28) {
          offStrokeLen = 0;
          offRevN = (simT - offRevT < 1.2) ? offRevN + 1 : 1;
          offRevT = simT;
          if (offRevN >= 3) {
            offPetting = true; offPettingT = simT; offRevN = 0;
          }
        }
        offPrevMoveX = ux; offPrevMoveY = uy;
      }
      if (offPetting && simT - offPettingT > 0.9) offPetting = false;
      realX = x; realY = y;
      if (lifeMode === 'off') {
        if (jd >= 0.5) { idleT = 0; offSettling = false; }
        var petNear = Math.hypot(x - frameX, y - frameY) < 110 * catScale();
        if (offPetting && !petNear) offPetting = false;
        if (catGrabbed || (YA && YA.on) || (offPetting && petNear)) {
          vpInit = true; vpX = x; vpY = y; ctrl.pointerMove(x, y, relT(t));
          offNativeT = simT;
          if (offPetting) offPettingT = simT;
        }
      } else if (lifeMode === 'return') {
        // destination updated; the return handler walks over
      } else if (jd >= 0.5) {
        exitLife();
      }
      if (YA && !YA.on && Math.hypot(x - YA.x, y - YA.y) > 4) tryGrabYarn();
    },
    press: function(side, x, y, t){
      idleT = 0; realX = x; realY = y; offSettling = false; offPtrMoveT = simT;
      if (lifeMode !== 'off') { if (lifeMode !== 'return') exitLife(); var pp = catPos(); if (Math.hypot(x - pp.x, y - pp.y) > 170) return true; }
      vpInit = true; vpX = x; vpY = y;
      return ctrl.press(side, x, y, relT(t));
    },
    scroll: function(dx, dy, t){
      idleT = 0; offSettling = false; offPtrMoveT = simT;
      if (lifeMode !== 'off') { if (lifeMode !== 'return') exitLife(); return false; }
      return ctrl.scroll(dx, dy, relT(t));
    },
    grabH: function(h, dy){
      idleT = 0;
      if (lifeMode !== 'off' && lifeMode !== 'return') exitLife();
      offSettling = false; catGrabbed = true;
      return ctrl.grab({ height: h, dy: dy });
    },
    drop: function(){ catGrabbed = false; offSettling = false; return ctrl.drop(); },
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
