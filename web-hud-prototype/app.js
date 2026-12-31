(() => {
  'use strict';

  // ===== GDD 数值锚点（与 Codex 包 1 完全一致） =====
  const TIERS = {
    sober: { key: 'sober', name: '清醒', dmg: 1.0, posture: 1.0, courage: 1.0, top: '#ECE5D5', bottom: '#C8BFAA' },
    tipsy: { key: 'tipsy', name: '微醺', dmg: 1.15, posture: 1.2, courage: 1.0, top: '#F4CE88', bottom: '#C6822A' },
    high:  { key: 'high',  name: '酣畅', dmg: 1.3, posture: 1.35, courage: 1.25, top: '#FFD886', bottom: '#D97B1E' },
    drunk: { key: 'drunk', name: '烂醉', dmg: 1.45, posture: 1.35, courage: 1.0, top: '#E96A5B', bottom: '#8F241B' },
  };

  const PHASE_POSTURE_MAX = { 1: 100, 2: 120, 3: 100 };
  const BOSS_MAX_HP = 1200;
  const BLEED_DURATION_S = 4.0;
  const HICCUP_DURATION_S = 48 / 60;
  const WET_ZONE_DURATION_S = 12.0;

  // ===== 音频合成（Web Audio，零外链依赖） =====
  const AudioCue = {
    ctx: null,
    enabled: true,
    ensure() {
      if (!this.enabled) return null;
      if (!this.ctx) {
        const AC = window.AudioContext || window.webkitAudioContext;
        if (AC) this.ctx = new AC();
      }
      if (this.ctx && this.ctx.state === 'suspended') {
        this.ctx.resume().catch(() => {});
      }
      return this.ctx;
    },
    tone(freq, endFreq, dur, type = 'triangle', gainPeak = 0.16) {
      const ctx = this.ensure();
      if (!ctx) return;
      const now = ctx.currentTime;
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = type;
      osc.frequency.setValueAtTime(freq, now);
      osc.frequency.exponentialRampToValueAtTime(Math.max(20, endFreq), now + dur);
      gain.gain.setValueAtTime(0.001, now);
      gain.gain.linearRampToValueAtTime(gainPeak, now + 0.012);
      gain.gain.exponentialRampToValueAtTime(0.001, now + dur);
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start(now);
      osc.stop(now + dur + 0.02);
    },
    noise(dur, freq = 900, gainPeak = 0.15) {
      const ctx = this.ensure();
      if (!ctx) return;
      const len = Math.floor(ctx.sampleRate * dur);
      const buf = ctx.createBuffer(1, len, ctx.sampleRate);
      const data = buf.getChannelData(0);
      for (let i = 0; i < len; i++) data[i] = (Math.random() * 2 - 1) * (1 - i / len);
      const src = ctx.createBufferSource();
      src.buffer = buf;
      const filter = ctx.createBiquadFilter();
      filter.type = 'bandpass';
      filter.frequency.value = freq;
      filter.Q.value = 1.2;
      const gain = ctx.createGain();
      gain.gain.setValueAtTime(gainPeak, ctx.currentTime);
      gain.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + dur);
      src.connect(filter);
      filter.connect(gain);
      gain.connect(ctx.destination);
      src.start();
    },
    punch() {
      this.tone(140, 48, 0.13, 'sine', 0.24);
      this.noise(0.08, 420, 0.14);
    },
    parry() {
      this.tone(1420, 920, 0.22, 'triangle', 0.16);
      this.tone(2150, 1480, 0.15, 'sine', 0.1);
    },
    feint() {
      this.tone(190, 52, 0.18, 'sine', 0.28);
      this.tone(860, 1320, 0.16, 'triangle', 0.12);
      this.noise(0.12, 1600, 0.1);
    },
    yuanyang() {
      this.tone(160, 38, 0.22, 'sawtooth', 0.18);
      setTimeout(() => {
        this.tone(210, 32, 0.34, 'sine', 0.32);
        this.noise(0.24, 520, 0.2);
      }, 150);
    },
    drink() {
      this.tone(260, 420, 0.09, 'sine', 0.1);
      setTimeout(() => this.tone(310, 490, 0.09, 'sine', 0.1), 110);
    },
    shatter() {
      this.noise(0.28, 2200, 0.22);
      this.tone(540, 180, 0.16, 'triangle', 0.1);
    },
    bangzi() {
      // 梆子双敲危招提示
      this.tone(920, 680, 0.07, 'square', 0.11);
      setTimeout(() => this.tone(1140, 820, 0.09, 'square', 0.14), 110);
    },
  };

  // ===== 粒子系统（浮尘 + 爆发溅射） =====
  const canvas = document.getElementById('fx-canvas');
  const ctx2d = canvas.getContext('2d');
  let particles = [];
  let dust = [];

  function resizeCanvas() {
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    canvas.width = Math.floor(window.innerWidth * dpr);
    canvas.height = Math.floor(window.innerHeight * dpr);
    ctx2d.setTransform(dpr, 0, 0, dpr, 0, 0);
    if (dust.length === 0) {
      for (let i = 0; i < 42; i++) {
        dust.push({
          x: Math.random() * window.innerWidth,
          y: Math.random() * window.innerHeight,
          r: 1 + Math.random() * 2.2,
          vx: 8 + Math.random() * 14,
          vy: -4 - Math.random() * 10,
          alpha: 0.12 + Math.random() * 0.26,
        });
      }
    }
  }

  function spawnBurst(color, count = 24, originYRatio = 0.48) {
    const cx = window.innerWidth * 0.5;
    const cy = window.innerHeight * originYRatio;
    for (let i = 0; i < count; i++) {
      const ang = Math.random() * Math.PI * 2;
      const spd = 80 + Math.random() * 340;
      particles.push({
        x: cx,
        y: cy,
        vx: Math.cos(ang) * spd,
        vy: Math.sin(ang) * spd - 60,
        r: 2 + Math.random() * 4.5,
        life: 0.35 + Math.random() * 0.45,
        maxLife: 0.8,
        color,
      });
    }
  }

  function drawFX(dt) {
    ctx2d.clearRect(0, 0, window.innerWidth, window.innerHeight);

    for (const d of dust) {
      d.x += d.vx * dt;
      d.y += d.vy * dt;
      if (d.x > window.innerWidth + 12) d.x = -12;
      if (d.y < -12) d.y = window.innerHeight + 12;
      ctx2d.fillStyle = `rgba(226, 190, 128, ${d.alpha})`;
      ctx2d.beginPath();
      ctx2d.arc(d.x, d.y, d.r, 0, Math.PI * 2);
      ctx2d.fill();
    }

    const alive = [];
    for (const p of particles) {
      p.life -= dt;
      if (p.life <= 0) continue;
      p.x += p.vx * dt;
      p.y += p.vy * dt;
      p.vy += 420 * dt;
      const a = Math.max(0, p.life / p.maxLife);
      ctx2d.globalAlpha = a;
      ctx2d.fillStyle = p.color;
      ctx2d.beginPath();
      ctx2d.arc(p.x, p.y, p.r * (0.6 + a * 0.5), 0, Math.PI * 2);
      ctx2d.fill();
      alive.push(p);
    }
    ctx2d.globalAlpha = 1;
    particles = alive;
  }

  // ===== 核心战斗状态 =====
  let state;
  let lastTime = performance.now();
  let dangerTimer = null;

  function createInitialState() {
    return {
      playerHp: 100,
      playerMaxHp: 100,
      playerPosture: 0,
      playerPostureMax: 100,
      courage: 0,
      drunk: 0,
      gourdCharges: 4,
      bleedPool: 0,
      bleedRate: 0,
      hiccupTime: 0,
      wetZoneTime: 0,
      bossHp: BOSS_MAX_HP,
      bossHpTrail: BOSS_MAX_HP,
      bossPosture: 0,
      bossPhase: 1,
      bossBroken: false,
      suspicion: 0,
      logs: ['已入快活林，选招演练 HUD 反馈'],
      comboStep: 0,
    };
  }

  function getTier(drunk) {
    if (drunk >= 85) return TIERS.drunk;
    if (drunk >= 60) return TIERS.high;
    if (drunk >= 25) return TIERS.tipsy;
    return TIERS.sober;
  }

  function clamp(v, lo, hi) {
    return Math.max(lo, Math.min(hi, v));
  }

  // ===== UI 元素缓存 =====
  const el = {
    stage: document.getElementById('stage'),
    arenaImage: document.getElementById('arena-image'),
    wetGlow: document.getElementById('wet-zone-glow'),
    hitFlash: document.getElementById('hit-flash'),
    bossPresence: document.getElementById('boss-presence'),
    dangerCue: document.getElementById('danger-cue'),
    dangerLabel: document.getElementById('danger-label'),
    breakCue: document.getElementById('break-cue'),
    calloutLayer: document.getElementById('callout-layer'),
    bossPostureLeft: document.getElementById('boss-posture-left'),
    bossPostureRight: document.getElementById('boss-posture-right'),
    bossPostureTrack: document.querySelector('.boss-posture-track'),
    bossHpFill: document.getElementById('boss-hp-fill'),
    bossHpTrail: document.getElementById('boss-hp-trail'),
    bossHpText: document.getElementById('boss-hp-text'),
    bossSuspicionFill: document.getElementById('boss-suspicion-fill'),
    bossSuspicionText: document.getElementById('boss-suspicion-text'),
    phaseDots: Array.from(document.querySelectorAll('.phase-dot')),
    liquidRect: document.getElementById('gourd-liquid-rect'),
    liquidWave: document.getElementById('gourd-wave'),
    liquidTop: document.getElementById('liquid-stop-top'),
    liquidBottom: document.getElementById('liquid-stop-bottom'),
    drunkTierName: document.getElementById('drunk-tier-name'),
    drunkValue: document.getElementById('drunk-value'),
    gourdCharges: Array.from(document.querySelectorAll('.charge-dot')),
    playerHpFill: document.getElementById('player-hp-fill'),
    playerHpBleed: document.getElementById('player-hp-bleed'),
    playerHpText: document.getElementById('player-hp-text'),
    bleedIndicator: document.getElementById('bleed-indicator'),
    bleedValue: document.getElementById('bleed-value'),
    courageOrbs: Array.from(document.querySelectorAll('.courage-orb')),
    courageText: document.getElementById('courage-text'),
    tierStats: document.getElementById('tier-stats'),
    playerPostureHud: document.getElementById('hud-player-posture'),
    playerPostureLeft: document.getElementById('player-posture-left'),
    playerPostureRight: document.getElementById('player-posture-right'),
    wetStatus: document.getElementById('wet-status'),
    hiccupStatus: document.getElementById('hiccup-status'),
    combatLog: document.getElementById('combat-log'),
    btnYuanyang: document.getElementById('btn-yuanyang'),
    btnExecute: document.getElementById('btn-execute'),
    btnSway: document.getElementById('btn-sway'),
    btnAudio: document.getElementById('btn-audio'),
    btnDeckToggle: document.getElementById('btn-deck-toggle'),
  };

  // 原画加载探测
  el.arenaImage.addEventListener('load', () => el.arenaImage.classList.add('loaded'));
  if (el.arenaImage.complete && el.arenaImage.naturalWidth > 0) {
    el.arenaImage.classList.add('loaded');
  }

  function pushLog(msg) {
    state.logs.unshift(msg);
    if (state.logs.length > 4) state.logs.pop();
  }

  function showCallout(text, tone = '') {
    const node = document.createElement('div');
    node.className = `callout ${tone}`;
    node.textContent = text;
    el.calloutLayer.appendChild(node);
    setTimeout(() => node.remove(), 980);
  }

  function flash(kind = 'gold') {
    el.hitFlash.className = `hit-flash active-${kind}`;
    setTimeout(() => {
      el.hitFlash.className = 'hit-flash';
    }, 150);
  }

  function shake(hitstopMs = 0) {
    el.stage.classList.remove('shake');
    void el.stage.offsetWidth;
    el.stage.classList.add('shake');
    if (hitstopMs > 0) {
      el.stage.classList.add('hitstop');
      setTimeout(() => el.stage.classList.remove('hitstop'), hitstopMs);
    }
  }

  function addCourage(baseAmount) {
    const tier = getTier(state.drunk);
    state.courage = clamp(state.courage + baseAmount * tier.courage, 0, 300);
  }

  function damageBoss(rawDmg, rawPosture, label) {
    if (state.bossHp <= 0) {
      showCallout('已破快活林，按 0 重置', 'gold');
      return;
    }
    const tier = getTier(state.drunk);
    const dmg = Math.round(rawDmg * tier.dmg);
    const wetBonus = state.wetZoneTime > 0 ? 18 : 0;
    const postureAdd = Math.round(rawPosture * tier.posture) + wetBonus;

    state.bossHp = Math.max(0, state.bossHp - dmg);
    const maxP = PHASE_POSTURE_MAX[state.bossPhase];
    state.bossPosture = clamp(state.bossPosture + postureAdd, 0, maxP);

    if (state.bossPhase === 1 && state.bossHp <= 800 && state.bossHp > 0) {
      state.bossPhase = 2;
      state.bossPosture = 0;
      state.bossBroken = false;
      showCallout('怒掀木桌 · 进入二阶段', 'red');
      pushLog('蒋门神进入 P2 暴怒摔跤（解锁危招）');
    } else if (state.bossPhase === 2 && state.bossHp <= 350 && state.bossHp > 0) {
      state.bossPhase = 3;
      state.bossPosture = 0;
      state.bossBroken = false;
      showCallout('碎坛抹酒 · 困兽拼命', 'red');
      pushLog('蒋门神进入 P3 困兽拼命');
    }

    if (state.bossPosture >= maxP && state.bossHp > 0) {
      state.bossBroken = true;
      showCallout('破防', 'gold');
      pushLog(`${label} 打满架势，可按 B 处决`);
    } else if (state.bossHp === 0) {
      state.bossBroken = false;
      showCallout('踹出快活林', 'gold');
      pushLog('蒋门神败退，快活林已夺回');
    } else {
      pushLog(`${label}：气血 -${dmg}，破架 +${postureAdd}${wetBonus ? '（含湿滑+18）' : ''}`);
    }
  }

  function consumeDrunk(amount) {
    state.drunk = Math.max(0, state.drunk - amount);
  }

  // ===== 动作处理器 =====
  const actions = {
    drink() {
      if (state.gourdCharges <= 0) {
        showCallout('葫芦已空', 'red');
        pushLog('酒葫芦已见底，按 0 重置补满');
        return;
      }
      AudioCue.drink();
      state.gourdCharges -= 1;
      state.playerHp = clamp(state.playerHp + 35, 0, state.playerMaxHp);
      state.drunk = clamp(state.drunk + 28, 0, 100);
      spawnBurst('#E2A458', 14, 0.72);
      if (state.drunk >= 100) {
        state.hiccupTime = HICCUP_DURATION_S;
        showCallout('烂醉打嗝 · 破绽 48f', 'red');
        pushLog('醉意满 100，触发 48f 打嗝破绽后回落至 85');
        shake(80);
      } else {
        const tier = getTier(state.drunk);
        showCallout(`饮酒 · ${tier.name}`, 'gold');
        pushLog(`喝一口酒：气血 +35，醉意 +28（${tier.name}）`);
      }
    },

    light() {
      const names = ['探马直拳', '横摆勾拳', '垫步侧踹', '翻身扫肘'];
      const dmgs = [18, 22, 26, 36];
      const posts = [10, 12, 16, 24];
      const courages = [8, 10, 12, 18];
      const idx = state.comboStep % 4;
      state.comboStep += 1;
      AudioCue.punch();
      addCourage(courages[idx]);
      damageBoss(dmgs[idx], posts[idx], names[idx]);
      spawnBurst('#D9D0BE', 10);
      shake(45);
    },

    parry() {
      AudioCue.parry();
      addCourage(35);
      state.playerPosture = Math.max(0, state.playerPosture - 12);
      damageBoss(0, 26, '精准弹反');
      flash('gold');
      spawnBurst('#FFD886', 24);
      shake(85);
      showCallout('弹反', 'gold');
    },

    feint() {
      AudioCue.feint();
      const tricked = state.suspicion < 0.6;
      consumeDrunk(20);
      addCourage(55);
      if (tricked) {
        state.suspicion = clamp(state.suspicion + 0.4, 0, 1);
        damageBoss(35, 38, '佯醉识破');
        showCallout('佯醉识破', 'gold');
        flash('gold');
        spawnBurst('#F4C476', 32);
      } else {
        state.suspicion = clamp(state.suspicion + 0.15, 0, 1);
        damageBoss(18, 20, '对手起疑 · 识破减弱');
        showCallout('他已起疑', 'red');
        pushLog('蒋门神警惕值 ≥ 60%，开始虚晃试探');
        spawnBurst('#A63429', 20);
      }
      shake(110);
    },

    yuanyang() {
      if (state.courage < 200) {
        showCallout('胆气不足两档', 'red');
        pushLog('施展玉环步·鸳鸯脚需至少 200 胆气');
        return;
      }
      AudioCue.yuanyang();
      state.courage -= 200;
      consumeDrunk(20);
      damageBoss(170, 52, '玉环步 · 鸳鸯脚');
      flash('gold');
      spawnBurst('#FFD886', 44);
      spawnBurst('#E2A458', 26);
      shake(165);
      showCallout('玉环步 · 鸳鸯脚', 'gold');
    },

    vat() {
      AudioCue.shatter();
      state.wetZoneTime = WET_ZONE_DURATION_S;
      spawnBurst('#E2C896', 36, 0.64);
      spawnBurst('#8E5D38', 18, 0.64);
      shake(90);
      showCallout('酒缸碎裂 · 湿滑', 'gold');
      pushLog('产生半径 3m 酒渍湿滑区（12s，额外 +18 破架）');
    },

    danger() {
      AudioCue.bangzi();
      const move = state.bossPhase >= 3 ? '掀地扫腿' : state.suspicion >= 0.6 ? '翻腕虚晃' : '铁山撞柱';
      el.dangerLabel.textContent = move;
      el.dangerCue.classList.add('visible');
      flash('red');
      pushLog(`蒋门神起手危招：${move}（梆子提示）`);
      clearTimeout(dangerTimer);
      dangerTimer = setTimeout(() => {
        el.dangerCue.classList.remove('visible');
      }, 1350);
    },

    hit() {
      AudioCue.punch();
      const raw = 26;
      state.playerPosture = clamp(state.playerPosture + 22, 0, state.playerPostureMax);
      if (state.drunk >= 85) {
        const instant = raw * 0.7;
        const deferred = raw * 0.3;
        state.playerHp = Math.max(1, state.playerHp - instant);
        state.bleedPool += deferred;
        state.bleedRate = state.bleedPool / BLEED_DURATION_S;
        showCallout('烂醉钝痛 · 缓扣', 'red');
        pushLog(`烂醉受击 ${raw}：即扣 ${instant.toFixed(1)}，缓扣 ${deferred.toFixed(1)}（4s）`);
      } else {
        state.playerHp = Math.max(1, state.playerHp - raw);
        showCallout(`受击 -${raw}`, 'red');
        pushLog(`武松受击 -${raw}，架势 +22`);
      }
      flash('red');
      shake(105);
    },

    execute() {
      if (!state.bossBroken) {
        showCallout('尚未破防', 'red');
        pushLog('先通过弹反 / 佯醉识破 / 湿滑区打满蒋门神架势');
        return;
      }
      AudioCue.yuanyang();
      consumeDrunk(25);
      state.bossBroken = false;
      state.bossPosture = 0;
      damageBoss(260, 0, '破防处决 · 鸳鸯脚');
      flash('gold');
      spawnBurst('#FFD886', 54);
      shake(190);
      showCallout('破防处决', 'gold');
    },

    reset() {
      state = createInitialState();
      el.dangerCue.classList.remove('visible');
      showCallout('重新开局', '');
      render();
    },
  };

  // ===== 渲染 =====
  function render() {
    const tier = getTier(state.drunk);
    el.stage.dataset.drunkTier = tier.key;

    // 葫芦液面（y=18 满, y=120 空）
    const fillRatio = state.drunk / 100;
    const liquidTopY = 120 - fillRatio * 102;
    el.liquidRect.setAttribute('y', liquidTopY.toFixed(1));
    el.liquidWave.setAttribute(
      'd',
      `M0 ${liquidTopY.toFixed(1)} Q22 ${(liquidTopY - 4).toFixed(1)} 44 ${liquidTopY.toFixed(1)} T88 ${liquidTopY.toFixed(1)} L88 130 L0 130 Z`
    );
    el.liquidTop.setAttribute('stop-color', tier.top);
    el.liquidBottom.setAttribute('stop-color', tier.bottom);

    el.drunkTierName.textContent = tier.key === 'high' ? '酣畅 ★' : tier.name;
    el.drunkValue.textContent = `${Math.round(state.drunk)}`;
    el.gourdCharges.forEach((dot, i) => dot.classList.toggle('filled', i < state.gourdCharges));

    // 武松气血与缓扣虚影段
    const hpPct = (state.playerHp / state.playerMaxHp) * 100;
    const bleedEdgePct = clamp(((state.playerHp + state.bleedPool) / state.playerMaxHp) * 100, hpPct, 100);
    el.playerHpFill.style.width = `${hpPct.toFixed(2)}%`;
    el.playerHpBleed.style.width = `${bleedEdgePct.toFixed(2)}%`;
    el.playerHpBleed.classList.toggle('pulsing', state.bleedPool > 0.2);
    el.playerHpText.textContent = `${Math.ceil(state.playerHp)} / ${state.playerMaxHp}`;
    el.bleedIndicator.hidden = state.bleedPool <= 0.2;
    el.bleedValue.textContent = state.bleedPool.toFixed(1);

    // 胆气三珠
    const readyYuanyang = state.courage >= 200;
    el.courageOrbs.forEach((orb, idx) => {
      const seg = clamp((state.courage - idx * 100) / 100, 0, 1);
      orb.querySelector('.orb-fill').style.width = `${(seg * 100).toFixed(1)}%`;
      orb.classList.toggle('filled', seg >= 1);
      orb.classList.toggle('ready-pulse', readyYuanyang && idx < 2);
    });
    el.courageText.textContent = `${Math.round(state.courage)}`;
    el.tierStats.textContent = `伤 ×${tier.dmg.toFixed(2)} · 破 ×${tier.posture.toFixed(2)} · 胆 ×${tier.courage.toFixed(2)}`;

    // 玩家架势槽
    const pPostPct = (state.playerPosture / state.playerPostureMax) * 50;
    el.playerPostureLeft.style.width = `${pPostPct.toFixed(1)}%`;
    el.playerPostureRight.style.width = `${pPostPct.toFixed(1)}%`;
    el.playerPostureHud.classList.toggle('active', state.playerPosture > 1);

    // Boss 血条与架势
    const bHpPct = (state.bossHp / BOSS_MAX_HP) * 100;
    const bTrailPct = (state.bossHpTrail / BOSS_MAX_HP) * 100;
    el.bossHpFill.style.width = `${bHpPct.toFixed(2)}%`;
    el.bossHpTrail.style.width = `${bTrailPct.toFixed(2)}%`;
    el.bossHpText.textContent = `${Math.ceil(state.bossHp)} / ${BOSS_MAX_HP}`;

    const maxBP = PHASE_POSTURE_MAX[state.bossPhase];
    const bPostPct = (state.bossPosture / maxBP) * 50;
    el.bossPostureLeft.style.width = `${bPostPct.toFixed(1)}%`;
    el.bossPostureRight.style.width = `${bPostPct.toFixed(1)}%`;
    el.bossPostureTrack.classList.toggle('broken', state.bossBroken);
    el.bossPresence.classList.toggle('staggered', state.bossBroken);
    el.breakCue.classList.toggle('visible', state.bossBroken);

    const remainingPhases = state.bossHp <= 0 ? 0 : 4 - state.bossPhase;
    el.phaseDots.forEach((dot, i) => dot.classList.toggle('active', i < remainingPhases));

    el.bossSuspicionFill.style.width = `${(state.suspicion * 100).toFixed(0)}%`;
    el.bossSuspicionFill.style.backgroundColor = state.suspicion >= 0.6 ? '#D4473A' : '#E2A458';
    el.bossSuspicionText.textContent = `${Math.round(state.suspicion * 100)}%`;

    // 状态提示与日志
    el.wetGlow.classList.toggle('active', state.wetZoneTime > 0);
    el.wetStatus.hidden = state.wetZoneTime <= 0;
    if (state.wetZoneTime > 0) {
      el.wetStatus.textContent = `酒缸湿滑区 ${state.wetZoneTime.toFixed(1)}s（额外 +18 破架）`;
    }
    el.hiccupStatus.hidden = state.hiccupTime <= 0;
    if (state.hiccupTime > 0) {
      el.hiccupStatus.textContent = `打嗝破绽 ${Math.ceil(state.hiccupTime * 60)}f（完成后回落至 85）`;
    }

    el.combatLog.innerHTML = state.logs.map((line) => `<li>${line}</li>`).join('');
    el.btnYuanyang.disabled = state.courage < 200;
    el.btnExecute.disabled = !state.bossBroken;
  }

  // ===== 主循环 =====
  function tick(now) {
    const dt = Math.min(0.05, (now - lastTime) / 1000);
    lastTime = now;

    // 烂醉缓扣流血（最低留 1 HP）
    if (state.bleedPool > 0) {
      const step = Math.min(state.bleedPool, state.bleedRate * dt);
      state.bleedPool = Math.max(0, state.bleedPool - step);
      state.playerHp = Math.max(1, state.playerHp - step);
      if (state.bleedPool <= 0.01) {
        state.bleedPool = 0;
        state.bleedRate = 0;
      }
    }

    // 满 100 打嗝 48f 后回落至 85
    if (state.hiccupTime > 0) {
      state.hiccupTime -= dt;
      if (state.hiccupTime <= 0) {
        state.hiccupTime = 0;
        state.drunk = 85;
        pushLog('打嗝结束，醉意回落至 85');
      }
    }

    // 湿滑区衰减
    if (state.wetZoneTime > 0) {
      state.wetZoneTime = Math.max(0, state.wetZoneTime - dt);
    }

    // 警惕自然衰减 0.02/s
    if (state.suspicion > 0) {
      state.suspicion = Math.max(0, state.suspicion - 0.02 * dt);
    }

    // 架势缓慢回复与 Boss 残影血条跟随
    if (state.playerPosture > 0) {
      state.playerPosture = Math.max(0, state.playerPosture - 6 * dt);
    }
    if (state.bossHpTrail > state.bossHp) {
      state.bossHpTrail = Math.max(state.bossHp, state.bossHpTrail - 220 * dt);
    }

    drawFX(dt);
    render();
    requestAnimationFrame(tick);
  }

  // ===== 交互绑定 =====
  document.querySelectorAll('[data-action]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const act = btn.dataset.action;
      if (actions[act]) {
        actions[act]();
        render();
      }
    });
  });

  el.btnSway.addEventListener('click', () => {
    const on = el.stage.dataset.sway === 'on';
    el.stage.dataset.sway = on ? 'off' : 'on';
    el.btnSway.setAttribute('aria-pressed', String(!on));
    el.btnSway.textContent = on ? '醉晃：关' : '醉晃：开';
  });

  el.btnAudio.addEventListener('click', () => {
    AudioCue.enabled = !AudioCue.enabled;
    el.btnAudio.setAttribute('aria-pressed', String(AudioCue.enabled));
    el.btnAudio.textContent = AudioCue.enabled ? '音效：开' : '音效：关';
  });

  el.btnDeckToggle.addEventListener('click', () => {
    const collapsed = el.stage.classList.toggle('deck-collapsed');
    el.btnDeckToggle.setAttribute('aria-expanded', String(!collapsed));
    el.btnDeckToggle.textContent = collapsed ? '展开演练栏' : '收起演练栏';
  });

  const keyMap = {
    1: 'drink',
    j: 'light',
    f: 'parry',
    q: 'feint',
    r: 'yuanyang',
    e: 'vat',
    x: 'danger',
    d: 'hit',
    b: 'execute',
    0: 'reset',
  };

  window.addEventListener('keydown', (e) => {
    if (e.target.tagName === 'INPUT' || e.target.tagName === 'TEXTAREA') return;
    if (e.key === 'Tab') {
      e.preventDefault();
      el.btnDeckToggle.click();
      return;
    }
    const act = keyMap[e.key.toLowerCase()];
    if (act && actions[act]) {
      e.preventDefault();
      actions[act]();
      render();
    }
  });

  window.addEventListener('resize', resizeCanvas);
  resizeCanvas();
  state = createInitialState();
  render();
  requestAnimationFrame(tick);
})();
