using System.Collections.Generic;
using UnityEngine;

namespace Xingzhe.ShizilouStory
{
    public readonly struct ShizilouSpotMarker
    {
        public readonly string SpotId;
        public readonly string Code;
        public readonly string Label;
        public readonly Vector3 Position;
        public readonly float Radius;
        public readonly bool UpperFloor;

        public ShizilouSpotMarker(string spotId, string code, string label, Vector3 position, float radius, bool upperFloor = false)
        {
            SpotId = spotId;
            Code = code;
            Label = label;
            Position = position;
            Radius = radius;
            UpperFloor = upperFloor;
        }
    }

    /// <summary>
    /// Authoritative spatial coordinates, walkable regions, stair ramp geometry, and duel standoffs
    /// matching docs/狮子楼_血债还/任务与剧情触发稿.md and 过场分镜.md.
    /// </summary>
    public static class ShizilouMap
    {
        public const float StreetY = 0.00f;
        public const float LobbyClearHeight = 3.60f;
        public const float SlabThickness = 0.30f;
        public const float UpperFloorY = 3.90f; // 3.60m + 0.30m
        public const float AwningY = 2.10f;
        public const float OuterStairLandingY = 1.80f;
        public const float StairMidY = 1.95f;

        // Spot IDs
        public const string SpotCrossroad = "spot.SZ01_crossroad";
        public const string SpotShoemaker = "spot.SZ01A_shoemaker";
        public const string SpotYunge = "spot.SZ01B_yunge_corner";
        public const string SpotLobbyStairs = "spot.SZ02_lobby_stairs";
        public const string Spot2FWindowTable = "spot.SZ03_2f_window_table";
        public const string SpotStreetArena = "spot.SZ04_street_arena";
        public const string SpotStreetCangue = "spot.SZ05_street_cangue";

        // Key world anchors
        public static readonly Vector3 SpawnCrossroad = new Vector3(-6.20f, StreetY, -1.40f);
        public static readonly Vector3 ShoemakerNpcPos = new Vector3(7.10f, StreetY, 2.25f);
        public static readonly Vector3 YungeNpcPos = new Vector3(4.10f, StreetY, -3.85f);
        public static readonly Vector3 WaiterNpcPos = new Vector3(-1.85f, StreetY, 7.65f);

        // 14-step wall staircase inside Lion Tower East wall (x in [3.05, 4.40], width 1.35m)
        public const float StairMinX = 3.05f;
        public const float StairMaxX = 4.40f;
        public const float StairFootZ = 5.80f;
        public const float StairMidZ = 8.70f;
        public const float StairTopZ = 11.60f;
        public const float StairCutsceneTriggerZ = 11.20f;

        // 2F Window & Props
        public static readonly Vector3 Window2FCenter = new Vector3(0.00f, UpperFloorY + 0.85f, 4.75f);
        public static readonly Vector3 MainTableIntactPos = new Vector3(0.00f, UpperFloorY, 6.35f);
        public static readonly Vector3 MainTableOverturnedPos = new Vector3(-1.45f, UpperFloorY + 0.42f, 7.55f);
        public static readonly Vector3 SideTable2FPos = new Vector3(-2.55f, UpperFloorY, 6.40f);
        public static readonly Vector3 ScreenLeft2FPos = new Vector3(-2.35f, UpperFloorY, 8.20f);
        public static readonly Vector3 ScreenRight2FPos = new Vector3(2.15f, UpperFloorY, 8.35f);
        public static readonly Vector3 StairGate2FPos = new Vector3(3.72f, UpperFloorY, 11.05f);

        // Downstairs awning & Zishi Street Wu house bamboo curtain landmark (lower-right diagonal out of 2F window)
        public static readonly Vector3 AwningBufferPos = new Vector3(0.15f, AwningY, 3.65f);
        public static readonly Vector3 OuterStairBufferPos = new Vector3(1.55f, OuterStairLandingY, 3.35f);
        public static readonly Vector3 ZishiBambooCurtainPos = new Vector3(-11.50f, 3.85f, -13.50f);
        public static readonly Vector3 ZishiOldDoorframePos = new Vector3(-11.50f, StreetY, -13.20f);

        // Checkpoint A: 2F standoff (exact 4.20m distance)
        public static readonly Vector3 Hero2FDuelStart = new Vector3(0.00f, UpperFloorY, 9.80f);
        public static readonly Vector3 Boss2FDuelStart = new Vector3(0.00f, UpperFloorY, 5.60f);

        // Checkpoint B: 1F street arena standoff (exact 5.00m distance)
        public static readonly Vector3 HeroStreetDuelStart = new Vector3(0.20f, StreetY, 2.30f);
        public static readonly Vector3 BossStreetDuelStart = new Vector3(0.20f, StreetY, -2.70f);

        // SZ05: Cangue handoff & Constable badge bench
        public static readonly Vector3 BadgeBenchPos = new Vector3(-2.55f, StreetY, -1.20f);
        public static readonly Vector3 BailiffGroupPos = new Vector3(-6.20f, StreetY, -1.40f);
        public static readonly Vector3 HeroCangueEndPos = new Vector3(-4.60f, StreetY, -1.40f);

