/**
 * Kuaihuolin 3D Playable Demo (M3 Polish) — Three.js v0.170.0 Renderer + 3D VFX +
 * Northern Song Townsfolk Crowd + Standard Gamepad API + "无三不过望" Intro + Ink-Stamp Rating.
 * Offline zero-CDN: reuses ../web-character-lab/vendor/ and ../web-character-lab/assets/models/.
 */

import * as THREE from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { CombatAudio } from './audio.js';
import { CombatEngine, FIXED_DT, PLAYER_ATTACKS, BOSS_MOVES, getDrunkTier } from './core.js';
import { SpectatorCrowd } from './crowd.js';
import { GamepadController } from './gamepad.js';
import { ArenaVFX } from './vfx.js';

const MODEL_BASE = '../web-character-lab/assets/models';
const WARMUP_DRUNK_LEVELS = [0, 20, 40, 56];

const DRUNK_GRADIENTS = {
  sober: ['#C8BFAA', '#ECE5D5'],
  tipsy: ['#C6822A', '#F4CE88'],
  high: ['#D97B1E', '#FFD886'],
  drunk: ['#8F241B', '#E96A5B'],
};

/** Offline Northern Song weathered bluestone courtyard tile texture */
function createStoneFloorTexture() {
  const c = document.createElement('canvas');
  c.width = 512;
  c.height = 512;
  const ctx = c.getContext('2d');
  ctx.fillStyle = '#474a4d';
  ctx.fillRect(0, 0, 512, 512);

  const tiles = 4;
  const step = 512 / tiles;
  for (let gx = 0; gx < tiles; gx++) {
    for (let gy = 0; gy < tiles; gy++) {
      const shade = 68 + ((gx * 17 + gy * 31) % 14);
      const warm = ((gx + gy) % 2) * 5;
      ctx.fillStyle = `rgb(${shade + warm}, ${shade + 2}, ${shade - 1})`;
      ctx.fillRect(gx * step + 3, gy * step + 3, step - 6, step - 6);
      ctx.fillStyle = 'rgba(180, 146, 102, 0.08)';
      ctx.fillRect(gx * step + 8, gy * step + 8, step - 16, step - 16);
    }
  }
  const tex = new THREE.CanvasTexture(c);
  tex.wrapS = THREE.RepeatWrapping;
  tex.wrapT = THREE.RepeatWrapping;
  tex.repeat.set(7, 6);
  tex.colorSpace = THREE.SRGBColorSpace;
  return tex;
}

/** Offline gold-on-black calligraphy plaque for Zuixianju gatehouse */
function createPlaqueMesh() {
  const c = document.createElement('canvas');
  c.width = 1024;
  c.height = 300;
  const ctx = c.getContext('2d');
  ctx.fillStyle = '#1b120e';
  ctx.fillRect(0, 0, c.width, c.height);
  ctx.strokeStyle = '#d4a046';
  ctx.lineWidth = 10;
  ctx.strokeRect(20, 20, c.width - 40, c.height - 40);
  ctx.lineWidth = 3;
  ctx.strokeRect(34, 34, c.width - 68, c.height - 68);
  ctx.fillStyle = '#e8b85a';
  ctx.font = '700 176px "Songti SC", "STSong", "Kaiti SC", "PingFang SC", Georgia, serif';
  ctx.textAlign = 'center';
  ctx.textBaseline = 'middle';
  ctx.shadowColor = 'rgba(0, 0, 0, 0.72)';
  ctx.shadowBlur = 8;
  ctx.shadowOffsetY = 4;
  ctx.fillText('醉  仙  居', c.width / 2, c.height / 2 + 8);

  const tex = new THREE.CanvasTexture(c);
  tex.colorSpace = THREE.SRGBColorSpace;
  return new THREE.Mesh(
    new THREE.PlaneGeometry(2.86, 0.8),
    new THREE.MeshStandardMaterial({ map: tex, roughness: 0.48, metalness: 0.18 })
  );
}

/** 2D FX Spark Overlay (complements 3D ArenaVFX) */
class FxParticles {
  constructor(canvas) {
    this.canvas = canvas;
    this.ctx = canvas.getContext('2d');
    this.items = [];
    this.resize();
  }

  resize() {
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    this.w = this.canvas.clientWidth || window.innerWidth;
    this.h = this.canvas.clientHeight || window.innerHeight;
    this.canvas.width = Math.floor(this.w * dpr);
    this.canvas.height = Math.floor(this.h * dpr);
    this.ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  }

  burst(sx, sy, color, count = 20, speed = 260, size = 3.5) {
    for (let i = 0; i < count; i++) {
      const ang = Math.random() * Math.PI * 2;
      const spd = (0.35 + Math.random() * 0.85) * speed;
      this.items.push({
        x: sx,
        y: sy,
        vx: Math.cos(ang) * spd,
        vy: Math.sin(ang) * spd - 65,
        life: 0.35 + Math.random() * 0.45,
        maxLife: 0.75,
        color,
        size: size * (0.6 + Math.random() * 0.8),
      });
    }
  }

  updateAndDraw(dt) {
    const ctx = this.ctx;
    ctx.clearRect(0, 0, this.w, this.h);
    const next = [];
    for (const p of this.items) {
      p.life -= dt;
      if (p.life <= 0) continue;
      p.vy += 420 * dt;
      p.x += p.vx * dt;
      p.y += p.vy * dt;
      const alpha = Math.max(0, Math.min(1, p.life / p.maxLife));
      ctx.globalAlpha = alpha;
      ctx.fillStyle = p.color;
      ctx.beginPath();
      ctx.arc(p.x, p.y, p.size, 0, Math.PI * 2);
      ctx.fill();
      next.push(p);
    }
    ctx.globalAlpha = 1;
    this.items = next;
  }
}

