#if UNITY_5_3_OR_NEWER
using UnityEngine;

namespace Xingzhe.Arena
{
    // Fixed table shot T1 defined in the square table's local reference frame.
    // Reused between the 46-50s family dinner ending and the later mourning return
    // (where Wu Da's left seat stays empty and only his outward-chipped bowl remains).
    public static class TableShotT1
    {
        public readonly struct CameraRigPose
        {
            public readonly Vector3 WorldPosition;
            public readonly Quaternion WorldRotation;
            public readonly float FieldOfView;
            public readonly float FocalLengthMm;

            public CameraRigPose(Vector3 worldPosition, Quaternion worldRotation, float fieldOfView, float focalLengthMm)
            {
                WorldPosition = worldPosition;
                WorldRotation = worldRotation;
                FieldOfView = fieldOfView;
                FocalLengthMm = focalLengthMm;
            }
        }

        public readonly struct SeatingLayout
        {
            public readonly Vector3 WuDaPosition;
            public readonly Quaternion WuDaRotation;
            public readonly Vector3 WuSongPosition;
            public readonly Quaternion WuSongRotation;
            public readonly Vector3 PanJinlianPosition;
            public readonly Quaternion PanJinlianRotation;

            public SeatingLayout(
                Vector3 wuDaPosition, Quaternion wuDaRotation,
                Vector3 wuSongPosition, Quaternion wuSongRotation,
                Vector3 panJinlianPosition, Quaternion panJinlianRotation)
            {
                WuDaPosition = wuDaPosition;
                WuDaRotation = wuDaRotation;
                WuSongPosition = wuSongPosition;
                WuSongRotation = wuSongRotation;
                PanJinlianPosition = panJinlianPosition;
                PanJinlianRotation = panJinlianRotation;
            }
        }

        public const string AnchorName = "T1";
        public const float ShotDuration = 4f;
        public const float SensorHeightMm = 24f;
        public const float FieldOfView = 36f;
        public static readonly float FocalLengthMm =
            Camera.FieldOfViewToFocalLength(FieldOfView, SensorHeightMm);

        // Camera in square-table local coordinates (table origin on floor center, tabletop y = 0.80m).
        public static readonly Vector3 LocalPosition = new Vector3(0f, 1.52f, -2.28f);
        public static readonly Vector3 LocalLookTarget = new Vector3(0f, .96f, .14f);
        public static readonly Quaternion LocalRotation =
            Quaternion.LookRotation(LocalLookTarget - LocalPosition, Vector3.up);

        // Three-person seating in square-table local space:
        // Wu Da on screen left (-X), Wu Song on screen right (+X), Pan Jinlian at far end (+Z).
        public static readonly Vector3 WuDaLocalPosition = new Vector3(-.92f, 0f, -.04f);
        public static readonly Quaternion WuDaLocalRotation = Quaternion.Euler(0f, 84f, 0f);

        public static readonly Vector3 WuSongLocalPosition = new Vector3(.94f, 0f, -.04f);
        public static readonly Quaternion WuSongLocalRotation = Quaternion.Euler(0f, -84f, 0f);

        public static readonly Vector3 PanJinlianLocalPosition = new Vector3(.02f, 0f, .98f);
        public static readonly Quaternion PanJinlianLocalRotation = Quaternion.Euler(0f, 180f, 0f);

        // Tabletop prop coordinates (tabletop height = 0.80m).
        // Bowls[0] is Wu Da's chipped old bowl rotated 180 deg so the chip faces outward.
        public static readonly Vector3 ChippedBowlLocalPosition = new Vector3(-.46f, .81f, -.04f);
        public static readonly Quaternion ChippedBowlLocalRotation = Quaternion.Euler(0f, 180f, 0f);
        public static readonly Vector3 FarBowlLocalPosition = new Vector3(.02f, .81f, .44f);
        public static readonly Vector3 NewBowlLocalPosition = new Vector3(.46f, .81f, -.04f);
        public static readonly Vector3 DishLocalPosition = new Vector3(0f, .815f, .06f);

        public static Vector3 TablePoint(Transform table, Vector3 localMetricOffset)
        {
            if (!table) return new Vector3(128.3f, 0f, 3f) + localMetricOffset;
            return table.position + table.rotation * localMetricOffset;
        }

        public static Quaternion TableRotation(Transform table, Quaternion localRotation)
            => table ? table.rotation * localRotation : localRotation;

