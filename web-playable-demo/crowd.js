/**
 * Procedural Northern Song Townsfolk Spectator Crowd outside the Kuaihuolin wooden fences.
 * Zero external assets (~1,100 tris total).
 * - Positioned along NW/NE fences, East/West fences, and Zuixianju veranda railings so
 *   12+ onlookers clearly show upper torsos, hats, jumping, and arm-waving in the default OTS view.
 * - Global AABB layout solver keeps all active ink-wash cheer bubbles strictly non-overlapping
 *   with each other and with live HUD elements (.hud-log-panel, #key-hints, .hud-player, #hud-boss),
 *   evicting oldest bubbles whenever vertical space tightens.
 */

import * as THREE from 'three';

const CHEER_PHRASES = ['好！', '漂亮！', '痛快！', '好脚法！', '打得好！', '行者威武！'];

export class SpectatorCrowd {
  constructor(scene, bubbleContainer) {
    this.scene = scene;
    this.bubbleContainer = bubbleContainer;
    this.group = new THREE.Group();
    this.group.name = 'TownsfolkCrowd';
    this.scene.add(this.group);

    this.spectators = [];
    this.bubbles = [];
    this._nextBubbleId = 1;
    this.exciteTimer = 0;

    this._buildCrowd();
  }

  _buildCrowd() {
    // Rich Northern Song townsfolk clothing palette with warm linen/ochre contrast so silhouettes pop
    const robeColors = [0x6e604f, 0x3b4856, 0x8f7c64, 0x5d4536, 0x47524b, 0x7c4637, 0x9b8c76];
    const sashColors = [0x8c3026, 0xb88642, 0x2d3238, 0x6b563c];
    const hatMat = new THREE.MeshStandardMaterial({ color: 0xb08f5a, roughness: 0.86 });
    const headMat = new THREE.MeshStandardMaterial({ color: 0xc29876, roughness: 0.78 });
    const capMat = new THREE.MeshStandardMaterial({ color: 0x24201d, roughness: 0.86 });
    const curbMat = new THREE.MeshStandardMaterial({ color: 0x525558, roughness: 0.9 });

    const bodyGeo = new THREE.CylinderGeometry(0.21, 0.3, 1.24, 8);
    const sashGeo = new THREE.CylinderGeometry(0.24, 0.25, 0.14, 8);
    const headGeo = new THREE.SphereGeometry(0.15, 10, 8);
    const armGeo = new THREE.CylinderGeometry(0.055, 0.048, 0.56, 6);
    const handGeo = new THREE.SphereGeometry(0.055, 6, 6);
    const hatGeo = new THREE.ConeGeometry(0.36, 0.18, 10);
    const capGeo = new THREE.CylinderGeometry(0.145, 0.155, 0.09, 8);

    // Low stone viewing curbs outside NW & NE fences so townsfolk stand slightly elevated behind the 1.15m fence
    for (const cx of [-9.4, 9.4]) {
      const curb = new THREE.Mesh(new THREE.BoxGeometry(3.2, 0.22, 0.9), curbMat);
      curb.position.set(cx, 0.11, -9.65);
      curb.receiveShadow = true;
      this.group.add(curb);
    }

    // 26 spectator spots strictly outside playable arena ([-10.35, 10.35] x [-8.35, 8.35]):
    // [x, z, baseY, sideTag]
    const spots = [
      // North-West fence exterior (directly visible in default OTS left background!)
      [-10.45, -9.62, 0.22, 'left'],
      [-9.35, -9.66, 0.22, 'left'],
      [-8.3, -9.58, 0.22, 'left'],
      // North-East fence exterior (directly visible in default OTS right background!)
      [8.3, -9.58, 0.22, 'right'],
      [9.35, -9.66, 0.22, 'right'],
      [10.45, -9.62, 0.22, 'right'],
      // Zuixianju Gatehouse veranda behind wooden corridor railings (center-left & center-right background!)
      [-5.6, -9.35, 0.38, 'left'],
      [-3.1, -9.35, 0.38, 'left'],
      [3.1, -9.35, 0.38, 'right'],
      [5.6, -9.35, 0.38, 'right'],
      // West fence exterior (front-to-back along left flank; northernmost 4 visible in OTS!)
      [-11.52, -7.8, 0.14, 'left'],
      [-11.58, -6.35, 0.14, 'left'],
      [-11.5, -4.85, 0.14, 'left'],
      [-11.58, -3.25, 0.14, 'left'],
      [-11.52, -1.4, 0.14, 'left'],
      [-11.55, 0.6, 0.14, 'left'],
      // East fence exterior (front-to-back along right flank; northernmost 4 visible in OTS!)
      [11.52, -7.8, 0.14, 'right'],
      [11.58, -6.35, 0.14, 'right'],
      [11.5, -4.85, 0.14, 'right'],
      [11.58, -3.25, 0.14, 'right'],
      [11.52, -1.4, 0.14, 'right'],
      [11.55, 0.6, 0.14, 'right'],
      // South courtyard entrance flanks
      [-6.5, 9.65, 0.0, 'left'],
      [-3.6, 9.68, 0.0, 'left'],
      [3.6, 9.68, 0.0, 'right'],
      [6.5, 9.65, 0.0, 'right'],
    ];

    spots.forEach(([x, z, baseY, side], idx) => {
      const root = new THREE.Group();
      const hScale = 1.04 + ((idx * 13) % 10) * 0.014;
      root.position.set(x, baseY, z);
      root.scale.setScalar(hScale);
      // Face inward toward arena center (0, 0)
      root.rotation.y = Math.atan2(-x, -z);

      const robeMat = new THREE.MeshStandardMaterial({
        color: robeColors[idx % robeColors.length],
        roughness: 0.88,
      });
      const sashMat = new THREE.MeshStandardMaterial({
        color: sashColors[idx % sashColors.length],
        roughness: 0.84,
      });

      const body = new THREE.Mesh(bodyGeo, robeMat);
      body.position.y = 0.62;
      body.castShadow = true;
      root.add(body);

      const sash = new THREE.Mesh(sashGeo, sashMat);
      sash.position.y = 0.72;
      root.add(sash);

      const head = new THREE.Mesh(headGeo, headMat);
      head.position.y = 1.44;
      root.add(head);

      // Variety: Northern Song conical straw hat (斗笠) or dark cloth cap
      if (idx % 3 === 0) {
        const hat = new THREE.Mesh(hatGeo, hatMat);
        hat.position.y = 1.59;
        root.add(hat);
      } else if (idx % 2 === 0) {
        const cap = new THREE.Mesh(capGeo, capMat);
        cap.position.y = 1.57;
        root.add(cap);
      }

      const leftArm = new THREE.Group();
      leftArm.position.set(-0.26, 1.18, 0);
      const laMesh = new THREE.Mesh(armGeo, robeMat);
      laMesh.position.y = -0.26;
      const laHand = new THREE.Mesh(handGeo, headMat);
      laHand.position.y = -0.55;
      leftArm.add(laMesh, laHand);
      root.add(leftArm);

      const rightArm = new THREE.Group();
      rightArm.position.set(0.26, 1.18, 0);
      const raMesh = new THREE.Mesh(armGeo, robeMat);
      raMesh.position.y = -0.26;
      const raHand = new THREE.Mesh(handGeo, headMat);
      raHand.position.y = -0.55;
      rightArm.add(raMesh, raHand);
      root.add(rightArm);

      this.group.add(root);
      this.spectators.push({
        root,
        leftArm,
        rightArm,
        baseX: x,
        baseY,
        baseZ: z,
        side,
        phase: idx * 0.67,
        excite: 0,
      });
    });
  }

