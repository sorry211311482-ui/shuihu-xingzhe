/**
 * Pure decoupled 60Hz fixed-timestep combat simulation core for
 * 《行者》第三回「快活林 · 醉打蒋门神」 (Zero Three.js / DOM dependencies).
 *
 * All frame timings strictly anchored to 60 FPS (1f = 1/60 s) per docs/02.
 */

export const FIXED_DT = 1 / 60;
export const ARENA_HALF_X = 10.35;
export const ARENA_HALF_Z = 8.35;

export const DRUNK_TIERS = {
  sober: {
    id: 'sober',
    name: '清醒',
    dmgMult: 1.0,
    postureMult: 1.0,
    courageMult: 1.0,
    dodgeIFrames: 11,
    feintWindow: 10,
    heavyRecoveryExtra: 0,
    hasHyperArmor: false,
    painDulling: false,
  },
  tipsy: {
    id: 'tipsy',
    name: '微醺',
    dmgMult: 1.15,
    postureMult: 1.2,
    courageMult: 1.0,
    dodgeIFrames: 13,
    feintWindow: 12,
    heavyRecoveryExtra: 0,
    hasHyperArmor: false,
    painDulling: false,
  },
  high: {
    id: 'high',
    name: '酣畅 ★',
    dmgMult: 1.3,
    postureMult: 1.35,
    courageMult: 1.25,
    dodgeIFrames: 13,
    feintWindow: 12,
    heavyRecoveryExtra: 0,
    hasHyperArmor: true,
    painDulling: false,
  },
  drunk: {
    id: 'drunk',
    name: '烂醉',
    dmgMult: 1.45,
    postureMult: 1.35,
    courageMult: 1.15,
    dodgeIFrames: 13,
    feintWindow: 12,
    heavyRecoveryExtra: 4,
    hasHyperArmor: true,
    painDulling: true,
  },
};

export function getDrunkTier(drunk) {
  if (drunk >= 85) return DRUNK_TIERS.drunk;
  if (drunk >= 60) return DRUNK_TIERS.high;
  if (drunk >= 25) return DRUNK_TIERS.tipsy;
  return DRUNK_TIERS.sober;
}

export const PLAYER_ATTACKS = {
  light1: {
    id: 'light1',
    name: '轻1·探马直拳',
    startup: 7,
    active: 4,
    recovery: 11,
    cancelStart: 14,
    damage: 18,
    posture: 10,
    courage: 8,
    drunkDelta: 0,
    range: 2.35,
    arc: 1.25,
    lunge: 0.9,
    heavy: false,
    knockback: 0.5,
    hitstop: 3,
    next: 'light2',
  },
  light2: {
    id: 'light2',
    name: '轻2·横摆勾拳',
    startup: 8,
    active: 4,
    recovery: 12,
    cancelStart: 15,
    damage: 22,
    posture: 12,
    courage: 10,
    drunkDelta: 0,
    range: 2.45,
    arc: 1.45,
    lunge: 1.0,
    heavy: false,
    knockback: 0.65,
    hitstop: 3,
    next: 'light3',
  },
  light3: {
    id: 'light3',
    name: '轻3·垫步侧踹',
    startup: 10,
    active: 5,
    recovery: 14,
    cancelStart: 18,
    damage: 26,
    posture: 16,
    courage: 12,
    drunkDelta: 0,
    range: 2.7,
    arc: 1.25,
    lunge: 1.35,
    heavy: false,
    knockback: 1.35,
    hitstop: 4,
    next: 'light4',
  },
  light4: {
    id: 'light4',
    name: '轻4·翻身扫肘',
    startup: 12,
    active: 5,
    recovery: 20,
    cancelStart: 22,
    damage: 36,
    posture: 24,
    courage: 18,
    drunkDelta: 0,
    range: 2.65,
    arc: 1.65,
    lunge: 1.2,
    heavy: true,
    knockback: 1.6,
    hitstop: 5,
    next: null,
  },
  heavy: {
    id: 'heavy',
    name: '重·劈肩靠',
    startup: 16,
    active: 6,
    recovery: 22,
    cancelStart: 30,
    damage: 42,
    posture: 28,
    courage: 14,
    drunkDelta: 0,
    range: 2.75,
    arc: 1.35,
    lunge: 1.7,
    heavy: true,
    knockback: 2.1,
    hitstop: 5,
    next: null,
  },
  courage_heavy: {
    id: 'courage_heavy',
    name: '切手重·醉撞铁肩',
    startup: 11,
    active: 6,
    recovery: 18,
    cancelStart: 24,
    damage: 68,
    posture: 42,
    courage: -100,
    drunkDelta: -8,
    range: 3.1,
    arc: 1.45,
    lunge: 2.8,
    heavy: true,
    hyperArmor: true,
    knockback: 2.9,
    hitstop: 7,
    next: null,
  },
  stool_smash: {
    id: 'stool_smash',
    name: '抄凳重砸',
    startup: 14,
    active: 6,
    recovery: 20,
    cancelStart: 26,
    damage: 58,
    posture: 30,
    courage: 18,
    drunkDelta: 0,
    range: 2.95,
    arc: 1.65,
    lunge: 1.3,
    heavy: true,
    knockback: 2.3,
    hitstop: 6,
    usesStool: true,
    next: null,
  },
  throw_prop: {
    id: 'throw_prop',
    name: '投掷家伙',
    startup: 12,
    active: 3,
    recovery: 14,
    cancelStart: 22,
    damage: 24,
    posture: 20,
    courage: 15,
    drunkDelta: 0,
    range: 0,
    arc: 0,
    lunge: 0.3,
    heavy: false,
    isThrow: true,
    next: null,
  },
};

export const BOSS_MOVES = {
  straight_punch: {
    id: 'straight_punch',
    name: '崩山直拳',
    minPhase: 1,
    unblockable: false,
    range: 3.2,
    hits: [{ startup: 18, active: 5, damage: 22, posture: 16, lunge: 1.6 }],
    recovery: 24,
  },
  wide_slap: {
    id: 'wide_slap',
    name: '横扫抡掌',
    minPhase: 1,
    unblockable: false,
    range: 3.35,
    hits: [{ startup: 20, active: 6, damage: 20, posture: 15, lunge: 1.2 }],
    recovery: 24,
  },
  triple_combo: {
    id: 'triple_combo',
    name: '垫步连拳',
    minPhase: 1,
    unblockable: false,
    range: 3.25,
    hits: [
      { startup: 16, active: 4, damage: 16, posture: 12, lunge: 1.1 },
      { startup: 14, active: 4, damage: 16, posture: 12, lunge: 1.0 },
      { startup: 22, active: 6, damage: 28, posture: 22, lunge: 1.5 },
    ],
    recovery: 28,
  },
  taunt_cleave: {
    id: 'taunt_cleave',
    name: '醉汉嘲讽·踏步重劈',
    minPhase: 1,
    unblockable: false,
    range: 3.6,
    hits: [{ startup: 28, active: 6, damage: 34, posture: 24, lunge: 2.3 }],
    recovery: 30,
  },
  iron_charge: {
    id: 'iron_charge',
    name: '铁山撞柱',
    minPhase: 2,
    unblockable: true,
    isCharge: true,
    range: 9.5,
    hits: [{ startup: 32, active: 18, damage: 40, posture: 28, lunge: 8.6 }],
    recovery: 34,
  },
  bawang_grab: {
    id: 'bawang_grab',
    name: '霸王锁喉扑摔',
    minPhase: 2,
    unblockable: true,
    range: 3.8,
    hits: [{ startup: 26, active: 8, damage: 48, posture: 30, lunge: 2.8 }],
    recovery: 36,
  },
  wrist_feint: {
    id: 'wrist_feint',
    name: '翻腕虚晃·回身鞭拳',
    minPhase: 2,
    unblockable: false,
    range: 3.4,
    hits: [{ startup: 28, active: 5, damage: 24, posture: 18, lunge: 1.9, feintAt: 14 }],
    recovery: 22,
  },
  low_sweep: {
    id: 'low_sweep',
    name: '掀地扫腿',
    minPhase: 3,
    unblockable: true,
    range: 3.5,
    hits: [{ startup: 24, active: 6, damage: 30, posture: 22, lunge: 1.4 }],
    recovery: 28,
  },
  desperate_quad: {
    id: 'desperate_quad',
    name: '穷途四连砸',
    minPhase: 3,
    unblockable: false,
    range: 3.4,
    hits: [
      { startup: 15, active: 4, damage: 18, posture: 14, lunge: 1.0 },
      { startup: 13, active: 4, damage: 18, posture: 14, lunge: 1.0 },
      { startup: 15, active: 4, damage: 20, posture: 16, lunge: 1.1 },
      { startup: 26, active: 7, damage: 38, posture: 28, lunge: 1.8 },
    ],
    recovery: 38,
  },
};

function clamp(v, lo, hi) {
  return Math.max(lo, Math.min(hi, v));
}

function angleTo(ax, az, bx, bz) {
  // Forward in Three.js is -Z: facing angle 0 means looking toward (0, -1)
  return Math.atan2(-(bx - ax), -(bz - az));
}

function lerpAngle(a, b, t) {
  let diff = ((b - a + Math.PI) % (Math.PI * 2)) - Math.PI;
  if (diff < -Math.PI) diff += Math.PI * 2;
  return a + diff * t;
}

