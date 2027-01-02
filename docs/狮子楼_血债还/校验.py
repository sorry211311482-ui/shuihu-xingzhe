#!/usr/bin/env python3
"""第二回《狮子楼 · 血债还》结构化点位对白、SRT 字幕时间轴与多路径状态机自动化校验脚本（纯 Python 3 标准库）。"""

import argparse
from collections import Counter
from copy import deepcopy
import json
from pathlib import Path
import re
from tempfile import TemporaryDirectory


HERE = Path(__file__).resolve().parent
REQUIRED_FILES = (
    "任务与剧情触发稿.md",
    "过场分镜.md",
    "临街那桌.srt",
    "破窗.srt",
    "血债还.srt",
    "点位与对白.json",
    "校验.py",
    "验证记录.md",
)
ID_TYPES = {
    "facts": "fact",
    "flags": "flag",
    "gates": "gate",
    "spots": "spot",
    "checkpoints": "checkpoint",
    "speakers": "speaker",
    "cutscenes": "cutscene",
    "rewards": "reward",
    "dialogue": "line",
    "events": "event",
    "objectives": "objective",
}
SAVED_GROUPS = ("flags", "checkpoints", "rewards")
EXPECTED_SPOT_CODES = {"SZ01", "SZ01A", "SZ01B", "SZ02", "SZ03", "SZ04", "SZ05"}
EXPECTED_CUTSCENE_DURATIONS = {
    "cutscene.window_table": ("临街那桌.srt", 30),
    "cutscene.break_window": ("破窗.srt", 15),
    "cutscene.blood_debt_paid": ("血债还.srt", 35),
}
CLEAR_REWARD = "reward.chapter2_shizilou_clear"
SRT_TS_RE = re.compile(
    r"^(\d{2}):(\d{2}):(\d{2}),(\d{3}) --> (\d{2}):(\d{2}):(\d{2}),(\d{3})$"
)
HANZI_RE = re.compile(r"[\u4e00-\u9fff]")


def check(condition, message):
    if not condition:
        raise ValueError(message)


def unique_keys(pairs):
    obj = {}
    for key, value in pairs:
        check(key not in obj, f"重复 JSON 键 {key}")
        obj[key] = value
    return obj


def read_json(path):
    return json.loads(path.read_text(encoding="utf-8"), object_pairs_hook=unique_keys)


def refs(values, allowed, label):
    check(
        isinstance(values, list) and all(isinstance(v, str) for v in values),
        f"{label} 应为字符串 ID 列表",
    )
    check(len(values) == len(set(values)), f"{label} 内存在重复引用")
    for value in values:
        check(value in allowed, f"{label} 引用了未声明或类型不符的 ID: {value}")


def parse_timestamp_ms(hh, mm, ss, mmm, label):
    h, m, s, ms = int(hh), int(mm), int(ss), int(mmm)
    check(m < 60 and s < 60 and ms < 1000, f"{label} 时间戳分秒越界")
    return ((h * 3600) + (m * 60) + s) * 1000 + ms


def parse_and_validate_srt(raw_text, max_duration_sec, allowed_speaker_names, label, storyboard_text=None):
    check(raw_text.strip(), f"{label} 内容为空")
    normalized = raw_text.replace("\r\n", "\n").strip("\n")
    blocks = re.split(r"\n{2,}", normalized)
    entries = []
    prev_end_ms = 0
    max_duration_ms = max_duration_sec * 1000

    for expected_index, block in enumerate(blocks, start=1):
        lines = block.split("\n")
        check(len(lines) >= 3, f"{label} 第 {expected_index} 条块结构不完整")
        idx_str = lines[0].strip()
        check(re.fullmatch(r"[1-9][0-9]*", idx_str), f"{label} 序号格式非法: {idx_str}")
        idx = int(idx_str)
        check(idx == expected_index, f"{label} 序号不连续: 期望 {expected_index}，实际 {idx}")

        match = SRT_TS_RE.fullmatch(lines[1].strip())
        check(match is not None, f"{label} 第 {idx} 条时间戳格式非法: {lines[1]}")
        start_ms = parse_timestamp_ms(*match.groups()[:4], f"{label}#{idx}.start")
        end_ms = parse_timestamp_ms(*match.groups()[4:], f"{label}#{idx}.end")
        check(0 <= start_ms < end_ms, f"{label} 第 {idx} 条时间戳倒挂或零时长 ({start_ms} >= {end_ms})")
        check(
            start_ms >= prev_end_ms,
            f"{label} 第 {idx} 条与上一条字幕时间重叠 ({start_ms} < {prev_end_ms})",
        )
        check(
            end_ms <= max_duration_ms,
            f"{label} 第 {idx} 条末时间戳超出过场总时长 {max_duration_sec}s ({end_ms} > {max_duration_ms})",
        )

        content_lines = [ln.strip() for ln in lines[2:]]
        check(all(content_lines), f"{label} 第 {idx} 条包含空字幕行")
        joined = " ".join(content_lines)
        check("：" in joined, f"{label} 第 {idx} 条缺少『说话人：台词』分隔符")
        speaker_name, utterance = joined.split("：", 1)
        check(
            speaker_name in allowed_speaker_names,
            f"{label} 第 {idx} 条说话人未在 speakers 中声明: {speaker_name}",
        )
        check(utterance.strip(), f"{label} 第 {idx} 条台词正文为空")
        if storyboard_text is not None:
            check(
                f"「{utterance}」" in storyboard_text,
                f"{label} 第 {idx} 条台词未在过场分镜.md 中对齐出现: {utterance}",
            )

        prev_end_ms = end_ms
        entries.append(
            {
                "index": idx,
                "start_ms": start_ms,
                "end_ms": end_ms,
                "speaker": speaker_name,
                "text": utterance,
            }
        )

    check(entries, f"{label} 未解析出任何有效字幕")
    return entries


