using UnityEngine;

namespace FocusWeave
{
    /// <summary>Spatial corrections for presentation only. The measured eye ray stays intact.</summary>
    public static class GazeGeometry
    {
        /// <summary>
        /// Hold the anchor inside one radius. Outside three radii take the new
        /// sample immediately. In between, leave at most one radius of error,
        /// so repeating the same sample cannot cause any further movement.
        /// </summary>
        public static Vector3 StablePoint(Vector3 anchor, Vector3 sample, float radius)
        {
            if (!(radius > 0f)) return sample;
            Vector3 delta = sample - anchor;
            float distanceSquared = delta.sqrMagnitude;
            if (distanceSquared <= radius * radius) return anchor;
            if (distanceSquared >= 9f * radius * radius) return sample;

            float distance = Mathf.Sqrt(distanceSquared);
            // Gradually give up the tolerance during pursuit. A linear band
            // only one radius wide feeds every error back with the opposite
            // sign, so steady movement alternates between a jump and a stop.
            // This curve's maximum slope is 0.75 and it is flat at both ends.
            float progress = (distance - radius) / (2f * radius);
            float residual = radius * (1f - Mathf.SmoothStep(0f, 1f, progress));
            return sample - delta * (residual / distance);
        }

        /// <summary>
        /// Keep the cursor near the target when a ray just misses its edge.
        /// Never move a marker through a nearer surface. Blending inverse range
        /// keeps the stereo disparity continuous as the ray leaves the target.
        /// </summary>
        public static float CursorRange(float surfaceRange, float targetRange, float miss, float radius,
            bool hasSurface = true)
        {
            // A fallback distance on an empty ray is not an occluder. It can
            // be closer than the target and still needs the same transition.
            if (!(targetRange > 0f) || !(surfaceRange > 0f) || !(radius > 0f) ||
                (hasSurface && surfaceRange <= targetRange) ||
                miss >= 1.5f * radius) return surfaceRange;
            if (miss <= radius) return targetRange;

            float t = Mathf.SmoothStep(0f, 1f, (miss - radius) / (0.5f * radius));
            return 1f / Mathf.Lerp(1f / targetRange, 1f / surfaceRange, t);
        }
    }
}
