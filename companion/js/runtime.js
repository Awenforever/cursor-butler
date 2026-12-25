// runtime.js — Canvas2D shim + original CatController driver for JadeCursorCompanion (mini original runtime).
// Loaded after engine.js (CatPose/CatRig/CatClips/CatController).
// ctx writes a compact numeric op stream into a preallocated Float32Array (zero per-frame string allocation).
// Opcodes: 1=M x y, 2=L x y, 3=Q cx cy x y, 4=C c1x c1y c2x c2y x y, 5=Z, 6=B,
//          7=F r g b a rule(0=nz,1=eo), 8=K r g b a width cap(0..2) join(0..2)
(function(){
  var W = 400, H = 400;
  var fbuf = new Float32Array(1 << 17);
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
  var state = { fillStyle:'#000', strokeStyle:'#000', lineWidth:1, lineCap:'butt', lineJoin:'miter', miterLimit:10, globalAlpha:1, globalCompositeOperation:'source-over', lineDashOffset:0, font:'10px sans-serif', textAlign:'start', textBaseline:'alphabetic', shadowBlur:0, shadowColor:'transparent', shadowOffsetX:0, shadowOffsetY:0, filter:'none' };
  var ctm = identity();
  var stack = [];
  var curX = 0, curY = 0, hasCur = false, subX = 0, subY = 0, hasSub = false;
  function emitMove(x, y){
    var dx = ctm.a * x + ctm.c * y + ctm.e, dy = ctm.b * x + ctm.d * y + ctm.f;
    fbuf[n++] = 1; fbuf[n++] = dx; fbuf[n++] = dy;
    curX = dx; curY = dy; hasCur = true; subX = dx; subY = dy; hasSub = true;
  }
  function lineToDev(dx, dy){ fbuf[n++] = 2; fbuf[n++] = dx; fbuf[n++] = dy; curX = dx; curY = dy; hasCur = true; }
  function bezToDev(p1x, p1y, p2x, p2y, dx, dy){ fbuf[n++] = 4; fbuf[n++] = p1x; fbuf[n++] = p1y; fbuf[n++] = p2x; fbuf[n++] = p2y; fbuf[n++] = dx; fbuf[n++] = dy; curX = dx; curY = dy; hasCur = true; }
  function arcToCubics(cx, cy, r, a0, a1, ccw){
    var delta;
    var twoPi = Math.PI * 2;
    if (!ccw) {
      if (a1 - a0 >= twoPi) { delta = twoPi; }
      else { while (a1 < a0) a1 += twoPi; delta = a1 - a0; }
    } else {
      if (a0 - a1 >= twoPi) { delta = -twoPi; }
      else { while (a1 > a0) a1 -= twoPi; delta = a1 - a0; }
    }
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
      var c1x = x0 - k * r * sa, c1y = y0 + k * r * ca;
      var c2x = x3 + k * r * sb, c2y = y3 - k * r * cb;
      segs.push([c1x, c1y, c2x, c2y, x3, y3]);
      a = b;
    }
    return { startX: cx + r * Math.cos(a0), startY: cy + r * Math.sin(a0), segs: segs };
  }
  function capCode(s){ return s === 'round' ? 1 : (s === 'square' ? 2 : 0); }
  function joinCode(s){ return s === 'round' ? 1 : (s === 'bevel' ? 2 : 0); }
  var ctx = {
    canvas: { width: W, height: H },
    getTransform: function(){ return { a: ctm.a, b: ctm.b, c: ctm.c, d: ctm.d, e: ctm.e, f: ctm.f }; },
    save: function(){
      stack.push({ s: { fillStyle: state.fillStyle, strokeStyle: state.strokeStyle, lineWidth: state.lineWidth, lineCap: state.lineCap, lineJoin: state.lineJoin, miterLimit: state.miterLimit, globalAlpha: state.globalAlpha, globalCompositeOperation: state.globalCompositeOperation }, m: { a: ctm.a, b: ctm.b, c: ctm.c, d: ctm.d, e: ctm.e, f: ctm.f } });
    },
    restore: function(){
      var st = stack.pop();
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
    beginPath: function(){ fbuf[n++] = 6; hasCur = false; hasSub = false; },
    closePath: function(){ if (hasSub) { fbuf[n++] = 5; curX = subX; curY = subY; hasCur = true; } },
    moveTo: function(x, y){ emitMove(x, y); },
    lineTo: function(x, y){
      lineToDev(ctm.a * x + ctm.c * y + ctm.e, ctm.b * x + ctm.d * y + ctm.f);
    },
    quadraticCurveTo: function(cx, cy, x, y){
      var c1x = ctm.a * cx + ctm.c * cy + ctm.e, c1y = ctm.b * cx + ctm.d * cy + ctm.f;
      var dx = ctm.a * x + ctm.c * y + ctm.e, dy = ctm.b * x + ctm.d * y + ctm.f;
      fbuf[n++] = 3; fbuf[n++] = c1x; fbuf[n++] = c1y; fbuf[n++] = dx; fbuf[n++] = dy; curX = dx; curY = dy; hasCur = true;
    },
    bezierCurveTo: function(c1x, c1y, c2x, c2y, x, y){
      var p1x = ctm.a * c1x + ctm.c * c1y + ctm.e, p1y = ctm.b * c1x + ctm.d * c1y + ctm.f;
      var p2x = ctm.a * c2x + ctm.c * c2y + ctm.e, p2y = ctm.b * c2x + ctm.d * c2y + ctm.f;
      var dx = ctm.a * x + ctm.c * y + ctm.e, dy = ctm.b * x + ctm.d * y + ctm.f;
      bezToDev(p1x, p1y, p2x, p2y, dx, dy);
    },
    arc: function(x, y, r, a0, a1, ccw){
      var res = arcToCubics(x, y, r, a0, a1, !!ccw);
      var sx = res.startX, sy = res.startY;
      if (hasSub && hasCur) { ctx.lineTo(sx, sy); } else { emitMove(sx, sy); }
      for (var i = 0; i < res.segs.length; i++) {
        var g = res.segs[i];
        ctx.bezierCurveTo(g[0], g[1], g[2], g[3], g[4], g[5]);
      }
    },
    fill: function(){
      var c = parseColor(state.fillStyle);
      var a = (c[3] == null ? 1 : c[3]) * state.globalAlpha;
      fbuf[n++] = 7; fbuf[n++] = Math.round(c[0]); fbuf[n++] = Math.round(c[1]); fbuf[n++] = Math.round(c[2]); fbuf[n++] = a; fbuf[n++] = 0;
    },
    stroke: function(){
      var c = parseColor(state.strokeStyle);
      var a = (c[3] == null ? 1 : c[3]) * state.globalAlpha;
      var sc = Math.sqrt(Math.abs(ctm.a * ctm.d - ctm.b * ctm.c)) || 1;
      fbuf[n++] = 8; fbuf[n++] = Math.round(c[0]); fbuf[n++] = Math.round(c[1]); fbuf[n++] = Math.round(c[2]); fbuf[n++] = a; fbuf[n++] = state.lineWidth * sc; fbuf[n++] = capCode(state.lineCap); fbuf[n++] = joinCode(state.lineJoin);
    },
    clearRect: function(){},
    fillRect: function(){},
    rect: function(){},
    clip: function(){},
    setLineDash: function(){},
    getLineDash: function(){ return []; }
  };
  ['fillStyle','strokeStyle','lineWidth','lineCap','lineJoin','miterLimit','globalAlpha','globalCompositeOperation','lineDashOffset','font','textAlign','textBaseline','shadowBlur','shadowColor','shadowOffsetX','shadowOffsetY','filter'].forEach(function(k){
    Object.defineProperty(ctx, k, {
      get: function(){ return state[k]; },
      set: function(v){ state[k] = v; }
    });
  });

  var ctrl = null, events = [];
  function init(opt){
    opt = opt || {};
    W = opt.w || 400; H = opt.h || 400;
    ctx.canvas.width = W; ctx.canvas.height = H;
    ctrl = CatController.create({ x: opt.x != null ? opt.x : W * 0.5, y: opt.y != null ? opt.y : H * 0.62, scale: opt.scale || 1.45, reducedMotion: false });
    ctrl.setBounds(opt.bw || W, opt.bh || H);
    if (opt.scale) ctrl.setScale(opt.scale);
    events = [];
    ctrl.on('state', function(e){ events.push('state:' + e.state); if (events.length > 80) events.shift(); });
    ctrl.on('hit', function(e){ events.push('hit:' + e.side); if (events.length > 80) events.shift(); });
    ctrl.on('meow', function(e){ events.push('meow:' + e.loud); if (events.length > 80) events.shift(); });
    return 'init-ok';
  }
  function resize(w, h, scale){
    W = w; H = h;
    ctx.canvas.width = W; ctx.canvas.height = H;
    if (ctrl && scale > 0) ctrl.setScale(scale);
    return 'ok';
  }
  function next(dt, draw){
    var fr = ctrl.update(dt);
    if (draw === false) return 'skip';
    var ox = Math.round(fr.x - W * 0.5);
    var oy = Math.round(fr.y - H * 0.66);
    n = 0;
    CatRig.draw(ctx, fr.pose, { x: fr.x - ox, y: fr.y - oy, scale: fr.scale, view: [0, 0, W, H] });
    var hs = fr.hotspot || { x: 0, y: 0 };
    return fr.state + '|' + Math.round(fr.x) + '|' + Math.round(fr.y) + '|' + Math.round(fr.scale * 1000) / 1000 + '|' + Math.round((hs.x || 0)) + '|' + Math.round((hs.y || 0)) + '|' + ox + '|' + oy + '|' + W + '|' + H + '|' + n;
  }
  function pollEvents(){ var s = events.join(','); events.length = 0; return s; }
  globalThis.__rt = {
    f32buf: fbuf.buffer,
    init: init, resize: resize, next: next,
    move: function(x, y, t){ return ctrl.pointerMove(x, y, t); },
    press: function(side, x, y, t){ return ctrl.press(side, x, y, t); },
    scroll: function(dx, dy, t){ return ctrl.scroll(dx, dy, t); },
    grabH: function(h, dy){ return ctrl.grab({ height: h, dy: dy }); },
    drop: function(){ return ctrl.drop(); },
    meow: function(l){ return ctrl.meow(l); },
    trigger: function(nm){ return ctrl.trigger(nm); },
    state: function(){ return ctrl ? ctrl.state : ''; },
    events: pollEvents,
    size: function(){ return [W, H]; }
  };
})();