def validate_data(data, base_dir=HERE, check_files=True):
    check(data.get("schema_version") == 1, "schema_version 必须为 1")
    check(data.get("chapterId") == "chapter.2.shizilou" and data.get("chapter_number") == 2, "章节标识不符")
    check(data.get("quest_id") == "quest.shizilou_blood_debt", "quest_id 不符")
    check(isinstance(data.get("task_id"), str) and data["task_id"], "缺少 task_id")
    check("原创改编" in data.get("adaptation", ""), "缺少原创改编声明")

    seen = {data["task_id"], data["chapterId"], data["quest_id"]}
    tables = {}
    for group, prefix in ID_TYPES.items():
        check(group in data and isinstance(data[group], list) and data[group], f"缺少分组列表 {group}")
        tables[group] = {}
        for item in data[group]:
            key = item["id"]
            check(
                isinstance(key, str) and key.startswith(prefix + ".") and len(key) > len(prefix) + 1,
                f"ID 前缀类型不符: {key} (期望 {prefix}.*)",
            )
            check(key not in seen, f"重复 ID: {key}")
            seen.add(key)
            tables[group][key] = item

    # 核对前置契约（主线 reward.lion_tower_lead 与 preview_default 独立试玩）
    prereq = data.get("prerequisites", {})
    mainline_pre = prereq.get("mainline", {})
    preview_pre = prereq.get("preview_default", {})
    check(mainline_pre.get("upstream_reward") == "reward.lion_tower_lead", "主线前置未绑定 reward.lion_tower_lead")
    refs([mainline_pre.get("mapped_fact", "")], tables["facts"], "prerequisites.mainline.mapped_fact")
    refs([mainline_pre.get("optional_cake_flag", "")], tables["facts"], "prerequisites.mainline.optional_cake_flag")
    check(preview_pre.get("mode_id") == "preview_default", "独立试玩前置未声明 preview_default")
    refs([preview_pre.get("mapped_fact", "")], tables["facts"], "prerequisites.preview_default.mapped_fact")
    loadout = preview_pre.get("default_loadout", {})
    check(
        loadout.get("armor") == "旧护腕"
        and set(loadout.get("weapons", [])) == {"短刀", "拳脚"}
        and loadout.get("gourd_capacity", 0) >= 4
        and "wusong_iron_elbow_counter" in loadout.get("unlocked_moves", []),
        "preview_default 默认配装未配齐护腕、短刀、拳脚、酒葫芦与铁肘反击",
    )

    # 核对点位与检查点
    spot_codes = {item["code"] for item in tables["spots"].values()}
    check(spot_codes == EXPECTED_SPOT_CODES, f"点位编码集合不符: {spot_codes}")
    check(
        set(tables["checkpoints"]) == {"checkpoint.shizilou_2f", "checkpoint.shizilou_street"},
        "检查点必须包含 checkpoint.shizilou_2f 与 checkpoint.shizilou_street",
    )
    for cp in tables["checkpoints"].values():
        refs([cp["spot"]], tables["spots"], f"{cp['id']}.spot")
        refs(cp.get("reset_transient_flags", []), tables["flags"], f"{cp['id']}.reset_transient_flags")

    # 核对条件引用（requires / requires_any / unless）
    leaf_ids = set().union(*(tables[g].keys() for g in ("facts", *SAVED_GROUPS)))
    for group in ("gates", "events", "objectives"):
        allowed = leaf_ids if group == "gates" else (leaf_ids | tables["gates"].keys())
        for item in tables[group].values():
            key = item["id"]
            req = item.get("requires", [])
            req_any = item.get("requires_any", [])
            unl = item.get("unless", [])
            refs(req, allowed, f"{key}.requires")
            refs(req_any, allowed, f"{key}.requires_any")
            refs(unl, allowed, f"{key}.unless")
            check(bool(req or req_any), f"{key} 至少需要 requires 或 requires_any 条件")
            check(not (set(req) & set(unl)), f"{key} requires 与 unless 自相矛盾")
            check(not (set(req_any) & set(unl)), f"{key} requires_any 与 unless 自相矛盾")

    # 核对场上动态字幕规范（<= 18 字，1.8s–3.6s）
    subtitle = data.get("subtitle", {})
    check(
        subtitle.get("max_lines") == 1
        and subtitle.get("max_text_chars") == 18
        and subtitle.get("min_duration_ms") == 1800
        and subtitle.get("max_duration_ms") == 3600
        and subtitle.get("blocks_input") is False
        and subtitle.get("suppress_during_danger_or_finisher") is True
        and subtitle.get("cutscene") is False,
        "场上动态字幕全局规格不符",
    )
    priority_ranks = subtitle.get("priority_ranks", {})
    check(
        set(priority_ranks) == {"ambient", "narrative", "combat_cue", "cutscene"},
        "缺少完整的四级字幕打断优先级定义",
    )

    for line in tables["dialogue"].values():
        lid, text, duration = line["id"], line["text"], line["duration_ms"]
        refs([line["speaker"]], tables["speakers"], f"{lid}.speaker")
        check(
            isinstance(text, str) and text.strip() == text and "\n" not in text and "\r" not in text,
            f"{lid} 字幕不可为空、首尾带空白或跨行",
        )
        hanzi_count = len(HANZI_RE.findall(text))
        check(
            0 < hanzi_count <= subtitle["max_text_chars"] and len(text) <= subtitle["max_text_chars"],
            f"{lid} 字幕超过 {subtitle['max_text_chars']} 字上限 (总长={len(text)}, 汉字={hanzi_count}): {text}",
        )
        check(
            type(duration) is int and subtitle["min_duration_ms"] <= duration <= subtitle["max_duration_ms"],
            f"{lid} 字幕时长超出 [{subtitle['min_duration_ms']}, {subtitle['max_duration_ms']}] ms: {duration}",
        )

    # 核对三段过场引用元数据
    check(set(tables["cutscenes"]) == set(EXPECTED_CUTSCENE_DURATIONS), "三段实时过场 ID 集合不符")
    referenced_spots = set()
    for cid, cut in tables["cutscenes"].items():
        expected_srt, expected_sec = EXPECTED_CUTSCENE_DURATIONS[cid]
        check(cut["srt_file"] == expected_srt and cut["duration_sec"] == expected_sec, f"{cid} SRT 或时长元数据不符")
        check(cut["fps"] == 24, f"{cid} 帧率应为 24fps")
        refs([cut["trigger_spot"]], tables["spots"], f"{cid}.trigger_spot")
        refs([cut["end_spot"]], tables["spots"], f"{cid}.end_spot")
        referenced_spots.update((cut["trigger_spot"], cut["end_spot"]))
        if cut["writes_checkpoint"] is not None:
            refs([cut["writes_checkpoint"]], tables["checkpoints"], f"{cid}.writes_checkpoint")
        check(
            cut.get("end_state", {}).get("debounce_release_required") is True,
            f"{cid} 必须开启松键防抖要求",
        )
        if check_files:
            check((base_dir / cut["srt_file"]).is_file(), f"{cid} 指向的字幕文件不存在: {cut['srt_file']}")
            check((base_dir / cut["storyboard_doc"]).is_file(), f"{cid} 指向的分镜文档不存在: {cut['storyboard_doc']}")

    # 核对事件、点位、过场、台词与效果写入闭环
    used_lines = set()
    written_effects = Counter()
    valid_triggers = {
        "enter",
        "interact",
        "climb_mid",
        "cutscene",
        "combat_start",
        "combat_retry",
        "combat_signal",
        "finisher",
    }
    for event in tables["events"].values():
        eid, spot, trigger, priority = event["id"], event["spot"], event["trigger"], event.get("priority")
        refs([spot], tables["spots"], f"{eid}.spot")
        referenced_spots.add(spot)
        check(trigger in valid_triggers, f"{eid} 触发类型非法: {trigger}")
        check(priority in priority_ranks, f"{eid} 打断优先级非法: {priority}")
        refs(event["lines"], tables["dialogue"], f"{eid}.lines")
        used_lines.update(event["lines"])

        if trigger == "cutscene":
            check("cutscene" in event, f"{eid} 为过场事件但缺少 cutscene 引用")
            refs([event["cutscene"]], tables["cutscenes"], f"{eid}.cutscene")
            cut_meta = tables["cutscenes"][event["cutscene"]]
            check(spot == cut_meta["trigger_spot"], f"{eid} 触发点位与 {event['cutscene']}.trigger_spot 不一致")
            check(priority == "cutscene" and not event["lines"], f"{eid} 过场事件不应混排场上短句")
        else:
            check("cutscene" not in event, f"{eid} 非过场事件不应携带 cutscene 字段")
            check(priority != "cutscene", f"{eid} 非过场事件不应使用 cutscene 优先级")
            if trigger != "finisher":
                check(bool(event["lines"]), f"{eid} 非处决场上事件缺少字幕")

        if trigger in {"interact", "finisher"}:
            check(isinstance(event.get("prompt"), str) and event["prompt"].strip(), f"{eid} 缺少交互提示词")
        if trigger == "combat_signal":
            check(isinstance(event.get("signal"), str) and event["signal"].strip(), f"{eid} 缺少战斗信号标识")

        effects = event.get("effects", {})
        check(set(effects) <= set(SAVED_GROUPS), f"{eid} 包含未知 effects 分组: {set(effects)}")
        for group, values in effects.items():
            refs(values, tables[group], f"{eid}.effects.{group}")
            written_effects.update(values)

    check(used_lines == set(tables["dialogue"]), "存在未被任何事件引用的孤立场上字幕")
    check(referenced_spots == set(tables["spots"]), "存在未被事件或过场引用的孤立点位")
    expected_written = set().union(*(tables[g].keys() for g in SAVED_GROUPS))
    check(set(written_effects) == expected_written, f"存在无写入来源的状态 ID: {expected_written - set(written_effects)}")

    # 核对奖励与第三回交接元数据
    clear_item = tables["rewards"][CLEAR_REWARD]
    check(
        clear_item["chapter_completed"] == 2
        and clear_item["unlock_move_proposal"] == "wusong_blade_reversal"
        and clear_item["next_chapter_id"] == "chapter.3.kuaihuolin",
        "通关交接奖励元数据与第二回/第三回契约不一致",
    )

    return tables, len(seen)


