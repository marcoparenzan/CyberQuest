// Data-driven scene renderer. It knows nothing about any story: it draws the SceneSnapshot the engine computes
// (background, sprites, player, effects). Logical resolution 960x600 (16:10); the canvas is scaled by CSS.

export const W = 960;
export const H = 600;

/** Loads images once and measures the content box of each (ignores the transparent margin/halo of sprites). */
export class ImageCache {
    constructor(baseUrl) { this.baseUrl = baseUrl.replace(/\/+$/, ''); this.items = new Map(); }

    get(path) {
        let e = this.items.get(path);
        if (!e) {
            e = { img: new Image(), ready: false, failed: false, box: null };
            e.img.onload = () => { e.box = ImageCache.contentBox(e.img); e.ready = true; };
            e.img.onerror = () => { e.failed = true; };
            e.img.src = `${this.baseUrl}/${path.replace(/^\/+/, '')}`;
            this.items.set(path, e);
        }
        return e;
    }

    static contentBox(img) {
        const c = document.createElement('canvas');
        c.width = img.naturalWidth; c.height = img.naturalHeight;
        const g = c.getContext('2d', { willReadFrequently: true });
        g.drawImage(img, 0, 0);
        const { data, width, height } = g.getImageData(0, 0, c.width, c.height);
        let x0 = width, y0 = height, x1 = 0, y1 = 0;
        for (let y = 0; y < height; y += 2) for (let x = 0; x < width; x += 2) {
            if (data[(y * width + x) * 4 + 3] > 140) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
        }
        return x1 > x0 ? { x: x0, y: y0, w: x1 - x0, h: y1 - y0 } : { x: 0, y: 0, w: width, h: height };
    }
}

/** Base class of procedural effects drawn over the scene. */
export class Effect {
    constructor(def) { this.def = def; this.p = def.parameters ?? {}; this.region = def.region; }

    num(name, fallback) { const v = this.p[name] ?? this.p[name.toLowerCase()]; return v ?? fallback; }

    /** Region in canvas pixels (the whole scene when none was declared). */
    rect() {
        const r = this.region;
        return r ? { x: W * r[0] / 100, y: H * r[1] / 100, w: W * r[2] / 100, h: H * r[3] / 100 } : { x: 0, y: 0, w: W, h: H };
    }

    draw(_g, _t) { }
}

export class RainEffect extends Effect {
    draw(g, t) {
        const { x, y, w, h } = this.rect();
        const n = this.num('density', 90), alpha = this.num('alpha', 0.35);
        g.save(); g.beginPath(); g.rect(x, y, w, h); g.clip();
        g.fillStyle = `rgba(170,205,255,${alpha})`;
        for (let i = 0; i < n; i++) {
            const px = x + (i * 157 + t * 0.12) % w, py = y + (i * 271 + t * 1.1) % h;
            g.fillRect(px | 0, py | 0, 2, 11);
        }
        g.restore();
    }
}

export class PulseEffect extends Effect {
    draw(g, t) {
        const { x, y, w, h } = this.rect();
        const base = this.num('alpha', 0.06), speed = this.num('speed', 350);
        const color = this.def.color ?? '255,255,255';
        g.fillStyle = `rgba(${color},${Math.max(0, base * (0.5 + 0.5 * Math.sin(t / speed)))})`;
        g.fillRect(x, y, w, h);
    }
}

/** Effect name -> class. Add an entry to teach the renderer a new effect (story: Room.Effect("name")). */
export const EFFECTS = { rain: RainEffect, windowrain: RainEffect, pulse: PulseEffect };

/** Draws a scene snapshot in a canvas and animates it. */
export class SceneRenderer {
    constructor(canvas, assetBase, cache = new ImageCache(assetBase)) {
        this.canvas = canvas;
        canvas.width = W; canvas.height = H;
        this.ctx = canvas.getContext('2d');
        this.ctx.imageSmoothingEnabled = true;
        this.ctx.imageSmoothingQuality = 'high';
        this.cache = cache;
        this.scene = null; this.room = null; this.effects = [];
        this.fade = 1; this.running = false;
        this._frame = this._frame.bind(this);
    }

    setScene(scene) {
        if (this.room !== null && scene.room !== this.room) this.fade = 0;
        this.room = scene.room;
        this.scene = scene;
        this.effects = (scene.effects ?? []).map(d => {
            const C = EFFECTS[d.name.toLowerCase()];
            return C ? new C(d) : null;
        }).filter(Boolean);
        this._preload(scene);
    }

    _preload(s) {
        if (s.background) this.cache.get(s.background);
        s.sprites?.forEach(x => this.cache.get(x.image));
        if (s.player) this.cache.get(s.player.image);
    }

    start() { if (!this.running) { this.running = true; requestAnimationFrame(this._frame); } }
    stop() { this.running = false; }

