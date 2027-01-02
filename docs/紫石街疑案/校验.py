#!/usr/bin/env python3
import argparse
from collections import Counter
from copy import deepcopy
from itertools import permutations
import json
from pathlib import Path
from tempfile import TemporaryDirectory
from zipfile import BadZipFile, ZipFile


HERE = Path(__file__).resolve().parent
FILES = ("任务稿.md", "对白与证据.json", "校验.py", "验证记录.md")
ID_TYPES = {
    "facts": "fact", "flags": "flag", "gates": "gate", "zones": "zone",
    "speakers": "speaker", "evidence": "evidence", "rewards": "reward",
    "dialogue": "line", "events": "event", "objectives": "objective",
}
SAVED_GROUPS = ("flags", "evidence", "rewards")
TRIP = (
    "fact.warrant_issued", "fact.highway_won", "fact.highway_exit_to_tokyo",
    "fact.tokyo_duty_complete", "fact.returned_to_yanggu",
)
WITNESSES = {
    "王婆": ("event.ask_wang",),
    "郓哥": ("event.ask_yun",),
    "何九叔": ("event.ask_he", "event.inspect_slip"),
}
PETITION_EVIDENCE = {
    "evidence.wang_saw_return", "evidence.yun_saw_ximen",
    "evidence.he_saw_funeral", "evidence.funeral_slip",
}
LEAD = "reward.lion_tower_lead"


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
    check(isinstance(values, list) and all(isinstance(value, str) for value in values), f"{label} 应为 ID 列表")
    check(len(values) == len(set(values)), f"{label} 内有重复引用")
    for value in values:
        check(value in allowed, f"{label} 引用了未声明或类型不符的 ID {value}")


