using UnityEngine;

namespace FocusWeave
{
    /// <summary>Presentation state shared by both eyes. Raw gaze and trial data stay untouched.</summary>
    public sealed class GazeFocusFilter
    {
        public struct Timing
        {
            public float PositionHalfLife;
            public float AcquisitionDwell;
            public float Attack;
            public float Grace;
            public float LookAwayGrace;
            public float Decay;
            public float Fade;
        }

        public bool HasFixation { get; private set; }
        public Vector3 Point { get; private set; }
        public float FocusMeters { get; private set; }
        public float Engagement { get; private set; }

        private int _frame = -1;
        private float _candidateSeconds;
        private float _phase;
        private float _lastAcceptedPhase;
        private float _missingSeconds;
        private float _awaySeconds;
        private float _releasingSeconds;

        public void Reset()
        {
            _frame = -1;
            _candidateSeconds = 0f;
            HasFixation = false;
            Point = default;
            FocusMeters = Engagement = _phase = _lastAcceptedPhase = 0f;
            _missingSeconds = _awaySeconds = _releasingSeconds = 0f;
        }

        /// <summary>
        /// Returns the target hit, or the closest point on the gaze ray to the target
        /// for soft acquisition. A distant wall behind a missed edge must never move
        /// the point of stereo convergence to the wall.
        /// </summary>
        public static Vector3? TargetPoint(Ray ray, Vector3 target, bool hitTarget, float hitMeters,
            bool requireCollider, float radius, float depthTolerance)
        {
            Vector3 offset = target - ray.origin;
            float alongRay = Vector3.Dot(offset, ray.direction);
            if (!(alongRay > 0f)) return null;

            // Trial distances are horizontal. A ray from the eyes to a floor target
            // can be considerably longer, particularly on the nearest trials.
            float range = offset.magnitude;
            if (hitTarget && hitMeters > 0f && Mathf.Abs(hitMeters - range) <= depthTolerance)
                return ray.GetPoint(hitMeters);

            if (requireCollider || radius <= 0f) return null;
            Vector3 projected = ray.GetPoint(alongRay);
            if ((projected - target).sqrMagnitude <= radius * radius &&
                Mathf.Abs(alongRay - range) <= depthTolerance)
                return projected;

            return null;
        }

        /// <summary>
        /// Pass null for a blink or miss. Only set lookingAway for a valid ray
        /// outside the target. An invalid eye sample is never evidence of a glance.
        /// Returns false for repeated renders of the same frame, including a second eye.
        /// </summary>
        public bool Advance(int frame, float dt, Vector3? point, float focusMeters, Timing timing,
            float stabilityRadiusMeters = 0f, bool lookingAway = false)
        {
            if (frame == _frame) return false;
            _frame = frame;
            if (!(dt > 0f) || float.IsInfinity(dt)) dt = 0f;

            if (point.HasValue && IsFinite(point.Value) && focusMeters > 0f && !float.IsInfinity(focusMeters))
            {
                // Ignore flybys only while fully clear. Once a fixation exists,
                // even a partial one, a return from a blink responds immediately.
                // Carry the part of the qualifying frame beyond the threshold
                // into the ramp so different refresh rates give the same onset.
                if (!HasFixation && timing.AcquisitionDwell > 0f)
                {
                    _candidateSeconds += dt;
                    if (_candidateSeconds <= timing.AcquisitionDwell) return true;
                    dt = _candidateSeconds - timing.AcquisitionDwell;
                    _candidateSeconds = 0f;
                }

                // An angular tolerance suppresses small movements without a time
                // lag. Custom rigs can still use the optional temporal filter.
                float alpha = !HasFixation || timing.PositionHalfLife <= 0f
                    ? 1f
                    : 1f - Mathf.Exp(-0.69314718f * dt / timing.PositionHalfLife);
                Vector3 sample = HasFixation
                    ? GazeGeometry.StablePoint(Point, point.Value, stabilityRadiusMeters)
                    : point.Value;
                Point = alpha >= 1f ? sample : Vector3.Lerp(Point, sample, alpha);
                FocusMeters = alpha >= 1f ? focusMeters : Mathf.Lerp(FocusMeters, focusMeters, alpha);
                HasFixation = true;
                _missingSeconds = _awaySeconds = _releasingSeconds = 0f;

                // A single bounded phase drives the blend. Reacquiring can only
                // increase it, with no stored velocity carrying over from a fade.
                _phase = timing.Attack > 0f ? Mathf.Min(1f, _phase + dt / (2f * timing.Attack)) : 1f;
                _lastAcceptedPhase = _phase;
                Engagement = Mathf.SmoothStep(0f, 1f, _phase);
                return true;
            }

            _candidateSeconds = 0f;
            if (!HasFixation) return true;

            // A blink holds the last level. A continuous measured look away
            // starts clearing sooner. Tracking loss during a release cannot
            // put the effect back into a hold or make it brighter.
            if (_releasingSeconds > 0f)
                _releasingSeconds += dt;
            else
            {
                _missingSeconds += dt;
                _awaySeconds = lookingAway ? _awaySeconds + dt : 0f;
                float lost = _missingSeconds - Mathf.Max(0f, timing.Grace);
                float away = _awaySeconds - Mathf.Max(0f, timing.LookAwayGrace);
                _releasingSeconds = Mathf.Max(0f, Mathf.Max(lost, away));
                if (_releasingSeconds <= 0f) return true;
            }

            if (_releasingSeconds >= timing.Fade)
            {
                HasFixation = false;
                Engagement = _phase = _lastAcceptedPhase = 0f;
                return true;
            }

            // Evaluate from the last accepted phase and elapsed seconds, never
            // the previous frame's result. Release ends at the configured deadline.
            float remaining = 1f - _releasingSeconds / timing.Fade;
            float decay = 1f + _releasingSeconds / Mathf.Max(0.001f, timing.Decay);
            _phase = _lastAcceptedPhase * remaining / decay;
            Engagement = Mathf.SmoothStep(0f, 1f, _phase);
            return true;
        }

        private static bool IsFinite(Vector3 point)
        {
            return !float.IsNaN(point.sqrMagnitude) && !float.IsInfinity(point.sqrMagnitude);
        }
    }
}