def validate_all_srts_and_docs(tables, base_dir=HERE):
    for filename in REQUIRED_FILES:
        check((base_dir / filename).is_file(), f"缺少必需交付文件: {filename}")
    quest_doc = (base_dir / "任务与剧情触发稿.md").read_text(encoding="utf-8")
    storyboard_doc = (base_dir / "过场分镜.md").read_text(encoding="utf-8")
    for code in EXPECTED_SPOT_CODES & {"SZ01", "SZ02", "SZ03", "SZ04", "SZ05"}:
        check(code in quest_doc, f"任务与剧情触发稿.md 缺少关卡节点 {code}")
    for token in ("reward.lion_tower_lead", "checkpoint.shizilou_2f", "checkpoint.shizilou_street", "wusong_blade_reversal"):
        check(token in quest_doc, f"任务与剧情触发稿.md 缺少关键契约标识 {token}")

    allowed_speakers = {s["name"] for s in tables["speakers"].values()}
    srt_stats = {}
    for cid, cut in tables["cutscenes"].items():
        title = cut["title"]
        duration_sec = cut["duration_sec"]
        srt_name = cut["srt_file"]
        check(title in storyboard_doc and f"{duration_sec} 秒" in storyboard_doc and srt_name in storyboard_doc,
              f"过场分镜.md 未完整记载 {title} ({duration_sec} 秒 / {srt_name})")
        raw_srt = (base_dir / srt_name).read_text(encoding="utf-8")
        entries = parse_and_validate_srt(
            raw_srt,
            max_duration_sec=duration_sec,
            allowed_speaker_names=allowed_speakers,
            label=srt_name,
            storyboard_text=storyboard_doc,
        )
        srt_stats[srt_name] = (len(entries), entries[-1]["end_ms"], duration_sec * 1000)
    return srt_stats