def validate_data(data):
    check(data["task_id"] == "gtask_7cc10d1a44" and data["schema_version"] == 1, "任务或数据版本不符")
    check(data["quest_id"] == "quest.zishi_case" and "原创改编" in data["adaptation"], "缺少任务标记")
    seen = {data["task_id"], data["quest_id"]}
    tables = {}
    for group, prefix in ID_TYPES.items():
        tables[group] = {}
        for item in data[group]:
            key = item["id"]
            check(key.startswith(prefix + ".") and len(key) > len(prefix) + 1, f"ID 类型不符 {key}")
            check(key not in seen, f"重复 ID {key}")
            seen.add(key)
            tables[group][key] = item

    leaf_ids = set().union(*(tables[group] for group in ("facts", *SAVED_GROUPS)))
    for group in ("gates", "events", "objectives"):
        allowed = leaf_ids if group == "gates" else leaf_ids | tables["gates"].keys()
        for item in tables[group].values():
            key = item["id"]
            requires, unless = item.get("requires", []), item.get("unless", [])
            refs(requires, allowed, f"{key}.requires")
            refs(unless, allowed, f"{key}.unless")
            check(not set(requires).intersection(unless), f"{key} 条件自相矛盾")

    subtitle = data["subtitle"]
    check(subtitle == {
        "position": "lower_center_above_controls", "max_lines": 1, "max_text_chars": 18,
        "min_duration_ms": 1800, "max_duration_ms": 3200, "advance": "timer",
        "cancel_on_zone_exit": True, "blocks_input": False, "cutscene": False,
    }, "字幕规格与任务稿不一致")
    for line in data["dialogue"]:
        key, text, duration = line["id"], line["text"], line["duration_ms"]
        refs([line["speaker"]], tables["speakers"], f"{key}.speaker")
        check(0 < len(text) <= subtitle["max_text_chars"] and text.splitlines() == [text], f"{key} 字幕过长或跨行")
        check(type(duration) is int and subtitle["min_duration_ms"] <= duration <= subtitle["max_duration_ms"],
              f"{key} 字幕时长不合规")

    for evidence in data["evidence"]:
        refs([evidence["source"]], tables["speakers"], f"{evidence['id']}.source")
        check(evidence["kind"] in {"direct_observation", "hearsay", "physical"}, "证据类型无效")
        check(evidence["role"] in {"petition", "context", "optional", "handoff"}, "证据用途无效")
        check(evidence["claim"].strip() and evidence["limits"].strip(), f"{evidence['id']} 缺内容或来源边界")
        if evidence["role"] == "petition":
            check(evidence["kind"] != "hearsay", "传闻不能作为递状条件")
    petition_refs = set(tables["gates"]["gate.petition"]["requires"]) & tables["evidence"].keys()
    check(petition_refs == PETITION_EVIDENCE == {e["id"] for e in data["evidence"] if e["role"] == "petition"},
          "递状条件与三方所见、收殓签不吻合")
    for reward in data["rewards"]:
        refs([reward["source_evidence"]], tables["evidence"], f"{reward['id']}.source_evidence")
        check(reward["kind"] == "lead_handoff", "本段只配置线索交接奖励")

    assigned = Counter()
    used_lines, enter_zones = set(), set()
    for event in data["events"]:
        key, zone, trigger = event["id"], event["zone"], event["trigger"]
        refs([zone], tables["zones"], f"{key}.zone")
        refs(event["lines"], tables["dialogue"], f"{key}.lines")
        check(event["lines"], f"{key} 缺少字幕")
        used_lines.update(event["lines"])
        check(trigger in {"enter", "interact"}, f"{key} 触发类型无效")
        if trigger == "enter":
            check(zone not in enter_zones, f"{zone} 有多个自动对白")
            enter_zones.add(zone)
        else:
            check(event.get("prompt"), f"{key} 缺交互提示")
        effects = event.get("effects", {})
        check(set(effects) <= set(SAVED_GROUPS), f"{key} 存在未知的存档字段")
        for group, values in effects.items():
            refs(values, tables[group], f"{key}.effects.{group}")
            assigned.update(values)
        speakers = {tables["dialogue"][line]["speaker"] for line in event["lines"]}
        for evidence_id in effects.get("evidence", []):
            check(tables["evidence"][evidence_id]["source"] in speakers, f"{key} 发放的证据没有对应来源对白")
        for reward_id in effects.get("rewards", []):
            check(tables["rewards"][reward_id]["source_evidence"] in effects.get("evidence", []),
                  f"{key} 的线索奖励应与对应证据一起写入")

    check(used_lines == tables["dialogue"].keys(), "存在未被事件引用的字幕")
    check(assigned == Counter(leaf_ids.difference(tables["facts"])), "每条证据、旗标和奖励都应只有一个写入事件")
    return tables, len(seen)


