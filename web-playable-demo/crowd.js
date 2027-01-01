/**
 * Procedural Northern Song Townsfolk Spectator Crowd outside the Kuaihuolin wooden fences.
 * Zero external assets (<900 tris total). Jumps & cheers with ink-wash callout bubbles
 * ("好！", "漂亮！", "痛快！", "好脚法！") on Parry / Feint Counter / Yuanyang / Finisher!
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
    this.exciteTimer = 0;

    this._buildCrowd();
  }

  _buildCrowd() {
    const robeColors = [0x3b4046, 0x524538, 0x2f3640, 0x625546, 0x47413c, 0x583c34];
    const hatMat = new THREE.MeshStandardMaterial({ color: 0x876c48, roughness: 0.9 });
    const headMat = new THREE.MeshStandardMaterial({ color: 0x9b795e, roughness: 0.85 });
    const capMat = new THREE.MeshStandardMaterial({ color: 0x24211f, roughness: 0.88 });

    const bodyGeo = new THREE.CylinderGeometry(0.19, 0.28, 1.24, 8);
    const headGeo = new THREE.SphereGeometry(0.145, 10, 8);
    const armGeo = new THREE.CylinderGeometry(0.048, 0.042, 0.52, 6);
    const hatGeo = new THREE.ConeGeometry(0.32, 0.16, 10);
    const capGeo = new THREE.CylinderGeometry(0.14, 0.15, 0.08, 8);

    // 22 spectator spots right behind West, East, and South wooden fences so heads/hats & cheering arms peek clearly over the 1.45m fence!
    const spots = [
      // West side (x ~ -11.55)
      [-11.55, -6.2], [-11.65, -4.4], [-11.5, -2.5], [-11.7, -0.6],
      [-11.55, 1.3], [-11.65, 3.2], [-11.5, 5.1], [-11.7, 6.9],
      // East side (x ~ +11.55)
      [11.55, -6.0], [11.65, -4.1], [11.5, -2.2], [11.7, -0.3],
      [11.55, 1.6], [11.65, 3.5], [11.5, 5.4], [11.7, 7.1],
      // South courtyard entrance flanks (z ~ +9.6)
      [-8.5, 9.65], [-5.8, 9.6], [-3.2, 9.7], [3.2, 9.7], [5.8, 9.6], [8.5, 9.65],
    ];

    spots.forEach(([x, z], idx) => {
      const root = new THREE.Group();
      const hScale = 1.06 + ((idx * 17) % 12) * 0.012;
      root.position.set(x, 0, z);
      root.scale.setScalar(hScale);
      // Face toward arena center (0, 0)
      root.rotation.y = Math.atan2(-x, -z);

      const robeMat = new THREE.MeshStandardMaterial({
        color: robeColors[idx % robeColors.length],
        roughness: 0.92,
      });

      const body = new THREE.Mesh(bodyGeo, robeMat);
      body.position.y = 0.62;
      body.castShadow = true;
      root.add(body);

      const head = new THREE.Mesh(headGeo, headMat);
      head.position.y = 1.42;
      root.add(head);

      // Variety: conical straw hat (斗笠) or Song scholar/merchant cloth cap
      if (idx % 3 === 0) {
        const hat = new THREE.Mesh(hatGeo, hatMat);
        hat.position.y = 1.56;
        root.add(hat);
      } else if (idx % 2 === 0) {
        const cap = new THREE.Mesh(capGeo, capMat);
        cap.position.y = 1.54;
        root.add(cap);
      }

      const leftArm = new THREE.Group();
      leftArm.position.set(-0.23, 1.15, 0);
      const laMesh = new THREE.Mesh(armGeo, robeMat);
      laMesh.position.y = -0.24;
      leftArm.add(laMesh);
      root.add(leftArm);

      const rightArm = new THREE.Group();
      rightArm.position.set(0.23, 1.15, 0);
      const raMesh = new THREE.Mesh(armGeo, robeMat);
      raMesh.position.y = -0.24;
      rightArm.add(raMesh);
      root.add(rightArm);

      this.group.add(root);
      this.spectators.push({
        root,
        leftArm,
        rightArm,
        baseX: x,
        baseZ: z,
        phase: idx * 0.73,
        excite: 0,
      });
    });
  }

  /** Trigger jumping excitement & ink-wash cheer speech bubbles! */
  cheer(intensity = 1.0, phrases = CHEER_PHRASES, bubbleCount = 3) {
    this.exciteTimer = Math.max(this.exciteTimer, 1.8 * intensity);
    for (const sp of this.spectators) {
      sp.excite = Math.max(sp.excite, (0.7 + Math.random() * 0.5) * intensity);
    }

    if (!this.bubbleContainer) return;

    // Pick distinct side spectators (west & east) and non-repeating phrases
    const preferred = [0, 1, 2, 8, 9, 10, 4, 12];
    const picked = [];
    const pool = [...preferred].sort(() => Math.random() - 0.5);
    for (let i = 0; i < Math.min(bubbleCount, pool.length); i++) {
      const sp = this.spectators[pool[i]];
      if (sp) picked.push(sp);
    }

    while (this.bubbles.length > 4) {
      const old = this.bubbles.shift();
      if (old.el.parentNode) old.el.remove();
    }

    const uniquePhrases = [...new Set(phrases)].sort(() => Math.random() - 0.5);
    picked.forEach((sp, idx) => {
      const text = uniquePhrases[idx % uniquePhrases.length];
      const el = document.createElement('div');
      el.className = 'crowd-bubble';
      el.textContent = text;
      this.bubbleContainer.appendChild(el);
      this.bubbles.push({
        el,
        worldPos: new THREE.Vector3(sp.baseX, 2.25, sp.baseZ),
        life: 1.45 + idx * 0.14,
        maxLife: 1.45 + idx * 0.14,
        sideBias: sp.baseX < 0 ? 'left' : 'right',
        slotOffsetY: idx * 44,
      });
    });
  }

  update(dt, tSec, camera) {
    if (this.exciteTimer > 0) this.exciteTimer = Math.max(0, this.exciteTimer - dt);

    for (const sp of this.spectators) {
      if (sp.excite > 0) {
        sp.excite = Math.max(0, sp.excite - dt * 0.65);
        const hop = Math.abs(Math.sin(tSec * 11.5 + sp.phase)) * 0.36 * Math.min(1.2, sp.excite);
        sp.root.position.y = hop;
        const wave = Math.sin(tSec * 14 + sp.phase) * 0.35;
        sp.leftArm.rotation.set(2.55 + wave, 0, -0.35);
        sp.rightArm.rotation.set(2.55 - wave, 0, 0.35);
      } else {
        // Subtle idle watching bob
        sp.root.position.y = Math.sin(tSec * 1.9 + sp.phase) * 0.025;
        sp.leftArm.rotation.set(0.15, 0, -0.08);
        sp.rightArm.rotation.set(0.15, 0, 0.08);
      }
    }

    // Project ink-wash cheer bubbles smoothly to screen edges
    const w = window.innerWidth;
    const h = window.innerHeight;
    const nextB = [];
    for (const b of this.bubbles) {
      b.life -= dt;
      if (b.life <= 0) {
        if (b.el.parentNode) b.el.remove();
        continue;
      }
      const prog = 1 - b.life / b.maxLife;
      const proj = b.worldPos.clone().project(camera);
      let sx = (proj.x * 0.5 + 0.5) * w;
      let sy = (-proj.y * 0.5 + 0.5) * h - prog * 36;

      // Clamp gracefully to clean side margins below top-right combat log
      const minY = b.sideBias === 'right' ? 285 : 140;
      if (proj.z > 1 || sx < 90 || sx > w - 90) {
        sx = b.sideBias === 'left' ? 112 : w - 118;
        sy = Math.max(minY, Math.min(h * 0.58, minY + b.slotOffsetY)) - prog * 28;
      } else {
        sx = Math.max(92, Math.min(w - 92, sx));
        sy = Math.max(minY, Math.min(h - 210, sy));
      }

      const opacity = prog < 0.14 ? prog / 0.14 : prog > 0.72 ? (1 - prog) / 0.28 : 1;
      b.el.style.transform = `translate3d(${sx.toFixed(0)}px, ${sy.toFixed(0)}px, 0) translate(-50%, -50%) scale(${(0.88 + Math.min(0.16, prog * 0.5)).toFixed(2)})`;
      b.el.style.opacity = Math.max(0, Math.min(1, opacity)).toFixed(2);
      nextB.push(b);
    }
    this.bubbles = nextB;
  }
}