async function initPlayableDemo() {
  const mount = document.getElementById('canvas-mount');
  const fallback = document.getElementById('viewport-fallback');
  const stage = document.getElementById('stage');
  const fx = new FxParticles(document.getElementById('fx-canvas'));
  const audio = new CombatAudio();
  const engine = new CombatEngine();
  const gamepad = new GamepadController();

  const dom = {
    btnStart: document.getElementById('btn-start'),
    btnQuickStart: document.getElementById('btn-quick-start'),
    btnWarmupDrink: document.getElementById('btn-warmup-drink'),
    btnWarmupReset: document.getElementById('btn-warmup-reset'),
    warmupReadout: document.getElementById('warmup-readout'),
    bowlChips: Array.from(document.querySelectorAll('.bowl-chip')),
    btnBackWarmup: document.getElementById('btn-back-warmup'),
    btnRestartEnd: document.getElementById('btn-restart-end'),
    btnRestartTop: document.getElementById('btn-restart-top'),
    btnInputMode: document.getElementById('btn-input-mode'),
    btnSway: document.getElementById('btn-sway'),
    btnAudio: document.getElementById('btn-audio'),
    btnLock: document.getElementById('btn-lock'),
    hintsKbm: document.getElementById('hints-kbm'),
    hintsGamepad: document.getElementById('hints-gamepad'),
    crowdBubbles: document.getElementById('crowd-bubbles'),
    overlayStart: document.getElementById('overlay-start'),
    overlayEnd: document.getElementById('overlay-end'),
    endSeal: document.getElementById('end-seal'),
    endSubtitle: document.getElementById('end-subtitle'),
    endTitle: document.getElementById('end-title'),
    endDesc: document.getElementById('end-desc'),
    endRankStamp: document.getElementById('end-rank-stamp'),
    endRankTitle: document.getElementById('end-rank-title'),
    endStats: document.getElementById('end-stats'),
    hitFlash: document.getElementById('hit-flash'),
    dangerCue: document.getElementById('danger-cue'),
    dangerLabel: document.getElementById('danger-label'),
    feintChainCue: document.getElementById('feint-chain-cue'),
    breakCue: document.getElementById('break-cue'),
    calloutLayer: document.getElementById('callout-layer'),
    bossHpFill: document.getElementById('boss-hp-fill'),
    bossHpTrail: document.getElementById('boss-hp-trail'),
    bossHpText: document.getElementById('boss-hp-text'),
    bossPostureTrack: document.getElementById('boss-posture-track'),
    bossPostureLeft: document.getElementById('boss-posture-left'),
    bossPostureRight: document.getElementById('boss-posture-right'),
    bossSuspFill: document.getElementById('boss-suspicion-fill'),
    bossSuspText: document.getElementById('boss-suspicion-text'),
    phaseDots: Array.from(document.querySelectorAll('.phase-dot')),
    playerHpFill: document.getElementById('player-hp-fill'),
    playerHpBleed: document.getElementById('player-hp-bleed'),
    playerHpText: document.getElementById('player-hp-text'),
    bleedIndicator: document.getElementById('bleed-indicator'),
    bleedValue: document.getElementById('bleed-value'),
    courageOrbs: Array.from(document.querySelectorAll('.courage-orb')),
    courageText: document.getElementById('courage-text'),
    tierStats: document.getElementById('tier-stats'),
    heldPropPill: document.getElementById('held-prop-pill'),
    gourdLiquidRect: document.getElementById('gourd-liquid-rect'),
    gourdWave: document.getElementById('gourd-wave'),
    liquidBottom: document.getElementById('liquid-stop-bottom'),
    liquidTop: document.getElementById('liquid-stop-top'),
    drunkTierName: document.getElementById('drunk-tier-name'),
    drunkValue: document.getElementById('drunk-value'),
    gourdChargeDots: Array.from(document.querySelectorAll('#gourd-charges .charge-dot')),
    playerPostureWrap: document.getElementById('hud-player-posture'),
    playerPostureLeft: document.getElementById('player-posture-left'),
    playerPostureRight: document.getElementById('player-posture-right'),
    wetStatus: document.getElementById('wet-status'),
    bossWetStatus: document.getElementById('boss-wet-status'),
    hiccupStatus: document.getElementById('hiccup-status'),
    combatLog: document.getElementById('combat-log'),
  };

  let renderer;
  try {
    renderer = new THREE.WebGLRenderer({ antialias: true });
  } catch (err) {
    console.error('WebGL init failed:', err);
    fallback.hidden = false;
    return;
  }

  const scene = new THREE.Scene();
  scene.background = new THREE.Color(0x282019);
  scene.fog = new THREE.FogExp2(0x3a2d20, 0.016);

  const camera = new THREE.PerspectiveCamera(60, mount.clientWidth / Math.max(1, mount.clientHeight), 0.1, 160);
  camera.position.set(1.3, 2.5, 8.2);

  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
  renderer.setSize(mount.clientWidth, mount.clientHeight);
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  renderer.toneMapping = THREE.ACESFilmicToneMapping;
  renderer.toneMappingExposure = 1.15;
  mount.appendChild(renderer.domElement);

  // Lighting
  scene.add(new THREE.HemisphereLight(0xffdca8, 0x3b4046, 0.88));
  const sun = new THREE.DirectionalLight(0xffcc80, 2.3);
  sun.position.set(14, 16, 10);
  sun.castShadow = true;
  sun.shadow.mapSize.set(2048, 2048);
  sun.shadow.bias = -0.0005;
  sun.shadow.camera.near = 2;
  sun.shadow.camera.far = 54;
  sun.shadow.camera.left = -16;
  sun.shadow.camera.right = 16;
  sun.shadow.camera.top = 16;
  sun.shadow.camera.bottom = -16;
  scene.add(sun);

  const rim = new THREE.DirectionalLight(0x8aa1b5, 0.68);
  rim.position.set(-12, 9, -10);
  scene.add(rim);

  const fill = new THREE.DirectionalLight(0xffdfb3, 0.44);
  fill.position.set(0, 5, 13);
  scene.add(fill);

  // 22m × 18m Kuaihuolin Stone Courtyard + Timber Perimeter Fence
  const floorMat = new THREE.MeshStandardMaterial({
    map: createStoneFloorTexture(),
    roughness: 0.82,
    metalness: 0.05,
  });
  const floor = new THREE.Mesh(new THREE.BoxGeometry(22, 0.2, 18), floorMat);
  floor.position.y = -0.1;
  floor.receiveShadow = true;
  scene.add(floor);

  const fenceMat = new THREE.MeshStandardMaterial({ color: 0x593e29, roughness: 0.84 });
  const postMat = new THREE.MeshStandardMaterial({ color: 0x432c1b, roughness: 0.86 });
  function addFence(x, z, w, d, h = 1.12) {
    const m = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), fenceMat);
    m.position.set(x, h / 2, z);
    m.castShadow = true;
    m.receiveShadow = true;
    scene.add(m);
    // Timber top rail cap for authentic Song palisade silhouette
    const rail = new THREE.Mesh(new THREE.BoxGeometry(w + 0.08, 0.08, d + 0.08), postMat);
    rail.position.set(x, h + 0.02, z);
    rail.castShadow = true;
    scene.add(rail);
  }
  addFence(-11, 0, 0.32, 18, 1.12);
  addFence(11, 0, 0.32, 18, 1.12);
  addFence(-9.5, -9, 3.0, 0.32, 1.15);
  addFence(9.5, -9, 3.0, 0.32, 1.15);
  addFence(-6.6, 9, 8.8, 0.32, 1.1);
  addFence(6.6, 9, 8.8, 0.32, 1.1);

  // 3D VFX & Northern Song Spectator Crowd
  const vfx = new ArenaVFX(scene);
  const crowd = new SpectatorCrowd(scene, dom.crowdBubbles);

  // Load all 10 Blender GLB models from ../web-character-lab/assets/models/
  const loader = new GLTFLoader();
  const modelUrls = {
    gatehouse: `${MODEL_BASE}/zuixianju_gatehouse.glb`,
    pillar: `${MODEL_BASE}/arena_pillar.glb`,
    vatIntact: `${MODEL_BASE}/wine_vat_intact.glb`,
    vatBroken: `${MODEL_BASE}/wine_vat_broken.glb`,
    wineJar: `${MODEL_BASE}/wine_jar.glb`,
    stool: `${MODEL_BASE}/wooden_stool.glb`,
    table: `${MODEL_BASE}/baxian_table.glb`,
    gourd: `${MODEL_BASE}/wine_gourd.glb`,
    wusong: `${MODEL_BASE}/wusong.glb`,
    jiang: `${MODEL_BASE}/jiangmenshen.glb`,
  };

  function enableShadows(root) {
    root.traverse((o) => {
      if (o.isMesh) {
        o.castShadow = true;
        o.receiveShadow = true;
      }
    });
    return root;
  }

  let assets;
  try {
    const loaded = await Promise.all(
      Object.entries(modelUrls).map(async ([k, u]) => {
        const gltf = await loader.loadAsync(u);
        enableShadows(gltf.scene);
        return [k, gltf.scene];
      })
    );
    assets = Object.fromEntries(loaded);
  } catch (err) {
    console.error('Failed to load GLB assets:', err);
    fallback.hidden = false;
    return;
  }

  // 1. Zuixianju Gatehouse + Offline "醉仙居" Plaque + Swaying Banners
  const gatehouse = assets.gatehouse;
  gatehouse.position.set(0, 0, -10.5);
  scene.add(gatehouse);
  const plaqueMesh = createPlaqueMesh();
  const plaqueAnchor = gatehouse.getObjectByName('Gate_Plaque_TextAnchor');
  if (plaqueAnchor) {
    plaqueAnchor.add(plaqueMesh);
  } else {
    plaqueMesh.position.set(0, 3.94, 1.99);
    plaqueMesh.rotation.x = 0.14;
    gatehouse.add(plaqueMesh);
  }
  const banners = ['Banner_0', 'Banner_1', 'Banner_2'].map((n) => gatehouse.getObjectByName(n)).filter(Boolean);

  // 2. Hard-Cover Pillars (×2)
  for (const pil of engine.pillars) {
    const m = assets.pillar.clone(true);
    m.position.set(pil.x, 0, pil.z);
    scene.add(m);
  }

  // 3. Destructible Baxian Tables (×2) + Decorative Gourd
  const tableViews = new Map();
  engine.tables.forEach((tbl, idx) => {
    const m = assets.table.clone(true);
    m.position.set(tbl.x, 0, tbl.z);
    m.rotation.y = idx === 0 ? 0.08 : -0.06;
    scene.add(m);
    tableViews.set(tbl.id, m);
  });
  const decorGourd = assets.gourd.clone(true);
  decorGourd.position.set(6.55, 0.805, -3.42);
  decorGourd.rotation.y = -0.65;
  scene.add(decorGourd);

  // 4. Interactive Large Wine Vats (×2) + Reflective 3m Wet Slip Zones
  const wetMatBase = new THREE.MeshStandardMaterial({
    color: 0xd9a85a,
    transparent: true,
    opacity: 0.48,
    roughness: 0.08,
    metalness: 0.38,
  });
  const vatViews = new Map();
  for (const vat of engine.vats) {
    const grp = new THREE.Group();
    grp.position.set(vat.x, 0, vat.z);
    const intact = assets.vatIntact.clone(true);
    const broken = assets.vatBroken.clone(true);
    broken.visible = false;
    const wetMesh = new THREE.Mesh(new THREE.CircleGeometry(3.0, 48), wetMatBase.clone());
    wetMesh.rotation.x = -Math.PI / 2;
    wetMesh.position.y = 0.024;
    wetMesh.visible = false;
    grp.add(intact, broken, wetMesh);
    scene.add(grp);
    vatViews.set(vat.id, { intact, broken, wetMesh });
  }

  // 5. Pickable Stools (×4) & Small Wine Jars (×6)
  const pickupViews = new Map();
  for (const pk of engine.pickups) {
    const m = (pk.kind === 'stool' ? assets.stool : assets.wineJar).clone(true);
    m.position.set(pk.x, 0, pk.z);
    m.rotation.y = pk.rotY;
    scene.add(m);
    pickupViews.set(pk.id, m);
  }
  const projMeshes = new Map();

  // 6. Bind Wu Song (1.80m) & Jiang Menshen (2.08m)
  function bindFighterRig(modelRoot) {
    const root = new THREE.Group();
    root.add(modelRoot);
    const pelvis = modelRoot.getObjectByName('Pelvis') || new THREE.Group();
    const head = modelRoot.getObjectByName('Head') || null;
    const leftArm = modelRoot.getObjectByName('LeftArm') || new THREE.Group();
    const rightArm = modelRoot.getObjectByName('RightArm') || new THREE.Group();
    const leftLeg = modelRoot.getObjectByName('LeftLeg') || new THREE.Group();
    const rightLeg = modelRoot.getObjectByName('RightLeg') || new THREE.Group();
    const hipGourd = modelRoot.getObjectByName('Socket_HipGourd') || null;
    return {
      root,
      pelvis,
      head,
      leftArm,
      rightArm,
      leftLeg,
      rightLeg,
      hipGourd,
      basePelvisY: pelvis.position.y,
      baseGourdRotZ: hipGourd ? hipGourd.rotation.z : 0,
    };
  }

  const wusongRig = bindFighterRig(assets.wusong);
  scene.add(wusongRig.root);

  const handSocket = new THREE.Group();
  handSocket.position.set(0.03, -0.58, -0.1);
  wusongRig.rightArm.add(handSocket);
  const heldStoolMesh = assets.stool.clone(true);
  heldStoolMesh.scale.setScalar(0.85);
  heldStoolMesh.rotation.set(Math.PI * 0.5, 0, 0.3);
  heldStoolMesh.position.set(0, -0.18, -0.18);
  heldStoolMesh.visible = false;
  handSocket.add(heldStoolMesh);

  const heldJarMesh = assets.wineJar.clone(true);
  heldJarMesh.scale.setScalar(0.82);
  heldJarMesh.position.set(0, -0.18, -0.14);
  heldJarMesh.visible = false;
  handSocket.add(heldJarMesh);

  const jiangRig = bindFighterRig(assets.jiang);
  scene.add(jiangRig.root);

  const bossRing = new THREE.Mesh(
    new THREE.RingGeometry(0.78, 0.95, 32),
    new THREE.MeshBasicMaterial({ color: 0xe2a458, side: THREE.DoubleSide, transparent: true, opacity: 0.5 })
  );
  bossRing.rotation.x = -Math.PI / 2;
  bossRing.position.y = 0.03;
  scene.add(bossRing);

  // ===== Input, Warmup, Camera & VFX State =====
  const keys = new Set();
  let cameraYaw = 0;
  let cameraPitch = 0.22;
  let currentFov = 60;
  let pointerLocked = false;
  let flashTimer = 0;
  let endShown = false;
  let warmupBowls = 0;
  let warmupDrinkAnim = 0;
  let inputMode = 'kbm';
  let cinematicOrbit = 0;

  function setInputMode(mode) {
    inputMode = mode === 'gamepad' ? 'gamepad' : 'kbm';
    const isGp = inputMode === 'gamepad';
    dom.hintsKbm.hidden = isGp;
    dom.hintsGamepad.hidden = !isGp;
    dom.btnInputMode.textContent = isGp ? (gamepad.connected ? '手柄已连接' : '手柄提示') : '键鼠';
  }

  function updateWarmupUI() {
    const drunkVal = WARMUP_DRUNK_LEVELS[warmupBowls];
    const tier = getDrunkTier(drunkVal);
    if (engine.mode === 'title') {
      engine.player.drunk = drunkVal;
    }
    dom.warmupReadout.textContent = `已饮 ${warmupBowls} / 3 碗 · 开局醉意 ${drunkVal}（${tier.name} · 伤 ×${tier.dmgMult.toFixed(2)}）`;
    dom.bowlChips.forEach((chip) => {
      const idx = Number(chip.dataset.bowl);
      chip.classList.toggle('drunk', idx <= warmupBowls);
    });
    if (warmupBowls < 3) {
      const nextDrunk = WARMUP_DRUNK_LEVELS[warmupBowls + 1];
      dom.btnWarmupDrink.disabled = false;
      dom.btnWarmupDrink.textContent = `仰头干第 ${warmupBowls + 1} 碗（醉意 ${drunkVal} → ${nextDrunk}）`;
    } else {
      dom.btnWarmupDrink.disabled = true;
      dom.btnWarmupDrink.textContent = '已满三碗透瓶香（醉意 56 · 微醺巅峰）';
    }
    dom.btnStart.textContent =
      warmupBowls > 0 ? `带酒踏入快活林（${warmupBowls} 碗 · 醉意 ${drunkVal}）` : '踏入快活林（开始试玩）';
  }

  function setWarmupBowls(n, withFx = true) {
    const clamped = Math.max(0, Math.min(3, Math.round(n)));
    const increased = clamped > warmupBowls;
    warmupBowls = clamped;
    updateWarmupUI();
    if (withFx && increased) {
      audio.unlock();
      audio.playDrink();
      warmupDrinkAnim = 0.75;
      vfx.spawnHitSparks(engine.player.x, 1.45, engine.player.z, false, 'gold');
    }
    updateHUD();
  }

  function projectToScreen(wx, wy, wz) {
    const v = new THREE.Vector3(wx, wy, wz).project(camera);
    return {
      x: (v.x * 0.5 + 0.5) * window.innerWidth,
      y: (-v.y * 0.5 + 0.5) * window.innerHeight,
    };
  }

  function pushCallout(text, tone = 'neutral') {
    dom.calloutLayer.innerHTML = '';
    const el = document.createElement('div');
    el.className = `callout ${tone}`;
    el.textContent = text;
    dom.calloutLayer.appendChild(el);
    window.setTimeout(() => {
      if (el.parentNode) el.remove();
    }, 980);
  }

  function triggerFlash(kind) {
    dom.hitFlash.classList.remove('active-gold', 'active-red');
    dom.hitFlash.classList.add(kind === 'red' ? 'active-red' : 'active-gold');
    flashTimer = 0.16;
  }

  function startOrRestart(bowls = warmupBowls, tryLock = false) {
    audio.unlock();
    engine.startMatch(bowls);
    endShown = false;
    cinematicOrbit = 0;
    dom.overlayStart.hidden = true;
    dom.overlayEnd.hidden = true;
    cameraYaw = 0;
    cameraPitch = 0.22;
    syncArenaPropsVisuals();
    if (bowls >= 3) {
      crowd.cheer(1.0, ['好酒量！', '痛快！'], 2);
      audio.playCrowdHype();
    }
    if (tryLock && renderer.domElement.requestPointerLock) {
      try {
        Promise.resolve(renderer.domElement.requestPointerLock()).catch(() => {});
      } catch {
        // Safe fallback
      }
    }
  }

  dom.btnStart.disabled = false;
  dom.btnQuickStart.disabled = false;
  updateWarmupUI();

  dom.btnWarmupDrink.addEventListener('click', () => setWarmupBowls(warmupBowls + 1, true));
  dom.btnWarmupReset.addEventListener('click', () => setWarmupBowls(0, false));
  dom.bowlChips.forEach((chip) => {
    chip.addEventListener('click', () => {
      const idx = Number(chip.dataset.bowl);
      setWarmupBowls(idx === warmupBowls ? idx - 1 : idx, true);
    });
  });

  dom.btnQuickStart.addEventListener('click', () => startOrRestart(0, true));
  dom.btnStart.addEventListener('click', () => startOrRestart(warmupBowls, true));
  dom.btnRestartEnd.addEventListener('click', () => startOrRestart(warmupBowls, false));
  dom.btnRestartTop.addEventListener('click', () => startOrRestart(warmupBowls, false));
  dom.btnBackWarmup.addEventListener('click', () => {
    engine.reset();
    endShown = false;
    dom.overlayEnd.hidden = true;
    dom.overlayStart.hidden = false;
    updateWarmupUI();
    updateHUD();
  });

  dom.btnInputMode.addEventListener('click', () => {
    setInputMode(inputMode === 'kbm' ? 'gamepad' : 'kbm');
  });

  dom.btnSway.addEventListener('click', () => {
    const on = stage.dataset.sway === 'on';
    stage.dataset.sway = on ? 'off' : 'on';
    dom.btnSway.setAttribute('aria-pressed', String(!on));
    dom.btnSway.textContent = `醉晃：${on ? '关' : '开'}`;
  });

  dom.btnAudio.addEventListener('click', () => {
    audio.unlock();
    audio.setMuted(!audio.muted);
    dom.btnAudio.setAttribute('aria-pressed', String(!audio.muted));
    dom.btnAudio.textContent = `音效：${audio.muted ? '关' : '开'}`;
  });

  dom.btnLock.addEventListener('click', () => {
    engine.lockOn = !engine.lockOn;
    dom.btnLock.setAttribute('aria-pressed', String(engine.lockOn));
    dom.btnLock.textContent = `锁定：${engine.lockOn ? '开' : '关'}`;
  });

  document.addEventListener('pointerlockchange', () => {
    pointerLocked = document.pointerLockElement === renderer.domElement;
  });

  renderer.domElement.addEventListener('mousedown', (e) => {
    audio.unlock();
    setInputMode('kbm');
    if (engine.mode !== 'playing') return;
    if (!pointerLocked && renderer.domElement.requestPointerLock) {
      try {
        Promise.resolve(renderer.domElement.requestPointerLock()).catch(() => {});
      } catch {
        // Safe fallback
      }
    }
    if (e.button === 0) engine.bufferAction('light');
    else if (e.button === 2) engine.bufferAction('heavy');
    else if (e.button === 1) engine.bufferAction('yuanyang');
  });

  renderer.domElement.addEventListener('contextmenu', (e) => e.preventDefault());

  window.addEventListener('mousemove', (e) => {
    if (!pointerLocked || engine.mode !== 'playing') return;
    cameraYaw -= e.movementX * 0.0028;
    cameraPitch = Math.max(0.06, Math.min(0.62, cameraPitch + e.movementY * 0.0022));
  });

  window.addEventListener('keydown', (e) => {
    audio.unlock();
    setInputMode('kbm');
    const code = e.code;
    if (['Space', 'Tab'].includes(code)) e.preventDefault();
    if (keys.has(code)) return;
    keys.add(code);

    if (code === 'KeyM') {
      dom.btnAudio.click();
      return;
    }

    if (engine.mode === 'title') {
      if (code === 'Digit1' || code === 'KeyC') setWarmupBowls(warmupBowls + 1, true);
      else if (code === 'Enter') startOrRestart(warmupBowls, true);
      return;
    }

    if (code === 'Tab' && engine.mode === 'playing') {
      dom.btnLock.click();
      return;
    }
    if (engine.mode !== 'playing') return;

    if (code === 'KeyJ') engine.bufferAction('light');
    else if (code === 'KeyK') engine.bufferAction('heavy');
    else if (code === 'KeyF' || code === 'ShiftLeft' || code === 'ShiftRight') engine.bufferAction('guard');
    else if (code === 'Space') engine.bufferAction('dodge');
    else if (code === 'KeyR') engine.bufferAction('yuanyang');
    else if (code === 'KeyC' || code === 'Digit1') engine.bufferAction('drink');
    else if (code === 'KeyE') engine.bufferAction('interact');
  });

  window.addEventListener('keyup', (e) => {
    keys.delete(e.code);
  });

  function readLiveInput(gpState) {
    let moveX = 0;
    let moveZ = 0;
    if (keys.has('KeyA') || keys.has('ArrowLeft')) moveX -= 1;
    if (keys.has('KeyD') || keys.has('ArrowRight')) moveX += 1;
    if (keys.has('KeyW') || keys.has('ArrowUp')) moveZ -= 1;
    if (keys.has('KeyS') || keys.has('ArrowDown')) moveZ += 1;

    if (gpState && Math.hypot(gpState.moveX, gpState.moveZ) > 0.01) {
      moveX = gpState.moveX;
      moveZ = gpState.moveZ;
    }

    return {
      moveX,
      moveZ,
      cameraYaw,
      guardHeld: keys.has('KeyF') || keys.has('ShiftLeft') || keys.has('ShiftRight') || Boolean(gpState?.guardHeld),
      feintHeld: keys.has('KeyQ') || Boolean(gpState?.feintHeld),
    };
  }

  function syncArenaPropsVisuals() {
    for (const vat of engine.vats) {
      const view = vatViews.get(vat.id);
      if (!view) continue;
      view.intact.visible = !vat.broken;
      view.broken.visible = vat.broken;
      view.wetMesh.visible = vat.broken && vat.wetFrames > 0;
      if (view.wetMesh.visible) {
        const fade = Math.min(1, vat.wetFrames / 90);
        view.wetMesh.material.opacity = (0.38 + 0.12 * Math.sin(performance.now() * 0.005)) * fade;
      }
    }
    for (const tbl of engine.tables) {
      const view = tableViews.get(tbl.id);
      if (view) view.visible = !tbl.broken;
    }
    for (const pk of engine.pickups) {
      const view = pickupViews.get(pk.id);
      if (view) view.visible = pk.available;
    }
    heldStoolMesh.visible = Boolean(engine.player.heldProp && engine.player.heldProp.kind === 'stool');
    heldJarMesh.visible = Boolean(engine.player.heldProp && engine.player.heldProp.kind === 'jar');

    const activeIds = new Set();
    for (const pr of engine.projectiles) {
      activeIds.add(pr.id);
      let m = projMeshes.get(pr.id);
      if (!m) {
        m = (pr.kind === 'jar' ? assets.wineJar : assets.stool).clone(true);
        m.scale.setScalar(0.85);
        scene.add(m);
        projMeshes.set(pr.id, m);
      }
      m.position.set(pr.x, pr.y, pr.z);
      m.rotation.set(pr.rot, pr.rot * 0.6, 0);
    }
    for (const [id, m] of projMeshes.entries()) {
      if (!activeIds.has(id)) {
        scene.remove(m);
        projMeshes.delete(id);
      }
    }
  }

  function animateCharacters(t) {
    const p = engine.player;
    const b = engine.boss;

    wusongRig.root.position.set(p.x, p.y, p.z);
    wusongRig.root.rotation.set(0, p.facing, 0);
    wusongRig.pelvis.position.y = wusongRig.basePelvisY;
    wusongRig.pelvis.rotation.set(0, 0, 0);
    wusongRig.leftArm.rotation.set(0.56, 0.14, -0.16);
    wusongRig.rightArm.rotation.set(0.74, -0.16, 0.18);
    wusongRig.leftLeg.rotation.set(0.14, 0, -0.04);
    wusongRig.rightLeg.rotation.set(-0.14, 0, 0.04);

    if (warmupDrinkAnim > 0 && engine.mode === 'title') {
      const k = Math.sin((warmupDrinkAnim / 0.75) * Math.PI);
      wusongRig.leftArm.rotation.set(0.56 + 1.65 * k, 0.38 * k, -0.25 * k);
      wusongRig.pelvis.rotation.x = 0.2 * k;
    } else if (p.state === 'locomotion') {
      const speed = Math.hypot(p.vx, p.vz);
      if (speed > 0.3) {
        const stride = Math.sin(t * 10.5);
        wusongRig.leftLeg.rotation.x = stride * 0.52;
        wusongRig.rightLeg.rotation.x = -stride * 0.52;
        wusongRig.pelvis.position.y += Math.abs(stride) * 0.04;
        if (p.drunk >= 25) {
          wusongRig.pelvis.rotation.z = Math.sin(t * 3.8) * (p.drunk >= 60 ? 0.14 : 0.08);
        }
      } else {
        wusongRig.pelvis.position.y += Math.sin(t * 2.6) * 0.025;
      }
    } else if (p.state === 'guard') {
      wusongRig.pelvis.position.y -= 0.06;
      wusongRig.leftArm.rotation.set(1.45, 0.55, -0.45);
      wusongRig.rightArm.rotation.set(1.38, -0.52, 0.42);
    } else if (p.state === 'feint') {
      wusongRig.pelvis.position.y -= 0.1;
      wusongRig.pelvis.rotation.set(-0.18, -0.26, 0.24 + Math.sin(t * 4.2) * 0.1);
      wusongRig.leftArm.rotation.set(0.22, 0, -0.58);
      wusongRig.rightArm.rotation.set(0.16, 0, 0.54);
    } else if (p.state === 'dodge') {
      const k = Math.sin(Math.min(1, p.stateFrame / 18) * Math.PI);
      wusongRig.pelvis.position.y -= 0.14 * k;
      wusongRig.pelvis.rotation.set(-0.34 * k, 0, 0.35 * k);
      wusongRig.leftLeg.rotation.x = 0.65 * k;
      wusongRig.rightLeg.rotation.x = -0.55 * k;
    } else if (p.state === 'drink') {
      const k = Math.sin(Math.min(1, p.stateFrame / 34) * Math.PI);
      wusongRig.leftArm.rotation.set(0.56 + 1.65 * k, 0.38 * k, -0.25 * k);
      wusongRig.pelvis.rotation.x = 0.22 * k;
    } else if (p.state === 'attack' && p.attackId) {
      const atk = PLAYER_ATTACKS[p.attackId];
      const prog = Math.min(1, p.stateFrame / Math.max(1, atk.startup + atk.active));
      const snap = Math.sin(prog * Math.PI);
      if (p.attackId === 'light1') {
        wusongRig.rightArm.rotation.set(0.74 + 1.05 * snap, 0, 0.1);
        wusongRig.pelvis.rotation.y = 0.42 * snap;
      } else if (p.attackId === 'light2') {
        wusongRig.leftArm.rotation.set(0.9 + 0.85 * snap, -0.75 * snap, -0.45 * snap);
        wusongRig.pelvis.rotation.y = -0.52 * snap;
      } else if (p.attackId === 'light3') {
        wusongRig.rightLeg.rotation.x = 1.38 * snap;
        wusongRig.pelvis.rotation.set(0.24 * snap, 0.35 * snap, 0.18 * snap);
      } else if (p.attackId === 'light4') {
        wusongRig.pelvis.rotation.y = -Math.PI * 0.75 * snap;
        wusongRig.rightArm.rotation.set(1.25 * snap, -0.8 * snap, 0.6 * snap);
      } else if (p.attackId === 'courage_heavy' || p.attackId === 'heavy') {
        wusongRig.pelvis.rotation.set(-0.36 * snap, -0.55 * snap, 0.14 * snap);
        wusongRig.rightArm.rotation.set(1.42 * snap, -0.35 * snap, 0.2);
      } else if (p.attackId === 'stool_smash') {
        const lift = p.stateFrame < atk.startup ? 2.4 * (p.stateFrame / atk.startup) : 0.4;
        wusongRig.rightArm.rotation.set(lift, -0.1, 0.15);
        wusongRig.leftArm.rotation.set(lift * 0.85, 0.2, -0.15);
        wusongRig.pelvis.rotation.x = p.stateFrame < atk.startup ? 0.18 : -0.34 * snap;
      } else if (p.attackId === 'throw_prop') {
        wusongRig.rightArm.rotation.set(1.8 * snap, -0.2, 0.15);
        wusongRig.pelvis.rotation.x = -0.24 * snap;
      }
    } else if (p.state === 'counter_success') {
      wusongRig.pelvis.rotation.y = 0.48;
      wusongRig.leftArm.rotation.set(1.35, 0.4, -0.45);
      wusongRig.rightArm.rotation.set(1.55, -0.35, 0.35);
    } else if (p.state === 'finisher') {
      const k = Math.sin(Math.min(1, p.stateFrame / 36) * Math.PI);
      wusongRig.root.position.y = 0.3 * k;
      wusongRig.pelvis.rotation.set(0.38 * k, 0.42 * k, 0.16 * k);
      if (p.stateFrame < 17) {
        wusongRig.leftLeg.rotation.x = 1.48 * k;
        wusongRig.rightLeg.rotation.x = 0.35 * k;
      } else {
        wusongRig.rightLeg.rotation.x = 1.62 * k;
        wusongRig.leftLeg.rotation.x = 0.45 * k;
      }
      wusongRig.leftArm.rotation.set(0.95, 0.3, -0.45);
      wusongRig.rightArm.rotation.set(0.65, -0.3, 0.45);
    } else if (p.state === 'staggered') {
      if (p.staggerKind === 'hiccup') {
        wusongRig.pelvis.rotation.set(0.18 + Math.sin(t * 20) * 0.14, 0, Math.sin(t * 8) * 0.22);
        wusongRig.leftArm.rotation.set(1.1, 0.3, -0.3);
      } else {
        wusongRig.pelvis.rotation.x = 0.34;
        wusongRig.leftArm.rotation.set(0.2, 0, -0.5);
        wusongRig.rightArm.rotation.set(0.2, 0, 0.5);
      }
    } else if (p.state === 'dead') {
      wusongRig.root.position.y = 0.24;
      wusongRig.root.rotation.x = -Math.PI * 0.48;
    }

    if (wusongRig.hipGourd) {
      wusongRig.hipGourd.rotation.z =
        wusongRig.baseGourdRotZ + Math.sin(t * (p.drunk >= 60 ? 4.4 : 2.5)) * (p.drunk >= 60 ? 0.18 : 0.06);
    }

    jiangRig.root.position.set(b.x, b.y, b.z);
    jiangRig.root.rotation.set(0, b.facing, 0);
    jiangRig.pelvis.position.y = jiangRig.basePelvisY;
    jiangRig.pelvis.rotation.set(0, 0, 0);
    jiangRig.leftArm.rotation.set(0.46, 0.12, -0.22);
    jiangRig.rightArm.rotation.set(0.54, -0.12, 0.22);
    jiangRig.leftLeg.rotation.set(0.1, 0, -0.05);
    jiangRig.rightLeg.rotation.set(-0.1, 0, 0.05);

    if (b.state === 'approach') {
      const s = Math.sin(t * 7.8);
      jiangRig.leftLeg.rotation.x = s * 0.44;
      jiangRig.rightLeg.rotation.x = -s * 0.44;
      jiangRig.pelvis.position.y += Math.abs(s) * 0.04;
    } else if (b.state === 'idle') {
      jiangRig.pelvis.position.y += Math.sin(t * 2.0) * 0.025;
    } else if (b.state === 'attack' && b.moveId) {
      const move = BOSS_MOVES[b.moveId];
      const hit = move.hits[b.hitIndex] || move.hits[0];
      if (b.inRecovery) {
        jiangRig.pelvis.rotation.x = -0.18;
      } else if (move.isCharge) {
        if (b.hitFrame < hit.startup) {
          jiangRig.pelvis.position.y -= 0.12;
          jiangRig.pelvis.rotation.x = -0.22;
          jiangRig.leftArm.rotation.set(0.95, 0.2, -0.35);
          jiangRig.rightArm.rotation.set(0.95, -0.2, 0.35);
        } else {
          jiangRig.pelvis.rotation.x = -0.44;
          jiangRig.leftArm.rotation.set(1.38, 0.15, -0.2);
          jiangRig.rightArm.rotation.set(1.38, -0.15, 0.2);
        }
      } else if (b.hitFrame < hit.startup) {
        const w = b.hitFrame / Math.max(1, hit.startup);
        jiangRig.rightArm.rotation.set(2.35 * w, -0.2 * w, 0.35 * w);
        jiangRig.pelvis.rotation.y = -0.45 * w;
      } else {
        jiangRig.rightArm.rotation.set(1.25, 0.45, -0.15);
        jiangRig.leftArm.rotation.set(0.95, -0.3, 0.15);
        jiangRig.pelvis.rotation.set(-0.24, 0.55, 0);
      }
    } else if (b.state === 'pillar_stun' || b.state === 'guard_broken') {
      const sway = Math.sin(t * 9.5) * 0.22;
      jiangRig.pelvis.position.y -= 0.14;
      jiangRig.pelvis.rotation.set(-0.32, 0, sway);
      jiangRig.leftArm.rotation.set(0.18, 0, -0.48);
      jiangRig.rightArm.rotation.set(0.18, 0, 0.48);
    } else if (b.state === 'stagger') {
      jiangRig.pelvis.rotation.x = 0.32;
      jiangRig.leftArm.rotation.set(0.3, 0, -0.55);
      jiangRig.rightArm.rotation.set(0.3, 0, 0.55);
    } else if (b.state === 'phase_shift') {
      const roar = Math.sin(t * 14) * 0.08;
      jiangRig.pelvis.rotation.x = 0.24 + roar;
      jiangRig.leftArm.rotation.set(2.2, 0.2, -0.55);
      jiangRig.rightArm.rotation.set(2.2, -0.2, 0.55);
    } else if (b.state === 'dead') {
      jiangRig.root.position.y = 0.28;
      jiangRig.root.rotation.x = -Math.PI * 0.48;
    }

    bossRing.position.set(b.x, 0.032, b.z);
    if (b.state === 'guard_broken') {
      bossRing.material.color.setHex(0xd4473a);
      bossRing.material.opacity = 0.65 + 0.3 * Math.sin(t * 14);
    } else if (b.wineWetFrames > 0) {
      bossRing.material.color.setHex(0xf4c476);
      bossRing.material.opacity = 0.55;
    } else {
      bossRing.material.color.setHex(0xe2a458);
      bossRing.material.opacity = engine.lockOn ? 0.26 : 0.08;
    }
  }

  function updateCamera(dt) {
    const p = engine.player;
    const b = engine.boss;
    const snap = engine.getSnapshot();

    if (snap.isP3Finisher) {
      cinematicOrbit += dt * 0.72;
      const midX = (p.x + b.x) * 0.5;
      const midZ = (p.z + b.z) * 0.5;
      const radius = 3.65;
      const ang = cameraYaw + 0.68 + Math.sin(cinematicOrbit) * 0.35;
      const cx = Math.max(-9.8, Math.min(9.8, midX + Math.sin(ang) * radius));
      const cz = Math.max(-7.8, Math.min(8.2, midZ + Math.cos(ang) * radius));
      camera.position.lerp(new THREE.Vector3(cx, 1.38, cz), Math.min(1, dt * 8));
      camera.lookAt(midX, 1.15, midZ);
      currentFov += (49 - currentFov) * Math.min(1, dt * 9);
      camera.fov = currentFov;
      camera.updateProjectionMatrix();
      return;
    }

    if (engine.lockOn && engine.mode === 'playing') {
      const toBossYaw = Math.atan2(-(b.x - p.x), -(b.z - p.z));
      let diff = ((toBossYaw - cameraYaw + Math.PI) % (Math.PI * 2)) - Math.PI;
      if (diff < -Math.PI) diff += Math.PI * 2;
      cameraYaw += diff * Math.min(1, dt * 6.5);
    }

    const distBack = 4.65;
    const sideRight = 0.72;
    const camHeight = 2.18 + Math.sin(cameraPitch) * 1.45;

    const fwdX = -Math.sin(cameraYaw);
    const fwdZ = -Math.cos(cameraYaw);
    const rightX = Math.cos(cameraYaw);
    const rightZ = -Math.sin(cameraYaw);

    let desiredX = Math.max(-10.1, Math.min(10.1, p.x - fwdX * distBack + rightX * sideRight));
    let desiredZ = Math.max(-8.1, Math.min(8.6, p.z - fwdZ * distBack + rightZ * sideRight));
    let desiredY = camHeight;

    if (engine.shakeFrames > 0) {
      const s = engine.shakeIntensity * (engine.shakeFrames / 12);
      desiredX += (Math.random() - 0.5) * s;
      desiredY += (Math.random() - 0.5) * s * 0.7;
    }

    camera.position.lerp(new THREE.Vector3(desiredX, desiredY, desiredZ), Math.min(1, dt * 10));
    const lookX = engine.lockOn ? p.x * 0.42 + b.x * 0.58 : p.x + fwdX * 4.5;
    const lookZ = engine.lockOn ? p.z * 0.42 + b.z * 0.58 : p.z + fwdZ * 4.5;
    camera.lookAt(lookX, 1.32, lookZ);

    const targetFov = engine.hitstopFrames > 0 ? 54.5 : 60;
    currentFov += (targetFov - currentFov) * Math.min(1, dt * 12);
    if (Math.abs(camera.fov - currentFov) > 0.05) {
      camera.fov = currentFov;
      camera.updateProjectionMatrix();
    }
  }

  function handleEngineEvents() {
    const events = engine.drainEvents();
    for (const ev of events) {
      if (ev.type === 'callout') {
        pushCallout(ev.text, ev.tone);
      } else if (ev.type === 'hit') {
        audio.playHit(ev.heavy);
        vfx.spawnHitSparks(ev.x, 1.32, ev.z, ev.heavy, 'gold');
        if (ev.heavy) vfx.spawnDustBurst(ev.x, ev.z, 10, 0.5);
        const s = projectToScreen(ev.x, 1.35, ev.z);
        fx.burst(s.x, s.y, ev.heavy ? '#F4C476' : '#F3ECE0', ev.heavy ? 20 : 10, ev.heavy ? 280 : 180, ev.heavy ? 3.8 : 2.8);
        if (ev.heavy) triggerFlash('gold');
      } else if (ev.type === 'parry') {
        audio.playParry();
        audio.playCrowdHype();
        triggerFlash('gold');
        vfx.spawnHitSparks(ev.x, 1.32, ev.z, true, 'gold');
        vfx.spawnShockwave(ev.x, 1.25, ev.z, 0xffe296, 3.6, 0.36, true);
        crowd.cheer(1.0, ['好！', '漂亮！', '硬气！'], 2);
        const s = projectToScreen(ev.x, 1.3, ev.z);
        fx.burst(s.x, s.y, '#FFE49E', 28, 350, 4.0);
      } else if (ev.type === 'block') {
        audio.playBlock();
        vfx.spawnHitSparks(ev.x, 1.22, ev.z, false, 'white');
        const s = projectToScreen(ev.x, 1.2, ev.z);
        fx.burst(s.x, s.y, '#D9D0BE', 10, 160, 2.5);
      } else if (ev.type === 'danger') {
        audio.playDanger();
      } else if (ev.type === 'vat_broken') {
        audio.playVatBreak();
        vfx.spawnVatShatter(ev.x, ev.z, Boolean(ev.small));
        const s = projectToScreen(ev.x, 0.7, ev.z);
        fx.burst(s.x, s.y, '#D98E32', 30, 290, 4.2);
      } else if (ev.type === 'table_broken') {
        audio.playPillarCrash();
        vfx.spawnTableFlipDebris(ev.x, ev.z);
        const s = projectToScreen(ev.x, 0.8, ev.z);
        fx.burst(s.x, s.y, '#8B623E', 22, 260, 4.2);
      } else if (ev.type === 'phase_shift') {
        if (ev.phase === 2) {
          audio.playPillarCrash();
          vfx.spawnTableFlipDebris(ev.tableX ?? ev.x, ev.tableZ ?? ev.z);
          vfx.spawnShockwave(ev.x, 0.2, ev.z, 0xd4473a, 4.8, 0.48, false);
          crowd.cheer(1.1, ['当心！', '掀桌了！'], 2);
        } else if (ev.phase === 3) {
          audio.playVatBreak();
          vfx.spawnPhase3WineSmash(ev.x, ev.z);
          crowd.cheer(1.2, ['狠人！', '拼命了！'], 2);
        }
      } else if (ev.type === 'drink_start') {
        audio.playDrink();
      } else if (ev.type === 'feint_counter') {
        audio.playFeintCounter();
        audio.playCrowdHype();
        triggerFlash('gold');
        vfx.spawnHitSparks(ev.x, 1.35, ev.z, true, 'gold');
        vfx.spawnShockwave(ev.x, 1.25, ev.z, 0xffd886, 4.2, 0.42, true);
        vfx.spawnDustBurst(ev.x, ev.z, 12, 0.55);
        crowd.cheer(1.25, ['漂亮！', '好计策！', '痛快！'], 3);
        const s = projectToScreen(ev.x, 1.35, ev.z);
        fx.burst(s.x, s.y, '#FFD886', 34, 340, 4.4);
      } else if (ev.type === 'yuanyang') {
        audio.playYuanyang();
        audio.playCrowdHype();
        triggerFlash('gold');
        vfx.spawnYuanyangImpact(ev.x, ev.z);
        crowd.cheer(1.45, ['痛快！', '好脚法！', '漂亮！'], 3);
        const s = projectToScreen(ev.x, 1.3, ev.z);
        fx.burst(s.x, s.y, '#FFD886', 40, 410, 4.6);
      } else if (ev.type === 'guard_break') {
        vfx.spawnShockwave(ev.x, 1.1, ev.z, 0xd4473a, 4.4, 0.46, true);
        crowd.cheer(1.3, ['好！', '破防了！', '痛快！'], 3);
      } else if (ev.type === 'pillar_crash') {
        audio.playPillarCrash();
        audio.playCrowdHype();
        triggerFlash('gold');
        vfx.spawnDustBurst(ev.x, ev.z, 22, 0.9);
        vfx.spawnShockwave(ev.x, 1.2, ev.z, 0xf4c476, 4.5, 0.46, true);
        crowd.cheer(1.35, ['漂亮！', '撞晕了！', '痛快！'], 3);
      } else if (ev.type === 'whoosh' || ev.type === 'throw') {
        audio.playWhoosh();
        if (engine.player.state === 'dodge') {
          vfx.spawnDustBurst(engine.player.x, engine.player.z, 6, 0.3);
        }
      } else if (ev.type === 'hiccup') {
        audio.playHiccup();
      } else if (ev.type === 'player_hit') {
        audio.playHit(true);
        vfx.spawnHitSparks(engine.player.x, 1.2, engine.player.z, true, 'red');
        triggerFlash('red');
        stage.classList.remove('shake');
        void stage.offsetWidth;
        stage.classList.add('shake');
      } else if (ev.type === 'victory') {
        audio.playCrowdCheer();
        triggerFlash('gold');
        vfx.spawnYuanyangImpact(engine.boss.x, engine.boss.z);
        crowd.cheer(1.8, ['好！', '漂亮！', '痛快！', '行者威武！'], 5);
      }
    }
  }

  let lastLogHash = '';
  function updateHUD() {
    const snap = engine.getSnapshot();
    const tier = snap.drunkTier;
    stage.dataset.drunkTier = tier.id;

    const bossHpPct = (snap.bossHp / snap.bossMaxHp) * 100;
    const bossTrailPct = (snap.bossHpTrail / snap.bossMaxHp) * 100;
    dom.bossHpFill.style.width = `${bossHpPct.toFixed(2)}%`;
    dom.bossHpTrail.style.width = `${bossTrailPct.toFixed(2)}%`;
    dom.bossHpText.textContent = `${Math.ceil(snap.bossHp)} / ${snap.bossMaxHp}`;

    const bossPosHalf = (snap.bossPosture / snap.bossPostureMax) * 50;
    dom.bossPostureLeft.style.width = `${bossPosHalf.toFixed(2)}%`;
    dom.bossPostureRight.style.width = `${bossPosHalf.toFixed(2)}%`;
    dom.bossPostureTrack.classList.toggle('broken', snap.canExecute);

    dom.phaseDots.forEach((dot) => {
      const ph = Number(dot.dataset.phase);
      dot.classList.toggle('active', ph >= snap.bossPhase);
    });

    const suspPct = Math.round(snap.suspicion * 100);
    dom.bossSuspFill.style.width = `${suspPct}%`;
    dom.bossSuspFill.style.backgroundColor = suspPct >= 60 ? '#D4473A' : '#E2A458';
    dom.bossSuspText.textContent = `${suspPct}%`;

    if (snap.unblockableWarning) {
      dom.dangerLabel.textContent = snap.unblockableWarning.label;
      dom.dangerCue.classList.add('visible');
    } else {
      dom.dangerCue.classList.remove('visible');
    }
    dom.feintChainCue.classList.toggle('visible', snap.feintChainActive);
    dom.breakCue.classList.toggle('visible', snap.canExecute);

    const hpPct = (snap.playerHp / snap.playerMaxHp) * 100;
    const bleedTotalPct = Math.min(100, ((snap.playerHp + snap.pendingBleed) / snap.playerMaxHp) * 100);
    dom.playerHpFill.style.width = `${hpPct.toFixed(2)}%`;
    dom.playerHpBleed.style.width = `${bleedTotalPct.toFixed(2)}%`;
    dom.playerHpBleed.classList.toggle('pulsing', snap.pendingBleed > 0.2);
    dom.playerHpText.textContent = `${Math.ceil(snap.playerHp)} / ${snap.playerMaxHp}`;
    dom.bleedIndicator.hidden = snap.pendingBleed <= 0.2;
    dom.bleedValue.textContent = snap.pendingBleed.toFixed(1);

    dom.courageOrbs.forEach((orb, idx) => {
      const slotFill = Math.max(0, Math.min(100, snap.courage - idx * 100));
      orb.querySelector('.orb-fill').style.width = `${slotFill.toFixed(1)}%`;
      orb.classList.toggle('filled', slotFill >= 100);
      orb.classList.toggle('ready-pulse', snap.courage >= 200 && idx < 2);
    });
    dom.courageText.textContent = `${Math.floor(snap.courage)}`;

    const liquidY = 120 - (snap.drunk / 100) * 100;
    dom.gourdLiquidRect.setAttribute('y', liquidY.toFixed(1));
    dom.gourdWave.setAttribute(
      'd',
      `M0 ${liquidY.toFixed(1)} Q22 ${(liquidY - 4).toFixed(1)} 44 ${liquidY.toFixed(1)} T88 ${liquidY.toFixed(1)} L88 130 L0 130 Z`
    );
    const [botCol, topCol] = DRUNK_GRADIENTS[tier.id];
    dom.liquidBottom.setAttribute('stop-color', botCol);
    dom.liquidTop.setAttribute('stop-color', topCol);
    dom.drunkTierName.textContent = tier.name;
    dom.drunkValue.textContent = `${Math.round(snap.drunk)}`;
    dom.gourdChargeDots.forEach((d, idx) => d.classList.toggle('filled', idx < snap.gourdCharges));

    dom.tierStats.textContent = `伤 ×${tier.dmgMult.toFixed(2)} · 破 ×${tier.postureMult.toFixed(2)} · 胆 ×${tier.courageMult.toFixed(2)}`;

    if (snap.heldProp) {
      const throwKey = inputMode === 'gamepad' ? 'RB' : 'E';
      dom.heldPropPill.textContent =
        snap.heldProp.kind === 'stool'
          ? `手持：木凳（剩余 ${snap.heldProp.uses}/3 次重砸 · 按 ${throwKey} 投掷）`
          : `手持：小酒坛（按 ${throwKey} 掷出致盲）`;
    } else {
      const pickKey = inputMode === 'gamepad' ? 'RB' : 'E';
      dom.heldPropPill.textContent = `空手拳脚（靠近木凳/酒坛按 ${pickKey} 抄家伙）`;
    }

    const pPosHalf = (snap.playerPosture / snap.playerPostureMax) * 50;
    dom.playerPostureLeft.style.width = `${pPosHalf.toFixed(2)}%`;
    dom.playerPostureRight.style.width = `${pPosHalf.toFixed(2)}%`;
    dom.playerPostureWrap.classList.toggle('active', snap.playerPosture > 1);

    dom.wetStatus.hidden = snap.wetZoneSec <= 0;
    if (!dom.wetStatus.hidden) {
      dom.wetStatus.textContent = `酒缸湿滑区 ${snap.wetZoneSec.toFixed(1)}s（敌急停/受重击 +18 破架）`;
    }
    dom.bossWetStatus.hidden = snap.bossWineWetSec <= 0;
    if (!dom.bossWetStatus.hidden) {
      dom.bossWetStatus.textContent = `蒋门神酒湿 ${snap.bossWineWetSec.toFixed(1)}s（架势 ×1.15）`;
    }
    dom.hiccupStatus.hidden = !(snap.playerState === 'staggered' && snap.staggerKind === 'hiccup');

    const logHash = snap.combatLog.join('|');
    if (logHash !== lastLogHash) {
      lastLogHash = logHash;
      dom.combatLog.innerHTML = '';
      for (const line of snap.combatLog) {
        const li = document.createElement('li');
        li.textContent = line;
        dom.combatLog.appendChild(li);
      }
    }

    if ((snap.mode === 'victory' || snap.mode === 'defeat') && !endShown) {
      endShown = true;
      if (document.pointerLockElement) document.exitPointerLock();
      const win = snap.mode === 'victory';
      const rank = snap.rank || engine.computeBattleRank();
      dom.endSeal.textContent = rank.seal;
      dom.endSubtitle.textContent = win ? '第三回 · 快活林大捷 · 战绩评定' : '第三回 · 力竭暂退 · 战绩评定';
      dom.endTitle.textContent = win ? `醉打蒋门神 · ${rank.title}` : `一时失手 · ${rank.title}`;
      dom.endDesc.textContent = rank.comment;

      dom.endRankStamp.className = `rank-stamp tier-${rank.tier}`;
      dom.endRankTitle.textContent = rank.title;

      const rows = [
        ['战斗耗时', `${snap.elapsedSec.toFixed(1)}s`],
        ['精准弹反', `${snap.stats.parries} 次`],
        ['佯醉识破', `${snap.stats.feintCounters} 次`],
        ['砸破酒缸', `${snap.stats.vatsBroken} 口`],
        ['撞柱晕眩', `${snap.stats.pillarStuns} 次`],
        ['鸳鸯脚', `${snap.stats.yuanyangs} 次`],
        ['开场烈酒', `${snap.stats.warmupBowls} 碗`],
        ['最高醉意', `${snap.stats.maxDrunk}`],
      ];
      dom.endStats.innerHTML = rows
        .map(([k, v]) => `<div class="stat-cell"><dt>${k}</dt><dd>${v}</dd></div>`)
        .join('');
      dom.overlayEnd.hidden = false;
    }
  }

  window.__DEMO__ = {
    ready: true,
    engine,
    vfx,
    crowd,
    setWarmupBowls: (n) => setWarmupBowls(n, true),
    setInputMode: (m) => setInputMode(m),
    start: (bowls = warmupBowls) => startOrRestart(bowls, false),
    getSnapshot: () => engine.getSnapshot(),
    stepFrames: (n, inputOverride = null) => {
      for (let i = 0; i < n; i++) {
        engine.step(inputOverride || readLiveInput(null));
        handleEngineEvents();
      }
      vfx.update(FIXED_DT * Math.max(1, n * 0.25));
      syncArenaPropsVisuals();
      animateCharacters(engine.elapsedSec);
      updateCamera(FIXED_DT);
      updateHUD();
      crowd.update(FIXED_DT * 2, performance.now() * 0.001, camera);
      renderer.render(scene, camera);
    },
    bufferAction: (act) => engine.bufferAction(act),
    breakVatA: () => {
      engine.breakVat(engine.vats[0], '砸破大酒缸 A');
      handleEngineEvents();
      syncArenaPropsVisuals();
      updateHUD();
      crowd.update(0.016, performance.now() * 0.001, camera);
    },
    triggerFeintCounterDemo: () => {
      engine.player.x = 0;
      engine.player.z = 0.2;
      engine.boss.x = 0;
      engine.boss.z = -1.9;
      engine.player.drunk = 66;
      engine.player.state = 'feint';
      engine.player.feintHeld = true;
      engine._startBossMove('taunt_cleave');
      engine.boss.hitFrame = 22;
      engine.bufferAction('dodge');
      handleEngineEvents();
      vfx.update(0.05);
      syncArenaPropsVisuals();
      animateCharacters(engine.elapsedSec);
      updateCamera(FIXED_DT);
      updateHUD();
      crowd.update(0.05, performance.now() * 0.001, camera);
      renderer.render(scene, camera);
    },
    triggerPhase2FlipDemo: () => {
      engine.boss.hp = 795;
      engine._checkBossPhaseAndOutcome();
      handleEngineEvents();
      vfx.update(0.08);
      syncArenaPropsVisuals();
      animateCharacters(engine.elapsedSec);
      updateCamera(FIXED_DT);
      updateHUD();
      crowd.update(0.08, performance.now() * 0.001, camera);
      renderer.render(scene, camera);
    },
    triggerPhase3SmashDemo: () => {
      engine.boss.phase = 2;
      engine.boss.hp = 340;
      engine._checkBossPhaseAndOutcome();
      handleEngineEvents();
      vfx.update(0.08);
      syncArenaPropsVisuals();
      animateCharacters(engine.elapsedSec);
      updateCamera(FIXED_DT);
      updateHUD();
      crowd.update(0.08, performance.now() * 0.001, camera);
      renderer.render(scene, camera);
    },
    triggerVictoryDemo: () => {
      engine.stats.parries = 3;
      engine.stats.feintCounters = 2;
      engine.stats.yuanyangs = 2;
      engine.stats.vatsBroken = 1;
      engine.stats.pillarStuns = 1;
      engine.elapsedSec = 42.6;
      engine.boss.phase = 3;
      engine.boss.hp = 0;
      engine._checkBossPhaseAndOutcome();
      handleEngineEvents();
      vfx.update(0.08);
      syncArenaPropsVisuals();
      animateCharacters(engine.elapsedSec);
      updateCamera(0.15);
      updateHUD();
      crowd.update(0.08, performance.now() * 0.001, camera);
      renderer.render(scene, camera);
    },
  };

  let prevMs = performance.now();
  let accumulator = 0;

  function frame(nowMs) {
    requestAnimationFrame(frame);
    const dt = Math.min(0.1, (nowMs - prevMs) / 1000);
    prevMs = nowMs;

    const tSec = nowMs * 0.001;
    banners.forEach((b, i) => {
      b.rotation.x = Math.sin(tSec * 2.2 + i) * 0.14;
      b.rotation.z = Math.cos(tSec * 1.4 + i) * 0.05;
    });

    if (warmupDrinkAnim > 0) warmupDrinkAnim = Math.max(0, warmupDrinkAnim - dt);

    const gp = gamepad.poll();
    if (gp.active) {
      audio.unlock();
      if (inputMode !== 'gamepad') setInputMode('gamepad');
      if (gp.startPressed) {
        if (engine.mode === 'title' || engine.mode === 'victory' || engine.mode === 'defeat') {
          startOrRestart(warmupBowls, false);
        }
      }
      if (gp.toggleLock && engine.mode === 'playing') {
        dom.btnLock.click();
      }
      if (engine.mode === 'playing') {
        cameraYaw += gp.camDeltaYaw;
        cameraPitch = Math.max(0.06, Math.min(0.62, cameraPitch + gp.camDeltaPitch));
        for (const act of gp.actions) engine.bufferAction(act);
      } else if (engine.mode === 'title' && gp.actions.includes('drink')) {
        setWarmupBowls(warmupBowls + 1, true);
      }
    }

    if (engine.mode === 'playing') {
      accumulator += dt;
      const input = readLiveInput(gp.connected ? gp : null);
      let steps = 0;
      while (accumulator >= FIXED_DT && steps < 6) {
        engine.step(input);
        accumulator -= FIXED_DT;
        steps += 1;
      }
      handleEngineEvents();
    } else {
      accumulator = 0;
    }

    if (flashTimer > 0) {
      flashTimer -= dt;
      if (flashTimer <= 0) dom.hitFlash.classList.remove('active-gold', 'active-red');
    }

    vfx.update(dt);
    syncArenaPropsVisuals();
    animateCharacters(tSec);
    updateCamera(dt);
    updateHUD();
    crowd.update(dt, tSec, camera);
    fx.updateAndDraw(dt);
    renderer.render(scene, camera);
  }

  syncArenaPropsVisuals();
  animateCharacters(0);
  updateCamera(0.1);
  updateHUD();
  requestAnimationFrame(frame);

  window.addEventListener('resize', () => {
    const w = mount.clientWidth;
    const h = Math.max(1, mount.clientHeight);
    camera.aspect = w / h;
    camera.updateProjectionMatrix();
    renderer.setSize(w, h);
    fx.resize();
  });
}

initPlayableDemo();
