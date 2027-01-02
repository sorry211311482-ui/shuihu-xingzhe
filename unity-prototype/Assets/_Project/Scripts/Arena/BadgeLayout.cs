using System;

namespace Xingzhe.Arena
{
    // One instance per view. All dimensions in canvas units, origin bottom left.
    public sealed class BadgeLayout
    {
        readonly float[] xs = new float[3], ys = new float[3];
        int count;
        float width, height, left, right, low, high, dx, dy;

        public void Begin(float w, float h, float badgeWidth, float badgeHeight,
                          float bottom = .36f, float top = .82f)
        {
            count = 0;
            width = w;
            height = h;
            left = badgeWidth * .5f + 6;
            right = w - left;
            low = bottom * h + badgeHeight * .5f + 2;
            high = top * h - badgeHeight * .5f - 2;
            dx = badgeWidth + 6;
            dy = badgeHeight + 6;
        }

        // Submit locked, then attacking, then other visible foes in stable order.
        public bool Place(float u, float v, float depth, out float x, out float y)
        {
            x = y = 0;
            if (!(depth > 0 && u >= 0 && u <= 1 && v >= 0 && v <= 1)
                || count == xs.Length || left > right || low > high) return false;
            float cx = Math.Max(left, Math.Min(right, width * u));
            float cy = Math.Max(low, Math.Min(high, height * v));
            float best = float.PositiveInfinity;
            // A nearest free point touches a prior edge or keeps its desired coordinate.
            for (int i = 0; i <= 2 * count; ++i)
            {
                float px = i == 0 ? cx : xs[(i-1)/2] + (i%2 == 1 ? dx : -dx);
                if (px < left || px > right) continue;
                for (int j = 0; j <= 2 * count; ++j)
                {
                    float py = j == 0 ? cy : ys[(j-1)/2] + (j%2 == 1 ? dy : -dy);
                    if (py < low || py > high) continue;
                    float cost = (px-cx)*(px-cx) + (py-cy)*(py-cy);
                    if (cost >= best) continue;
                    int k = 0;
                    for (; k < count; ++k)
                        if (Math.Abs(px-xs[k]) < dx-.01f && Math.Abs(py-ys[k]) < dy-.01f) break;
                    if (k != count) continue;
                    best = cost;
                    x = px;
                    y = py;
                }
            }
            if (float.IsInfinity(best)) return false;
            xs[count] = x;
            ys[count++] = y;
            return true;
        }
    }
}