function dist2D(ax, az, bx, bz) {
  return Math.hypot(bx - ax, bz - az);
}

export class CombatEngine {
  constructor() {
    this.events = [];
    this.reset();
  }

  reset() {
    this.mode = 'title'; // 'title' | 'playing' | 'victory' | 'defeat'
    this.tickCount = 0;
    this.elapsedSec = 0;
    this.hitstopFrames = 0;
    this.shakeFrames = 0;
    this.shakeIntensity = 0;
    this.lockOn = true;
    this.events = [];
    this.combatLog = [];
    this.stats = {
      parries: 0,
      feintCounters: 0,
      yuanyangs: 0,
      vatsBroken: 0,
      pillarStuns: 0,
      maxDrunk: 0,
      warmupBowls: 0,
    };

    // Player (Wu Song, 1.80m)
    this.player = {
      x: 0,
      z: 3.4,
      y: 0,
      facing: 0, // 0 faces -Z (North toward Jiang Menshen)
      vx: 0,
      vz: 0,
      radius: 0.45,
      hp: 100,
      maxHp: 100,
      pendingBleed: 0,
      posture: 0,
      postureMax: 100,
      postureRegenDelay: 0,
      courage: 0,
      courageMax: 300,
      drunk: 0,
      gourdCharges: 4,
      maxGourdCharges: 4,
      state: 'locomotion',
      stateFrame: 0,
      stateDuration: 0,
      staggerKind: null, // 'hit' | 'posture_break' | 'hiccup'
      attackId: null,
      attackHitApplied: false,
      attackHitVats: new Set(),
      guardHeld: false,
      guardFrames: 0,
      feintHeld: false,
      feintCounterWindow: 0, // active counter timing after pressing counter key in feint
      feintChainWindow: 0, // 10f zero-delay window for R -> Yuanyang kick!
      dodgeDirX: 0,
      dodgeDirZ: -1,
      dodgeGrazed: false,
      drinkHealed: false,
      finisherKind: null, // 'yuanyang' | 'execute'
      finisherHit1: false,
      finisherHit2: false,
      heldProp: null, // null | { kind: 'stool', uses: 3 } | { kind: 'jar', uses: 1 }
      comboCount: 0,
      invulnFrames: 0,
      inputBuffer: [], // [{ action, ttl }]
    };

    // Boss (Jiang Menshen, 2.08m)
    this.boss = {
      x: 0,
      z: -2.4,
      y: 0,
      facing: Math.PI, // faces +Z (South toward Wu Song)
      radius: 0.65,
      hp: 1200,
      maxHp: 1200,
      hpTrail: 1200,
      posture: 0,
      postureMax: 100,
      postureRegenDelay: 0,
      phase: 1,
      suspicion: 0,
      feintHitsTaken: 0,
      wineWetFrames: 0, // 5s (300f) wine-wet debuff (+15% posture damage)
      wetSlipCooldown: 0,
      state: 'idle', // 'idle' | 'approach' | 'attack' | 'stagger' | 'pillar_stun' | 'guard_broken' | 'phase_shift' | 'dead'
      stateFrame: 0,
      stateDuration: 0,
      aiCooldown: 54,
      moveId: null,
      hitIndex: 0,
      hitFrame: 0,
      hitConnected: false,
      chargeDirX: 0,
      chargeDirZ: 1,
      inRecovery: false,
      dangerCue: null, // { label, frames }
    };

    // Arena hard-cover pillars (2)
    this.pillars = [
      { id: 'pillar_L', x: -5.5, z: 2.0, radius: 0.56 },
      { id: 'pillar_R', x: 5.5, z: 2.0, radius: 0.56 },
    ];

    // Interactive large wine vats (2) -> each spawns 3m / 12s wet slip zone when smashed
    this.vats = [
      { id: 'vat_A', x: 3.2, z: -2.0, radius: 0.58, broken: false, wetFrames: 0 },
      { id: 'vat_B', x: -4.0, z: 5.2, radius: 0.58, broken: false, wetFrames: 0 },
    ];

    // Destructible Baxian tables (2)
    this.tables = [
      { id: 'table_L', x: -6.2, z: -3.2, radius: 0.72, broken: false },
      { id: 'table_R', x: 6.2, z: -3.2, radius: 0.72, broken: false },
    ];

    // Pickable wooden stools (4) & small wine jars (6)
    this.pickups = [
      { id: 'stool_0', kind: 'stool', x: -5.05, z: -3.15, rotY: 0.35, available: true },
      { id: 'stool_1', kind: 'stool', x: -6.25, z: -2.05, rotY: -0.18, available: true },
      { id: 'stool_2', kind: 'stool', x: 5.05, z: -3.15, rotY: -0.42, available: true },
      { id: 'stool_3', kind: 'stool', x: 6.15, z: -2.05, rotY: 0.22, available: true },
      { id: 'jar_0', kind: 'jar', x: -4.6, z: -6.2, rotY: 0.2, available: true },
      { id: 'jar_1', kind: 'jar', x: -5.05, z: -6.05, rotY: 1.4, available: true },
      { id: 'jar_2', kind: 'jar', x: -4.82, z: -5.72, rotY: -0.8, available: true },
      { id: 'jar_3', kind: 'jar', x: 4.6, z: -6.2, rotY: -0.3, available: true },
      { id: 'jar_4', kind: 'jar', x: 5.05, z: -6.05, rotY: 2.1, available: true },
      { id: 'jar_5', kind: 'jar', x: 4.82, z: -5.72, rotY: 0.9, available: true },
    ];

    this.projectiles = [];
    this.log('踏入快活林：按住 Q 佯醉诱敌，F 精准弹反，E 抄家伙砸缸！');
  }

  /** Start match with optional "无三不过望" warmup bowls (0/1/2/3 -> drunk 0/20/40/56) */
  startMatch(warmupBowls = 0) {
    const bowls = clamp(Math.round(warmupBowls), 0, 3);
    const drunkMap = [0, 20, 40, 56];
    const startDrunk = drunkMap[bowls];
    this.reset();
    this.mode = 'playing';
    this.player.drunk = startDrunk;
    this.stats.warmupBowls = bowls;
    this.stats.maxDrunk = startDrunk;
    if (bowls === 0) {
      this.log('滴酒未沾，清醒稳健踏入快活林！');
    } else if (bowls === 1) {
      this.log('无三不过望 · 浅饮一碗（醉意 20），拳风稳健！');
    } else if (bowls === 2) {
      this.log('无三不过望 · 连饮两碗（醉意 40 · 微醺），步法渐活！');
    } else {
      this.log('无三不过望 · 连干三碗透瓶香（醉意 56 · 微醺巅峰）踏入快活林！');
    }
    this.emit('match_start', { warmupBowls: bowls, startDrunk });
  }

  /** Compute final Northern Song ink-seal battle rank */
  computeBattleRank() {
    if (this.mode === 'defeat') {
      return {
        title: '醉卧沙场',
        seal: '败',
        tier: 'D',
        comment: '一时失手莫气馁，善用弹反、佯醉识破与大酒缸湿滑区再战蒋门神！',
      };
    }
    const s = this.stats;
    const score =
      s.parries * 22 +
      s.feintCounters * 30 +
      s.yuanyangs * 20 +
      s.vatsBroken * 16 +
      s.pillarStuns * 26 +
      (this.player.hp >= 65 ? 25 : 0) +
      (this.elapsedSec <= 80 ? 20 : 0);

    if (score >= 115 || (s.parries + s.feintCounters >= 4 && this.player.hp >= 50)) {
      return {
        title: '打虎英雄',
        seal: '雄',
        tier: 'S',
        comment: '步法如神、招招破势，尽显景阳冈打虎行者之无双威风！',
      };
    }
    if (score >= 55 || (s.maxDrunk >= 56 && s.feintCounters + s.yuanyangs >= 1)) {
      return {
        title: '饮酒豪侠',
        seal: '侠',
        tier: 'A',
        comment: '我有十分酒，只有五分醉——借酒劲连环破敌，痛快淋漓！',
      };
    }
    return {
      title: '过关行者',
      seal: '行',
      tier: 'B',
      comment: '稳扎稳打降伏蒋门神，下次不妨多试佯醉识破与撞柱博弈！',
    };
  }

  emit(type, payload = {}) {
    this.events.push({ type, ...payload });
  }

  drainEvents() {
    const out = this.events;
    this.events = [];
    return out;
  }

  log(text) {
    this.combatLog.unshift(text);
    if (this.combatLog.length > 5) this.combatLog.length = 5;
  }

  /** Push an action into the 9f (150ms) input buffer */
  bufferAction(action) {
    if (this.mode !== 'playing') return;
    // Direct feint-counter trigger while holding Q!
    const p = this.player;
    if (p.state === 'feint' && (action === 'dodge' || action === 'heavy' || action === 'guard')) {
      const tier = getDrunkTier(p.drunk);
      p.feintCounterWindow = tier.feintWindow;
      if (this._tryFeintCounterImmediate()) return;
    }
    // Zero-delay R during feintChainWindow (even during hitstop!)
    if (action === 'yuanyang' && p.feintChainWindow > 0) {
      this.hitstopFrames = 0;
      this._startFinisher('yuanyang', true);
      return;
    }
    p.inputBuffer = p.inputBuffer.filter((b) => b.action !== action);
    p.inputBuffer.push({ action, ttl: 9 });
  }

