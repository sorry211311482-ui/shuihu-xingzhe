/**
 * Standard W3C Gamepad API Poller for Kuaihuolin 3D Playable Demo.
 *
 * Mapping (Standard XInput / DualSense layout):
 * - X (btn 2): Light attack
 * - Y (btn 3): Heavy / Courage-switch heavy
 * - LB (btn 4): Guard / 10f Perfect Parry
 * - A (btn 0): Drunken Dodge
 * - LT (btn 6): Hold Feint Drunk
 * - RT (btn 7): Yuanyang Kick / Finisher
 * - B (btn 1): Drink from gourd
 * - RB (btn 5): Pick up / Throw stool or wine jar
 * - Left Stick (axes 0, 1): 8-way Movement
 * - Right Stick (axes 2, 3): Camera Yaw / Pitch
 * - R3 (btn 11) / Back (btn 8): Lock-On toggle
 * - Start (btn 9): Start / Restart match
 */

export class GamepadController {
  constructor() {
    this.connected = false;
    this.padName = '';
    this.prevButtons = [];
    this.prevLT = false;
    this.prevRT = false;
    this.deadzone = 0.18;

    window.addEventListener('gamepadconnected', (e) => {
      this.connected = true;
      this.padName = e.gamepad?.id || 'Standard Gamepad';
    });
    window.addEventListener('gamepaddisconnected', () => {
      const pads = navigator.getGamepads ? Array.from(navigator.getGamepads()).filter(Boolean) : [];
      this.connected = pads.length > 0;
      this.padName = pads[0]?.id || '';
    });
  }

  poll() {
    const empty = {
      active: false,
      connected: this.connected,
      moveX: 0,
      moveZ: 0,
      camDeltaYaw: 0,
      camDeltaPitch: 0,
      guardHeld: false,
      feintHeld: false,
      actions: [],
      toggleLock: false,
      startPressed: false,
    };

    if (!navigator.getGamepads) return empty;
    const pads = navigator.getGamepads();
    const gp = pads ? Array.from(pads).find((p) => p && p.connected) : null;
    if (!gp) {
      this.connected = false;
      return empty;
    }

    this.connected = true;
    this.padName = gp.id || 'Gamepad';

    const btn = (i) => Boolean(gp.buttons[i]?.pressed);
    const val = (i) => Number(gp.buttons[i]?.value || 0);
    const edge = (i) => btn(i) && !this.prevButtons[i];

    const lx = Math.abs(gp.axes[0] || 0) > this.deadzone ? gp.axes[0] : 0;
    const ly = Math.abs(gp.axes[1] || 0) > this.deadzone ? gp.axes[1] : 0;
    const rx = Math.abs(gp.axes[2] || 0) > this.deadzone ? gp.axes[2] : 0;
    const ry = Math.abs(gp.axes[3] || 0) > this.deadzone ? gp.axes[3] : 0;

    const ltNow = val(6) > 0.35 || btn(6);
    const rtNow = val(7) > 0.45 || btn(7);

    const actions = [];
    if (edge(2)) actions.push('light'); // X
    if (edge(3)) actions.push('heavy'); // Y
    if (edge(4)) actions.push('guard'); // LB
    if (edge(0)) actions.push('dodge'); // A
    if (rtNow && !this.prevRT) actions.push('yuanyang'); // RT
    if (edge(1)) actions.push('drink'); // B
    if (edge(5)) actions.push('interact'); // RB

    const toggleLock = edge(11) || edge(8);
    const startPressed = edge(9);
    const anyActive =
      actions.length > 0 ||
      toggleLock ||
      startPressed ||
      ltNow ||
      btn(4) ||
      Math.hypot(lx, ly) > 0 ||
      Math.hypot(rx, ry) > 0;

    this.prevButtons = gp.buttons.map((b) => Boolean(b?.pressed));
    this.prevLT = ltNow;
    this.prevRT = rtNow;

    return {
      active: anyActive,
      connected: true,
      moveX: lx,
      moveZ: ly,
      camDeltaYaw: -rx * 0.048,
      camDeltaPitch: ry * 0.032,
      guardHeld: btn(4),
      feintHeld: ltNow,
      actions,
      toggleLock,
      startPressed,
    };
  }
}