        public static Transform EnsureAnchor(Transform table)
        {
            if (!table) return null;
            var anchor = table.Find(AnchorName);
            if (!anchor)
            {
                anchor = new GameObject(AnchorName).transform;
                anchor.SetParent(table, false);
            }
            var scale = table.localScale;
            anchor.localPosition = new Vector3(
                Mathf.Abs(scale.x) > 1e-4f ? LocalPosition.x / scale.x : LocalPosition.x,
                Mathf.Abs(scale.y) > 1e-4f ? LocalPosition.y / scale.y : LocalPosition.y,
                Mathf.Abs(scale.z) > 1e-4f ? LocalPosition.z / scale.z : LocalPosition.z);
            anchor.localRotation = LocalRotation;
            anchor.localScale = Vector3.one;
            return anchor;
        }

        public static CameraRigPose ReadPose(Transform table)
        {
            if (table)
            {
                var anchor = EnsureAnchor(table);
                if (anchor && table.lossyScale == Vector3.one)
                    return new CameraRigPose(anchor.position, anchor.rotation, FieldOfView, FocalLengthMm);
            }
            return new CameraRigPose(
                TablePoint(table, LocalPosition),
                TableRotation(table, LocalRotation),
                FieldOfView,
                FocalLengthMm);
        }

        public static SeatingLayout ReadSeating(Transform table)
            => new SeatingLayout(
                TablePoint(table, WuDaLocalPosition), TableRotation(table, WuDaLocalRotation),
                TablePoint(table, WuSongLocalPosition), TableRotation(table, WuSongLocalRotation),
                TablePoint(table, PanJinlianLocalPosition), TableRotation(table, PanJinlianLocalRotation));

        public static CameraRigPose ApplyCamera(Camera camera, Transform table)
        {
            var pose = ReadPose(table);
            if (camera)
            {
                camera.transform.SetPositionAndRotation(pose.WorldPosition, pose.WorldRotation);
                camera.usePhysicalProperties = false;
                camera.fieldOfView = pose.FieldOfView;
            }
            return pose;
        }

        public static SeatingLayout PlaceSeats(Transform table, Transform wuDa, Transform wuSong, Transform panJinlian)
        {
            var seats = ReadSeating(table);
            if (wuDa) wuDa.SetPositionAndRotation(seats.WuDaPosition, seats.WuDaRotation);
            if (wuSong) wuSong.SetPositionAndRotation(seats.WuSongPosition, seats.WuSongRotation);
            if (panJinlian) panJinlian.SetPositionAndRotation(seats.PanJinlianPosition, seats.PanJinlianRotation);
            return seats;
        }

        public static void PlaceDinnerBowls(Transform table, Transform[] bowls, Transform fallbackParent = null)
        {
            if (bowls == null) return;
            Vector3[] slots = { ChippedBowlLocalPosition, FarBowlLocalPosition, NewBowlLocalPosition };
            Quaternion[] angles = { ChippedBowlLocalRotation, Quaternion.identity, Quaternion.identity };
            var parent = table && table.localScale == Vector3.one ? table : fallbackParent;
            for (int i = 0; i < bowls.Length; i++)
            {
                var bowl = bowls[i];
                if (!bowl) continue;
                var offset = i < slots.Length ? slots[i] : NewBowlLocalPosition + Vector3.right * (.2f * i);
                var rot = i < angles.Length ? angles[i] : Quaternion.identity;
                bowl.gameObject.SetActive(true);
                if (parent && parent == table)
                {
                    bowl.SetParent(table, false);
                    bowl.SetLocalPositionAndRotation(offset, rot);
                }
                else
                {
                    if (parent) bowl.SetParent(parent, true);
                    bowl.SetPositionAndRotation(TablePoint(table, offset), TableRotation(table, rot));
                }
            }
        }

        // Reusable mourning setup: same T1 camera & table frame, Wu Da's left seat empty,
        // only the outward-chipped old bowl left on the table.
        public static CameraRigPose ApplyMourningLayout(
            Camera camera, Transform table, Transform[] bowls, Transform wuDa = null)
        {
            var pose = ApplyCamera(camera, table);
            if (wuDa) wuDa.gameObject.SetActive(false);
            if (bowls != null)
            {
                PlaceDinnerBowls(table, bowls);
                for (int i = 1; i < bowls.Length; i++)
                    if (bowls[i]) bowls[i].gameObject.SetActive(false);
            }
            return pose;
        }
    }
}
#endif
