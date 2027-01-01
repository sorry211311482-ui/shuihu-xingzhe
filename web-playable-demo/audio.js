/**
 * Pure Web Audio API procedural sound synthesizer for Kuaihuolin 3D Playable Demo.
 * Zero external files, zero CDN dependencies. Unlocks cleanly on first user gesture.
 */

export class CombatAudio {
  constructor() {
    this.ctx = null;
    this.master = null;
    this.noiseBuf = null;
    this.muted = false;
  }

  unlock() {
    if (this.ctx) {
      if (this.ctx.state === 'suspended') {
        this.ctx.resume().catch(() => {});
      }
      return;
    }
    const AudioCtx = window.AudioContext || window.webkitAudioContext;
    if (!AudioCtx) return;
    try {
      this.ctx = new AudioCtx();
      this.master = this.ctx.createGain();
      this.master.gain.value = this.muted ? 0 : 0.72;
      this.master.connect(this.ctx.destination);
      this.noiseBuf = this._createNoiseBuffer(1.2);
    } catch {
      this.ctx = null;
    }
  }

  setMuted(flag) {
    this.muted = Boolean(flag);
    if (this.master && this.ctx) {
      this.master.gain.setTargetAtTime(this.muted ? 0 : 0.72, this.ctx.currentTime, 0.015);
    }
  }

  _ready() {
    if (this.muted || !this.ctx || !this.master) return false;
    if (this.ctx.state === 'suspended') {
      this.ctx.resume().catch(() => {});
    }
    return this.ctx.state === 'running';
  }

  _createNoiseBuffer(seconds) {
    const sr = this.ctx.sampleRate;
    const len = Math.floor(sr * seconds);
    const buf = this.ctx.createBuffer(1, len, sr);
    const data = buf.getChannelData(0);
    for (let i = 0; i < len; i++) {
      data[i] = Math.random() * 2 - 1;
    }
    return buf;
  }

  _noiseBurst(startOffset, duration, filterType, freqStart, freqEnd, q, gainPeak) {
    const now = this.ctx.currentTime + startOffset;
    const src = this.ctx.createBufferSource();
    src.buffer = this.noiseBuf;
    const filter = this.ctx.createBiquadFilter();
    filter.type = filterType;
    filter.Q.value = q;
    filter.frequency.setValueAtTime(freqStart, now);
    if (freqEnd !== freqStart) {
      filter.frequency.exponentialRampToValueAtTime(Math.max(40, freqEnd), now + duration);
    }
    const g = this.ctx.createGain();
    g.gain.setValueAtTime(0.0001, now);
    g.gain.linearRampToValueAtTime(gainPeak, now + 0.006);
    g.gain.exponentialRampToValueAtTime(0.0001, now + duration);

    src.connect(filter);
    filter.connect(g);
    g.connect(this.master);
    src.start(now);
    src.stop(now + duration + 0.02);
  }

  _tone(startOffset, duration, type, freqStart, freqEnd, gainPeak) {
    const now = this.ctx.currentTime + startOffset;
    const osc = this.ctx.createOscillator();
    osc.type = type;
    osc.frequency.setValueAtTime(freqStart, now);
    if (freqEnd !== freqStart) {
      osc.frequency.exponentialRampToValueAtTime(Math.max(24, freqEnd), now + duration);
    }
    const g = this.ctx.createGain();
    g.gain.setValueAtTime(0.0001, now);
    g.gain.linearRampToValueAtTime(gainPeak, now + 0.008);
    g.gain.exponentialRampToValueAtTime(0.0001, now + duration);
    osc.connect(g);
    g.connect(this.master);
    osc.start(now);
    osc.stop(now + duration + 0.02);
  }

  /** Punch / martial impact */
  playHit(heavy = false) {
    if (!this._ready()) return;
    if (heavy) {
      this._tone(0, 0.22, 'sine', 128, 36, 0.65);
      this._tone(0, 0.14, 'triangle', 220, 62, 0.34);
      this._noiseBurst(0, 0.15, 'bandpass', 950, 260, 1.4, 0.42);
    } else {
      this._tone(0, 0.13, 'sine', 155, 52, 0.42);
      this._noiseBurst(0, 0.09, 'bandpass', 1400, 420, 1.6, 0.28);
    }
  }

  /** Crisp Sekiro-like metallic parry clang ("叮铛!") */
  playParry() {
    if (!this._ready()) return;
    this._tone(0, 0.34, 'triangle', 1540, 1460, 0.36);
    this._tone(0, 0.28, 'sine', 2380, 2260, 0.26);
    this._tone(0.015, 0.24, 'sine', 3420, 3180, 0.18);
    this._tone(0, 0.10, 'sine', 190, 75, 0.32);
    this._noiseBurst(0, 0.06, 'highpass', 2600, 1800, 1.0, 0.24);
  }

  /** Normal guard thud */
  playBlock() {
    if (!this._ready()) return;
    this._tone(0, 0.14, 'triangle', 180, 72, 0.35);
    this._noiseBurst(0, 0.08, 'bandpass', 620, 260, 2.0, 0.26);
  }