    /** Draws one frame at time t (ms). Also used by tests/screenshots. */
    paint(t) {
        const g = this.ctx, s = this.scene;
        g.fillStyle = '#05050a'; g.fillRect(0, 0, W, H);
        if (!s) return;
        if (s.background) {
            const bg = this.cache.get(s.background);
            if (bg.ready) g.drawImage(bg.img, 0, 0, W, H);
        }
        s.sprites?.forEach(x => this._sprite(x.image, x.x, x.y, x.height, x.alpha, x.flip, Math.sin(t / 700) * x.bob));
        if (s.player) this._sprite(s.player.image, s.player.x, s.player.y, s.player.height, 1, false, Math.sin(t / 700) * 1.5);
        this.effects.forEach(e => e.draw(g, t));
        this._scanlines(t);
        if (this.fade < 1) {
            this.fade = Math.min(1, this.fade + 0.06);
            g.fillStyle = `rgba(0,0,0,${1 - this.fade})`; g.fillRect(0, 0, W, H);
        }
    }

    /** Sprite anchored bottom-centre: x centre %, y base %, h height % of the scene. */
    _sprite(path, x, y, h, alpha = 1, flip = false, bob = 0) {
        const e = this.cache.get(path);
        if (!e.ready) return;
        const b = e.box, g = this.ctx;
        const dh = H * h / 100, dw = dh * b.w / b.h;
        const cx = W * x / 100, by = H * y / 100 + bob;
        g.save(); g.globalAlpha = alpha;
        if (flip) { g.translate(cx, 0); g.scale(-1, 1); g.translate(-cx, 0); }
        g.drawImage(e.img, b.x, b.y, b.w, b.h, cx - dw / 2, by - dh, dw, dh);
        g.restore();
    }

    _scanlines(t) {
        const g = this.ctx;
        g.fillStyle = 'rgba(0,0,0,.10)';
        for (let y = 0; y < H; y += 3) g.fillRect(0, y, W, 1);
        g.fillStyle = `rgba(255,255,255,${0.015 + Math.random() * 0.01})`;
        g.fillRect(0, (t / 30) % H, W, 6);
    }

    _frame(t) {
        if (!this.running) return;
        this.paint(t);
        requestAnimationFrame(this._frame);
    }
}

/**
 * Draws an indexed frame the way a VGA/EGA card shows it: one palette index per pixel plus a palette (the engine's
 * Screen9 card computed both). Rotating a range of palette entries animates the picture without touching a pixel
 * (palette cycling): that is how the rain falls in the VGA look.
 */
export class IndexedRenderer {
    constructor(canvas) {
        this.canvas = canvas;
        canvas.width = W; canvas.height = H;
        this.ctx = canvas.getContext('2d');
        this.ctx.imageSmoothingEnabled = false;                    // crisp, integer-looking pixels
        this.off = document.createElement('canvas');
        this.offCtx = this.off.getContext('2d');
        this.frame = null; this.timer = null; this.room = null; this.fade = 1;
    }

    /** frame: { width, height, indices, palette (rgb triplets), cycleStart, cycleLength, cycleMs }; byte arrays as Uint8Array or base64. */
    setFrame(frame, room) {
        this.stop();
        // Blazor hands byte[] members over as Uint8Array; accept base64 text too (other hosts)
        const bytes = v => typeof v === 'string' ? Uint8Array.from(atob(v), c => c.charCodeAt(0)) : new Uint8Array(v);
        this.w = frame.width; this.h = frame.height;
        this.indices = bytes(frame.indices);
        this.palette = bytes(frame.palette);
        this.cycle = { start: frame.cycleStart, length: frame.cycleLength, ms: frame.cycleMs };
        this.off.width = this.w; this.off.height = this.h;
        this.image = this.offCtx.createImageData(this.w, this.h);
        if (this.room !== null && room !== this.room) this.fade = 0;      // dissolve between rooms, not between turns
        this.room = room;
        this.paint();
        if (this.fade < 1) this._fadeIn();
        if (this.cycle.start >= 0 && this.cycle.length > 1 && this.cycle.ms > 0) this.timer = setInterval(() => this.rotate(), this.cycle.ms);
    }

    /** Palette cycling: entry i takes the colour of entry i+1 inside the cycle range. */
    rotate() {
        const { start, length } = this.cycle, p = this.palette;
        const first = p.slice(start * 3, start * 3 + 3);
        p.copyWithin(start * 3, (start + 1) * 3, (start + length) * 3);
        p.set(first, (start + length - 1) * 3);
        this.paint();
    }

    paint() {
        const d = this.image.data, p = this.palette, ix = this.indices;
        for (let i = 0, o = 0; i < ix.length; i++, o += 4) {
            const c = ix[i] * 3;
            d[o] = p[c]; d[o + 1] = p[c + 1]; d[o + 2] = p[c + 2]; d[o + 3] = 255;
        }
        this.offCtx.putImageData(this.image, 0, 0);
        this.ctx.drawImage(this.off, 0, 0, W, H);
        if (this.fade < 1) { this.ctx.fillStyle = `rgba(0,0,0,${1 - this.fade})`; this.ctx.fillRect(0, 0, W, H); }
    }

    // a timer, not requestAnimationFrame: a hidden tab must not freeze the picture half way through a fade
    _fadeIn() {
        clearInterval(this.fadeTimer);
        this.fadeTimer = setInterval(() => {
            this.fade = Math.min(1, this.fade + 0.15); this.paint();
            if (this.fade >= 1) clearInterval(this.fadeTimer);
        }, 30);
    }

    stop() { if (this.timer) { clearInterval(this.timer); this.timer = null; } clearInterval(this.fadeTimer); this.fade = 1; }
}