class Session:
    """仅在校验中执行数据条件。字幕和点位停留状态独立于进度档。"""

    def __init__(self, tables, facts, progress=None):
        self.tables = tables
        self.facts = {key: facts.get(key) is True for key in tables["facts"]}
        self.progress = {key: set((progress or {}).get(key, [])) for key in SAVED_GROUPS}
        self.zone = None
        self.queue = []
        self.remaining_ms = 0

    def true(self, key):
        group = key.split(".", 1)[0]
        if group == "gate":
            return self.allowed(self.tables["gates"][key])
        if group == "fact":
            return self.facts[key]
        return any(key in values for values in self.progress.values())

    def allowed(self, record):
        return all(self.true(key) for key in record.get("requires", [])) and not any(
            self.true(key) for key in record.get("unless", [])
        )

    def objective(self):
        return next((item["id"] for item in self.tables["objectives"].values() if self.allowed(item)), None)

    @property
    def visible(self):
        return self.queue[0] if self.queue else None

    def show(self, lines):
        self.queue = list(lines)
        self.remaining_ms = self.tables["dialogue"][self.visible]["duration_ms"] if self.visible else 0

    def elapse(self, milliseconds):
        while self.queue and milliseconds >= self.remaining_ms:
            milliseconds -= self.remaining_ms
            self.show(self.queue[1:])
        if self.queue:
            self.remaining_ms -= milliseconds

    def fire(self, event, trigger):
        if event["zone"] != self.zone or event["trigger"] != trigger or not self.allowed(event):
            return None
        effects = event.get("effects", {})
        new_ids = {key: set(effects.get(key, [])) - self.progress[key] for key in SAVED_GROUPS}
        for key, values in new_ids.items():
            self.progress[key].update(values)
        self.show(event["lines"])
        return new_ids

    def visit(self, zone):
        if self.zone == zone:
            return
        self.zone = zone
        self.show([])
        for event in self.tables["events"].values():
            self.fire(event, "enter")

    def press(self, event_id):
        return self.fire(self.tables["events"][event_id], "interact")

    def use(self, event_id):
        self.visit(self.tables["events"][event_id]["zone"])
        return self.press(event_id)

    def save(self, path):
        snapshot = {"quest_id": "quest.zishi_case", "facts": self.facts}
        snapshot.update({key: sorted(values) for key, values in self.progress.items()})
        path.write_text(json.dumps(snapshot, ensure_ascii=False), encoding="utf-8")

    @classmethod
    def load(cls, tables, path):
        snapshot = read_json(path)
        check(snapshot["quest_id"] == "quest.zishi_case", "非疑案进度")
        for group in SAVED_GROUPS:
            refs(snapshot[group], tables[group], f"存档 {group}")
        return cls(tables, snapshot["facts"], snapshot)


def open_case(tables, cake_delivered):
    facts = dict.fromkeys(TRIP, True)
    if cake_delivered is not None:
        facts["fact.cake_delivered"] = cake_delivered
    session = Session(tables, facts)
    session.visit("zone.street_entry")
    check(session.objective() == "objective.knock", "回街后应让玩家主动去敲门")
    check(session.use("event.ask_pan") is None, "未亲手敲门就听到了报丧")
    check(session.press("event.knock")["flags"] == {"flag.knocked"}, "敲门未记录")
    check(session.objective() == "objective.ask_pan", "敲过门应可问嫂嫂")
    check(session.press("event.ask_pan")["evidence"] == {"evidence.pan_illness_rumor"}, "报丧未记录传闻")
    return session


def check_trip(tables):
    objectives = (None, None, "objective.highway_exit", "objective.tokyo", "objective.return_yanggu")
    for count, expected in enumerate(objectives):
        session = Session(tables, dict.fromkeys(TRIP[:count], True))
        session.visit("zone.street_entry")
        check(session.objective() == expected and session.visible is None, f"行程第 {count} 阶段目标不符或提前报丧")
        check(session.use("event.knock") is None, f"行程第 {count} 阶段提前开放武家")
    for missing in TRIP:
        session = Session(tables, {key: True for key in TRIP if key != missing})
        session.visit("zone.street_entry")
        check(not session.true("flag.case_started"), f"欠缺前置 {missing} 仍进入疑案")
    print("[通过] 行程：分阶段核对官道清场、赴东京、交差、返阳谷，逐一缺少前置均无法进案")


def interview(session, name):
    if name == "何九叔":
        check(session.use("event.inspect_slip") is None, "未问何九叔就取得副签")
    for event_id in WITNESSES[name]:
        result = session.use(event_id)
        check(result is not None and result["evidence"] and not result["rewards"], f"{name} 首次取证结果不符")


def finish_case(session):
    check(session.use("event.ask_lion_lead") is None, "未递状就已有狮子楼席位消息")
    check(session.objective() == "objective.petition", "三人及副签齐全后没有递状目标")
    result = session.use("event.file_complaint")
    check(result is not None and result["flags"] == {"flag.complaint_blocked"} and not result["rewards"],
          "县衙未记录递状受阻")
    check(session.objective() == "objective.county_steps", "受阻后未指向县衙外郓哥")
    check(session.use("event.ask_yun") is None, "郓哥在递状受阻后仍留在后巷")
    result = session.use("event.ask_lion_lead")
    check(result is not None and result["rewards"] == {LEAD}
          and result["evidence"] == {"evidence.lion_table_rumor"}, "首次问到狮子楼未一次写入证据和交接")
    check(session.objective() == "objective.lion_lead", "结尾未停在狮子楼线索")