  /** Step exactly 1 frame (1/60 s) with live input state */
  step(input) {
    if (this.mode !== 'playing') return;
    this.tickCount += 1;

    // Update screen shake & boss hp trail smoothly even during hitstop
    if (this.shakeFrames > 0) this.shakeFrames -= 1;
    if (this.boss.hpTrail > this.boss.hp) {
      this.boss.hpTrail = Math.max(this.boss.hp, this.boss.hpTrail - 220 * FIXED_DT);
    }

    // Input buffer decay
    for (const item of this.player.inputBuffer) item.ttl -= 1;
    this.player.inputBuffer = this.player.inputBuffer.filter((b) => b.ttl > 0);

    // Hitstop freeze frames (keep R-chain listening active!)
    if (this.hitstopFrames > 0) {
      this.hitstopFrames -= 1;
      if (this.player.feintChainWindow > 0 && this._consumeBuffered('yuanyang')) {
        this.hitstopFrames = 0;
        this._startFinisher('yuanyang', true);
      }
      return;
    }

    this.elapsedSec += FIXED_DT;
    this.player.guardHeld = Boolean(input.guardHeld);
    this.player.feintHeld = Boolean(input.feintHeld);

    this._updateTimers();
    this._updatePlayer(input);
    this._updateBoss();
    this._updateProjectiles();
    this._resolveBodySeparation();
    this._clampAndPillarCollide(this.player, false);
    this._clampAndPillarCollide(this.boss, true);
    this._checkBossPhaseAndOutcome();
  }

  _updateTimers() {
    const p = this.player;
    const b = this.boss;

    if (p.invulnFrames > 0) p.invulnFrames -= 1;
    if (p.feintCounterWindow > 0) p.feintCounterWindow -= 1;
    if (p.feintChainWindow > 0) p.feintChainWindow -= 1;

    // Delayed pain-dulling bleed (4s drain, never kills, minimum 1 HP!)
    if (p.pendingBleed > 0.05 && p.hp > 0) {
      const tickBleed = Math.min(p.pendingBleed, Math.max(0.12, p.pendingBleed * 0.015 + 0.08));
      p.pendingBleed = Math.max(0, p.pendingBleed - tickBleed);
      p.hp = Math.max(1, p.hp - tickBleed);
    } else if (p.pendingBleed <= 0.05) {
      p.pendingBleed = 0;
    }

    // Player posture recovery
    if (p.postureRegenDelay > 0) {
      p.postureRegenDelay -= 1;
    } else if (p.posture > 0 && p.state !== 'staggered') {
      const rate = p.state === 'guard' ? 18 : 11;
      p.posture = Math.max(0, p.posture - rate * FIXED_DT);
    }

    // Boss posture recovery & timers
    if (b.postureRegenDelay > 0) {
      b.postureRegenDelay -= 1;
    } else if (b.posture > 0 && b.state !== 'guard_broken' && b.state !== 'stagger' && b.state !== 'pillar_stun') {
      const hpRatio = b.hp / b.maxHp;
      b.posture = Math.max(0, b.posture - (7 + 9 * hpRatio) * FIXED_DT);
    }
    if (b.wineWetFrames > 0) b.wineWetFrames -= 1;
    if (b.wetSlipCooldown > 0) b.wetSlipCooldown -= 1;
    if (b.suspicion > 0) {
      b.suspicion = Math.max(0, b.suspicion - 0.02 * FIXED_DT);
    }
    if (b.dangerCue) {
      b.dangerCue.frames -= 1;
      if (b.dangerCue.frames <= 0) b.dangerCue = null;
    }

    // Wet zones countdown (12s = 720f)
    for (const v of this.vats) {
      if (v.wetFrames > 0) v.wetFrames -= 1;
    }
  }

  _consumeBuffered(action) {
    const idx = this.player.inputBuffer.findIndex((b) => b.action === action);
    if (idx >= 0) {
      this.player.inputBuffer.splice(idx, 1);
      return true;
    }
    return false;
  }

  _popHighestPriorityAction(allowedSet) {
    const priority = ['yuanyang', 'dodge', 'guard', 'interact', 'drink', 'heavy', 'light'];
    for (const act of priority) {
      if (!allowedSet.has(act)) continue;
      if (this._consumeBuffered(act)) return act;
    }
    return null;
  }

  _computeMoveWorld(input) {
    const mx = input.moveX || 0;
    const mz = input.moveZ || 0;
    const len = Math.hypot(mx, mz);
    if (len < 0.01) return { x: 0, z: 0, active: false };
    const nx = mx / len;
    const nz = mz / len;
    // Rotate move input by camera yaw (yaw = 0 looks along -Z)
    const yaw = input.cameraYaw || 0;
    const cos = Math.cos(yaw);
    const sin = Math.sin(yaw);
    // Forward is (-sin(yaw), -cos(yaw)), Right is (cos(yaw), -sin(yaw))
    const wx = nx * cos + nz * sin;
    const wz = -nx * sin + nz * cos;
    return { x: wx, z: wz, active: true };
  }

  _updatePlayer(input) {
    const p = this.player;
    const b = this.boss;
    const move = this._computeMoveWorld(input);
    const tier = getDrunkTier(p.drunk);

    // Check drunk 100 hiccup overflow in safe states
    if (
      p.drunk >= 100 &&
      (p.state === 'locomotion' ||
        (p.state === 'attack' && p.attackId && p.stateFrame >= PLAYER_ATTACKS[p.attackId].cancelStart))
    ) {
      p.state = 'staggered';
      p.staggerKind = 'hiccup';
      p.stateFrame = 0;
      p.stateDuration = 48;
      p.attackId = null;
      this.emit('hiccup', {});
      this.emit('callout', { text: '烂醉打嗝！48f 破绽', tone: 'red' });
      this.log('醉意满 100 触发打嗝 48f（随后回落至 85）');
      return;
    }

    p.stateFrame += 1;

    // 1. Dead
    if (p.state === 'dead') return;

    // 2. Staggered
    if (p.state === 'staggered') {
      if (p.stateFrame >= p.stateDuration) {
        if (p.staggerKind === 'hiccup') {
          p.drunk = 85;
          this.log('打嗝结束，醉意回落至 85');
        }
        p.staggerKind = null;
        p.state = 'locomotion';
        p.stateFrame = 0;
      }
      return;
    }

    // 3. Finisher (玉环步·鸳鸯脚 / 处决版)
    if (p.state === 'finisher') {
      this._stepPlayerFinisher();
      return;
    }

    // 4. CounterSuccess (弹反成功 / 佯醉识破)
    if (p.state === 'counter_success') {
      // Allow zero-delay R -> Yuanyang during feintChainWindow, or attack follow-up
      if (p.feintChainWindow > 0 && this._consumeBuffered('yuanyang')) {
        this._startFinisher('yuanyang', true);
        return;
      }
      if (p.stateFrame >= 6) {
        const act = this._popHighestPriorityAction(new Set(['yuanyang', 'heavy', 'light', 'dodge', 'guard']));
        if (act) {
          this._dispatchPlayerAction(act, move);
          return;
        }
      }
      if (p.stateFrame >= p.stateDuration) {
        p.state = 'locomotion';
        p.stateFrame = 0;
      }
      return;
    }

    // 5. GuardOrParry
    if (p.state === 'guard') {
      p.guardFrames += 1;
      if (this.lockOn) {
        p.facing = lerpAngle(p.facing, angleTo(p.x, p.z, b.x, b.z), 0.28);
      }
      if (move.active) {
        p.x += move.x * 2.1 * FIXED_DT;
        p.z += move.z * 2.1 * FIXED_DT;
      }
      const urgent = this._popHighestPriorityAction(new Set(['yuanyang', 'dodge', 'light', 'heavy']));
      if (urgent) {
        this._dispatchPlayerAction(urgent, move);
        return;
      }
      if (!p.guardHeld && p.guardFrames >= 10) {
        p.state = 'locomotion';
        p.stateFrame = 0;
        p.guardFrames = 0;
      }
      return;
    }

    // 6. Dodge (醉步闪避)
    if (p.state === 'dodge') {
      const iFrames = tier.dodgeIFrames;
      const total = 1 + iFrames + 10;
      if (p.stateFrame <= iFrames + 2) {
        const speed = p.stateFrame <= iFrames ? 7.6 : 3.2;
        p.x += p.dodgeDirX * speed * FIXED_DT;
        p.z += p.dodgeDirZ * speed * FIXED_DT;
      }
      // Grazing active boss attack grants +25 courage!
      if (!p.dodgeGrazed && p.invulnFrames > 0 && b.state === 'attack' && this._isBossHitActive()) {
        const d = dist2D(p.x, p.z, b.x, b.z);
        if (d <= 3.6) {
          p.dodgeGrazed = true;
          this._addCourage(25);
          this.emit('callout', { text: '惊险醉步 +25 胆气', tone: 'gold' });
          this.emit('whoosh', {});
          this.log('醉步擦身规避，胆气 +25');
        }
      }
      if (p.stateFrame >= total - 4) {
        const act = this._popHighestPriorityAction(new Set(['yuanyang', 'light', 'heavy', 'guard', 'drink', 'interact']));
        if (act) {
          this._dispatchPlayerAction(act, move);
          return;
        }
      }
      if (p.stateFrame >= total) {
        p.state = 'locomotion';
        p.stateFrame = 0;
      }
      return;
    }

    // 7. Attack
    if (p.state === 'attack') {
      this._stepPlayerAttack(move, tier);
      return;
    }

    // 8. Drink (饮酒)
    if (p.state === 'drink') {
      if (move.active) {
        p.x += move.x * (5.2 * 0.55) * FIXED_DT;
        p.z += move.z * (5.2 * 0.55) * FIXED_DT;
      }
      if (!p.drinkHealed && p.stateFrame >= 16) {
        p.drinkHealed = true;
        p.gourdCharges = Math.max(0, p.gourdCharges - 1);
        p.hp = Math.min(p.maxHp, p.hp + 35);
        p.drunk = clamp(p.drunk + 28, 0, 100);
        this.stats.maxDrunk = Math.max(this.stats.maxDrunk, Math.round(p.drunk));
        this.emit('drink_complete', { drunk: p.drunk });
        this.emit('callout', { text: `饮酒 +35 HP · 醉意 ${Math.round(p.drunk)}`, tone: 'gold' });
        this.log(`饮酒一口：+35 气血，醉意升至 ${Math.round(p.drunk)}（${getDrunkTier(p.drunk).name}）`);
      }
      if (p.stateFrame >= 32) {
        const act = this._popHighestPriorityAction(new Set(['dodge', 'guard', 'yuanyang', 'light', 'heavy']));
        if (act) {
          this._dispatchPlayerAction(act, move);
          return;
        }
      }
      if (p.stateFrame >= 38) {
        p.state = 'locomotion';
        p.stateFrame = 0;
      }
      return;
    }

    // 9. FeintDrunk (佯醉架势)
    if (p.state === 'feint') {
      if (this.lockOn) {
        p.facing = lerpAngle(p.facing, angleTo(p.x, p.z, b.x, b.z), 0.16);
      }
      if (move.active) {
        p.x += move.x * (5.2 * 0.45) * FIXED_DT;
        p.z += move.z * (5.2 * 0.45) * FIXED_DT;
      }
      if (p.feintCounterWindow > 0 && this._tryFeintCounterImmediate()) {
        return;
      }
      if (!p.feintHeld && p.stateFrame >= 8) {
        p.state = 'locomotion';
        p.stateFrame = 0;
      }
      return;
    }

    // 10. Locomotion
    if (p.feintHeld) {
      p.state = 'feint';
      p.stateFrame = 0;
      return;
    }
    if (p.guardHeld) {
      this._startGuard();
      return;
    }

    const act = this._popHighestPriorityAction(new Set(['yuanyang', 'dodge', 'guard', 'interact', 'drink', 'heavy', 'light']));
    if (act) {
      this._dispatchPlayerAction(act, move);
      return;
    }

    const speed = 5.4;
    if (move.active) {
      p.vx = move.x * speed;
      p.vz = move.z * speed;
      p.x += p.vx * FIXED_DT;
      p.z += p.vz * FIXED_DT;
      if (this.lockOn) {
        p.facing = lerpAngle(p.facing, angleTo(p.x, p.z, b.x, b.z), 0.22);
      } else {
        p.facing = lerpAngle(p.facing, Math.atan2(-move.x, -move.z), 0.24);
      }
    } else {
      p.vx = 0;
      p.vz = 0;
      if (this.lockOn) {
        p.facing = lerpAngle(p.facing, angleTo(p.x, p.z, b.x, b.z), 0.15);
      }
    }
  }