class ShizilouSession:
    """模拟狮子楼关卡运行时状态机：点位流转、字幕优先级、危招静默、过场完播/跳过、松键防抖、A/B检查点与存档隔离。"""

    def __init__(self, data, tables, facts, progress=None):
        self.data = data
        self.tables = tables
        self.priority_ranks = data["subtitle"]["priority_ranks"]
        self.facts = {k: bool(facts.get(k, False)) for k in tables["facts"]}
        self.progress = {k: set((progress or {}).get(k, [])) for k in SAVED_GROUPS}
        self.spot = None
        self.floor_layer = "1F_street"
        self.upper_floor_locked = False
        self.hero_weapon = "sheathed"
        self.boss_weapon = "unarmed"
        self.main_table = "intact"
        self.window_frame = "open_intact"
        self.cangue_locked = False
        self.await_input_release = False
        self.danger_or_finisher_active = False
        self.queue = []
        self.queue_priority = 0
        self.remaining_ms = 0

        if self.facts["fact.preview_default"]:
            self.loadout = deepcopy(data["prerequisites"]["preview_default"]["default_loadout"])
        else:
            self.loadout = {
                "armor": "旧护腕",
                "weapons": ["短刀", "拳脚"],
                "gourd_capacity": 5,
                "gourd_heal_per_sip": 40,
                "unlocked_moves": ["wusong_iron_elbow_counter"],
            }

    @property
    def isolates_formal_save(self):
        return self.facts["fact.preview_default"] or self.facts["fact.practice_replay"]

    @property
    def visible(self):
        return self.queue[0] if self.queue else None

    def true(self, key):
        prefix = key.split(".", 1)[0]
        if prefix == "gate":
            return self.allowed(self.tables["gates"][key])
        if prefix == "fact":
            return self.facts[key]
        return any(key in self.progress[group] for group in SAVED_GROUPS)

    def allowed(self, record):
        req = record.get("requires", [])
        req_any = record.get("requires_any", [])
        unl = record.get("unless", [])
        if req and not all(self.true(k) for k in req):
            return False
        if req_any and not any(self.true(k) for k in req_any):
            return False
        if any(self.true(k) for k in unl):
            return False
        return True

    def objective(self):
        return next((item["id"] for item in self.tables["objectives"].values() if self.allowed(item)), None)

    def clear_subtitles(self):
        self.queue = []
        self.queue_priority = 0
        self.remaining_ms = 0

    def set_danger_window(self, active):
        self.danger_or_finisher_active = bool(active)
        if self.danger_or_finisher_active:
            self.clear_subtitles()

    def enqueue_lines(self, lines, priority_name):
        if not lines or self.danger_or_finisher_active:
            return False
        rank = self.priority_ranks[priority_name]
        if self.queue and rank < self.queue_priority:
            return False
        self.queue = list(lines)
        self.queue_priority = rank
        self.remaining_ms = self.tables["dialogue"][self.queue[0]]["duration_ms"]
        return True

    def elapse(self, ms):
        while self.queue and ms >= self.remaining_ms:
            ms -= self.remaining_ms
            nxt = self.queue[1:]
            if nxt:
                self.queue = nxt
                self.remaining_ms = self.tables["dialogue"][self.queue[0]]["duration_ms"]
            else:
                self.clear_subtitles()
        if self.queue:
            self.remaining_ms -= ms

    def release_keys(self):
        self.await_input_release = False

    def _apply_effects(self, event):
        effects = event.get("effects", {})
        new_ids = {group: set(effects.get(group, [])) - self.progress[group] for group in SAVED_GROUPS}
        for group, values in new_ids.items():
            self.progress[group].update(values)
        return new_ids

    def _commit_cutscene_end_state(self, cutscene):
        end_state = cutscene["end_state"]
        self.spot = cutscene["end_spot"]
        self.floor_layer = end_state["floor_layer"]
        if end_state.get("upper_floor_collision") == "sealed":
            self.upper_floor_locked = True
        if "hero_weapon" in end_state:
            self.hero_weapon = end_state["hero_weapon"]
        if "boss_weapon" in end_state:
            self.boss_weapon = end_state["boss_weapon"]
        if "main_table" in end_state:
            self.main_table = end_state["main_table"]
        if "window_frame" in end_state:
            self.window_frame = end_state["window_frame"]
        if end_state.get("cangue_state") == "locked_on_wrists":
            self.cangue_locked = True

    def fire(self, event_id, trigger, signal=None, skip_at_sec=None):
        if self.await_input_release and trigger in {"interact", "combat_signal", "finisher"}:
            return None
        event = self.tables["events"][event_id]
        if event["spot"] != self.spot or event["trigger"] != trigger or not self.allowed(event):
            return None
        if trigger == "combat_signal" and event.get("signal") != signal:
            return None

        if trigger == "cutscene":
            cut = self.tables["cutscenes"][event["cutscene"]]
            if skip_at_sec is not None:
                check(0 <= skip_at_sec < cut["duration_sec"], "跳过秒数必须在过场时长范围内")
            self.clear_subtitles()
            new_ids = self._apply_effects(event)
            self._commit_cutscene_end_state(cut)
            # 跳过或按键驻留时启动松键防抖
            self.await_input_release = skip_at_sec is not None
            return new_ids

        new_ids = self._apply_effects(event)
        self.enqueue_lines(event["lines"], event["priority"])
        return new_ids

    def visit(self, spot_id):
        if spot_id is not None and self.upper_floor_locked:
            target_floor = self.tables["spots"][spot_id]["floor"]
            if target_floor.startswith("2F"):
                return False
        if self.spot == spot_id:
            return True
        self.spot = spot_id
        self.clear_subtitles()
        if spot_id is not None:
            self.floor_layer = self.tables["spots"][spot_id]["floor"]
            for event in self.tables["events"].values():
                if event["spot"] == spot_id and event["trigger"] == "enter":
                    self.fire(event["id"], "enter")
        return True

    def retry_latest_checkpoint(self):
        self.clear_subtitles()
        self.danger_or_finisher_active = False
        if "checkpoint.shizilou_street" in self.progress["checkpoints"]:
            cp = self.tables["checkpoints"]["checkpoint.shizilou_street"]
            self.upper_floor_locked = True
            self.hero_weapon = "short_blade_drawn"
            self.boss_weapon = "twin_blades_true_stance"
            self.window_frame = "shattered"
            self.main_table = "overturned"
        elif "checkpoint.shizilou_2f" in self.progress["checkpoints"]:
            cp = self.tables["checkpoints"]["checkpoint.shizilou_2f"]
            self.upper_floor_locked = False
            self.hero_weapon = "short_blade_drawn"
            self.boss_weapon = "twin_blades_drawn"
            self.main_table = "overturned"
        else:
            raise ValueError("尚未到达任何检查点，无法执行检查点重试")

        for transient_flag in cp["reset_transient_flags"]:
            self.progress["flags"].discard(transient_flag)
        self.spot = cp["spot"]
        self.floor_layer = cp["floor_layer"]
        if cp["id"] == "checkpoint.shizilou_street":
            self.fire("event.sz04_p2_retry_bark", "combat_retry")
        else:
            self.fire("event.sz03_p1_start", "combat_start")
        return cp["id"]

    def snapshot_state(self):
        return {
            "spot": self.spot,
            "floor_layer": self.floor_layer,
            "upper_floor_locked": self.upper_floor_locked,
            "hero_weapon": self.hero_weapon,
            "boss_weapon": self.boss_weapon,
            "main_table": self.main_table,
            "window_frame": self.window_frame,
            "cangue_locked": self.cangue_locked,
            "flags": sorted(self.progress["flags"]),
            "checkpoints": sorted(self.progress["checkpoints"]),
            "rewards": sorted(self.progress["rewards"]),
        }

    def save_formal_mainline(self, path):
        if self.isolates_formal_save:
            return False
        payload = {
            "quest_id": self.data["quest_id"],
            "chapterId": self.data["chapterId"],
            "facts": self.facts,
            "flags": sorted(self.progress["flags"]),
            "checkpoints": sorted(self.progress["checkpoints"]),
            "rewards": sorted(self.progress["rewards"]),
        }
        path.write_text(json.dumps(payload, ensure_ascii=False, indent=2), encoding="utf-8")
        return True

    @classmethod
    def load_formal_mainline(cls, data, tables, path):
        payload = read_json(path)
        check(payload["quest_id"] == data["quest_id"], "存档 quest_id 不匹配")
        for group in SAVED_GROUPS:
            refs(payload[group], tables[group], f"存档.{group}")
        session = cls(data, tables, payload["facts"], payload)
        if "flag.cutscene_ending_done" in session.progress["flags"]:
            session._commit_cutscene_end_state(tables["cutscenes"]["cutscene.blood_debt_paid"])
        elif "checkpoint.shizilou_street" in session.progress["checkpoints"]:
            session._commit_cutscene_end_state(tables["cutscenes"]["cutscene.break_window"])
        elif "checkpoint.shizilou_2f" in session.progress["checkpoints"]:
            session._commit_cutscene_end_state(tables["cutscenes"]["cutscene.window_table"])
        return session


