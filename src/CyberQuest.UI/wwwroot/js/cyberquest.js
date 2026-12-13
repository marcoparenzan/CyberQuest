import { SceneRenderer, IndexedRenderer } from './renderer.js';

/**
 * The object Blazor holds for one canvas. Two ways to draw into it: setScene() (HD: a scene snapshot drawn from the
 * story's images) and setFrame() (retro: an indexed VGA/EGA frame computed by the server). Switching is automatic.
 */
export class GameCanvas {
    constructor(canvas, assetBase) {
        this.hd = new SceneRenderer(canvas, assetBase);
        this.retro = new IndexedRenderer(canvas);
        this.mode = 'hd';
        this.hd.start();
    }

    setScene(scene) {
        if (this.mode !== 'hd') { this.retro.stop(); this.mode = 'hd'; this.hd.start(); }
        this.hd.setScene(scene);
    }

    setFrame(frame, room) {
        if (this.mode !== 'retro') { this.hd.stop(); this.mode = 'retro'; }
        this.retro.setFrame(frame, room);
    }

    dispose() { this.hd.stop(); this.retro.stop(); }
}

export function createCanvas(canvas, assetBase) { return new GameCanvas(canvas, assetBase); }

export function scrollToBottom(el) { if (el) el.scrollTop = el.scrollHeight; }

export function focus(el) { el?.focus(); }