  _dispatchPlayerAction(action, move) {
    const p = this.player;
    const b = this.boss;

    if (action === 'yuanyang') {
      // Check free execution if Boss is guard-broken!
      if (b.state === 'guard_broken' && dist2D(p.x, p.z, b.x, b.z) <= 4.5) {
        this._startFinisher('execute', false);
        return;
      }
      // Chained within 10f after Feint Counter OR >= 200 courage (2 bars)
      if (p.feintChainWindow > 0) {
        this._startFinisher('yuanyang', true);
        return;
      }
      if (p.courage >= 200) {
        this._startFinisher('yuanyang', false);
        return;
      }
      this.emit('callout', { text: '胆气不足（需 2 档或佯醉识破派生）', tone: 'neutral' });
      return;
    }

    if (action === 'guard') {
      this._startGuard();
      return;
    }

    if (action === 'dodge') {
      const tier = getDrunkTier(p.drunk);
      p.state = 'dodge';
      p.stateFrame = 0;
      p.invulnFrames = tier.dodgeIFrames;
      p.dodgeGrazed = false;
      if (move.active) {
        p.dodgeDirX = move.x;
        p.dodgeDirZ = move.z;
      } else {
        // Default sidestep right-forward around boss
        const toBoss = angleTo(p.x, p.z, b.x, b.z);
        p.dodgeDirX = Math.cos(toBoss);
        p.dodgeDirZ = -Math.sin(toBoss);
      }
      p.facing = Math.atan2(-p.dodgeDirX, -p.dodgeDirZ);
      this.emit('whoosh', {});
      return;
    }

    if (action === 'drink') {
      if (p.gourdCharges <= 0) {
        this.emit('callout', { text: '酒葫芦已空！', tone: 'red' });
        return;
      }
      p.state = 'drink';
      p.stateFrame = 0;
      p.drinkHealed = false;
      this.emit('drink_start', {});
      return;
    }

    if (action === 'interact') {
      if (p.heldProp) {
        this._startAttack('throw_prop');
        return;
      }
      // Find nearest available pickup (stool or small wine jar) within 2.3m
      let best = null;
      let bestD = 2.35;
      for (const pk of this.pickups) {
        if (!pk.available) continue;
        const d = dist2D(p.x, p.z, pk.x, pk.z);
        if (d < bestD) {
          bestD = d;
          best = pk;
        }
      }
      if (best) {
        best.available = false;
        p.heldProp = { kind: best.kind, uses: best.kind === 'stool' ? 3 : 1, pickupId: best.id };
        const label = best.kind === 'stool' ? '抄起木凳（3次重砸 / E投掷）' : '捞起小酒坛（按 E 掷出致盲）';
        this.emit('pickup', { kind: best.kind, id: best.id });
        this.emit('callout', { text: label, tone: 'gold' });
        this.log(label);
      } else {
        this.emit('callout', { text: '附近无可抄家伙（靠近木凳或酒坛）', tone: 'neutral' });
      }
      return;
    }

    if (action === 'heavy') {
      if (p.heldProp && p.heldProp.kind === 'stool') {
        this._startAttack('stool_smash');
        return;
      }
      if (p.heldProp && p.heldProp.kind === 'jar') {
        this._startAttack('throw_prop');
        return;
      }
      if (p.courage >= 100) {
        this._startAttack('courage_heavy');
      } else {
        this._startAttack('heavy');
      }
      return;
    }

    if (action === 'light') {
      if (p.heldProp && p.heldProp.kind === 'stool') {
        this._startAttack('stool_smash');
        return;
      }
      if (p.heldProp && p.heldProp.kind === 'jar') {
        this._startAttack('throw_prop');
        return;
      }
      // Continue combo if currently in attack cancel window
      if (p.state === 'attack' && p.attackId && PLAYER_ATTACKS[p.attackId].next) {
        this._startAttack(PLAYER_ATTACKS[p.attackId].next);
      } else {
        this._startAttack('light1');
      }
    }
  }

  _startGuard() {
    const p = this.player;
    p.state = 'guard';
    p.stateFrame = 0;
    p.guardFrames = 0;
  }

  _startAttack(attackId) {
    const p = this.player;
    const b = this.boss;
    const atk = PLAYER_ATTACKS[attackId];
    if (!atk) return;

    if (atk.courage < 0) {
      p.courage = Math.max(0, p.courage + atk.courage);
    }
    if (atk.drunkDelta < 0) {
      p.drunk = clamp(p.drunk + atk.drunkDelta, 0, 100);
    }
    p.state = 'attack';
    p.stateFrame = 0;
    p.attackId = attackId;
    p.attackHitApplied = false;
    p.attackHitVats = new Set();
    if (this.lockOn) {
      p.facing = angleTo(p.x, p.z, b.x, b.z);
    }
    if (attackId === 'courage_heavy') {
      this.emit('callout', { text: '切手重 · 醉撞铁肩！', tone: 'gold' });
      this.log('消耗 1 档胆气释放「醉撞铁肩」');
    }
    this.emit('whoosh', {});
  }