def check_entry_gates(data, tables):
    blocked = ShizilouSession(data, tables, {})
    blocked.visit("spot.SZ01_crossroad")
    check(not blocked.true("flag.shizilou_entered") and blocked.objective() is None,
          "缺少 reward.lion_tower_lead 且非 preview_default 时仍错误放行入关")


def check_path_1_mainline_delivered(data, tables):
    """路径 ①：主线已送饼 + 街口补鞋匠/郓哥可选交互 → 登楼 → 一阶段 → 破窗 → 二阶段(含危招静默) → 通关。"""
    s = ShizilouSession(data, tables, {"fact.lion_tower_lead": True, "fact.cake_delivered": True})
    s.visit("spot.SZ01_crossroad")
    check(s.visible == "line.sz01_enter_mainline" and s.objective() == "objective.sz01_go_to_tower", "SZ01 主线入场异常")

    # 东头补鞋摊主动招呼 + 离区清空 + 回区交互
    s.visit("spot.SZ01A_shoemaker")
    check(s.visible == "line.sz01_shoe_hail", "已送饼线补鞋匠未主动招呼")
    s.visit("spot.SZ01_crossroad")
    check(s.visible is None and not s.true("flag.heard_shoemaker_tip"), "离区未清字幕或误记鞋匠提醒")
    s.visit("spot.SZ01A_shoemaker")
    res = s.fire("event.sz01a_ask_shoe", "interact")
    check(res is not None and res["flags"] == {"flag.heard_shoemaker_tip"}, "补鞋匠后梯门栓交互失败")

    # 街角问郓哥
    s.visit("spot.SZ01B_yunge_corner")
    res = s.fire("event.sz01b_ask_yun", "interact")
    check(res is not None and res["flags"] == {"flag.asked_yunge_window"}, "街角郓哥指认席位失败")

    # SZ02 一楼堂口酒保退让 + 登楼旁听（含多句按时长自动递进） + 越过二楼门槛即时收声播片一
    s.visit("spot.SZ02_lobby_stairs")
    check(s.visible == "line.sz02_waiter_step_back" and s.objective() == "objective.sz02_climb_stairs", "酒保退让未触发")
    s.fire("event.sz02_stairs_overhear", "climb_mid")
    check(s.visible == "line.sz02_stairs_ximen_laugh" and len(s.queue) == 2, "登楼旁听未入队")
    s.elapse(tables["dialogue"]["line.sz02_stairs_ximen_laugh"]["duration_ms"])
    check(s.visible == "line.sz02_stairs_ximen_toast", "登楼旁听未按时长推进至第二句")
    res = s.fire("event.sz02_trigger_cutscene_table", "cutscene")
    check(
        res is not None
        and res["checkpoints"] == {"checkpoint.shizilou_2f"}
        and s.spot == "spot.SZ03_2f_window_table"
        and s.visible is None
        and s.objective() == "objective.sz03_2f_duel",
        "片一《临街那桌》完播落点或检查点 A 写入异常",
    )

    # SZ03 二楼一阶段：环境短句被高优 combat_cue 抢占
    s.fire("event.sz03_p1_start", "combat_start")
    s.fire("event.sz03_smash_screen", "combat_signal", signal="prop_screen_smashed")
    check(s.visible == "line.sz03_p1_open", "低优先级环境短句不应打断正在播放的高优先级战斗短句")
    s.elapse(5000)
    s.fire("event.sz03_parry_elbow", "combat_signal", signal="parry_iron_elbow")
    check(s.visible == "line.sz03_elbow_counter", "铁肘反击短句未触发")
    s.fire("event.sz03_hidden_dart", "combat_signal", signal="evade_or_deflect_dart")
    check(s.true("flag.p1_hidden_dart_warned"), "暗器反馈旗标未写入")

    # 触发片二《破窗》落街
    res = s.fire("event.sz03_p1_break_threshold", "cutscene")
    check(
        res is not None
        and res["checkpoints"] == {"checkpoint.shizilou_street"}
        and s.spot == "spot.SZ04_street_arena"
        and s.upper_floor_locked is True
        and not s.visit("spot.SZ03_2f_window_table")
        and s.objective() == "objective.sz04_street_duel",
        "片二《破窗》完播后检查点 B 或二楼碰撞封锁异常",
    )

    # SZ04 街面二阶段：验证危招/处决窗口静默规则
    s.fire("event.sz04_p2_start", "combat_start")
    check(s.visible == "line.sz04_crowd_gasp", "街面开战短句未触发")
    s.set_danger_window(True)
    check(s.visible is None, "进入危招/破防窗口未即时消隐场上字幕")
    s.fire("event.sz04_dart_volley", "combat_signal", signal="ximen_dart_volley")
    check(s.visible is None, "危招读招期间不应弹出遮挡视线的字幕")
    s.set_danger_window(False)

    # 玩家亲手处决 → 片三《血债还》完播收章
    fin = s.fire("event.sz04_finisher_confirm", "finisher")
    check(fin is not None and fin["flags"] == {"flag.p2_finisher_confirmed"}, "终局破防处决确认失败")
    end = s.fire("event.sz05_cangue_handoff", "cutscene")
    check(
        end is not None
        and end["rewards"] == {CLEAR_REWARD}
        and s.spot == "spot.SZ05_street_cangue"
        and s.cangue_locked is True
        and s.hero_weapon == "sheathed_sealed"
        and s.objective() == "objective.chapter2_complete",
        "片三《血债还》通关交接或领枷终态异常",
    )
    print("[通过] 路径①：主线已送饼 + 补鞋匠/郓哥街角回响 → 登楼 → P1 刀拳/铁肘 → 破窗 → P2 危招静默/处决 → 领枷通关")
    return s


