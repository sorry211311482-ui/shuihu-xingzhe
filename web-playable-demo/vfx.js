/**
 * 3D Combat & Environment VFX System (Zero external assets, lightweight pooled meshes).
 * Covers: punch sparks, dust bursts, arcing wine splashes, gold-ink shockwaves,
 * tumbling ceramic vat shards, P1->P2 table-flip splinters, and P2->P3 wine-jar chest smash.
 */

import * as THREE from 'three';

export class ArenaVFX {
  constructor(scene) {
    this.scene = scene;
    this.group = new THREE.Group();
    this.group.name = 'ArenaVFXGroup';
    this.scene.add(this.group);

    this.particles = [];
    this.rings = [];
    this.flashes = [];

    // Shared geometries (allocated once)
    this.geo = {
      spark: new THREE.BoxGeometry(0.035, 0.035, 0.24),
      dust: new THREE.DodecahedronGeometry(0.14, 0),
      drop: new THREE.SphereGeometry(0.055, 7, 7),
      shard: new THREE.BoxGeometry(0.16, 0.045, 0.14),
      plank: new THREE.BoxGeometry(0.55, 0.05, 0.16),
      cloth: new THREE.PlaneGeometry(0.22, 0.18),
      ring: new THREE.RingGeometry(0.22, 0.42, 32),
      flash: new THREE.SphereGeometry(0.32, 12, 12),
    };

    // Shared materials (Northern Song Kuaihuolin palette)
    this.mat = {
      sparkGold: new THREE.MeshBasicMaterial({ color: 0xffe296 }),
      sparkWhite: new THREE.MeshBasicMaterial({ color: 0xf7f1e3 }),
      sparkRed: new THREE.MeshBasicMaterial({ color: 0xe65c4a }),
      dust: new THREE.MeshStandardMaterial({ color: 0x8f7b62, roughness: 0.95, transparent: true, opacity: 0.72 }),
      wine: new THREE.MeshStandardMaterial({ color: 0xd9902e, roughness: 0.14, metalness: 0.15, transparent: true, opacity: 0.86 }),
      ceramic: new THREE.MeshStandardMaterial({ color: 0x452718, roughness: 0.36 }),
      terracotta: new THREE.MeshStandardMaterial({ color: 0x765541, roughness: 0.8 }),
      wood: new THREE.MeshStandardMaterial({ color: 0x6b4b30, roughness: 0.84 }),
      redCloth: new THREE.MeshStandardMaterial({ color: 0xa63429, roughness: 0.86, side: THREE.DoubleSide }),
    };
  }

  _spawnParticle(geo, mat, pos, vel, opts = {}) {
    const mesh = new THREE.Mesh(geo, mat);
    mesh.position.set(pos.x, pos.y, pos.z);
    if (opts.scale) mesh.scale.setScalar(opts.scale);
    mesh.rotation.set(Math.random() * 6, Math.random() * 6, Math.random() * 6);
    this.group.add(mesh);

    this.particles.push({
      mesh,
      vx: vel.x,
      vy: vel.y,
      vz: vel.z,
      rx: (Math.random() - 0.5) * (opts.spin ?? 10),
      ry: (Math.random() - 0.5) * (opts.spin ?? 10),
      rz: (Math.random() - 0.5) * (opts.spin ?? 10),
      gravity: opts.gravity ?? 12.5,
      drag: opts.drag ?? 0.985,
      bounce: opts.bounce ?? 0.25,
      life: opts.life ?? 0.65,
      maxLife: opts.life ?? 0.65,
      baseScale: opts.scale ?? 1,
      grow: opts.grow ?? 0,
      orientVel: Boolean(opts.orientVel),
    });
  }

  /** Gold-ink shockwave ring expanding outward */
  spawnShockwave(x, y, z, colorHex = 0xf4c476, maxScale = 3.4, duration = 0.38, tilted = false) {
    const mat = new THREE.MeshBasicMaterial({
      color: colorHex,
      side: THREE.DoubleSide,
      transparent: true,
      opacity: 0.85,
      depthWrite: false,
    });
    const mesh = new THREE.Mesh(this.geo.ring, mat);
    mesh.position.set(x, y, z);
    if (tilted) {
      mesh.rotation.set(Math.PI * 0.32, Math.random() * Math.PI, 0);
    } else {
      mesh.rotation.x = -Math.PI / 2;
    }
    mesh.scale.setScalar(0.35);
    this.group.add(mesh);
    this.rings.push({ mesh, mat, life: duration, maxLife: duration, maxScale });

    // Secondary dark-ink outer silhouette ring for Northern Song gold-ink contrast
    const inkMat = new THREE.MeshBasicMaterial({
      color: 0x1a1410,
      side: THREE.DoubleSide,
      transparent: true,
      opacity: 0.58,
      depthWrite: false,
    });
    const inkMesh = new THREE.Mesh(this.geo.ring, inkMat);
    inkMesh.position.set(x, y + 0.01, z);
    inkMesh.rotation.copy(mesh.rotation);
    inkMesh.scale.setScalar(0.45);
    this.group.add(inkMesh);
    this.rings.push({ mesh: inkMesh, mat: inkMat, life: duration * 1.12, maxLife: duration * 1.12, maxScale: maxScale * 1.18 });
  }