  _stepPlayerAttack(move, tier) {
    const p = this.player;
    const b = this.boss;
    const atk = PLAYER_ATTACKS[p.attackId];
    const extraRec = atk.heavy ? tier.heavyRecoveryExtra : 0;
    const total = atk.startup + atk.active + atk.recovery + extraRec;

    // Emergency cancel into Dodge or Guard within first 3f of startup (docs/02 4.2)
    if (p.stateFrame <= 3) {
      const em = this._popHighestPriorityAction(new Set(['dodge', 'guard']));
      if (em) {
        this._dispatchPlayerAction(em, move);
        return;
      }
    }

    // Forward lunge during startup & active
    if (p.stateFrame <= atk.startup + atk.active && atk.lunge > 0) {
      const fwdX = -Math.sin(p.facing);
      const fwdZ = -Math.cos(p.facing);
      const stepLunge = atk.lunge / (atk.startup + atk.active);
      p.x += fwdX * stepLunge;
      p.z += fwdZ * stepLunge;
    }

    // Throw projectile at end of startup
    if (atk.isThrow && !p.attackHitApplied && p.stateFrame >= atk.startup) {
      p.attackHitApplied = true;
      const prop = p.heldProp;
      p.heldProp = null;
      if (prop) {
        const dirX = -Math.sin(p.facing);
        const dirZ = -Math.cos(p.facing);
        this.projectiles.push({
          id: `proj_${this.tickCount}`,
          kind: prop.kind,
          x: p.x + dirX * 0.6,
          y: 1.25,
          z: p.z + dirZ * 0.6,
          vx: dirX * 14.5,
          vz: dirZ * 14.5,
          rot: 0,
          ttl: 90,
        });
        this.emit('throw', { kind: prop.kind });
        this.log(prop.kind === 'jar' ? '掷出小酒坛！' : '掷出木凳打断敌招！');
      }
    }

    // Melee Active hitbox window
    if (!atk.isThrow && p.stateFrame >= atk.startup && p.stateFrame < atk.startup + atk.active) {
      // Check boss hit
      if (!p.attackHitApplied) {
        const d = dist2D(p.x, p.z, b.x, b.z);
        if (d <= atk.range + b.radius) {
          const toB = angleTo(p.x, p.z, b.x, b.z);
          let angDiff = Math.abs(((toB - p.facing + Math.PI) % (Math.PI * 2)) - Math.PI);
          if (angDiff > Math.PI) angDiff = Math.PI * 2 - angDiff;
          if (angDiff <= atk.arc || d < 1.35) {
            p.attackHitApplied = true;
            this._applyPlayerHitToBoss(atk);
            if (atk.usesStool && p.heldProp && p.heldProp.kind === 'stool') {
              p.heldProp.uses -= 1;
              if (p.heldProp.uses <= 0) {
                p.heldProp = null;
                this.emit('callout', { text: '木凳砸碎！', tone: 'neutral' });
                this.log('木凳 3 次重砸耗尽碎裂，自动切回拳脚');
              }
            }
          }
        }
      }
      // Check breaking intact wine vats & tables with melee strikes!
      for (const vat of this.vats) {
        if (!vat.broken && !p.attackHitVats.has(vat.id)) {
          if (dist2D(p.x, p.z, vat.x, vat.z) <= atk.range + vat.radius + 0.35) {
            p.attackHitVats.add(vat.id);
            this.breakVat(vat, '武松砸破大酒缸');
          }
        }
      }
      for (const tbl of this.tables) {
        if (!tbl.broken && dist2D(p.x, p.z, tbl.x, tbl.z) <= atk.range + tbl.radius) {
          tbl.broken = true;
          this.emit('table_broken', { id: tbl.id, x: tbl.x, z: tbl.z });
          this.log('八仙桌被震碎，木屑飞溅！');
        }
      }
    }

    // Cancel window (after cancelStart)
    if (p.stateFrame >= atk.cancelStart) {
      const act = this._popHighestPriorityAction(new Set(['yuanyang', 'dodge', 'guard', 'heavy', 'light', 'drink', 'interact']));
      if (act) {
        this._dispatchPlayerAction(act, move);
        return;
      }
    }

    if (p.stateFrame >= total) {
      p.state = 'locomotion';
      p.stateFrame = 0;
      p.attackId = null;
    }
  }

  _startFinisher(kind, fromFeintChain) {
    const p = this.player;
    const b = this.boss;
    p.state = 'finisher';
    p.stateFrame = 0;
    p.finisherKind = kind;
    p.finisherHit1 = false;
    p.finisherHit2 = false;
    p.invulnFrames = 38;
    p.feintChainWindow = 0;
    p.facing = angleTo(p.x, p.z, b.x, b.z);

    if (kind === 'yuanyang') {
      if (!fromFeintChain) {
        p.courage = Math.max(0, p.courage - 200);
      } else {
        p.courage = Math.max(0, p.courage - Math.min(p.courage, 100));
      }
      p.drunk = Math.max(0, p.drunk - 20);
      p.stateDuration = 41;
      this.stats.yuanyangs += 1;
      this.emit('yuanyang', { x: b.x, z: b.z });
      this.emit('callout', {
        text: fromFeintChain ? '零延迟派生 · 玉环步·鸳鸯脚！' : '绝技 · 玉环步·鸳鸯脚！',
        tone: 'gold',
      });
      this.log(fromFeintChain ? '识破零延迟衔接「玉环步·鸳鸯脚」（泄醉 -20）' : '消耗 2 档胆气施展「玉环步·鸳鸯脚」（泄醉 -20）');
    } else {
      // Execute版·鸳鸯脚 (free on Guard Break!)
      p.drunk = Math.max(0, p.drunk - 25);
      p.stateDuration = 44;
      this.stats.yuanyangs += 1;
      this.emit('yuanyang', { x: b.x, z: b.z, execute: true });
      this.emit('callout', { text: '破防处决 · 玉环步·鸳鸯脚！', tone: 'gold' });
      this.log('破防处决「玉环步·鸳鸯脚」重创蒋门神（-25 醉意）！');
    }
  }

  _stepPlayerFinisher() {
    const p = this.player;
    const b = this.boss;
    const tier = getDrunkTier(p.drunk);

    // Slide/magnet smoothly into striking range
    if (p.stateFrame <= 12) {
      const dx = b.x - p.x;
      const dz = b.z - p.z;
      const d = Math.hypot(dx, dz);
      if (d > 1.45) {
        p.x += (dx / d) * Math.min(d - 1.4, 0.36);
        p.z += (dz / d) * Math.min(d - 1.4, 0.36);
      }
      p.facing = angleTo(p.x, p.z, b.x, b.z);
    }

    if (p.finisherKind === 'yuanyang') {
      // First kick at frame 12 (55 dmg)
      if (!p.finisherHit1 && p.stateFrame >= 12) {
        p.finisherHit1 = true;
        this._damageBoss(55 * tier.dmgMult, 20 * tier.postureMult, true, 0.8);
        this.hitstopFrames = 5;
        this._triggerShake(8, 0.22);
      }
      // Second devastating heart-kick at frame 19 (115 dmg + 5.5m knockback!)
      if (!p.finisherHit2 && p.stateFrame >= 19) {
        p.finisherHit2 = true;
        this._damageBoss(115 * tier.dmgMult, 32 * tier.postureMult, true, 5.5);
        this.hitstopFrames = 10;
        this._triggerShake(14, 0.38);
      }
    } else {
      // Execution finisher: massive 260 dmg + posture reset + knockback
      if (!p.finisherHit1 && p.stateFrame >= 10) {
        p.finisherHit1 = true;
        this._damageBoss(90, 0, true, 0.6);
        this.hitstopFrames = 6;
        this._triggerShake(10, 0.26);
      }
      if (!p.finisherHit2 && p.stateFrame >= 22) {
        p.finisherHit2 = true;
        b.posture = 0;
        if (b.phase === 3 && b.hp <= 260) {
          b.hp = 0;
        } else {
          this._damageBoss(170, 0, true, 5.8);
        }
        this.hitstopFrames = 11;
        this._triggerShake(16, 0.44);
      }
    }

    if (p.stateFrame >= p.stateDuration) {
      p.state = 'locomotion';
      p.stateFrame = 0;
      p.finisherKind = null;
    }
  }

  _tryFeintCounterImmediate() {
    const p = this.player;
    const b = this.boss;
    if (p.state !== 'feint' || b.state !== 'attack' || !b.moveId) return false;
    const move = BOSS_MOVES[b.moveId];
    if (!move || move.unblockable) return false;
    const hit = move.hits[b.hitIndex];
    if (!hit) return false;

    const framesToHit = hit.startup - b.hitFrame;
    const tier = getDrunkTier(p.drunk);
    const inTiming = framesToHit <= tier.feintWindow && b.hitFrame < hit.startup + hit.active;
    const inRange = dist2D(p.x, p.z, b.x, b.z) <= move.range + 1.25;

    if (inTiming && inRange) {
      this._triggerFeintCounterSuccess();
      return true;
    }
    return false;
  }

  _triggerFeintCounterSuccess() {
    const p = this.player;
    const b = this.boss;
    p.state = 'counter_success';
    p.stateFrame = 0;
    p.stateDuration = 14;
    p.feintCounterWindow = 0;
    p.feintChainWindow = 10; // 10f zero-delay window for R -> Yuanyang kick!
    p.invulnFrames = 16;
    p.drunk = Math.max(0, p.drunk - 20);
    this._addCourage(55);

    this.stats.feintCounters += 1;
    b.feintHitsTaken += 1;
    b.suspicion = clamp(b.suspicion + 0.4, 0, 1);

    // Force boss stagger + 35 dmg + 38 posture
    b.state = 'stagger';
    b.stateFrame = 0;
    b.stateDuration = 46;
    b.moveId = null;
    b.dangerCue = null;
    this._damageBoss(35, 38, true, 1.2);

    this.hitstopFrames = 8;
    this._triggerShake(10, 0.28);
    this.emit('feint_counter', { x: b.x, z: b.z });
    this.emit('callout', { text: '★ 借力识破！速按 R 接鸳鸯脚', tone: 'gold' });
    this.log(`佯醉识破成功！+38 架势、+55 胆气、-20 醉意（蒋门神警惕 ${Math.round(b.suspicion * 100)}%）`);
  }