def check_path_2_rush_and_ab_retries(data, tables):
    """路径 ②：主线未送饼直冲 → 检查点 A 战败重试 → 检查点 B 战败重试 → 通关。"""
    s = ShizilouSession(data, tables, {"fact.lion_tower_lead": True, "fact.cake_delivered": False})
    s.visit("spot.SZ01_crossroad")
    s.visit("spot.SZ01A_shoemaker")
    check(s.visible is None and s.fire("event.sz01a_ask_shoe", "interact") is None, "未送饼线不应触发补鞋匠招呼或后梯提醒")

    # 略过郓哥直冲堂口与二楼
    s.visit("spot.SZ02_lobby_stairs")
    s.fire("event.sz02_trigger_cutscene_table", "cutscene")
    s.fire("event.sz03_p1_start", "combat_start")
    s.fire("event.sz03_parry_elbow", "combat_signal", signal="parry_iron_elbow")
    check(s.true("flag.p1_parry_elbow_landed"), "P1 铁肘旗标未记录")

    # 一阶段落败：检查点 A 重试（免爬楼、免重播片一，重置本阶段临时短句旗标）
    cp_a = s.retry_latest_checkpoint()
    check(
        cp_a == "checkpoint.shizilou_2f"
        and s.spot == "spot.SZ03_2f_window_table"
        and s.true("flag.cutscene_table_done")
        and not s.true("flag.p1_parry_elbow_landed")
        and s.main_table == "overturned",
        "检查点 A 重试未能直接恢复二楼开战态或未重置临时战斗短句",
    )
    check(s.fire("event.sz02_trigger_cutscene_table", "cutscene") is None, "检查点 A 重试不应重播片一")

    # 推进至二阶段街面后落败：检查点 B 重试（锁定一楼街面，绝不退回二楼）
    s.fire("event.sz03_p1_break_threshold", "cutscene")
    s.fire("event.sz04_p2_start", "combat_start")
    s.fire("event.sz04_dart_volley", "combat_signal", signal="ximen_dart_volley")
    cp_b = s.retry_latest_checkpoint()
    check(
        cp_b == "checkpoint.shizilou_street"
        and s.spot == "spot.SZ04_street_arena"
        and s.upper_floor_locked is True
        and s.visible == "line.sz04_p2_retry"
        and not s.true("flag.p2_dart_volley_warned")
        and not s.visit("spot.SZ03_2f_window_table"),
        "检查点 B 重试异常回退二楼或未播放街面再战短句",
    )

    s.fire("event.sz04_finisher_confirm", "finisher")
    end = s.fire("event.sz05_cangue_handoff", "cutscene")
    check(end is not None and end["rewards"] == {CLEAR_REWARD} and s.objective() == "objective.chapter2_complete",
          "A/B 双检查点重试后通关结算异常")
    print("[通过] 路径②：主线未送饼直冲 → 检查点 A 二楼直开重试 → 检查点 B 街面封楼重试 → 处决通关")


