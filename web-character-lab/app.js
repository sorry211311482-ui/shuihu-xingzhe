// Tab 切换永远可用（即使离线无法加载 Three.js）
const tabs = Array.from(document.querySelectorAll('.tab'));
const panels = {
  arena: document.getElementById('panel-arena'),
  wusong: document.getElementById('panel-wusong'),
  jiang: document.getElementById('panel-jiang'),
  props: document.getElementById('panel-props'),
};

tabs.forEach((tab) => {
  tab.addEventListener('click', () => {
    const key = tab.dataset.tab;
    tabs.forEach((t) => {
      const active = t === tab;
      t.classList.toggle('active', active);
      t.setAttribute('aria-selected', String(active));
    });
    Object.entries(panels).forEach(([k, node]) => node.classList.toggle('active', k === key));
  });
});

// 3D 灰盒场景初始化
async function initArena3D() {
  const mount = document.getElementById('canvas-mount');
  const fallback = document.getElementById('viewport-fallback');
  let THREE, OrbitControls;
  try {
    THREE = await import('three');
    ({ OrbitControls } = await import('three/addons/controls/OrbitControls.js'));
  } catch (err) {
    console.warn('Three.js load failed:', err);
    fallback.hidden = false;
    return;
  }

  const scene = new THREE.Scene();
  scene.background = new THREE.Color(0x28211a);
  scene.fog = new THREE.FogExp2(0x3a2d20, 0.022);

  const camera = new THREE.PerspectiveCamera(60, mount.clientWidth / Math.max(1, mount.clientHeight), 0.1, 120);
  camera.position.set(1.2, 2.45, 7.6);

  const renderer = new THREE.WebGLRenderer({ antialias: true });
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
  renderer.setSize(mount.clientWidth, mount.clientHeight);
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  renderer.toneMapping = THREE.ACESFilmicToneMapping;
  renderer.toneMappingExposure = 1.08;
  mount.appendChild(renderer.domElement);

  const controls = new OrbitControls(camera, renderer.domElement);
  controls.enableDamping = true;
  controls.dampingFactor = 0.08;
  controls.maxPolarAngle = Math.PI * 0.485;
  controls.target.set(0, 1.25, -0.4);

  // 午后斜阳主光 + 冷石补光
  scene.add(new THREE.HemisphereLight(0xffd79e, 0x3b4046, 0.72));
  const sun = new THREE.DirectionalLight(0xffcc80, 2.1);
  sun.position.set(14, 15, 8);
  sun.castShadow = true;
  sun.shadow.mapSize.set(2048, 2048);
  sun.shadow.camera.near = 2;
  sun.shadow.camera.far = 48;
  sun.shadow.camera.left = -15;
  sun.shadow.camera.right = 15;
  sun.shadow.camera.top = 15;
  sun.shadow.camera.bottom = -15;
  scene.add(sun);

  const rim = new THREE.DirectionalLight(0x8aa1b5, 0.55);
  rim.position.set(-12, 8, -10);
  scene.add(rim);

  // 材质库（严格对齐快活林配色板）
  const mat = {
    floor: new THREE.MeshStandardMaterial({ color: 0x4b4f52, roughness: 0.78, metalness: 0.05 }),
    wood: new THREE.MeshStandardMaterial({ color: 0x5c422c, roughness: 0.82 }),
    pillar: new THREE.MeshStandardMaterial({ color: 0x472f1e, roughness: 0.86 }),
    clay: new THREE.MeshStandardMaterial({ color: 0x523120, roughness: 0.46, metalness: 0.1 }),
    banner: new THREE.MeshStandardMaterial({ color: 0xa63429, roughness: 0.9, side: THREE.DoubleSide }),
    linen: new THREE.MeshStandardMaterial({ color: 0xd9d0be, roughness: 0.85 }),
    skin: new THREE.MeshStandardMaterial({ color: 0xc29572, roughness: 0.75 }),
    slateCloth: new THREE.MeshStandardMaterial({ color: 0x3a4046, roughness: 0.86 }),
    vest: new THREE.MeshStandardMaterial({ color: 0x262c33, roughness: 0.84 }),
    redSash: new THREE.MeshStandardMaterial({ color: 0xa63429, roughness: 0.78 }),
    gourd: new THREE.MeshStandardMaterial({ color: 0xcf8e38, roughness: 0.42 }),
    wet: new THREE.MeshStandardMaterial({ color: 0xd9a85a, transparent: true, opacity: 0.42, roughness: 0.12, metalness: 0.2 }),
  };

  // ===== 22m × 18m 快活林主竞技场 =====
  const floor = new THREE.Mesh(new THREE.BoxGeometry(22, 0.2, 18), mat.floor);
  floor.position.y = -0.1;
  floor.receiveShadow = true;
  scene.add(floor);

  const grid = new THREE.GridHelper(22, 22, 0x7c7466, 0x595957);
  grid.position.y = 0.01;
  grid.scale.set(1, 1, 18 / 22);
  scene.add(grid);

  // 围栏边界
  function addFence(x, z, w, d, h = 1.6) {
    const mesh = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), mat.wood);
    mesh.position.set(x, h / 2, z);
    mesh.castShadow = true;
    mesh.receiveShadow = true;
    scene.add(mesh);
  }
  addFence(-11, 0, 0.35, 18);
  addFence(11, 0, 0.35, 18);
  addFence(-6.5, -9, 9, 0.4, 2.2);
  addFence(6.5, -9, 9, 0.4, 2.2);
  // 北侧醉仙居门楼剪影
  const tavern = new THREE.Mesh(new THREE.BoxGeometry(16, 5.4, 3.2), mat.pillar);
  tavern.position.set(0, 2.7, -11.2);
  tavern.receiveShadow = true;
  scene.add(tavern);
  const roof = new THREE.Mesh(new THREE.BoxGeometry(18, 0.65, 4.8), mat.slateCloth);
  roof.position.set(0, 5.65, -10.8);
  scene.add(roof);

  // 2 根硬掩体立柱（可引蒋门神撞晕）
  function addPillar(x, z) {
    const p = new THREE.Mesh(new THREE.CylinderGeometry(0.45, 0.48, 5.2, 16), mat.pillar);
    p.position.set(x, 2.6, z);
    p.castShadow = true;
    p.receiveShadow = true;
    scene.add(p);
  }
  addPillar(-5.5, 2.0);
  addPillar(5.5, 2.0);

  // 红幌酒旗
  const banners = [];
  [[-3.6, 4.2, -8.5], [0, 4.4, -8.5], [3.6, 4.2, -8.5]].forEach(([x, y, z]) => {
    const b = new THREE.Mesh(new THREE.PlaneGeometry(0.9, 1.85), mat.banner);
    b.position.set(x, y, z);
    scene.add(b);
    banners.push(b);
  });

  // 2 组木桌 + 长凳
  function addTable(x, z) {
    const g = new THREE.Group();
    const top = new THREE.Mesh(new THREE.BoxGeometry(1.7, 0.12, 1.15), mat.wood);
    top.position.y = 0.78;
    top.castShadow = true;
    g.add(top);
    [[-0.7, -0.42], [0.7, -0.42], [-0.7, 0.42], [0.7, 0.42]].forEach(([lx, lz]) => {
      const leg = new THREE.Mesh(new THREE.BoxGeometry(0.1, 0.78, 0.1), mat.pillar);
      leg.position.set(lx, 0.39, lz);
      leg.castShadow = true;
      g.add(leg);
    });
    g.position.set(x, 0, z);
    scene.add(g);
  }
  addTable(-6.2, -3.2);
  addTable(6.2, -3.2);

  // 大酒缸 A + 3m 湿滑区
  const vatGroup = new THREE.Group();
  const vatMesh = new THREE.Mesh(new THREE.CylinderGeometry(0.46, 0.56, 1.15, 18), mat.clay);
  vatMesh.position.y = 0.575;
  vatMesh.castShadow = true;
  vatGroup.add(vatMesh);
  vatGroup.position.set(3.2, 0, -2.0);
  scene.add(vatGroup);

  const vat2 = vatMesh.clone();
  vat2.position.set(-4.0, 0.575, 5.2);
  scene.add(vat2);

  const wetZone = new THREE.Mesh(new THREE.CircleGeometry(3.0, 36), mat.wet);
  wetZone.rotation.x = -Math.PI / 2;
  wetZone.position.set(3.2, 0.025, -2.0);
  wetZone.visible = false;
  scene.add(wetZone);

  // ===== 关节化角色工厂（真实身高比例） =====
  function buildFighter(opts) {
    const root = new THREE.Group();
    const s = opts.scale;
    const w = opts.width;

    const pelvis = new THREE.Group();
    pelvis.position.y = 0.94 * s;
    root.add(pelvis);

    const torso = new THREE.Mesh(
      new THREE.BoxGeometry(0.44 * w, 0.58 * s, 0.28 * w),
      opts.torsoMat
    );
    torso.position.y = 0.3 * s;
    torso.castShadow = true;
    pelvis.add(torso);

    const sash = new THREE.Mesh(
      new THREE.BoxGeometry(0.47 * w, 0.13 * s, 0.31 * w),
      mat.redSash
    );
    sash.position.y = 0.04 * s;
    pelvis.add(sash);

    // 随身酒葫芦（仅武松）
    if (opts.hasGourd) {
      const gourd = new THREE.Group();
      const lower = new THREE.Mesh(new THREE.SphereGeometry(0.11, 14, 14), mat.gourd);
      lower.position.y = -0.06;
      const upper = new THREE.Mesh(new THREE.SphereGeometry(0.068, 12, 12), mat.gourd);
      upper.position.y = 0.09;
      gourd.add(lower, upper);
      gourd.position.set(-0.27 * w, -0.02, 0.05);
      gourd.rotation.z = 0.22;
      pelvis.add(gourd);
    }

    const head = new THREE.Mesh(new THREE.SphereGeometry(0.135 * s, 16, 16), mat.skin);
    head.position.y = 0.72 * s;
    head.castShadow = true;
    pelvis.add(head);

    if (opts.hasBand) {
      const band = new THREE.Mesh(new THREE.TorusGeometry(0.135 * s, 0.018, 8, 20), mat.redSash);
      band.rotation.x = Math.PI / 2;
      band.position.y = 0.77 * s;
      pelvis.add(band);
    }

    function makeLimb(x, y, r, len, limbMat) {
      const pivot = new THREE.Group();
      pivot.position.set(x, y, 0);
      const mesh = new THREE.Mesh(new THREE.CylinderGeometry(r, r * 0.86, len, 12), limbMat);
      mesh.position.y = -len / 2;
      mesh.castShadow = true;
      pivot.add(mesh);
      return pivot;
    }

    const leftArm = makeLimb(-0.3 * w, 0.56 * s, 0.068 * w, 0.62 * s, opts.armMat);
    const rightArm = makeLimb(0.3 * w, 0.56 * s, 0.068 * w, 0.62 * s, opts.armMat);
    pelvis.add(leftArm, rightArm);

    const leftLeg = makeLimb(-0.14 * w, 0.94 * s, 0.088 * w, 0.92 * s, mat.slateCloth);
    const rightLeg = makeLimb(0.14 * w, 0.94 * s, 0.088 * w, 0.92 * s, mat.slateCloth);
    root.add(leftLeg, rightLeg);

    // 调试 Hitbox 线框
    const hitbox = new THREE.Mesh(
      new THREE.BoxGeometry(0.75 * w, 0.7 * s, 1.15),
      new THREE.MeshBasicMaterial({ color: 0xd4473a, wireframe: true })
    );
    hitbox.position.set(0, 1.15 * s, -0.75);
    hitbox.visible = false;
    root.add(hitbox);

    return { root, pelvis, leftArm, rightArm, leftLeg, rightLeg, hitbox };
  }

  // 武松（1.80m，南侧面向北）
  const wusong = buildFighter({
    scale: 1.0,
    width: 1.0,
    torsoMat: mat.linen,
    armMat: mat.skin,
    hasGourd: true,
    hasBand: true,
  });
  wusong.root.position.set(0, 0, 2.6);
  scene.add(wusong.root);

  // 蒋门神（2.08m，厚重宽肩，北侧面向南）
  const jiang = buildFighter({
    scale: 1.155,
    width: 1.38,
    torsoMat: mat.vest,
    armMat: mat.skin,
    hasGourd: false,
    hasBand: false,
  });
  jiang.root.position.set(0, 0, -2.1);
  jiang.root.rotation.y = Math.PI;
  scene.add(jiang.root);

  // ===== 姿态与镜头预设 =====
  let activePose = 'idle';
  const poseLabels = {
    idle: '当前姿态：清醒戒备（武松 1.80m vs 蒋门神 2.08m）',
    tipsy: '当前姿态：微醺醉步（重心摇摆、残影闪避窗口 +2f）',
    feint: '当前姿态：佯醉诱敌（肩沉暴露中门，诱发蒋门神重劈）',
    yuanyang: '当前姿态：玉环步 · 鸳鸯脚（贴地绕侧连环窝心脚）',
    charge: '当前姿态：蒋门神 · 铁山撞柱（直线危招）',
    drink: '当前姿态：饮酒回血（+35 HP / +28 醉意）',
  };

  const camPresets = {
    ots: { pos: [1.3, 2.4, 7.3], target: [0, 1.25, -0.4] },
    top: { pos: [0, 22.5, 0.01], target: [0, 0, 0] },
    wusong: { pos: [1.7, 1.65, 5.2], target: [0, 1.05, 2.6] },
    jiang: { pos: [-2.1, 1.9, 1.0], target: [0, 1.22, -2.1] },
  };

  let camLerpTarget = null;

  document.querySelectorAll('[data-pose]').forEach((btn) => {
    btn.addEventListener('click', () => {
      activePose = btn.dataset.pose;
      document.querySelectorAll('[data-pose]').forEach((b) => b.classList.toggle('active', b === btn));
      document.getElementById('pose-status').textContent = poseLabels[activePose];
    });
  });

  document.querySelectorAll('[data-cam]').forEach((btn) => {
    btn.addEventListener('click', () => {
      document.querySelectorAll('[data-cam]').forEach((b) => b.classList.toggle('active', b === btn));
      camLerpTarget = camPresets[btn.dataset.cam];
    });
  });

  let vatBroken = false;
  document.getElementById('btn-toggle-vat').addEventListener('click', (e) => {
    vatBroken = !vatBroken;
    vatMesh.scale.y = vatBroken ? 0.32 : 1;
    vatMesh.position.y = vatBroken ? 0.18 : 0.575;
    wetZone.visible = vatBroken;
    e.currentTarget.textContent = vatBroken ? '恢复大酒缸' : '砸破酒缸（湿滑区）';
  });

  let showHitbox = false;
  document.getElementById('btn-toggle-hitbox').addEventListener('click', (e) => {
    showHitbox = !showHitbox;
    wusong.hitbox.visible = showHitbox;
    jiang.hitbox.visible = showHitbox;
    e.currentTarget.textContent = showHitbox ? '判定框：开' : '判定框：关';
  });

  // 动画循环
  const clock = new THREE.Clock();
  function animate() {
    requestAnimationFrame(animate);
    const t = clock.getElapsedTime();

    // 酒旗微风
    banners.forEach((b, i) => {
      b.rotation.x = Math.sin(t * 2.2 + i) * 0.14;
      b.rotation.z = Math.cos(t * 1.4 + i) * 0.05;
    });

    // 重置基础变换
    wusong.root.position.set(0, 0, 2.6);
    wusong.root.rotation.set(0, 0, 0);
    wusong.pelvis.position.y = 0.94;
    wusong.pelvis.rotation.set(0, 0, 0);
    wusong.leftArm.rotation.set(-0.4, 0, 0.12);
    wusong.rightArm.rotation.set(-0.55, 0, -0.12);
    wusong.leftLeg.rotation.set(0, 0, 0);
    wusong.rightLeg.rotation.set(0, 0, 0);

    jiang.root.position.set(0, 0, -2.1);
    jiang.pelvis.position.y = 0.94 * 1.155;
    jiang.pelvis.rotation.set(0, 0, 0);
    jiang.leftArm.rotation.set(-0.45, 0, 0.25);
    jiang.rightArm.rotation.set(-0.45, 0, -0.25);

    if (activePose === 'idle') {
      wusong.pelvis.position.y += Math.sin(t * 2.4) * 0.025;
      jiang.pelvis.position.y += Math.sin(t * 1.8) * 0.025;
    } else if (activePose === 'tipsy') {
      wusong.root.position.x = Math.sin(t * 1.8) * 0.65;
      wusong.pelvis.rotation.z = Math.sin(t * 2.2) * 0.18;
      wusong.leftArm.rotation.x = -0.9 + Math.sin(t * 3) * 0.25;
      wusong.rightArm.rotation.x = -0.35 - Math.sin(t * 3) * 0.25;
    } else if (activePose === 'feint') {
      wusong.pelvis.position.y = 0.84;
      wusong.pelvis.rotation.set(0.22, -0.28, 0.24 + Math.sin(t * 3.2) * 0.08);
      wusong.leftArm.rotation.set(0.25, 0, 0.65);
      wusong.rightArm.rotation.set(0.18, 0, -0.55);
      jiang.rightArm.rotation.set(-1.35 + Math.sin(t * 3) * 0.15, 0, -0.15);
    } else if (activePose === 'yuanyang') {
      const k = (Math.sin(t * 3.6) + 1) * 0.5;
      wusong.root.position.set(0.55 * (1 - k), 0.18 * k, 1.4 - 1.3 * k);
      wusong.pelvis.rotation.set(-0.35 * k, 0.45, 0.18);
      wusong.rightLeg.rotation.x = -1.45 * k;
      wusong.leftLeg.rotation.x = -0.45 * (1 - k);
      jiang.pelvis.rotation.x = -0.28 * k;
      jiang.root.position.z = -2.1 - 0.6 * k;
    } else if (activePose === 'charge') {
      const c = (t * 0.8) % 1;
      jiang.root.position.z = -3.8 + c * 4.5;
      jiang.pelvis.rotation.x = 0.34;
      jiang.leftArm.rotation.x = -1.2;
      jiang.rightArm.rotation.x = -1.2;
    } else if (activePose === 'drink') {
      wusong.leftArm.rotation.set(-2.15, -0.35, 0.35);
      wusong.pelvis.rotation.x = -0.22;
    }

    if (camLerpTarget) {
      camera.position.lerp(new THREE.Vector3(...camLerpTarget.pos), 0.1);
      controls.target.lerp(new THREE.Vector3(...camLerpTarget.target), 0.1);
      if (camera.position.distanceTo(new THREE.Vector3(...camLerpTarget.pos)) < 0.08) {
        camLerpTarget = null;
      }
    }

    controls.update();
    renderer.render(scene, camera);
  }
  animate();

  window.addEventListener('resize', () => {
    const w = mount.clientWidth;
    const h = Math.max(1, mount.clientHeight);
    camera.aspect = w / h;
    camera.updateProjectionMatrix();
    renderer.setSize(w, h);
  });
}

initArena3D();