  _addCourage(amount) {
    const p = this.player;
    const mult = getDrunkTier(p.drunk).courageMult;
    p.courage = clamp(p.courage + amount * mult, 0, p.courageMax);
  }

  _applyPlayerHitToBoss(atk) {
    const p = this.player;
    const tier = getDrunkTier(p.drunk);
    const dmg = atk.damage * tier.dmgMult;
    const pos = atk.posture * tier.postureMult;
    if (atk.courage > 0) this._addCourage(atk.courage);
    this._damageBoss(dmg, pos, atk.heavy, atk.knockback || 0.8);
    this.hitstopFrames = Math.max(this.hitstopFrames, atk.hitstop || 3);
    this._triggerShake(atk.heavy ? 8 : 4, atk.heavy ? 0.18 : 0.08);
    this.emit('hit', { heavy: atk.heavy, x: this.boss.x, z: this.boss.z });
  }

  _damageBoss(dmg, postureDmg, isHeavy, knockbackDist) {
    const b = this.boss;
    const p = this.player;
    if (b.state === 'dead') return;

    const wetMult = b.wineWetFrames > 0 ? 1.15 : 1.0;
    let totalPosture = postureDmg * wetMult;

    // Check wet slip zone bonus (+18 extra posture + slip stagger on heavy strike!)
    const inWet = this.isPointInWetZone(b.x, b.z);
    if (inWet && isHeavy && b.wetSlipCooldown <= 0) {
      totalPosture += 18;
      b.wetSlipCooldown = 90;
      if (b.state !== 'guard_broken' && b.state !== 'pillar_stun') {
        b.state = 'stagger';
        b.stateFrame = 0;
        b.stateDuration = 22;
        b.moveId = null;
      }
      this.emit('callout', { text: '湿滑失衡！额外 +18 破架', tone: 'gold' });
      this.log('蒋门神在湿滑区受重击滑步失衡，额外 +18 架势！');
    }

    b.hp = Math.max(0, b.hp - dmg);
    b.posture = Math.min(b.postureMax, b.posture + totalPosture);
    b.postureRegenDelay = 120;

    // Apply knockback away from player
    if (knockbackDist > 0) {
      const dx = b.x - p.x;
      const dz = b.z - p.z;
      const len = Math.max(0.01, Math.hypot(dx, dz));
      b.x += (dx / len) * knockbackDist;
      b.z += (dz / len) * knockbackDist;
      // Knockback into intact wine vat smashes it!
      for (const vat of this.vats) {
        if (!vat.broken && dist2D(b.x, b.z, vat.x, vat.z) <= vat.radius + b.radius + 0.45) {
          this.breakVat(vat, '蒋门神被踹飞撞碎大酒缸');
        }
      }
    }

    // Check posture break -> Guard Broken (red dot execution window!)
    if (b.posture >= b.postureMax && b.state !== 'guard_broken' && b.hp > 0) {
      b.state = 'guard_broken';
      b.stateFrame = 0;
      b.stateDuration = 210; // 3.5s generous execution window
      b.moveId = null;
      b.dangerCue = null;
      this.emit('guard_break', { x: b.x, z: b.z });
      this.emit('callout', { text: '蒋门神破防！按 R 处决', tone: 'gold' });
      this.log('蒋门神架势击破！趁红点按 R 发动处决版·鸳鸯脚！');
    }
  }

  breakVat(vat, reason = '大酒缸炸裂') {
    if (vat.broken) return;
    vat.broken = true;
    vat.wetFrames = 720; // 12 seconds at 60Hz
    this.stats.vatsBroken += 1;
    this._triggerShake(10, 0.25);
    this.emit('vat_broken', { id: vat.id, x: vat.x, z: vat.z });
    this.emit('callout', { text: '大酒缸炸裂 · 3m 湿滑区 12s', tone: 'gold' });
    this.log(`${reason}，生成 3m 酒渍湿滑区（12s）`);
  }

  isPointInWetZone(x, z) {
    for (const v of this.vats) {
      if (v.broken && v.wetFrames > 0 && dist2D(x, z, v.x, v.z) <= 3.0) {
        return true;
      }
    }
    return false;
  }

  _isBossHitActive() {
    const b = this.boss;
    if (b.state !== 'attack' || !b.moveId || b.inRecovery) return false;
    const hit = BOSS_MOVES[b.moveId].hits[b.hitIndex];
    return Boolean(hit && b.hitFrame >= hit.startup && b.hitFrame < hit.startup + hit.active);
  }

  _updateBoss() {
    const b = this.boss;
    const p = this.player;
    if (b.state === 'dead') return;

    b.stateFrame += 1;

    if (b.state === 'phase_shift') {
      if (b.stateFrame >= b.stateDuration) {
        b.state = 'idle';
        b.stateFrame = 0;
        b.aiCooldown = 28;
      }
      return;
    }

    if (b.state === 'stagger' || b.state === 'pillar_stun') {
      if (b.stateFrame >= b.stateDuration) {
        b.state = 'idle';
        b.stateFrame = 0;
        b.aiCooldown = 24;
      }
      return;
    }

    if (b.state === 'guard_broken') {
      if (b.stateFrame >= b.stateDuration) {
        b.posture = b.postureMax * 0.45;
        b.state = 'idle';
        b.stateFrame = 0;
        b.aiCooldown = 36;
        this.log('蒋门神喘息稳住架势！');
      }
      return;
    }

    if (b.state === 'attack') {
      this._stepBossAttack();
      return;
    }

    // Idle / Approach AI
    const d = dist2D(b.x, b.z, p.x, p.z);
    b.facing = lerpAngle(b.facing, angleTo(b.x, b.z, p.x, p.z), 0.14);

    if (b.aiCooldown > 0) b.aiCooldown -= 1;

    // Suspicious boss backs off slightly when player feints and suspicion >= 0.6
    if (p.state === 'feint' && b.suspicion >= 0.6 && d < 3.6 && b.aiCooldown > 10) {
      const awayX = (b.x - p.x) / Math.max(0.01, d);
      const awayZ = (b.z - p.z) / Math.max(0.01, d);
      b.x += awayX * 2.2 * FIXED_DT;
      b.z += awayZ * 2.2 * FIXED_DT;
      return;
    }

    if (d > 2.85) {
      b.state = 'approach';
      const spd = b.phase === 3 ? 4.4 : b.phase === 2 ? 3.9 : 3.4;
      const dirX = (p.x - b.x) / d;
      const dirZ = (p.z - b.z) / d;
      b.x += dirX * spd * FIXED_DT;
      b.z += dirZ * spd * FIXED_DT;
    } else {
      b.state = 'idle';
    }

    // Decide next Boss move
    if (b.aiCooldown <= 0) {
      this._chooseBossMove(d);
    }
  }

  _chooseBossMove(dist) {
    const b = this.boss;
    const p = this.player;
    const r = Math.random();
    let moveId = null;

    // P2+ long range charge opportunity ("铁山撞柱")
    if (b.phase >= 2 && dist > 4.6 && dist <= 9.2 && r < 0.55) {
      moveId = 'iron_charge';
    } else if (dist <= 3.6) {
      // AI reads player FeintDrunk + Suspicion!
      if (p.state === 'feint') {
        if (b.suspicion < 0.6) {
          // Arrogant Jiang falls for the feint 75%+ of the time!
          moveId = r < 0.52 ? 'taunt_cleave' : r < 0.82 ? 'straight_punch' : 'wide_slap';
        } else {
          // Suspicious Jiang uses wrist_feint or unblockable grab!
          moveId = b.phase >= 2 && r < 0.62 ? 'wrist_feint' : b.phase >= 2 ? 'bawang_grab' : 'triple_combo';
        }
      } else if (b.phase === 1) {
        if (r < 0.34) moveId = 'straight_punch';
        else if (r < 0.64) moveId = 'wide_slap';
        else if (r < 0.88) moveId = 'triple_combo';
        else moveId = 'taunt_cleave';
      } else if (b.phase === 2) {
        if (r < 0.22) moveId = 'iron_charge';
        else if (r < 0.42) moveId = 'bawang_grab';
        else if (r < 0.62) moveId = 'triple_combo';
        else if (r < 0.80) moveId = b.feintHitsTaken >= 2 ? 'wrist_feint' : 'taunt_cleave';
        else moveId = 'straight_punch';
      } else {
        // Phase 3 desperate onslaught
        if (r < 0.25) moveId = 'desperate_quad';
        else if (r < 0.45) moveId = 'low_sweep';
        else if (r < 0.65) moveId = 'iron_charge';
        else if (r < 0.82) moveId = 'bawang_grab';
        else moveId = 'wrist_feint';
      }
    }

    if (moveId) {
      this._startBossMove(moveId);
    }
  }