  /** Quick bright impact core flash */
  spawnFlash(x, y, z, colorHex = 0xffe6a3, maxScale = 1.8) {
    const mat = new THREE.MeshBasicMaterial({
      color: colorHex,
      transparent: true,
      opacity: 0.78,
      depthWrite: false,
    });
    const mesh = new THREE.Mesh(this.geo.flash, mat);
    mesh.position.set(x, y, z);
    this.group.add(mesh);
    this.flashes.push({ mesh, mat, life: 0.14, maxLife: 0.14, maxScale });
  }

  /** Fist & parry directional sparks */
  spawnHitSparks(x, y, z, heavy = false, tone = 'gold') {
    const count = heavy ? 22 : 11;
    const mat = tone === 'red' ? this.mat.sparkRed : heavy ? this.mat.sparkGold : this.mat.sparkWhite;
    for (let i = 0; i < count; i++) {
      const ang = Math.random() * Math.PI * 2;
      const elev = (Math.random() - 0.15) * Math.PI * 0.65;
      const spd = (heavy ? 5.8 : 3.8) * (0.55 + Math.random() * 0.8);
      this._spawnParticle(
        this.geo.spark,
        i % 3 === 0 ? this.mat.sparkWhite : mat,
        { x, y, z },
        { x: Math.cos(ang) * Math.cos(elev) * spd, y: Math.sin(elev) * spd + 1.4, z: Math.sin(ang) * Math.cos(elev) * spd },
        { scale: heavy ? 1.1 : 0.75, gravity: 8.5, life: heavy ? 0.42 : 0.28, orientVel: true }
      );
    }
    this.spawnFlash(x, y, z, tone === 'red' ? 0xe65c4a : 0xffe6a3, heavy ? 1.9 : 1.1);
    if (heavy) {
      this.spawnShockwave(x, y, z, tone === 'red' ? 0xd4473a : 0xf4c476, 2.9, 0.34, true);
    }
  }

  /** Courtyard dirt / dust burst on dodges, leaps, pillar crashes */
  spawnDustBurst(x, z, count = 12, radius = 0.45) {
    for (let i = 0; i < count; i++) {
      const ang = Math.random() * Math.PI * 2;
      const r = Math.random() * radius;
      const spd = 1.4 + Math.random() * 2.4;
      this._spawnParticle(
        this.geo.dust,
        this.mat.dust,
        { x: x + Math.cos(ang) * r, y: 0.12 + Math.random() * 0.12, z: z + Math.sin(ang) * r },
        { x: Math.cos(ang) * spd, y: 0.9 + Math.random() * 1.6, z: Math.sin(ang) * spd },
        { scale: 0.7 + Math.random() * 0.7, grow: 1.4, gravity: 1.8, drag: 0.94, bounce: 0, life: 0.65 + Math.random() * 0.3, spin: 3 }
      );
    }
  }

  /** Arcing amber wine droplets + tumbling ceramic shards when wine vat shatters */
  spawnVatShatter(x, z, small = false) {
    const dropCount = small ? 20 : 38;
    const shardCount = small ? 10 : 20;
    for (let i = 0; i < dropCount; i++) {
      const ang = Math.random() * Math.PI * 2;
      const spd = (small ? 2.6 : 4.2) * (0.45 + Math.random() * 0.85);
      this._spawnParticle(
        this.geo.drop,
        this.mat.wine,
        { x, y: small ? 1.35 : 0.75, z },
        { x: Math.cos(ang) * spd, y: (small ? 2.4 : 3.8) + Math.random() * 2.6, z: Math.sin(ang) * spd },
        { scale: 0.75 + Math.random() * 0.9, gravity: 13.5, bounce: 0.12, life: 0.75 + Math.random() * 0.35 }
      );
    }
    for (let i = 0; i < shardCount; i++) {
      const ang = Math.random() * Math.PI * 2;
      const spd = (small ? 2.8 : 4.6) * (0.5 + Math.random() * 0.75);
      this._spawnParticle(
        this.geo.shard,
        i % 3 === 0 ? this.mat.terracotta : this.mat.ceramic,
        { x, y: small ? 1.35 : 0.7, z },
        { x: Math.cos(ang) * spd, y: 2.5 + Math.random() * 3.0, z: Math.sin(ang) * spd },
        { scale: small ? 0.65 : 1.05, gravity: 15.0, bounce: 0.32, life: 1.0 + Math.random() * 0.4, spin: 14 }
      );
    }
    this.spawnShockwave(x, 0.08, z, 0xe2a458, small ? 2.4 : 4.5, 0.45, false);
    this.spawnDustBurst(x, z, small ? 8 : 14, 0.6);
  }