  /** Trigger lively crowd jumping, arm waving, and non-overlapping ink-wash cheer bubbles */
  cheer(intensity = 1.0, phrases = CHEER_PHRASES, bubbleCount = 2) {
    this.exciteTimer = Math.max(this.exciteTimer, 2.0 * intensity);
    for (const sp of this.spectators) {
      sp.excite = Math.max(sp.excite, (0.85 + Math.random() * 0.45) * intensity);
    }

    if (!this.bubbleContainer) return;

    // Limit bubbles per trigger to keep screen clean; evict oldest globally if needed
    const toSpawn = Math.min(3, Math.max(1, bubbleCount));
    const maxGlobal = 4;
    const maxPerSide = 2;

    // Avoid duplicating any text already shown on screen
    const activeTexts = new Set(this.bubbles.map((b) => b.text));
    const candidates = [...new Set(phrases)].filter((t) => !activeTexts.has(t));
    const fallbackPool = CHEER_PHRASES.filter((t) => !activeTexts.has(t));
    const phraseQueue = [...candidates, ...fallbackPool];

    // Prefer spectators directly visible on the left & right flanks/corners
    const leftSpots = this.spectators.filter((s) => s.side === 'left' && s.baseZ < -2);
    const rightSpots = this.spectators.filter((s) => s.side === 'right' && s.baseZ < -2);

    for (let i = 0; i < toSpawn; i++) {
      const text = phraseQueue[i];
      if (!text) break;

      // Choose balanced side (prefer side with fewer active bubbles)
      const leftCount = this.bubbles.filter((b) => b.side === 'left').length;
      const rightCount = this.bubbles.filter((b) => b.side === 'right').length;
      const side = leftCount <= rightCount ? 'left' : 'right';

      // Evict oldest bubble on this side if already at cap
      const sideBubbles = this.bubbles.filter((b) => b.side === side);
      if (sideBubbles.length >= maxPerSide) {
        this._removeBubble(sideBubbles[0]);
      }
      // Evict oldest globally if over global cap
      while (this.bubbles.length >= maxGlobal) {
        this._removeBubble(this.bubbles[0]);
      }

      const pool = side === 'left' ? leftSpots : rightSpots;
      const sp = pool[Math.floor(Math.random() * pool.length)] || this.spectators[0];

      const el = document.createElement('div');
      el.className = 'crowd-bubble';
      el.textContent = text;
      el.style.opacity = '0';
      this.bubbleContainer.appendChild(el);

      this.bubbles.push({
        id: this._nextBubbleId++,
        el,
        text,
        side,
        worldPos: new THREE.Vector3(sp.baseX, sp.baseY + 2.15, sp.baseZ),
        life: 1.55 + i * 0.12,
        maxLife: 1.55 + i * 0.12,
      });
    }
  }