def check_orders(tables):
    routes = 0
    for delivered in (False, True):
        for order in permutations(WITNESSES):
            session = open_case(tables, delivered)
            bowl = session.use("event.inspect_bowl")
            check(bowl is not None and not any(bowl.values()) and session.visible == "line.bowl", "观碗被计为取证")
            session.visit("zone.shoemaker")
            shoe = "evidence.shoe_yun_location"
            check(session.visible == ("line.shoe_hail" if delivered else None), "鞋匠主动招呼条件不符")
            check(not session.true(shoe), "只路过就记下了鞋匠证词")
            result = session.press("event.ask_shoe")
            if delivered:
                check(result is not None and result["evidence"] == {shoe} and not result["rewards"], "鞋匠支线取证错误")
            else:
                check(result is None, "未送饼也能问到鞋匠支线")
            for name in order:
                check(session.use("event.file_complaint") is None, f"三人证词未齐却能递状 {order}")
                interview(session, name)
            check(PETITION_EVIDENCE <= session.progress["evidence"], f"三方证词与副签未全部记入 {order}")
            check(session.true(shoe) == delivered, "鞋匠线索条件错误")
            finish_case(session)
            routes += 1
    print(f"[通过] 两种送饼状态 × 三位证人六种顺序，共 {routes} 条走通递状和狮子楼线索")


def check_optional(tables):
    for delivered in (None, True):
        session = open_case(tables, delivered)
        session.visit("zone.shoemaker")
        check(session.visible == ("line.shoe_hail" if delivered else None), "旧档或送饼档招呼不符")
        for name in WITNESSES:
            interview(session, name)
        check(not session.true("evidence.shoe_yun_location"), "未接可选支线也写入了鞋匠证词")
        finish_case(session)
    print("[通过] 缺送饼字段的旧档、已送饼但略过鞋摊，均可完成主线")


