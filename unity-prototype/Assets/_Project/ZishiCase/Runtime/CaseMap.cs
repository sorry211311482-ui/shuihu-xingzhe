using UnityEngine;

namespace Xingzhe.ZishiCase
{
    public readonly struct CasePoint
    {
        public readonly string Zone;
        public readonly string Label;
        public readonly Vector2 Position;
        public readonly float Radius;

        internal CasePoint(string zone, string label, float x, float z, float radius)
        {
            Zone = zone;
            Label = label;
            Position = new Vector2(x, z);
            Radius = radius;
        }
    }

    public static class CaseMap
    {
        static readonly CasePoint[] Tokyo =
        {
            new CasePoint(CaseSession.TokyoDesk, "东京交差处", 0f, 3f, 1.4f),
            new CasePoint(CaseSession.TokyoGate, "阳谷驿路", 4.2f, 0.8f, 1.35f)
        };

        static readonly CasePoint[] Yanggu =
        {
            new CasePoint("zone.county_desk", "县衙外案", 4.4f, 1.7f, 1.3f),
            new CasePoint("zone.county_steps", "县衙外台阶", 4.4f, 4.15f, 1.05f),
            new CasePoint("zone.shoemaker", "东头鞋摊", 3.8f, 9.2f, 1.45f),
            new CasePoint("zone.wang_tea", "王婆茶坊", -1.8f, 12.75f, 1.32f),
            new CasePoint("zone.yun_lane", "茶坊后巷", -6.0f, 14f, 1.36f),
            new CasePoint("zone.wu_door", "武家门口", -1.65f, 17.6f, 1.27f),
            new CasePoint("zone.wu_room", "堂屋方桌", -5.15f, 18.2f, 1.12f),
            new CasePoint("zone.he_workbench", "何九叔案边", 3.75f, 22.2f, 1.38f)
        };

        static readonly Rect[] StreetWalkable =
        {
            Rect.MinMaxRect(-2.47f, -1.7f, 2.47f, 25.8f),
            Rect.MinMaxRect(2.25f, -0.5f, 5.7f, 5.3f),
            Rect.MinMaxRect(2.25f, 7.6f, 5.1f, 10.65f),
            Rect.MinMaxRect(-7.45f, 9.55f, -2.3f, 11.6f),
            Rect.MinMaxRect(-7.45f, 10.45f, -4.95f, 15.85f),
            Rect.MinMaxRect(2.25f, 20.55f, 5.4f, 24.35f)
        };
        static readonly Rect HouseDoorway = Rect.MinMaxRect(-3.85f, 17.05f, -2.3f, 18.12f);
        static readonly Rect HouseRoom = Rect.MinMaxRect(-7.4f, 16.65f, -3.6f, 20.85f);
        static readonly Rect TokyoCourt = Rect.MinMaxRect(-5.6f, -2.6f, 5.6f, 4.1f);

        public static Vector2 Spawn(CaseTravel travel) => travel == CaseTravel.Yanggu ? new Vector2(0f, 4.7f) : Vector2.zero;
        public static System.Collections.Generic.IReadOnlyList<CasePoint> Points(CaseTravel travel) => travel == CaseTravel.Yanggu ? Yanggu : Tokyo;

        public static string ZoneAt(CaseTravel travel, Vector2 position)
        {
            if (travel == CaseTravel.Yanggu && position.y >= 6.05f && position.y <= 7.05f) return CaseSession.EnterStreet;
            string closest = null;
            var shortest = float.MaxValue;
            foreach (var point in Points(travel))
            {
                var squared = (position - point.Position).sqrMagnitude;
                if (squared >= shortest || squared > point.Radius * point.Radius) continue;
                shortest = squared;
                closest = point.Zone;
            }
            return closest;
        }

        public static bool CanWalk(CaseTravel travel, Vector2 position, bool opened)
        {
            if (travel != CaseTravel.Yanggu) return TokyoCourt.Contains(position);
            foreach (var segment in StreetWalkable)
                if (segment.Contains(position)) return true;
            return opened && (HouseDoorway.Contains(position) || HouseRoom.Contains(position));
        }
    }
}