def check_path_3_preview_default_isolation(data, tables):
    """路径 ③：独立试玩预览入口（preview_default）直达通关，且不污染正式主线存档。"""
    with TemporaryDirectory(prefix="shizilou-preview-") as tmp:
        formal_save = Path(tmp) / "mainline-shizilou-v1.json"
        s = ShizilouSession(data, tables, {"fact.preview_default": True})
        check(
            s.isolates_formal_save
            and s.loadout["armor"] == "旧护腕"
            and "wusong_iron_elbow_counter" in s.loadout["unlocked_moves"],
            "preview_default 未隔离存档或未配齐默认装备与铁肘反击",
        )
        s.visit("spot.SZ01_crossroad")
        check(s.visible == "line.sz01_enter_preview", "独立预览入场短句不符")
        s.visit("spot.SZ02_lobby_stairs")
        s.fire("event.sz02_trigger_cutscene_table", "cutscene")
        s.fire("event.sz03_p1_break_threshold", "cutscene")
        s.fire("event.sz04_finisher_confirm", "finisher")
        s.fire("event.sz05_cangue_handoff", "cutscene")
        check(s.objective() == "objective.chapter2_complete", "独立预览未能完整打通至收章")
        check(s.save_formal_mainline(formal_save) is False and not formal_save.exists(),
              "preview_default 错误写入了正式主线存档文件")
    print("[通过] 路径③：独立试玩 preview_default 默认配装直达通关，正式主线存档零写入污染")


def check_path_4_cutscene_skip_debounce_and_dedup(data, tables):
    """路径 ④：三段过场任意秒跳过终态一致性、松键防抖拦截与重复通关/重练防重复发奖去重。"""
    # 自然完播基准会话
    full = ShizilouSession(data, tables, {"fact.lion_tower_lead": True})
    full.visit("spot.SZ01_crossroad")
    full.visit("spot.SZ02_lobby_stairs")
    full.fire("event.sz02_trigger_cutscene_table", "cutscene", skip_at_sec=None)
    snap_a_full = full.snapshot_state()
    full.fire("event.sz03_p1_break_threshold", "cutscene", skip_at_sec=None)
    snap_b_full = full.snapshot_state()
    full.fire("event.sz04_finisher_confirm", "finisher")
    full.fire("event.sz05_cangue_handoff", "cutscene", skip_at_sec=None)
    snap_end_full = full.snapshot_state()

    # 分别在道具/楼层切换关键帧前后（片一 2s/22s、片二 6s 半空帧、片三 26s 卸牌帧）按 Enter/Start 跳过
    for skip_1, skip_2, skip_3 in ((2, 6, 3), (22, 9, 26), (28, 14, 33)):
        skipped = ShizilouSession(data, tables, {"fact.lion_tower_lead": True})
        skipped.visit("spot.SZ01_crossroad")
        skipped.visit("spot.SZ02_lobby_stairs")
        skipped.fire("event.sz02_trigger_cutscene_table", "cutscene", skip_at_sec=skip_1)
        check(skipped.await_input_release is True, "跳过片一后未置位松键防抖")
        check(
            skipped.fire("event.sz03_parry_elbow", "combat_signal", signal="parry_iron_elbow") is None,
            "未松开跳过键前不应响应首帧战斗输入",
        )
        check(skipped.snapshot_state() == snap_a_full, f"片一在第 {skip_1}s 跳过终态与自然完播不一致")
        skipped.release_keys()

        skipped.fire("event.sz03_p1_break_threshold", "cutscene", skip_at_sec=skip_2)
        check(skipped.await_input_release is True, "跳过片二后未置位松键防抖")
        check(skipped.snapshot_state() == snap_b_full, f"片二在第 {skip_2}s 跳过终态(含一楼碰撞层切换)与完播不一致")
        check(
            skipped.fire("event.sz04_finisher_confirm", "finisher") is None,
            "跳过片二尚未松键时不应误触发处决输入",
        )
        skipped.release_keys()

        skipped.fire("event.sz04_finisher_confirm", "finisher")
        skipped.fire("event.sz05_cangue_handoff", "cutscene", skip_at_sec=skip_3)
        check(skipped.snapshot_state() == snap_end_full, f"片三在第 {skip_3}s 跳过终态与自然完播不一致")
        skipped.release_keys()

    # 正式档存盘、读档免重播与重复通关/重练去重
    with TemporaryDirectory(prefix="shizilou-dedup-") as tmp:
        save_path = Path(tmp) / "mainline-shizilou-v1.json"
        check(full.save_formal_mainline(save_path) is True and save_path.is_file(), "正式主线通关档写入失败")
        saved_bytes_before = save_path.read_bytes()

        reloaded = ShizilouSession.load_formal_mainline(data, tables, save_path)
        check(
            reloaded.objective() == "objective.chapter2_complete"
            and reloaded.progress["rewards"] == {CLEAR_REWARD}
            and reloaded.fire("event.sz05_cangue_handoff", "cutscene") is None,
            "通关档重读后丢失收章状态或重复触发片三领奖",
        )

        # 用已含奖励进度模拟二次结算事件触发去重，以及重练模式不覆盖正式主线档
        already_rewarded = ShizilouSession(
            data,
            tables,
            {"fact.lion_tower_lead": True, "fact.practice_replay": True},
            progress={"rewards": [CLEAR_REWARD]},
        )
        already_rewarded.visit("spot.SZ01_crossroad")
        already_rewarded.visit("spot.SZ02_lobby_stairs")
        already_rewarded.fire("event.sz02_trigger_cutscene_table", "cutscene", skip_at_sec=5)
        already_rewarded.release_keys()
        already_rewarded.fire("event.sz03_p1_break_threshold", "cutscene", skip_at_sec=5)
        already_rewarded.release_keys()
        already_rewarded.fire("event.sz04_finisher_confirm", "finisher")
        repeat_res = already_rewarded.fire("event.sz05_cangue_handoff", "cutscene", skip_at_sec=10)
        check(repeat_res is not None and repeat_res["rewards"] == set(), "重复通关未对章节通关奖励去重")
        check(
            already_rewarded.save_formal_mainline(save_path) is False
            and save_path.read_bytes() == saved_bytes_before,
            "重练模式覆盖了正式主线存档",
        )

    print("[通过] 路径④：三段过场前/中/后跳过 100% 终态收敛、双键松键防抖、正式档读档免重播及重复通关零重复发奖")


