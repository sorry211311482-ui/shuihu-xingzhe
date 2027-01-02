using System;

namespace Xingzhe.Arena
{
    // One instance per view. Positions use canvas units with a bottom-left origin.
    public sealed class BadgeLayout
    {
        public const int Capacity = 3;

        public enum Priority
        {
            Locked,
            Attacking,
            Normal
        }

        sealed class Badge
        {
            public object Owner;
            public bool Visible, WasVisible, Continuing;
            public Priority Priority;
            public float X, TargetY, PreferredY, OrderY, Y;
            public float PreviousY, PreviousTargetY;
            public float MinY, MaxY;
        }

        readonly Badge[] slots = { new Badge(), new Badge(), new Badge() };
        readonly Badge[] verticalOrder = new Badge[Capacity];
        readonly float[,] gaps = new float[Capacity, Capacity];
        int count;
        float width, height, left, right, low, high;
        float horizontalGap, verticalGap, approachDistance, recoveryStep;

        public void Begin(float width, float height, float badgeWidth, float badgeHeight, float deltaTime)
        {
            this.width = width;
            this.height = height;
            left = badgeWidth * .5f + 6;
            right = width - left;
            low = .36f * height + badgeHeight * .5f + 2;
            high = .82f * height - badgeHeight * .5f - 2;
            horizontalGap = badgeWidth + 6;
            verticalGap = badgeHeight + 6;
            approachDistance = badgeWidth * .5f;
            recoveryStep = badgeHeight * 6 * Clamp(deltaTime, 0, .05f);
            count = 0;
            foreach (var badge in slots)
            {
                badge.WasVisible = badge.Visible;
                badge.Visible = false;
            }
        }

        public void Submit(int slot, object owner, float u, float v, float depth, Priority priority)
        {
            if (!(depth > 0 && u >= 0 && u <= 1 && v >= 0 && v <= 1))
                return;

            var badge = slots[slot];
            badge.Continuing = badge.WasVisible && ReferenceEquals(badge.Owner, owner);
            badge.Owner = owner;
            badge.Visible = true;
            badge.Priority = priority;
            badge.X = Clamp(u * width, left, right);
            badge.TargetY = Clamp(v * height, low, high);
            badge.OrderY = badge.Continuing ? badge.PreviousY * height : badge.TargetY;

            // Follow the head immediately and ease only the displacement introduced by avoidance.
            float offset = badge.Continuing ? (badge.PreviousY - badge.PreviousTargetY) * height : 0;
            badge.PreferredY = badge.TargetY + offset - Clamp(offset, -recoveryStep, recoveryStep);
            badge.MinY = low;
            badge.MaxY = high;
        }

        public void Resolve()
        {
            foreach (var badge in slots)
            {
                if (!badge.Visible)
                {
                    badge.Owner = null;
                    continue;
                }

                if (badge.Continuing)
                    InsertByY(badge);
            }

            bool hasContinuingBadges = count > 0;
            for (int rank = (int)Priority.Locked; rank <= (int)Priority.Normal; rank++)
            foreach (var badge in slots)
            {
                if (!badge.Visible || badge.Continuing || (int)badge.Priority != rank)
                    continue;

                if (hasContinuingBadges)
                    FindEntryPosition(badge);
                InsertByY(badge);
            }

            for (int i = 0; i < count; i++)
            for (int j = i + 1; j < count; j++)
                gaps[i, j] = VerticalSeparation(verticalOrder[i], verticalOrder[j]);

            PropagateBounds();
            for (int rank = (int)Priority.Locked; rank <= (int)Priority.Normal; rank++)
            foreach (var badge in slots)
            {
                if (!badge.Visible || (int)badge.Priority != rank)
                    continue;

                // The higher-priority actor gets first choice inside the space that
                // still fits every other onscreen badge in its current order.
                badge.Y = Clamp(badge.PreferredY, badge.MinY, badge.MaxY);
                badge.MinY = badge.MaxY = badge.Y;
                PropagateBounds();
                badge.PreviousY = badge.Y / height;
                badge.PreviousTargetY = badge.TargetY / height;
            }
        }

        // Keep an overlapping pair in its previous vertical order. Pairs that
        // separate horizontally can cross again once they no longer need a gap.
        void InsertByY(Badge badge)
        {
            int i = count++;
            while (i > 0 && Below(badge, verticalOrder[i - 1]))
            {
                verticalOrder[i] = verticalOrder[i - 1];
                i--;
            }
            verticalOrder[i] = badge;
        }

        void FindEntryPosition(Badge badge)
        {
            // A foe entering the screen or becoming eligible can take an open spot
            // without making already visible badges jump to make room.
            float closestDistance = float.PositiveInfinity;
            ConsiderEntryY(badge, badge.TargetY, ref closestDistance);
            for (int i = 0; i < count; i++)
            {
                var existing = verticalOrder[i];
                float gap = VerticalSeparation(badge, existing);
                ConsiderEntryY(badge, existing.OrderY - gap, ref closestDistance);
                ConsiderEntryY(badge, existing.OrderY + gap, ref closestDistance);
            }
        }

        void ConsiderEntryY(Badge badge, float y, ref float closestDistance)
        {
            float distance = Math.Abs(y - badge.TargetY);
            if (y < low || y > high || distance >= closestDistance)
                return;

            for (int i = 0; i < count; i++)
            {
                var existing = verticalOrder[i];
                if (Math.Abs(y - existing.OrderY) + .001f < VerticalSeparation(badge, existing))
                    return;
            }

            closestDistance = distance;
            badge.OrderY = badge.PreferredY = y;
        }

        float VerticalSeparation(Badge a, Badge b)
        {
            // Reserve vertical space before the badges touch, continuously as they approach.
            float distance = Math.Abs(a.X - b.X);
            float t = Clamp(1 - (distance - horizontalGap) / approachDistance, 0, 1);
            return verticalGap * t * t * (3 - 2 * t);
        }

        void PropagateBounds()
        {
            for (int i = 0; i < count; i++)
            for (int j = i + 1; j < count; j++)
                if (gaps[i, j] > 0)
                    verticalOrder[j].MinY = Math.Max(verticalOrder[j].MinY, verticalOrder[i].MinY + gaps[i, j]);

            for (int j = count - 1; j >= 0; j--)
            for (int i = j - 1; i >= 0; i--)
                if (gaps[i, j] > 0)
                    verticalOrder[i].MaxY = Math.Min(verticalOrder[i].MaxY, verticalOrder[j].MaxY - gaps[i, j]);
        }

        public bool TryGetPosition(int slot, out float x, out float y)
        {
            var badge = slots[slot];
            x = badge.Visible ? badge.X : 0;
            y = badge.Visible ? badge.Y : 0;
            return badge.Visible;
        }

        public void Reset()
        {
            count = 0;
            foreach (var badge in slots)
            {
                badge.Owner = null;
                badge.Visible = badge.WasVisible = false;
            }
        }

        static bool Below(Badge a, Badge b) => a.OrderY < b.OrderY ||
            (a.OrderY == b.OrderY && (int)a.Priority > (int)b.Priority);

        static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));
    }
}