  /** Unblockable warning: bamboo xiao swell + double sharp wooden clapper (竹箫 + 梆子急敲) */
  playDanger() {
    if (!this._ready()) return;
    // Wooden clapper (梆子) sharp double crack
    for (const dt of [0, 0.095]) {
      this._tone(dt, 0.055, 'square', 1420, 920, 0.22);
      this._noiseBurst(dt, 0.05, 'bandpass', 2100, 1500, 4.2, 0.45);
    }
    // Breathy bamboo xiao (竹箫) tense high slide
    this._tone(0.02, 0.42, 'sine', 587, 659, 0.18);
    this._tone(0.02, 0.42, 'triangle', 1174, 1318, 0.06);
    this._noiseBurst(0.02, 0.36, 'bandpass', 1400, 1750, 5.5, 0.12);
  }

  /** Ceramic wine vat shatter + splashing amber wine */
  playVatBreak() {
    if (!this._ready()) return;
    this._tone(0, 0.18, 'sine', 140, 44, 0.46);
    this._noiseBurst(0, 0.34, 'highpass', 1650, 900, 1.2, 0.42);
    // Ceramic shards clinking
    const freqs = [1380, 1890, 2410, 2960, 1620];
    freqs.forEach((f, idx) => {
      this._tone(0.02 + idx * 0.035, 0.12, 'triangle', f, f * 0.88, 0.12);
    });
    // Wine splash whoosh
    this._noiseBurst(0.06, 0.46, 'bandpass', 720, 260, 1.5, 0.32);
  }

  /** Gourd drinking gulps */
  playDrink() {
    if (!this._ready()) return;
    this._tone(0.02, 0.12, 'sine', 210, 355, 0.28);
    this._tone(0.18, 0.13, 'sine', 235, 395, 0.28);
    this._noiseBurst(0.0, 0.28, 'bandpass', 520, 340, 2.2, 0.09);
  }

  /** Feint-drunk counter ("借力识破!") */
  playFeintCounter() {
    if (!this._ready()) return;
    this._noiseBurst(0, 0.14, 'bandpass', 900, 2400, 1.6, 0.30);
    this._tone(0, 0.38, 'triangle', 880, 1320, 0.32);
    this._tone(0.03, 0.36, 'sine', 1760, 2200, 0.20);
    this._tone(0, 0.18, 'sine', 160, 58, 0.48);
  }

  /** Signature double heart-kick ("玉环步 · 鸳鸯脚!") */
  playYuanyang() {
    if (!this._ready()) return;
    // Low sweeping cloth slide
    this._noiseBurst(0, 0.18, 'bandpass', 620, 1650, 1.8, 0.28);
    // First kick impact
    this._tone(0.12, 0.18, 'sine', 160, 46, 0.56);
    this._noiseBurst(0.12, 0.12, 'bandpass', 1100, 340, 1.4, 0.38);
    // Second devastating heart-kick boom
    this._tone(0.28, 0.34, 'sine', 135, 30, 0.78);
    this._tone(0.28, 0.24, 'triangle', 260, 54, 0.42);
    this._noiseBurst(0.28, 0.22, 'bandpass', 1200, 220, 1.2, 0.52);
  }

  /** Pillar crash stun */
  playPillarCrash() {
    if (!this._ready()) return;
    this._tone(0, 0.38, 'sine', 92, 28, 0.75);
    this._tone(0, 0.22, 'sawtooth', 140, 46, 0.22);
    this._noiseBurst(0, 0.26, 'lowpass', 580, 140, 1.4, 0.50);
    this._tone(0.08, 0.45, 'sine', 980, 620, 0.14);
  }

  /** Dodge / throw cloth swoosh */
  playWhoosh() {
    if (!this._ready()) return;
    this._noiseBurst(0, 0.14, 'bandpass', 920, 320, 1.8, 0.22);
  }

  /** Drunk 100 hiccup */
  playHiccup() {
    if (!this._ready()) return;
    this._tone(0, 0.09, 'sine', 290, 540, 0.26);
    this._tone(0.16, 0.08, 'sine', 260, 490, 0.18);
  }

  /** Tavern crowd short hype cheer on parry / feint counter / Yuanyang */
  playCrowdHype() {
    if (!this._ready()) return;
    this._noiseBurst(0.02, 0.42, 'bandpass', 720, 1180, 1.8, 0.16);
    this._tone(0.04, 0.14, 'triangle', 420, 560, 0.08);
  }

  /** Tavern crowd cheer on victory */
  playCrowdCheer() {
    if (!this._ready()) return;
    this._noiseBurst(0.05, 1.15, 'bandpass', 620, 1180, 1.4, 0.34);
    this._noiseBurst(0.12, 1.05, 'bandpass', 1350, 900, 2.2, 0.18);
    // Celebratory clappers & gong swell
    this._tone(0.0, 0.95, 'sine', 196, 188, 0.30);
    this._tone(0.0, 0.75, 'triangle', 392, 386, 0.18);
    this._tone(0.16, 0.06, 'square', 1320, 980, 0.18);
    this._tone(0.32, 0.06, 'square', 1480, 1080, 0.18);
  }
}