def check_negative_regressions(data, tables):
    """向内存副本注入重复 ID、悬空引用、超长/超时字幕与异常 .srt 时间戳进行反向回归拦截测试。"""
    dup_id = deepcopy(data)
    dup_id["dialogue"].append(deepcopy(dup_id["dialogue"][0]))

    dangling_req = deepcopy(data)
    dangling_req["events"][0]["requires"].append("flag.non_existent")

    dangling_spot = deepcopy(data)
    dangling_spot["events"][0]["spot"] = "spot.SZ99_missing"

    dangling_speaker = deepcopy(data)
    dangling_speaker["dialogue"][0]["speaker"] = "speaker.ghost"

    dangling_cutscene = deepcopy(data)
    dangling_cutscene["events"][7]["cutscene"] = "cutscene.missing_clip"

    overlong_line = deepcopy(data)
    overlong_line["dialogue"][0]["text"] = "这张状纸县衙既然不肯收那我今日便在狮子楼自己讨回公道"

    bad_duration = deepcopy(data)
    bad_duration["dialogue"][0]["duration_ms"] = 4200

    json_cases = (
        (dup_id, "重复 ID"),
        (dangling_req, "未声明"),
        (dangling_spot, "未声明"),
        (dangling_speaker, "未声明"),
        (dangling_cutscene, "未声明"),
        (overlong_line, "超过 18 字上限"),
        (bad_duration, "字幕时长超出"),
    )
    for mutated, expected_msg in json_cases:
        try:
            validate_data(mutated, check_files=False)
        except ValueError as err:
            check(expected_msg in str(err), f"期望拦截『{expected_msg}』，实际报错: {err}")
        else:
            raise ValueError(f"反向校验漏放了异常 JSON 用例: {expected_msg}")

    allowed_speakers = {s["name"] for s in tables["speakers"].values()}
    srt_cases = (
        (
            "1\n00:00:05,000 --> 00:00:03,000\n武松：倒挂时间戳。\n",
            15,
            "时间戳倒挂",
        ),
        (
            "1\n00:00:01,000 --> 00:00:04,500\n西门庆：第一句。\n\n2\n00:00:04,000 --> 00:00:06,000\n武松：重叠第二句。\n",
            15,
            "时间重叠",
        ),
        (
            "1\n00:00:01,000 --> 00:00:02,500\n西门庆：第一句。\n\n3\n00:00:03,000 --> 00:00:04,500\n武松：跳号第三句。\n",
            15,
            "序号不连续",
        ),
        (
            "1\n00:00:12,000 --> 00:00:15,500\n武松：超出十五秒片长。\n",
            15,
            "超出过场总时长",
        ),
    )
    for bad_srt, max_sec, expected_msg in srt_cases:
        try:
            parse_and_validate_srt(bad_srt, max_sec, allowed_speakers, "内存负向测试.srt")
        except ValueError as err:
            check(expected_msg in str(err), f"期望拦截 SRT『{expected_msg}』，实际报错: {err}")
        else:
            raise ValueError(f"反向校验漏放了异常 SRT 用例: {expected_msg}")

    print(
        f"[通过] 负向回归：内存注入 {len(json_cases)} 类 JSON 异常与 {len(srt_cases)} 类 SRT 时间轴异常，全部精准拦截"
    )


def main():
    parser = argparse.ArgumentParser(description="校验第二回《狮子楼 · 血债还》剧本、SRT 字幕轴与点位对白数据")
    parser.parse_args()

    data = read_json(HERE / "点位与对白.json")
    tables, total_ids = validate_data(data, base_dir=HERE, check_files=True)
    print(
        f"[通过] JSON 契约：{total_ids} 个全局唯一 ID，{len(tables['spots'])} 个点位，"
        f"{len(tables['checkpoints'])} 个检查点，{len(tables['cutscenes'])} 段过场，"
        f"{len(tables['events'])} 个事件，{len(tables['dialogue'])} 条场上短句（均 <=18 字、1.8–3.6s），零悬空引用"
    )

    srt_stats = validate_all_srts_and_docs(tables, base_dir=HERE)
    srt_summary = "；".join(
        f"{name} 共 {count} 条 (末条 {last_ms / 1000:.1f}s <= {limit_ms // 1000}s)"
        for name, (count, last_ms, limit_ms) in srt_stats.items()
    )
    print(f"[通过] SRT 与分镜对齐：{srt_summary}")

    check_entry_gates(data, tables)
    check_path_1_mainline_delivered(data, tables)
    check_path_2_rush_and_ab_retries(data, tables)
    check_path_3_preview_default_isolation(data, tables)
    check_path_4_cutscene_skip_debounce_and_dedup(data, tables)
    check_negative_regressions(data, tables)
    print("[全绿] 《狮子楼 · 血债还》全部自动化校验通过。")


if __name__ == "__main__":
    try:
        main()
    except (KeyError, OSError, TypeError, ValueError) as error:
        raise SystemExit(f"[失败] {error}") from error
