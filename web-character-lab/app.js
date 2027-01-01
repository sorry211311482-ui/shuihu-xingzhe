// Tab 切换永远可用（即使离线或 WebGL 不可用）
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

// 3D 竞技场初始化（加载 Blender 导出的真实 .glb 资产）
async function initArena3D() {
  const mount = document.getElementById('canvas-mount');
  const fallback = document.getElementById('viewport-fallback');
  let THREE, OrbitControls, GLTFLoader;
  try {
    THREE = await import('three');
    ({ OrbitControls } = await import('three/addons/controls/OrbitControls.js'));
    ({ GLTFLoader } = await import('three/addons/loaders/GLTFLoader.js'));
  } catch (err) {
    console.warn('Three.js module load failed:', err);
    fallback.hidden = false;
    return;
  }

  const scene = new THREE.Scene();
  scene.background = new THREE.Color(0x28211a);
  scene.fog = new THREE.FogExp2(0x3a2d20, 0.018);

  const camera = new THREE.PerspectiveCamera(58, mount.clientWidth / Math.max(1, mount.clientHeight), 0.1, 140);
  camera.position.set(1.3, 2.4, 7.3);

  const renderer = new THREE.WebGLRenderer({ antialias: true });
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
  renderer.setSize(mount.clientWidth, mount.clientHeight);
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  renderer.toneMapping = THREE.ACESFilmicToneMapping;
  renderer.toneMappingExposure = 1.12;
  mount.appendChild(renderer.domElement);

  const controls = new OrbitControls(camera, renderer.domElement);
  controls.enableDamping = true;
  controls.dampingFactor = 0.08;
  controls.maxPolarAngle = Math.PI * 0.485;
  controls.target.set(0, 1.25, -0.4);

  // 午后斜阳主光 + 冷石补光 + 暖檐补光
  scene.add(new THREE.HemisphereLight(0xffdca8, 0x3b4046, 0.85));
  const sun = new THREE.DirectionalLight(0xffcc80, 2.25);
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

  const rim = new THREE.DirectionalLight(0x8aa1b5, 0.65);
  rim.position.set(-12, 9, -10);
  scene.add(rim);

  const fill = new THREE.DirectionalLight(0xffdfb3, 0.42);
  fill.position.set(0, 5, 12);
  scene.add(fill);

  // 基础场地材质
  const mat = {
    floor: new THREE.MeshStandardMaterial({ color: 0x4b4f52, roughness: 0.78, metalness: 0.05 }),
    wood: new THREE.MeshStandardMaterial({ color: 0x5c422c, roughness: 0.82 }),
    wet: new THREE.MeshStandardMaterial({
      color: 0xd9a85a,
      transparent: true,
      opacity: 0.46,
      roughness: 0.12,
      metalness: 0.22,
    }),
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

  // 围栏边界（北侧留出醉仙居门楼入口）
  function addFence(x, z, w, d, h = 1.55) {
    const mesh = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), mat.wood);
    mesh.position.set(x, h / 2, z);
    mesh.castShadow = true;
    mesh.receiveShadow = true;
    scene.add(mesh);
  }
  addFence(-11, 0, 0.35, 18);
  addFence(11, 0, 0.35, 18);
  addFence(-9.5, -9, 3.0, 0.35, 1.85);
  addFence(9.5, -9, 3.0, 0.35, 1.85);

  // 3m 半径湿滑区 Decal（大酒缸 A 砸破时显现）
  const wetZone = new THREE.Mesh(new THREE.CircleGeometry(3.0, 48), mat.wet);
  wetZone.rotation.x = -Math.PI / 2;
  wetZone.position.set(3.2, 0.025, -2.0);
  wetZone.visible = false;
  scene.add(wetZone);

  // ===== 批量加载 Blender 导出的 GLB 资产 =====
  const loader = new GLTFLoader();
  const modelFiles = {
    gatehouse: './assets/models/zuixianju_gatehouse.glb',
    pillar: './assets/models/arena_pillar.glb',
    vatIntact: './assets/models/wine_vat_intact.glb',
    vatBroken: './assets/models/wine_vat_broken.glb',
    wineJar: './assets/models/wine_jar.glb',
    stool: './assets/models/wooden_stool.glb',
    table: './assets/models/baxian_table.glb',
    gourd: './assets/models/wine_gourd.glb',
    wusong: './assets/models/wusong.glb',
    jiang: './assets/models/jiangmenshen.glb',
  };

  function enableShadows(root) {
    root.traverse((obj) => {
      if (obj.isMesh) {
        obj.castShadow = true;
        obj.receiveShadow = true;
      }
    });
    return root;
  }

  let assets;
  try {
    const entries = await Promise.all(
      Object.entries(modelFiles).map(async ([key, url]) => {
        const gltf = await loader.loadAsync(url);
        enableShadows(gltf.scene);
        return [key, gltf.scene];
      })
    );
    assets = Object.fromEntries(entries);
  } catch (err) {
    console.error('GLB asset load failed:', err);
    fallback.hidden = false;
    return;
  }

  // 1. 北侧醉仙居北宋门楼（含飞檐翘角、木廊柱、栏杆、瓦顶、红幌酒旗与离线“醉仙居”匾额）
  const gatehouse = assets.gatehouse;
  gatehouse.position.set(0, 0, -10.5);
  scene.add(gatehouse);

  // 离线 CanvasTexture 绘制“醉仙居”金字黑底匾额，贴合门楼匾额锚点
  const plaqueCanvas = document.createElement('canvas');
  plaqueCanvas.width = 1024;
  plaqueCanvas.height = 300;
  const pctx = plaqueCanvas.getContext('2d');
  if (pctx) {
    pctx.fillStyle = '#1b120e';
    pctx.fillRect(0, 0, plaqueCanvas.width, plaqueCanvas.height);
    pctx.strokeStyle = '#d4a046';
    pctx.lineWidth = 10;
    pctx.strokeRect(20, 20, plaqueCanvas.width - 40, plaqueCanvas.height - 40);
    pctx.lineWidth = 3;
    pctx.strokeRect(34, 34, plaqueCanvas.width - 68, plaqueCanvas.height - 68);
    pctx.fillStyle = '#e8b85a';
    pctx.font = '700 176px "Songti SC", "STSong", "Kaiti SC", "PingFang SC", Georgia, serif';
    pctx.textAlign = 'center';
    pctx.textBaseline = 'middle';
    pctx.shadowColor = 'rgba(0, 0, 0, 0.7)';
    pctx.shadowBlur = 8;
    pctx.shadowOffsetY = 4;
    pctx.fillText('醉  仙  居', plaqueCanvas.width / 2, plaqueCanvas.height / 2 + 8);
  }
  const plaqueTex = new THREE.CanvasTexture(plaqueCanvas);
  plaqueTex.colorSpace = THREE.SRGBColorSpace;
  const plaqueMesh = new THREE.Mesh(
    new THREE.PlaneGeometry(2.86, 0.80),
    new THREE.MeshStandardMaterial({ map: plaqueTex, roughness: 0.48, metalness: 0.18 })
  );
  const plaqueAnchor = gatehouse.getObjectByName('Gate_Plaque_TextAnchor');
  if (plaqueAnchor) {
    plaqueAnchor.add(plaqueMesh);
  } else {
    plaqueMesh.position.set(0, 3.94, 1.99);
    plaqueMesh.rotation.x = 0.14;
    gatehouse.add(plaqueMesh);
  }

  const banners = ['Banner_0', 'Banner_1', 'Banner_2']
    .map((name) => gatehouse.getObjectByName(name))
    .filter(Boolean);

  // 2. 2 根硬掩体立柱（带石柱础，可引蒋门神撞晕）
  [[-5.5, 2.0], [5.5, 2.0]].forEach(([x, z]) => {
    const pillar = assets.pillar.clone(true);
    pillar.position.set(x, 0, z);
    scene.add(pillar);
  });

  // 3. 2 组八仙桌（带粗瓷碗）+ 木凳
  [[-6.2, -3.2, 0.08], [6.2, -3.2, -0.06]].forEach(([x, z, rotY]) => {
    const table = assets.table.clone(true);
    table.position.set(x, 0, z);
    table.rotation.y = rotY;
    scene.add(table);
  });

  [
    [-5.05, -3.15, 0.35],
    [-6.25, -2.05, -0.18],
    [5.05, -3.15, -0.42],
    [6.15, -2.05, 0.22],
  ].forEach(([x, z, rotY]) => {
    const stool = assets.stool.clone(true);
    stool.position.set(x, 0, z);
    stool.rotation.y = rotY;
    scene.add(stool);
  });

  // 4. 2 堆小酒坛（红布封口与麻绳）
  [
    [-4.6, 0, -6.2, 0.2],
    [-5.05, 0, -6.05, 1.4],
    [-4.82, 0, -5.72, -0.8],
    [4.6, 0, -6.2, -0.3],
    [5.05, 0, -6.05, 2.1],
    [4.82, 0, -5.72, 0.9],
  ].forEach(([x, y, z, rotY]) => {
    const jar = assets.wineJar.clone(true);
    jar.position.set(x, y, z);
    jar.rotation.y = rotY;
    scene.add(jar);
  });

  // 5. 红绳竹柄酒葫芦（独立桌面陈列，方便检视道具细节）
  const tableGourd = assets.gourd;
  tableGourd.position.set(6.55, 0.805, -3.42);
  tableGourd.rotation.y = -0.65;
  scene.add(tableGourd);

  // 6. 大酒缸 A（完整态 / 破损态切换）与大酒缸 B（完整态）
  const vatAGroup = new THREE.Group();
  vatAGroup.position.set(3.2, 0, -2.0);
  const vatAIntact = assets.vatIntact.clone(true);
  const vatABroken = assets.vatBroken;
  vatABroken.visible = false;
  vatAGroup.add(vatAIntact, vatABroken);
  scene.add(vatAGroup);

  const vatB = assets.vatIntact.clone(true);
  vatB.position.set(-4.0, 0, 5.2);
  vatB.rotation.y = 1.25;
  scene.add(vatB);

  // 7. 绑定写实比例角色（武松 1.80m & 蒋门神 2.08m）
  function bindFighter(modelRoot, opts) {
    const root = new THREE.Group();
    root.add(modelRoot);

    const pelvis = modelRoot.getObjectByName('Pelvis') || new THREE.Group();
    const head = modelRoot.getObjectByName('Head') || null;
    const leftArm = modelRoot.getObjectByName('LeftArm') || new THREE.Group();
    const rightArm = modelRoot.getObjectByName('RightArm') || new THREE.Group();
    const leftLeg = modelRoot.getObjectByName('LeftLeg') || new THREE.Group();
    const rightLeg = modelRoot.getObjectByName('RightLeg') || new THREE.Group();
    const hipGourd = modelRoot.getObjectByName('Socket_HipGourd') || null;

    const basePelvisY = pelvis.position.y;
    const baseGourdRotZ = hipGourd ? hipGourd.rotation.z : 0;

    // 调试 Hitbox 线框
    const hitbox = new THREE.Mesh(
      new THREE.BoxGeometry(0.75 * opts.width, 0.7 * opts.scale, 1.15),
      new THREE.MeshBasicMaterial({ color: 0xd4473a, wireframe: true })
    );
    hitbox.position.set(0, 1.15 * opts.scale, -0.75);
    hitbox.visible = false;
    root.add(hitbox);

    return {
      root,
      pelvis,
      head,
      leftArm,
      rightArm,
      leftLeg,
      rightLeg,
      hipGourd,
      basePelvisY,
      baseGourdRotZ,
      hitbox,
    };
  }

  const wusong = bindFighter(assets.wusong, { scale: 1.0, width: 1.0 });
  wusong.root.position.set(0, 0, 2.6);
  scene.add(wusong.root);

  const jiang = bindFighter(assets.jiang, { scale: 1.155, width: 1.38 });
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
    wusong: { pos: [-1.45, 1.48, 0.35], target: [0, 1.02, 2.6] },
    jiang: { pos: [-1.95, 1.75, 0.85], target: [0, 1.15, -2.1] },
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
    vatAIntact.visible = !vatBroken;
    vatABroken.visible = vatBroken;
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

  // 供本地自动化自查脚本直接切镜头而无需等待 lerp
  window.__ARENA_READY__ = true;
  window.__SET_CAM_INSTANT__ = (presetKey) => {
    const preset = camPresets[presetKey];
    if (!preset) return;
    camLerpTarget = null;
    camera.position.set(...preset.pos);
    controls.target.set(...preset.target);
    controls.update();
    renderer.render(scene, camera);
  };

  // 动画循环
  const clock = new THREE.Clock();
  function animate() {
    requestAnimationFrame(animate);
    const t = clock.getElapsedTime();

    // 门楼红幌酒旗微风摆动
    banners.forEach((b, i) => {
      b.rotation.x = Math.sin(t * 2.2 + i) * 0.14;
      b.rotation.z = Math.cos(t * 1.4 + i) * 0.05;
    });

    // 重置角色基础变换（Three.js 右手系：手臂/腿沿 -Y 向下，+X 旋转向前摆 -Z；躯干沿 +Y 向上，-X 旋转前倾 -Z）
    wusong.root.position.set(0, 0, 2.6);
    wusong.root.rotation.set(0, 0, 0);
    wusong.pelvis.position.y = wusong.basePelvisY;
    wusong.pelvis.rotation.set(0, 0, 0);
    wusong.leftArm.rotation.set(0.56, 0.14, -0.16);
    wusong.rightArm.rotation.set(0.74, -0.16, 0.18);
    wusong.leftLeg.rotation.set(0.14, 0, -0.04);
    wusong.rightLeg.rotation.set(-0.14, 0, 0.04);
    if (wusong.hipGourd) {
      wusong.hipGourd.rotation.z = wusong.baseGourdRotZ + Math.sin(t * 2.4) * 0.05;
    }

    jiang.root.position.set(0, 0, -2.1);
    jiang.pelvis.position.y = jiang.basePelvisY;
    jiang.pelvis.rotation.set(0, 0, 0);
    jiang.leftArm.rotation.set(0.46, 0.12, -0.22);
    jiang.rightArm.rotation.set(0.54, -0.12, 0.22);
    jiang.leftLeg.rotation.set(0.10, 0, -0.05);
    jiang.rightLeg.rotation.set(-0.10, 0, 0.05);

    if (activePose === 'idle') {
      wusong.pelvis.position.y += Math.sin(t * 2.4) * 0.025;
      jiang.pelvis.position.y += Math.sin(t * 1.8) * 0.025;
    } else if (activePose === 'tipsy') {
      wusong.root.position.x = Math.sin(t * 1.8) * 0.65;
      wusong.pelvis.rotation.z = Math.sin(t * 2.2) * 0.18;
      wusong.leftArm.rotation.set(0.88 + Math.sin(t * 3) * 0.25, 0.18, -0.22);
      wusong.rightArm.rotation.set(0.42 - Math.sin(t * 3) * 0.25, -0.12, 0.24);
      if (wusong.hipGourd) {
        wusong.hipGourd.rotation.z = wusong.baseGourdRotZ + Math.sin(t * 3.2) * 0.22;
      }
    } else if (activePose === 'feint') {
      wusong.pelvis.position.y = wusong.basePelvisY - 0.10;
      wusong.pelvis.rotation.set(-0.20, -0.28, 0.22 + Math.sin(t * 3.2) * 0.08);
      wusong.leftArm.rotation.set(0.18, 0, -0.58);
      wusong.rightArm.rotation.set(0.12, 0, 0.52);
      jiang.rightArm.rotation.set(2.15 + Math.sin(t * 3) * 0.15, -0.1, 0.18);
    } else if (activePose === 'yuanyang') {
      const k = (Math.sin(t * 3.6) + 1) * 0.5;
      wusong.root.position.set(0.55 * (1 - k), 0.18 * k, 1.4 - 1.3 * k);
      wusong.pelvis.rotation.set(0.32 * k, 0.42, 0.16);
      wusong.rightLeg.rotation.x = 1.42 * k;
      wusong.leftLeg.rotation.x = 0.42 * (1 - k);
      wusong.leftArm.rotation.set(0.85, 0.2, -0.35);
      wusong.rightArm.rotation.set(0.55, -0.2, 0.42);
      jiang.pelvis.rotation.x = 0.28 * k;
      jiang.root.position.z = -2.1 - 0.6 * k;
    } else if (activePose === 'charge') {
      const c = (t * 0.8) % 1;
      jiang.root.position.z = -3.8 + c * 4.5;
      jiang.pelvis.rotation.x = -0.32;
      jiang.leftArm.rotation.set(1.15, 0.15, -0.18);
      jiang.rightArm.rotation.set(1.15, -0.15, 0.18);
    } else if (activePose === 'drink') {
      wusong.leftArm.rotation.set(2.08, 0.35, -0.28);
      wusong.pelvis.rotation.x = 0.18;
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