  _startBossMove(moveId) {
    const b = this.boss;
    const p = this.player;
    const move = BOSS_MOVES[moveId];
    b.state = 'attack';
    b.stateFrame = 0;
    b.moveId = moveId;
    b.hitIndex = 0;
    b.hitFrame = 0;
    b.hitConnected = false;
    b.inRecovery = false;
    b.facing = angleTo(b.x, b.z, p.x, p.z);
    b.chargeDirX = -Math.sin(b.facing);
    b.chargeDirZ = -Math.cos(b.facing);

    if (move.unblockable) {
      b.dangerCue = { label: move.name, frames: move.hits[0].startup + 10 };
      this.emit('danger', { label: move.name });
      this.log(`危招来袭：蒋门神使出「${move.name}」！`);
    }
  }

  _stepBossAttack() {
    const b = this.boss;
    const p = this.player;
    const move = BOSS_MOVES[b.moveId];
    if (!move) {
      b.state = 'idle';
      return;
    }

    if (b.inRecovery) {
      b.hitFrame += 1;
      // Wet slip zone check on abrupt stop!
      if (b.hitFrame === 2 && this.isPointInWetZone(b.x, b.z) && b.wetSlipCooldown <= 0) {
        b.wetSlipCooldown = 90;
        b.posture = Math.min(b.postureMax, b.posture + 18);
        b.postureRegenDelay = 120;
        b.state = 'stagger';
        b.stateFrame = 0;
        b.stateDuration = 24;
        b.moveId = null;
        this.emit('callout', { text: '酒渍滑步！蒋门神 +18 架势', tone: 'gold' });
        this.log('蒋门神急停踩中湿滑区，滑步失衡 +18 架势！');
        return;
      }
      if (b.hitFrame >= move.recovery) {
        b.state = 'idle';
        b.stateFrame = 0;
        b.moveId = null;
        b.aiCooldown = b.phase === 3 ? 22 : b.phase === 2 ? 32 : 44;
      }
      return;
    }

    const hit = move.hits[b.hitIndex];
    b.hitFrame += 1;

    // Track player during early startup (not during charge dash!)
    if (b.hitFrame < hit.startup * 0.72) {
      b.facing = lerpAngle(b.facing, angleTo(b.x, b.z, p.x, p.z), 0.14);
      b.chargeDirX = -Math.sin(b.facing);
      b.chargeDirZ = -Math.cos(b.facing);
    }

    // Lunge / Iron Charge dash movement
    if (move.isCharge) {
      if (b.hitFrame >= hit.startup && b.hitFrame < hit.startup + hit.active) {
        const dashSpd = hit.lunge / (hit.active * FIXED_DT);
        b.x += b.chargeDirX * dashSpd * FIXED_DT;
        b.z += b.chargeDirZ * dashSpd * FIXED_DT;

        // Check colliding with either hard-cover pillar -> 42f self-stun!
        for (const pil of this.pillars) {
          if (dist2D(b.x, b.z, pil.x, pil.z) <= pil.radius + b.radius + 0.15) {
            b.state = 'pillar_stun';
            b.stateFrame = 0;
            b.stateDuration = 42;
            b.moveId = null;
            b.dangerCue = null;
            b.posture = Math.min(b.postureMax, b.posture + 32);
            b.postureRegenDelay = 120;
            this.stats.pillarStuns += 1;
            this.hitstopFrames = 7;
            this._triggerShake(14, 0.36);
            this.emit('pillar_crash', { x: pil.x, z: pil.z });
            this.emit('callout', { text: '铁山撞柱 · 蒋门神晕眩 42f！', tone: 'gold' });
            this.log('引敌撞柱成功！蒋门神撞晕 42f 并承受 +32 架势！');
            return;
          }
        }

        // Charge smashing wine vats or tables along its path!
        for (const vat of this.vats) {
          if (!vat.broken && dist2D(b.x, b.z, vat.x, vat.z) <= vat.radius + b.radius) {
            this.breakVat(vat, '蒋门神冲锋撞碎大酒缸');
          }
        }
        for (const tbl of this.tables) {
          if (!tbl.broken && dist2D(b.x, b.z, tbl.x, tbl.z) <= tbl.radius + b.radius) {
            tbl.broken = true;
            this.emit('table_broken', { id: tbl.id, x: tbl.x, z: tbl.z });
          }
        }
      }
    } else if (b.hitFrame >= hit.startup - 4 && b.hitFrame <= hit.startup + hit.active) {
      const fwdX = -Math.sin(b.facing);
      const fwdZ = -Math.cos(b.facing);
      b.x += fwdX * (hit.lunge / (hit.active + 4));
      b.z += fwdZ * (hit.lunge / (hit.active + 4));
    }

    // Active strike check against player
    if (!b.hitConnected && b.hitFrame >= hit.startup && b.hitFrame < hit.startup + hit.active) {
      const d = dist2D(b.x, b.z, p.x, p.z);
      const reach = move.isCharge ? 1.55 : move.range;
      if (d <= reach) {
        b.hitConnected = true;
        this._resolveBossHitOnPlayer(move, hit);
        if (b.state !== 'attack') return; // interrupted by feint counter or posture break
      }
    }

    if (b.hitFrame >= hit.startup + hit.active) {
      if (b.hitIndex + 1 < move.hits.length) {
        b.hitIndex += 1;
        b.hitFrame = 0;
        b.hitConnected = false;
      } else {
        b.inRecovery = true;
        b.hitFrame = 0;
      }
    }
  }

  _resolveBossHitOnPlayer(move, hit) {
    const p = this.player;
    const b = this.boss;
    const tier = getDrunkTier(p.drunk);

    // Invulnerable (drunken dodge or finisher)
    if (p.invulnFrames > 0) {
      if (p.state === 'dodge' && !p.dodgeGrazed) {
        p.dodgeGrazed = true;
        this._addCourage(25);
        this.emit('callout', { text: '惊险醉步 +25 胆气', tone: 'gold' });
      }
      return;
    }

    // Active Feint Counter window catches parriable moves!
    if (p.state === 'feint' && p.feintCounterWindow > 0 && !move.unblockable) {
      this._triggerFeintCounterSuccess();
      return;
    }

    // Guard / 10f Perfect Parry (only for parriable moves)
    if (p.state === 'guard' && !move.unblockable) {
      if (p.guardFrames <= 10) {
        // PERFECT PARRY!
        this.stats.parries += 1;
        this._addCourage(35);
        b.posture = Math.min(b.postureMax, b.posture + 26 * (b.wineWetFrames > 0 ? 1.15 : 1.0));
        b.postureRegenDelay = 120;
        this.hitstopFrames = 6;
        this._triggerShake(7, 0.20);
        p.state = 'counter_success';
        p.stateFrame = 0;
        p.stateDuration = 10;
        this.emit('parry', { x: (p.x + b.x) * 0.5, z: (p.z + b.z) * 0.5 });
        this.emit('callout', { text: '叮！精准弹反 +26 破架', tone: 'gold' });
        this.log('精准弹反成功！反伤蒋门神 +26 架势、+35 胆气');
        if (b.posture >= b.postureMax) {
          b.state = 'guard_broken';
          b.stateFrame = 0;
          b.stateDuration = 210;
          b.moveId = null;
          this.emit('guard_break', { x: b.x, z: b.z });
          this.emit('callout', { text: '弹反破防！按 R 处决', tone: 'gold' });
        }
        return;
      }

      // Normal Block (80% damage mitigated, +16 self posture, +5 courage, 14f blockstun)
      const chip = hit.damage * 0.2;
      this._applyDamageToPlayer(chip, false);
      p.posture = Math.min(p.postureMax, p.posture + 16);
      p.postureRegenDelay = 90;
      this._addCourage(5);
      this.emit('block', { x: p.x, z: p.z });
      if (p.posture >= p.postureMax) {
        p.posture = 0;
        p.state = 'staggered';
        p.staggerKind = 'posture_break';
        p.stateFrame = 0;
        p.stateDuration = 28;
        this.emit('callout', { text: '架势崩溃！', tone: 'red' });
      }
      return;
    }

    // Direct Hit on Player!
    let dmg = hit.damage;
    if (p.state === 'feint') dmg *= 1.15; // Feint uncountered penalty

    // Drinking interrupted during startup!
    if (p.state === 'drink' && !p.drinkHealed) {
      this.emit('callout', { text: '饮酒被打断！', tone: 'red' });
      this.log('饮酒前摇受击被打断，未回血！');
    }

    // Check hyperarmor (courage_heavy or high/drunk attack)
    const hasArmor =
      p.state === 'attack' &&
      p.attackId &&
      (PLAYER_ATTACKS[p.attackId].hyperArmor || (tier.hasHyperArmor && p.attackId === 'light4'));

    this._applyDamageToPlayer(dmg, !hasArmor);
    p.posture = Math.min(p.postureMax, p.posture + hit.posture);
    p.postureRegenDelay = 100;
    this.hitstopFrames = 5;
    this._triggerShake(10, 0.28);
    this.emit('player_hit', { dmg: Math.round(dmg) });
  }