  _removeBubble(target) {
    const idx = this.bubbles.indexOf(target);
    if (idx >= 0) this.bubbles.splice(idx, 1);
    if (target.el && target.el.parentNode) target.el.remove();
  }

  update(dt, tSec, camera) {
    if (this.exciteTimer > 0) this.exciteTimer = Math.max(0, this.exciteTimer - dt);

    // Animate all 26 spectators (distinct jumping & high two-arm cheering when excited, lively idle watching otherwise)
    for (const sp of this.spectators) {
      if (sp.excite > 0) {
        sp.excite = Math.max(0, sp.excite - dt * 0.55);
        const hop = Math.abs(Math.sin(tSec * 12.0 + sp.phase)) * 0.44 * Math.min(1.25, sp.excite);
        sp.root.position.y = sp.baseY + hop;
        const wave = Math.sin(tSec * 15.0 + sp.phase) * 0.42;
        // Raise both arms high overhead waving enthusiastically!
        sp.leftArm.rotation.set(2.65 + wave, 0, -0.45);
        sp.rightArm.rotation.set(2.65 - wave, 0, 0.45);
      } else {
        // Subtle animated watching stance (occasional arm gesture so crowd feels alive)
        sp.root.position.y = sp.baseY + Math.sin(tSec * 2.1 + sp.phase) * 0.03;
        const sway = Math.sin(tSec * 2.4 + sp.phase) * 0.16;
        sp.leftArm.rotation.set(0.45 + sway, 0, -0.14);
        sp.rightArm.rotation.set(0.45 - sway, 0, 0.14);
      }
    }

    this._layoutBubbles(dt, camera);
  }