  /** P1->P2 Baxian table flip & wood splinter burst */
  spawnTableFlipDebris(x, z) {
    for (let i = 0; i < 18; i++) {
      const ang = Math.random() * Math.PI * 2;
      const spd = 2.8 + Math.random() * 4.4;
      this._spawnParticle(
        i < 7 ? this.geo.plank : this.geo.shard,
        this.mat.wood,
        { x, y: 0.75, z },
        { x: Math.cos(ang) * spd, y: 3.6 + Math.random() * 3.4, z: Math.sin(ang) * spd },
        { scale: i < 7 ? 1.0 : 0.85, gravity: 14.5, bounce: 0.35, life: 1.25 + Math.random() * 0.4, spin: 12 }
      );
    }
    this.spawnShockwave(x, 0.12, z, 0xd4473a, 4.2, 0.46, false);
    this.spawnDustBurst(x, z, 18, 0.9);
  }

  /** P2->P3 Jiang smashes wine jar over chest with red cloth & amber shower */
  spawnPhase3WineSmash(x, z) {
    this.spawnVatShatter(x, z, true);
    for (let i = 0; i < 8; i++) {
      const ang = Math.random() * Math.PI * 2;
      this._spawnParticle(
        this.geo.cloth,
        this.mat.redCloth,
        { x, y: 1.65, z },
        { x: Math.cos(ang) * 2.4, y: 2.2 + Math.random() * 1.8, z: Math.sin(ang) * 2.4 },
        { scale: 0.9, gravity: 5.5, drag: 0.95, bounce: 0.05, life: 1.15, spin: 9 }
      );
    }
    this.spawnShockwave(x, 1.2, z, 0xd4473a, 3.8, 0.45, true);
  }

  /** Signature Yuanyang / Finisher grand gold-ink burst */
  spawnYuanyangImpact(x, z) {
    this.spawnHitSparks(x, 1.3, z, true, 'gold');
    this.spawnShockwave(x, 0.1, z, 0xffd886, 5.2, 0.52, false);
    this.spawnShockwave(x, 1.3, z, 0xf4c476, 4.0, 0.42, true);
    this.spawnDustBurst(x, z, 16, 0.8);
  }

  update(dt) {
    // Update particles
    const nextP = [];
    for (const p of this.particles) {
      p.life -= dt;
      if (p.life <= 0) {
        this.group.remove(p.mesh);
        continue;
      }
      p.vy -= p.gravity * dt;
      p.vx *= p.drag;
      p.vz *= p.drag;
      p.mesh.position.x += p.vx * dt;
      p.mesh.position.y += p.vy * dt;
      p.mesh.position.z += p.vz * dt;

      if (p.mesh.position.y < 0.04) {
        p.mesh.position.y = 0.04;
        if (p.bounce > 0 && Math.abs(p.vy) > 0.6) {
          p.vy = -p.vy * p.bounce;
          p.vx *= 0.7;
          p.vz *= 0.7;
        } else {
          p.vy = 0;
          p.vx *= 0.8;
          p.vz *= 0.8;
        }
      }

      if (p.orientVel) {
        p.mesh.lookAt(p.mesh.position.x + p.vx, p.mesh.position.y + p.vy, p.mesh.position.z + p.vz);
      } else {
        p.mesh.rotation.x += p.rx * dt;
        p.mesh.rotation.y += p.ry * dt;
        p.mesh.rotation.z += p.rz * dt;
      }

      const ratio = p.life / p.maxLife;
      const sc = p.grow > 0 ? p.baseScale * (1 + (1 - ratio) * p.grow) * Math.min(1, ratio * 2.2) : p.baseScale * Math.min(1, ratio * 1.8);
      p.mesh.scale.setScalar(Math.max(0.01, sc));
      nextP.push(p);
    }
    this.particles = nextP;

    // Update shockwave rings
    const nextR = [];
    for (const r of this.rings) {
      r.life -= dt;
      if (r.life <= 0) {
        this.group.remove(r.mesh);
        r.mat.dispose();
        continue;
      }
      const prog = 1 - r.life / r.maxLife;
      const eased = 1 - (1 - prog) ** 3;
      r.mesh.scale.setScalar(0.35 + eased * r.maxScale);
      r.mat.opacity = (1 - prog) * 0.82;
      nextR.push(r);
    }
    this.rings = nextR;

    // Update impact flashes
    const nextF = [];
    for (const f of this.flashes) {
      f.life -= dt;
      if (f.life <= 0) {
        this.group.remove(f.mesh);
        f.mat.dispose();
        continue;
      }
      const prog = 1 - f.life / f.maxLife;
      f.mesh.scale.setScalar(0.6 + prog * f.maxScale);
      f.mat.opacity = (1 - prog) * 0.78;
      nextF.push(f);
    }
    this.flashes = nextF;
  }
}