  _applyDamageToPlayer(dmg, stagger) {
    const p = this.player;
    const tier = getDrunkTier(p.drunk);

    if (tier.painDulling) {
      // Drunk (85-100): 70% immediate, 30% delayed bleed over 4s (never kills)
      const immediate = dmg * 0.7;
      const delayed = dmg * 0.3;
      p.hp = Math.max(0, p.hp - immediate);
      p.pendingBleed += delayed;
    } else {
      p.hp = Math.max(0, p.hp - dmg);
    }

    if (p.hp <= 0) {
      p.hp = 0;
      p.pendingBleed = 0;
      p.state = 'dead';
      this.mode = 'defeat';
      this.emit('defeat', {});
      this.log('武松力竭倒地……点击重开再战快活林！');
      return;
    }

    if (stagger) {
      if (p.staggerKind === 'hiccup') {
        p.drunk = Math.min(p.drunk, 85);
      }
      p.state = 'staggered';
      p.staggerKind = 'hit';
      p.stateFrame = 0;
      p.stateDuration = 16;
      p.attackId = null;
    }
  }

  _updateProjectiles() {
    const b = this.boss;
    const alive = [];
    for (const pr of this.projectiles) {
      pr.x += pr.vx * FIXED_DT;
      pr.z += pr.vz * FIXED_DT;
      pr.rot += 0.25;
      pr.ttl -= 1;

      let hitSomething = false;

      // Hit Boss
      if (dist2D(pr.x, pr.z, b.x, b.z) <= b.radius + 0.42) {
        hitSomething = true;
        this._addCourage(15);
        this._damageBoss(24, 20, true, 0.7);
        if (pr.kind === 'jar') {
          b.wineWetFrames = 300; // 5s wine-wet debuff (+15% posture dmg)
          b.state = 'stagger';
          b.stateFrame = 0;
          b.stateDuration = 36;
          b.moveId = null;
          b.dangerCue = null;
          this.emit('vat_broken', { x: b.x, z: b.z, small: true });
          this.emit('callout', { text: '酒坛糊脸！致盲 36f + 酒湿易伤', tone: 'gold' });
          this.log('小酒坛命中蒋门神：致盲硬直 36f，挂 5s 酒湿（架势 ×1.15）');
        } else {
          if (b.state === 'attack' && b.moveId && !BOSS_MOVES[b.moveId].unblockable) {
            b.state = 'stagger';
            b.stateFrame = 0;
            b.stateDuration = 26;
            b.moveId = null;
          }
          this.emit('hit', { heavy: true, x: b.x, z: b.z });
          this.emit('callout', { text: '木凳掷中！打断敌招', tone: 'gold' });
          this.log('投掷木凳命中蒋门神，打断起手并削减 20 架势！');
        }
      }

      // Hit intact wine vat -> shatters vat!
      if (!hitSomething) {
        for (const vat of this.vats) {
          if (!vat.broken && dist2D(pr.x, pr.z, vat.x, vat.z) <= vat.radius + 0.35) {
            hitSomething = true;
            this.breakVat(vat, '投掷道具砸破大酒缸');
            break;
          }
        }
      }

      // Bounds / Pillar collision
      if (!hitSomething) {
        if (Math.abs(pr.x) > ARENA_HALF_X || Math.abs(pr.z) > ARENA_HALF_Z) hitSomething = true;
        for (const pil of this.pillars) {
          if (dist2D(pr.x, pr.z, pil.x, pil.z) <= pil.radius + 0.25) hitSomething = true;
        }
      }

      if (!hitSomething && pr.ttl > 0) alive.push(pr);
    }
    this.projectiles = alive;
  }

  _resolveBodySeparation() {
    const p = this.player;
    const b = this.boss;
    const minDist = p.radius + b.radius + 0.15;
    const dx = p.x - b.x;
    const dz = p.z - b.z;
    const d = Math.hypot(dx, dz);
    if (d < minDist && d > 0.0001) {
      const push = (minDist - d) * 0.5;
      p.x += (dx / d) * push;
      p.z += (dz / d) * push;
      b.x -= (dx / d) * push;
      b.z -= (dz / d) * push;
    }
  }

  _clampAndPillarCollide(actor, isBoss) {
    actor.x = clamp(actor.x, -ARENA_HALF_X + actor.radius, ARENA_HALF_X - actor.radius);
    actor.z = clamp(actor.z, -ARENA_HALF_Z + actor.radius, ARENA_HALF_Z - actor.radius);

    for (const pil of this.pillars) {
      const dx = actor.x - pil.x;
      const dz = actor.z - pil.z;
      const d = Math.hypot(dx, dz);
      const minD = pil.radius + actor.radius;
      if (d < minD && d > 0.0001) {
        actor.x = pil.x + (dx / d) * minD;
        actor.z = pil.z + (dz / d) * minD;
      }
    }

    // Intact vats act as solid obstacles until smashed
    for (const vat of this.vats) {
      if (vat.broken) continue;
      const dx = actor.x - vat.x;
      const dz = actor.z - vat.z;
      const d = Math.hypot(dx, dz);
      const minD = vat.radius + actor.radius;
      if (d < minD && d > 0.0001) {
        actor.x = vat.x + (dx / d) * minD;
        actor.z = vat.z + (dz / d) * minD;
      }
    }
    void isBoss;
  }

  _checkBossPhaseAndOutcome() {
    const b = this.boss;
    if (b.hp <= 0 && b.state !== 'dead') {
      b.hp = 0;
      b.state = 'dead';
      b.moveId = null;
      b.dangerCue = null;
      this.mode = 'victory';
      this.emit('victory', {});
      this.emit('callout', { text: '醉打蒋门神 · 快活林大捷！', tone: 'gold' });
      this.log('玉环步·鸳鸯脚定音！蒋门神摔翻在地，市井百姓齐声喝彩！');
      return;
    }

    if (b.phase === 1 && b.hp <= 800) {
      b.phase = 2;
      b.postureMax = 120;
      b.posture = 0;
      b.state = 'phase_shift';
      b.stateFrame = 0;
      b.stateDuration = 45;
      b.moveId = null;
      b.dangerCue = null;
      // Smash nearest intact table!
      const nearestTable = this.tables.find((t) => !t.broken);
      if (nearestTable) {
        nearestTable.broken = true;
        this.emit('table_broken', { id: nearestTable.id, x: nearestTable.x, z: nearestTable.z });
      }
      this._triggerShake(12, 0.30);
      this.emit('phase_shift', {
        phase: 2,
        x: b.x,
        z: b.z,
        tableX: nearestTable ? nearestTable.x : b.x + 1.5,
        tableZ: nearestTable ? nearestTable.z : b.z,
      });
      this.emit('callout', { text: '二阶段 · 暴怒摔跤！“醉汉找死！”', tone: 'red' });
      this.log('蒋门神掀翻木桌进入二阶段：解锁「铁山撞柱」与「霸王扑摔」！');
    } else if (b.phase === 2 && b.hp <= 350) {
      b.phase = 3;
      b.postureMax = 100;
      b.posture = 0;
      b.state = 'phase_shift';
      b.stateFrame = 0;
      b.stateDuration = 45;
      b.moveId = null;
      b.dangerCue = null;
      this._triggerShake(12, 0.32);
      this.emit('phase_shift', { phase: 3, x: b.x, z: b.z });
      this.emit('callout', { text: '三阶段 · 碎坛抹酒拼命！', tone: 'red' });
      this.log('蒋门神碎坛泼酒进入绝命三阶段：攻势加快，寻破绽一脚定音！');
    }
  }

  _triggerShake(frames, intensity) {
    this.shakeFrames = Math.max(this.shakeFrames, frames);
    this.shakeIntensity = Math.max(this.shakeIntensity, intensity);
  }

  getSnapshot() {
    const p = this.player;
    const b = this.boss;
    const tier = getDrunkTier(p.drunk);
    const maxWetFrames = Math.max(...this.vats.map((v) => v.wetFrames), 0);
    return {
      mode: this.mode,
      elapsedSec: this.elapsedSec,
      lockOn: this.lockOn,
      hitstopFrames: this.hitstopFrames,
      shakeFrames: this.shakeFrames,
      shakeIntensity: this.shakeIntensity,
      playerHp: p.hp,
      playerMaxHp: p.maxHp,
      pendingBleed: p.pendingBleed,
      playerPosture: p.posture,
      playerPostureMax: p.postureMax,
      courage: p.courage,
      drunk: p.drunk,
      drunkTier: tier,
      gourdCharges: p.gourdCharges,
      maxGourdCharges: p.maxGourdCharges,
      playerState: p.state,
      staggerKind: p.staggerKind,
      feintChainActive: p.feintChainWindow > 0,
      heldProp: p.heldProp,
      bossHp: b.hp,
      bossMaxHp: b.maxHp,
      bossHpTrail: b.hpTrail,
      bossPosture: b.posture,
      bossPostureMax: b.postureMax,
      bossPhase: b.phase,
      bossState: b.state,
      suspicion: b.suspicion,
      bossWineWetSec: b.wineWetFrames * FIXED_DT,
      wetZoneSec: maxWetFrames * FIXED_DT,
      unblockableWarning: b.dangerCue,
      canExecute: b.state === 'guard_broken',
      combatLog: this.combatLog,
      stats: { ...this.stats },
      rank: this.mode === 'victory' || this.mode === 'defeat' ? this.computeBattleRank() : null,
      isP3Finisher:
        (p.state === 'finisher' && (p.finisherKind === 'execute' || b.phase === 3)) ||
        this.mode === 'victory',
    };
  }
}