def check_interruption_and_reload(tables):
    session = open_case(tables, True)
    session.visit("zone.shoemaker")
    check(session.visible == "line.shoe_hail", "鞋匠未主动招呼")
    session.visit(None)
    check(not session.queue and not session.true("evidence.shoe_yun_location"), "离鞋摊时字幕或未取线索仍残留")
    session.visit("zone.shoemaker")
    check(session.visible == "line.shoe_hail", "未问鞋匠，回区后无法再次收到招呼")

    interview(session, "王婆")
    interview(session, "郓哥")
    result = session.use("event.ask_he")
    check(result is not None and result["evidence"] == {"evidence.he_saw_funeral"}, "第一次问何九叔未记下所见")
    check(session.visible == "line.he_arrived" and len(session.queue) == 3, "何九叔对白未入队")
    session.elapse(tables["dialogue"]["line.he_arrived"]["duration_ms"])
    check(session.visible == "line.he_hurry", "未按时长推进下一条字幕")
    session.visit(None)
    check(session.visible is None and not session.queue and session.remaining_ms == 0, "离区未同时清掉当前字幕和排队字幕")
    check(session.true("evidence.he_saw_funeral") and not session.true("evidence.funeral_slip"),
          "离区丢失已问证词或提前取得副签")
    session.visit("zone.he_workbench")
    check(not session.queue, "回区错误恢复了被中断的对白")
    check(session.use("event.file_complaint") is None, "只有三人口供、尚无副签时也能递状")
    check(session.press("event.inspect_slip") is None, "在县衙能远程查验何九叔的副签")
    print("[通过] 离区：清空当前句和队列，已取证据保留，未查副签不入卷")

    with TemporaryDirectory(prefix="zishi-validation-") as temporary:
        path = Path(temporary) / "progress.json"
        replay = session.use("event.ask_he")
        check(replay is not None and not any(replay.values()) and session.visible, "复听何九叔重复取证或发奖")
        session.save(path)
        session = Session.load(tables, path)
        check(session.zone is None and not session.queue and session.objective() == "objective.inquire", "读档恢复了字幕，或调查目标丢失")
        session.visit("zone.street_entry")
        check(not session.queue, "读档后回街重播入案字幕")
        result = session.use("event.inspect_slip")
        check(result is not None and result["evidence"] == {"evidence.funeral_slip"}, "读档后未能从副签查起")
        finish_case(session)
        before = deepcopy(session.progress)
        replay = session.press("event.ask_lion_lead")
        check(replay is not None and not any(replay.values()), "同一次停留重复问席位时新增证据或奖励")
        session.save(path)
        session = Session.load(tables, path)
        check(not session.queue and session.objective() == "objective.lion_lead", "结尾读档丢失线索目标")
        for event_id in ("event.ask_pan", "event.ask_wang", "event.ask_he", "event.inspect_slip", "event.ask_lion_lead"):
            replay = session.use(event_id)
            check(replay is not None and not any(replay.values()), f"重复交互新增证据或奖励 {event_id}")
        check(session.use("event.file_complaint") is None, "同一档重复递状")
        check(session.progress == before and session.progress["rewards"] == {LEAD}, "读档与复听改变已保存的进度")
    print("[通过] 读档：临时 JSON 档实写实读，从三方已问、尚缺副签续查到狮子楼")
    print("[通过] 去重：首问席位发一次交接，二次读档与重复问话、查签、递状均未新增证据或奖励")


def check_rejects_invalid_data(data):
    duplicate = deepcopy(data)
    duplicate["dialogue"].append(duplicate["dialogue"][0])
    broken = deepcopy(data)
    broken["events"][0]["lines"] = ["line.missing"]
    for invalid, expected in ((duplicate, "重复 ID"), (broken, "未声明")):
        try:
            validate_data(invalid)
        except ValueError as error:
            check(expected in str(error), f"应拒绝 {expected}，实际 {error}")
        else:
            raise ValueError(f"校验未拒绝 {expected}")
    print("[通过] 反向验证：注入重复 ID、悬空引用后均正确报错")


def check_archive(path):
    expected = {f"紫石街疑案/{name}": HERE / name for name in FILES}
    with ZipFile(path) as archive:
        names = archive.namelist()
        check(len(names) == len(expected) and set(names) == expected.keys(), "ZIP 条目与四份交付文件不符")
        check(archive.testzip() is None, "ZIP CRC 校验失败")
        for name, local in expected.items():
            check(archive.read(name) == local.read_bytes(), f"ZIP 条目与目录文件字节不同 {name}")
    print(f"[通过] ZIP：{len(expected)} 个文件，目录层级、CRC、逐文件字节均一致")


def main():
    parser = argparse.ArgumentParser(description="校验紫石街疑案对白、证据和进度")
    parser.add_argument("--zip", type=Path, help="同时核对交付 ZIP")
    arguments = parser.parse_args()
    data = read_json(HERE / "对白与证据.json")
    tables, id_count = validate_data(data)
    print(f"[通过] 数据：{id_count} 个唯一 ID，{len(tables['events'])} 个事件，"
          f"{len(tables['dialogue'])} 条字幕，{len(tables['evidence'])} 条证据，引用有效")
    check_rejects_invalid_data(data)
    check_trip(tables)
    check_orders(tables)
    check_optional(tables)
    check_interruption_and_reload(tables)
    if arguments.zip:
        check_archive(arguments.zip)


if __name__ == "__main__":
    try:
        main()
    except (BadZipFile, KeyError, OSError, TypeError, ValueError) as error:
        raise SystemExit(f"[失败] {error}") from error