        // Walkable bounds
        static readonly Rect CrossroadWalkable = Rect.MinMaxRect(-8.60f, -5.40f, 8.20f, 4.75f);
        static readonly Rect LobbyDoorway = Rect.MinMaxRect(-1.55f, 4.50f, 1.55f, 5.20f);
        static readonly Rect LobbyWalkable = Rect.MinMaxRect(-4.35f, 4.85f, 4.40f, 12.50f);
        public static readonly Rect UpperParlorArena = Rect.MinMaxRect(-3.75f, 5.30f, 3.75f, 11.80f);
        public static readonly Rect StreetDuelArena = Rect.MinMaxRect(-6.80f, -4.60f, 6.80f, 4.50f);

        static readonly ShizilouSpotMarker[] Markers =
        {
            new ShizilouSpotMarker(SpotCrossroad, "SZ01", "十字街口", new Vector3(-6.20f, StreetY, -1.40f), 2.55f),
            new ShizilouSpotMarker(SpotShoemaker, "SZ01A", "东头补鞋摊", new Vector3(6.40f, StreetY, 1.80f), 1.75f),
            new ShizilouSpotMarker(SpotYunge, "SZ01B", "街角箩筐 · 郓哥", new Vector3(3.60f, StreetY, -3.40f), 1.75f),
            new ShizilouSpotMarker(SpotLobbyStairs, "SZ02", "狮子楼堂口", new Vector3(0.00f, StreetY, 6.20f), 2.20f),
            new ShizilouSpotMarker(Spot2FWindowTable, "SZ03", "二楼临街席", new Vector3(0.00f, UpperFloorY, 7.60f), 3.80f, true),
            new ShizilouSpotMarker(SpotStreetArena, "SZ04", "门前长街", new Vector3(0.20f, StreetY, -0.20f), 4.80f),
            new ShizilouSpotMarker(SpotStreetCangue, "SZ05", "街口领枷处", new Vector3(-5.20f, StreetY, -1.40f), 2.20f)
        };

        public static IReadOnlyList<ShizilouSpotMarker> AllMarkers => Markers;

        public static bool IsOnStairRamp(Vector3 position) =>
            position.x >= StairMinX - 0.15f && position.x <= StairMaxX + 0.15f &&
            position.z >= StairFootZ && position.z <= StairTopZ + 0.35f;

        public static float SampleExplorationHeight(Vector2 planarPos, bool upperFloorLocked)
        {
            if (!upperFloorLocked &&
                planarPos.x >= StairMinX - 0.15f && planarPos.x <= StairMaxX + 0.15f &&
                planarPos.y >= StairFootZ && planarPos.y <= StairTopZ + 0.35f)
            {
                float t = Mathf.InverseLerp(StairFootZ, StairTopZ, planarPos.y);
                return Mathf.Lerp(StreetY, UpperFloorY, t);
            }
            return StreetY;
        }

        public static float SampleExplorationFov(Vector3 worldPos)
        {
            if (!IsOnStairRamp(worldPos)) return 62f;
            float climbT = Mathf.InverseLerp(StreetY, UpperFloorY, worldPos.y);
            return Mathf.Lerp(62f, 56f, climbT);
        }

        public static bool CanWalkExploration(Vector2 planarPos, bool upperFloorLocked)
        {
            if (CrossroadWalkable.Contains(planarPos)) return true;
            if (upperFloorLocked) return false;
            return LobbyDoorway.Contains(planarPos) || LobbyWalkable.Contains(planarPos);
        }

        public static Vector3 ClampToCombatArena(Vector3 candidate, bool upperFloorStage)
        {
            var bounds = upperFloorStage ? UpperParlorArena : StreetDuelArena;
            float y = upperFloorStage ? UpperFloorY : StreetY;
            float x = Mathf.Clamp(candidate.x, bounds.xMin, bounds.xMax);
            float z = Mathf.Clamp(candidate.z, bounds.yMin, bounds.yMax);

            // Prevent walking onto the overturned main table on 2F
            if (upperFloorStage)
            {
                var tableDelta = new Vector2(x - MainTableOverturnedPos.x, z - MainTableOverturnedPos.z);
                if (tableDelta.sqrMagnitude < 0.72f * 0.72f)
                {
                    var push = tableDelta.sqrMagnitude > 0.0001f ? tableDelta.normalized : Vector2.right;
                    x = Mathf.Clamp(MainTableOverturnedPos.x + push.x * 0.74f, bounds.xMin, bounds.xMax);
                    z = Mathf.Clamp(MainTableOverturnedPos.z + push.y * 0.74f, bounds.yMin, bounds.yMax);
                }
            }
            return new Vector3(x, y, z);
        }

        public static string ResolveExplorationSpot(Vector3 position, bool upperFloorLocked)
        {
            var planar = new Vector2(position.x, position.z);
            if (!upperFloorLocked && (LobbyWalkable.Contains(planar) || LobbyDoorway.Contains(planar)) && planar.y >= 4.80f)
                return SpotLobbyStairs;

            if ((planar - new Vector2(6.40f, 1.80f)).sqrMagnitude <= 1.75f * 1.75f)
                return SpotShoemaker;

            if ((planar - new Vector2(3.60f, -3.40f)).sqrMagnitude <= 1.75f * 1.75f)
                return SpotYunge;

            if ((planar - new Vector2(-6.20f, -1.40f)).sqrMagnitude <= 3.10f * 3.10f)
                return SpotCrossroad;

            return null;
        }
    }
}
