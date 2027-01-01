/**
 * Kuaihuolin 3D Playable Demo — Three.js v0.170.0 Renderer + Northern Song HUD + Input Loop.
 * Offline zero-CDN: reuses ../web-character-lab/vendor/ and ../web-character-lab/assets/models/.
 */

import * as THREE from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { CombatAudio } from './audio.js';
import { CombatEngine, FIXED_DT, PLAYER_ATTACKS, BOSS_MOVES } from './core.js';

const MODEL_BASE = '../web-character-lab/assets/models';

const DRUNK_GRADIENTS = {
  sober: ['#C8BFAA', '#ECE5D5'],
  tipsy: ['#C6822A', '#F4CE88'],
  high: ['#D97B1E', '#FFD886'],
  drunk: ['#8F241B', '#E96A5B'],
};

/** Build a subtle offline Northern Song bluestone courtyard tile texture */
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
      // Warm dust speckle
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

/** 2D FX Particle Overlay (parry sparks, amber wine splash, wood splinters) */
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

  burst(sx, sy, color, count = 22, speed = 260, size = 3.5) {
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

  // DOM HUD refs
  const dom = {
    btnStart: document.getElementById('btn-start'),
    btnRestartEnd: document.getElementById('btn-restart-end'),
    btnRestartTop: document.getElementById('btn-restart-top'),
    btnSway: document.getElementById('btn-sway'),
    btnAudio: document.getElementById('btn-audio'),
    btnLock: document.getElementById('btn-lock'),
    overlayStart: document.getElementById('overlay-start'),
    overlayEnd: document.getElementById('overlay-end'),
    endSeal: document.getElementById('end-seal'),
    endSubtitle: document.getElementById('end-subtitle'),
    endTitle: document.getElementById('end-title'),
    endDesc: document.getElementById('end-desc'),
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

  // Three.js Scene setup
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
  scene.fog = new THREE.FogExp2(0x3a2d20, 0.017);

  const camera = new THREE.PerspectiveCamera(60, mount.clientWidth / Math.max(1, mount.clientHeight), 0.1, 150);
  camera.position.set(1.3, 2.5, 8.2);

  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
  renderer.setSize(mount.clientWidth, mount.clientHeight);
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  renderer.toneMapping = THREE.ACESFilmicToneMapping;
  renderer.toneMappingExposure = 1.14;
  mount.appendChild(renderer.domElement);

  // Afternoon warm sun + cool stone rim + gentle fill
  scene.add(new THREE.HemisphereLight(0xffdca8, 0x3b4046, 0.88));
  const sun = new THREE.DirectionalLight(0xffcc80, 2.3);
  sun.position.set(14, 16, 10);
  sun.castShadow = true;
  sun.shadow.mapSize.set(2048, 2048);
  sun.shadow.bias = -0.0005;
  sun.shadow.camera.near = 2;
  sun.shadow.camera.far = 52;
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
  function addFence(x, z, w, d, h = 1.6) {
    const m = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), fenceMat);
    m.position.set(x, h / 2, z);
    m.castShadow = true;
    m.receiveShadow = true;
    scene.add(m);
  }
  addFence(-11, 0, 0.35, 18);
  addFence(11, 0, 0.35, 18);
  addFence(-9.5, -9, 3.0, 0.35, 1.85);
  addFence(9.5, -9, 3.0, 0.35, 1.85);
  addFence(-6.6, 9, 8.8, 0.35, 1.35);
  addFence(6.6, 9, 8.8, 0.35, 1.35);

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

  // 3. Destructible Baxian Tables (×2) + Decorative Table Gourd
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

  // Active flying projectile meshes pool
  const projMeshes = new Map();

  // 6. Bind Wu Song (1.80m) & Jiang Menshen (2.08m) hierarchical rigs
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

  // Attach held prop visuals to Wu Song's right hand!
  const handSocket = new THREE.Group();
  handSocket.position.set(0.03, -0.58, -0.10);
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

  // Boss Wine-Wet sheen highlight ring & Guard-Break aura under Boss
  const bossRing = new THREE.Mesh(
    new THREE.RingGeometry(0.78, 0.95, 32),
    new THREE.MeshBasicMaterial({ color: 0xe2a458, side: THREE.DoubleSide, transparent: true, opacity: 0.5 })
  );
  bossRing.rotation.x = -Math.PI / 2;
  bossRing.position.y = 0.03;
  scene.add(bossRing);

  // ===== Input & Camera State =====
  const keys = new Set();
  let cameraYaw = 0;
  let cameraPitch = 0.22;
  let currentFov = 60;
  let targetFov = 60;
  let pointerLocked = false;
  let flashTimer = 0;
  let endShown = false;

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

  function startOrRestart(tryLock = false) {
    audio.unlock();
    engine.startMatch();
    endShown = false;
    dom.overlayStart.hidden = true;
    dom.overlayEnd.hidden = true;
    cameraYaw = 0;
    cameraPitch = 0.22;
    syncArenaPropsVisuals();
    if (tryLock && renderer.domElement.requestPointerLock) {
      try {
        Promise.resolve(renderer.domElement.requestPointerLock()).catch(() => {});
      } catch {
        // Headless or browser gesture policy may ignore pointer lock cleanly
      }
    }
  }

  dom.btnStart.disabled = false;
  dom.btnStart.textContent = '踏入快活林（开始试玩）';
  dom.btnStart.addEventListener('click', () => startOrRestart(true));
  dom.btnRestartEnd.addEventListener('click', () => startOrRestart(false));
  dom.btnRestartTop.addEventListener('click', () => startOrRestart(false));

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
    const code = e.code;
    if (['Space', 'Tab'].includes(code)) e.preventDefault();
    if (keys.has(code)) return;
    keys.add(code);

    if (code === 'KeyM') {
      dom.btnAudio.click();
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

  function readLiveInput() {
    let moveX = 0;
    let moveZ = 0;
    if (keys.has('KeyA') || keys.has('ArrowLeft')) moveX -= 1;
    if (keys.has('KeyD') || keys.has('ArrowRight')) moveX += 1;
    if (keys.has('KeyW') || keys.has('ArrowUp')) moveZ -= 1;
    if (keys.has('KeyS') || keys.has('ArrowDown')) moveZ += 1;
    return {
      moveX,
      moveZ,
      cameraYaw,
      guardHeld: keys.has('KeyF') || keys.has('ShiftLeft') || keys.has('ShiftRight'),
      feintHeld: keys.has('KeyQ'),
    };
  }

  // ===== Visual Sync Helpers =====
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
    // Sync held prop in Wu Song's right hand
    heldStoolMesh.visible = Boolean(engine.player.heldProp && engine.player.heldProp.kind === 'stool');
    heldJarMesh.visible = Boolean(engine.player.heldProp && engine.player.heldProp.kind === 'jar');

    // Sync active flying projectiles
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

  /** Procedural hierarchical pose driver for Wu Song & Jiang Menshen (right-hand rule verified!) */
  function animateCharacters(t) {
    const p = engine.player;
    const b = engine.boss;

    // --- WU SONG ---
    wusongRig.root.position.set(p.x, p.y, p.z);
    wusongRig.root.rotation.set(0, p.facing, 0);
    wusongRig.pelvis.position.y = wusongRig.basePelvisY;
    wusongRig.pelvis.rotation.set(0, 0, 0);
    wusongRig.leftArm.rotation.set(0.56, 0.14, -0.16);
    wusongRig.rightArm.rotation.set(0.74, -0.16, 0.18);
    wusongRig.leftLeg.rotation.set(0.14, 0, -0.04);
    wusongRig.rightLeg.rotation.set(-0.14, 0, 0.04);

    const speed = Math.hypot(p.vx, p.vz);
    if (p.state === 'locomotion') {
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
      // Iconic drunken lure: shoulders dropped, swaying exposed center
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
      // Signature leaping double heart-kick ("玉环步 · 鸳鸯脚")
      const k = Math.sin(Math.min(1, p.stateFrame / 36) * Math.PI);
      wusongRig.root.position.y = 0.28 * k;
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
        const j = Math.sin(t * 20) * 0.14;
        wusongRig.pelvis.rotation.set(0.18 + j, 0, Math.sin(t * 8) * 0.22);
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

    // --- JIANG MENSHEN ---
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

    // Boss ground target indicator ring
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

  /** Over-the-shoulder camera with lock-on framing, hitstop FOV punch, and micro-shake */
  function updateCamera(dt) {
    const p = engine.player;
    const b = engine.boss;

    if (engine.lockOn && engine.mode === 'playing') {
      const toBossYaw = Math.atan2(-(b.x - p.x), -(b.z - p.z));
      let diff = ((toBossYaw - cameraYaw + Math.PI) % (Math.PI * 2)) - Math.PI;
      if (diff < -Math.PI) diff += Math.PI * 2;
      cameraYaw += diff * Math.min(1, dt * 6.5);
    }

    // Position camera behind & slightly right of Wu Song's shoulder (classic OTS)
    const distBack = 4.65;
    const sideRight = 0.72;
    const camHeight = 2.18 + Math.sin(cameraPitch) * 1.45;

    const fwdX = -Math.sin(cameraYaw);
    const fwdZ = -Math.cos(cameraYaw);
    const rightX = Math.cos(cameraYaw);
    const rightZ = -Math.sin(cameraYaw);

    let desiredX = p.x - fwdX * distBack + rightX * sideRight;
    let desiredZ = p.z - fwdZ * distBack + rightZ * sideRight;
    let desiredY = camHeight;

    // Keep camera inside courtyard walls
    desiredX = Math.max(-10.1, Math.min(10.1, desiredX));
    desiredZ = Math.max(-8.1, Math.min(8.6, desiredZ));

    // Micro camera shake
    if (engine.shakeFrames > 0) {
      const s = engine.shakeIntensity * (engine.shakeFrames / 12);
      desiredX += (Math.random() - 0.5) * s;
      desiredY += (Math.random() - 0.5) * s * 0.7;
    }

    camera.position.lerp(new THREE.Vector3(desiredX, desiredY, desiredZ), Math.min(1, dt * 10));

    // Look at midpoint biased toward Boss when locked on
    const lookX = engine.lockOn ? p.x * 0.42 + b.x * 0.58 : p.x + fwdX * 4.5;
    const lookZ = engine.lockOn ? p.z * 0.42 + b.z * 0.58 : p.z + fwdZ * 4.5;
    const lookY = 1.32;
    camera.lookAt(lookX, lookY, lookZ);

    // Dynamic FOV punch
    targetFov = engine.hitstopFrames > 0 ? 54.5 : 60;
    currentFov += (targetFov - currentFov) * Math.min(1, dt * 12);
    if (Math.abs(camera.fov - currentFov) > 0.05) {
      camera.fov = currentFov;
      camera.updateProjectionMatrix();
    }
  }

  /** Process engine combat events -> Audio + Particles + Flash + Callouts */
  function handleEngineEvents() {
    const events = engine.drainEvents();
    for (const ev of events) {
      if (ev.type === 'callout') {
        pushCallout(ev.text, ev.tone);
      } else if (ev.type === 'hit') {
        audio.playHit(ev.heavy);
        const s = projectToScreen(ev.x, 1.35, ev.z);
        fx.burst(s.x, s.y, ev.heavy ? '#F4C476' : '#F3ECE0', ev.heavy ? 24 : 12, ev.heavy ? 290 : 190, ev.heavy ? 4 : 3);
        if (ev.heavy) triggerFlash('gold');
      } else if (ev.type === 'parry') {
        audio.playParry();
        triggerFlash('gold');
        const s = projectToScreen(ev.x, 1.3, ev.z);
        fx.burst(s.x, s.y, '#FFE49E', 32, 360, 4.2);
      } else if (ev.type === 'block') {
        audio.playBlock();
        const s = projectToScreen(ev.x, 1.2, ev.z);
        fx.burst(s.x, s.y, '#D9D0BE', 10, 160, 2.5);
      } else if (ev.type === 'danger') {
        audio.playDanger();
      } else if (ev.type === 'vat_broken') {
        audio.playVatBreak();
        const s = projectToScreen(ev.x, 0.7, ev.z);
        fx.burst(s.x, s.y, '#D98E32', 36, 300, 4.5);
        fx.burst(s.x, s.y, '#5A3622', 16, 240, 5.0);
      } else if (ev.type === 'table_broken') {
        audio.playPillarCrash();
        const s = projectToScreen(ev.x, 0.8, ev.z);
        fx.burst(s.x, s.y, '#8B623E', 26, 270, 4.5);
      } else if (ev.type === 'drink_start') {
        audio.playDrink();
      } else if (ev.type === 'feint_counter') {
        audio.playFeintCounter();
        triggerFlash('gold');
        const s = projectToScreen(ev.x, 1.35, ev.z);
        fx.burst(s.x, s.y, '#FFD886', 36, 340, 4.4);
      } else if (ev.type === 'yuanyang') {
        audio.playYuanyang();
        triggerFlash('gold');
        const s = projectToScreen(ev.x, 1.3, ev.z);
        fx.burst(s.x, s.y, '#FFD886', 44, 420, 4.8);
      } else if (ev.type === 'pillar_crash') {
        audio.playPillarCrash();
        triggerFlash('gold');
        const s = projectToScreen(ev.x, 1.5, ev.z);
        fx.burst(s.x, s.y, '#D9D0BE', 32, 320, 4.2);
      } else if (ev.type === 'whoosh' || ev.type === 'throw') {
        audio.playWhoosh();
      } else if (ev.type === 'hiccup') {
        audio.playHiccup();
      } else if (ev.type === 'player_hit') {
        audio.playHit(true);
        triggerFlash('red');
        stage.classList.remove('shake');
        void stage.offsetWidth;
        stage.classList.add('shake');
      } else if (ev.type === 'victory') {
        audio.playCrowdCheer();
        triggerFlash('gold');
      }
    }
  }

  /** Sync all HUD elements from immutable core.js CombatSnapshot */
  let lastLogHash = '';
  function updateHUD() {
    const snap = engine.getSnapshot();
    const tier = snap.drunkTier;
    stage.dataset.drunkTier = tier.id;

    // Boss HP + Trail + Posture + Phases + Suspicion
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
      // Phase 1 active: all 3 lit; Phase 2: 2 lit; Phase 3: 1 lit
      dot.classList.toggle('active', ph >= snap.bossPhase);
    });

    const suspPct = Math.round(snap.suspicion * 100);
    dom.bossSuspFill.style.width = `${suspPct}%`;
    dom.bossSuspFill.style.backgroundColor = suspPct >= 60 ? '#D4473A' : '#E2A458';
    dom.bossSuspText.textContent = `${suspPct}%`;

    // Center Cues (Danger / Feint Chain / Break Execution)
    if (snap.unblockableWarning) {
      dom.dangerLabel.textContent = snap.unblockableWarning.label;
      dom.dangerCue.classList.add('visible');
    } else {
      dom.dangerCue.classList.remove('visible');
    }
    dom.feintChainCue.classList.toggle('visible', snap.feintChainActive);
    dom.breakCue.classList.toggle('visible', snap.canExecute);

    // Player HP + Delayed Bleed Ghost
    const hpPct = (snap.playerHp / snap.playerMaxHp) * 100;
    const bleedTotalPct = Math.min(100, ((snap.playerHp + snap.pendingBleed) / snap.playerMaxHp) * 100);
    dom.playerHpFill.style.width = `${hpPct.toFixed(2)}%`;
    dom.playerHpBleed.style.width = `${bleedTotalPct.toFixed(2)}%`;
    dom.playerHpBleed.classList.toggle('pulsing', snap.pendingBleed > 0.2);
    dom.playerHpText.textContent = `${Math.ceil(snap.playerHp)} / ${snap.playerMaxHp}`;
    dom.bleedIndicator.hidden = snap.pendingBleed <= 0.2;
    dom.bleedValue.textContent = snap.pendingBleed.toFixed(1);

    // 3 Courage Orbs (pulse when >= 200 ready for Yuanyang!)
    dom.courageOrbs.forEach((orb, idx) => {
      const slotFill = Math.max(0, Math.min(100, snap.courage - idx * 100));
      orb.querySelector('.orb-fill').style.width = `${slotFill.toFixed(1)}%`;
      orb.classList.toggle('filled', slotFill >= 100);
      orb.classList.toggle('ready-pulse', snap.courage >= 200 && idx < 2);
    });
    dom.courageText.textContent = `${Math.floor(snap.courage)}`;

    // Gourd Liquid SVG (0..100 maps y from 120 down to 20)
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
      dom.heldPropPill.textContent =
        snap.heldProp.kind === 'stool'
          ? `手持：木凳（剩余 ${snap.heldProp.uses}/3 次重砸 · 按 E 投掷）`
          : '手持：小酒坛（按 E 或左键掷出致盲）';
    } else {
      dom.heldPropPill.textContent = '空手拳脚（靠近木凳/酒坛按 E 抄家伙）';
    }

    // Player Bidirectional Posture
    const pPosHalf = (snap.playerPosture / snap.playerPostureMax) * 50;
    dom.playerPostureLeft.style.width = `${pPosHalf.toFixed(2)}%`;
    dom.playerPostureRight.style.width = `${pPosHalf.toFixed(2)}%`;
    dom.playerPostureWrap.classList.toggle('active', snap.playerPosture > 1);

    // Top-right status badges & log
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

    // Victory / Defeat Overlay
    if ((snap.mode === 'victory' || snap.mode === 'defeat') && !endShown) {
      endShown = true;
      if (document.pointerLockElement) document.exitPointerLock();
      const win = snap.mode === 'victory';
      dom.endSeal.textContent = win ? '胜' : '败';
      dom.endSubtitle.textContent = win ? '第三回 · 快活林大捷' : '第三回 · 力竭暂退';
      dom.endTitle.textContent = win ? '醉打蒋门神 · 完胜！' : '一时失手 · 再战快活林';
      dom.endDesc.textContent = win
        ? '武松「玉环步·鸳鸯脚」定音，蒋门神摔翻街心，快活林市井百姓齐声喝彩！'
        : '莫慌，善用 F 10f 精准弹反、按住 Q 佯醉识破与大酒缸湿滑区再战！';

      const rows = [
        ['战斗耗时', `${snap.elapsedSec.toFixed(1)}s`],
        ['精准弹反', `${snap.stats.parries} 次`],
        ['佯醉识破', `${snap.stats.feintCounters} 次`],
        ['玉环步·鸳鸯脚', `${snap.stats.yuanyangs} 次`],
        ['砸破酒缸', `${snap.stats.vatsBroken} 口`],
        ['撞柱晕眩', `${snap.stats.pillarStuns} 次`],
      ];
      dom.endStats.innerHTML = rows
        .map(([k, v]) => `<div class="stat-cell"><dt>${k}</dt><dd>${v}</dd></div>`)
        .join('');
      dom.overlayEnd.hidden = false;
    }
  }

  // Expose clean testing/diagnostic interface for automated verification
  window.__DEMO__ = {
    ready: true,
    engine,
    start: () => startOrRestart(false),
    getSnapshot: () => engine.getSnapshot(),
    stepFrames: (n, inputOverride = null) => {
      for (let i = 0; i < n; i++) {
        engine.step(inputOverride || readLiveInput());
        handleEngineEvents();
      }
      syncArenaPropsVisuals();
      animateCharacters(engine.elapsedSec);
      updateCamera(FIXED_DT);
      updateHUD();
      renderer.render(scene, camera);
    },
    bufferAction: (act) => engine.bufferAction(act),
    breakVatA: () => {
      engine.breakVat(engine.vats[0], '实测砸破大酒缸 A');
      handleEngineEvents();
      syncArenaPropsVisuals();
      updateHUD();
    },
    triggerFeintCounterDemo: () => {
      // Position Wu Song & Jiang face-to-face, drink to tipsy/high, trigger genuine Boss attack -> Feint Counter!
      engine.player.x = 0;
      engine.player.z = 0.2;
      engine.boss.x = 0;
      engine.boss.z = -1.9;
      engine.player.drunk = 66; // 酣畅★
      engine.player.state = 'feint';
      engine.player.feintHeld = true;
      engine._startBossMove('taunt_cleave');
      engine.boss.hitFrame = 22; // within 12f feint window!
      engine.bufferAction('dodge');
      handleEngineEvents();
      syncArenaPropsVisuals();
      animateCharacters(engine.elapsedSec);
      updateCamera(FIXED_DT);
      updateHUD();
      renderer.render(scene, camera);
    },
    triggerDangerDemo: () => {
      engine.boss.phase = 2;
      engine.boss.hp = 720;
      engine._startBossMove('iron_charge');
      handleEngineEvents();
      animateCharacters(engine.elapsedSec);
      updateCamera(FIXED_DT);
      updateHUD();
      renderer.render(scene, camera);
    },
  };

  // ===== Main 60Hz Fixed-Timestep Accumulator Loop =====
  let prevMs = performance.now();
  let accumulator = 0;

  function frame(nowMs) {
    requestAnimationFrame(frame);
    const dt = Math.min(0.1, (nowMs - prevMs) / 1000);
    prevMs = nowMs;

    // Gatehouse red wine banners gentle breeze
    const tSec = nowMs * 0.001;
    banners.forEach((b, i) => {
      b.rotation.x = Math.sin(tSec * 2.2 + i) * 0.14;
      b.rotation.z = Math.cos(tSec * 1.4 + i) * 0.05;
    });

    if (engine.mode === 'playing') {
      accumulator += dt;
      const input = readLiveInput();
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
      if (flashTimer <= 0) {
        dom.hitFlash.classList.remove('active-gold', 'active-red');
      }
    }

    syncArenaPropsVisuals();
    animateCharacters(tSec);
    updateCamera(dt);
    updateHUD();
    fx.updateAndDraw(dt);
    renderer.render(scene, camera);
  }

  // Initial pose & HUD render behind Start Overlay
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