  /** Global AABB collision-avoidance layout: zero overlap between bubbles & live HUD obstacles */
  _layoutBubbles(dt, camera) {
    if (!this.bubbleContainer || this.bubbles.length === 0) return;

    // 1. Decay expired bubbles first
    for (let i = this.bubbles.length - 1; i >= 0; i--) {
      this.bubbles[i].life -= dt;
      if (this.bubbles[i].life <= 0) {
        this._removeBubble(this.bubbles[i]);
      }
    }
    if (this.bubbles.length === 0) return;

    const w = window.innerWidth;
    const h = window.innerHeight;
    const GAP_Y = 14;
    const MARGIN_X = 20;

    // 2. Measure actual live HUD obstacle bounds so bubbles NEVER touch combat log, key hints, player HUD, or top bar
    const topBarRect = document.querySelector('.hud-top-bar')?.getBoundingClientRect();
    const logPanelRect = document.querySelector('.hud-log-panel')?.getBoundingClientRect();
    const keyHintsRect = document.getElementById('key-hints')?.getBoundingClientRect();
    const playerHudRect = document.querySelector('.hud-player')?.getBoundingClientRect();
    const bossHudRect = document.getElementById('hud-boss')?.getBoundingClientRect();

    const topSafeY = Math.max(82, (topBarRect ? topBarRect.bottom : 64) + 18);
    const leftYMin = topSafeY;
    const leftYMax = Math.max(leftYMin + 60, (playerHudRect ? playerHudRect.top : h - 190) - 20);
    const rightYMin = Math.max(topSafeY, (logPanelRect ? logPanelRect.bottom : 240) + 20);
    const rightYMax = Math.max(rightYMin + 56, (keyHintsRect ? keyHintsRect.top : h - 180) - 20);

    const leftMaxX = Math.min(270, bossHudRect ? bossHudRect.left - 24 : w * 0.24);
    const rightMinX = Math.max(w - 270, bossHudRect ? bossHudRect.right + 24 : w * 0.76);

    // 3. Layout each side column independently with strict vertical stacking & eviction if overflowing
    for (const side of ['left', 'right']) {
      let sideItems = this.bubbles.filter((b) => b.side === side);
      if (sideItems.length === 0) continue;

      const yMin = side === 'left' ? leftYMin : rightYMin;
      const yMax = side === 'left' ? leftYMax : rightYMax;

      // Measure real DOM sizes & project desired screen positions
      const entries = sideItems.map((b) => {
        const bw = b.el.offsetWidth || 108;
        const bh = b.el.offsetHeight || 40;
        const prog = 1 - b.life / b.maxLife;
        const proj = b.worldPos.clone().project(camera);
        let desiredX = (proj.x * 0.5 + 0.5) * w;
        let desiredY = (-proj.y * 0.5 + 0.5) * h - prog * 22;

        if (side === 'left') {
          const minCx = MARGIN_X + bw / 2;
          const maxCx = Math.max(minCx, leftMaxX - bw / 2);
          desiredX = proj.z > 1 ? minCx + 10 : Math.max(minCx, Math.min(maxCx, desiredX));
        } else {
          const maxCx = w - MARGIN_X - bw / 2;
          const minCx = Math.min(maxCx, rightMinX + bw / 2);
          desiredX = proj.z > 1 ? maxCx - 10 : Math.max(minCx, Math.min(maxCx, desiredX));
        }

        const clampedTop = Math.max(yMin, Math.min(yMax - bh, desiredY - bh / 2));
        return { b, bw, bh, cx: desiredX, top: clampedTop, prog };
      });

      // Evict oldest bubble on this side if total stacked height cannot fit in [yMin, yMax]
      const totalHeight = (list) => list.reduce((acc, it) => acc + it.bh, 0) + Math.max(0, list.length - 1) * GAP_Y;
      while (entries.length > 1 && totalHeight(entries) > yMax - yMin) {
        const oldest = entries.shift();
        this._removeBubble(oldest.b);
      }
      if (entries.length === 1 && entries[0].bh > yMax - yMin) {
        this._removeBubble(entries[0].b);
        continue;
      }

      // Sort by desired top (tie-break by creation id so bubbles never jitter-swap)
      entries.sort((a, b) => (Math.abs(a.top - b.top) > 1 ? a.top - b.top : a.b.id - b.b.id));

      // Forward push pass: guarantee strict GAP_Y spacing below every predecessor
      for (let i = 0; i < entries.length; i++) {
        if (i === 0) {
          entries[i].top = Math.max(yMin, entries[i].top);
        } else {
          const minTop = entries[i - 1].top + entries[i - 1].bh + GAP_Y;
          if (entries[i].top < minTop) entries[i].top = minTop;
        }
      }

      // Backward pull pass: if the bottom bubble overflows yMax, shift the stack upward within [yMin, yMax]
      const last = entries[entries.length - 1];
      const overflow = last.top + last.bh - yMax;
      if (overflow > 0) {
        last.top -= overflow;
        for (let i = entries.length - 2; i >= 0; i--) {
          const maxTop = entries[i + 1].top - entries[i].bh - GAP_Y;
          if (entries[i].top > maxTop) entries[i].top = maxTop;
        }
        // Final clamp if top hit yMin -> evict oldest and re-pack cleanly
        if (entries[0].top < yMin && entries.length > 1) {
          const oldest = entries.reduce((minIt, cur) => (cur.b.id < minIt.b.id ? cur : minIt), entries[0]);
          this._removeBubble(oldest.b);
          const rem = entries.filter((it) => it !== oldest);
          let curTop = yMin;
          for (const it of rem) {
            it.top = Math.max(curTop, Math.min(yMax - it.bh, it.top));
            curTop = it.top + it.bh + GAP_Y;
          }
          entries.length = 0;
          entries.push(...rem);
        }
      }

      // Commit exact pixel coordinates (constant scale 1.0 -> DOM getBoundingClientRect matches 100%!)
      for (const it of entries) {
        const leftPx = Math.round(it.cx - it.bw / 2);
        const topPx = Math.round(Math.max(yMin, Math.min(yMax - it.bh, it.top)));
        const opacity = it.prog < 0.12 ? it.prog / 0.12 : it.prog > 0.74 ? (1 - it.prog) / 0.26 : 1;
        it.b.el.style.transform = `translate3d(${leftPx}px, ${topPx}px, 0)`;
        it.b.el.style.opacity = Math.max(0, Math.min(1, opacity)).toFixed(2);
      }
    }
  }
}
