using NUnit.Framework;
using UnityEngine;

namespace FocusWeave.Tests
{
    public class GazeStabilityTests
    {
        private static readonly Vector3 Center = new Vector3(0f, 0f, 4f);
        private static readonly GazeFocusFilter.Timing Timing = new GazeFocusFilter.Timing
        {
            Attack = 0.5f, Grace = 0.4f, LookAwayGrace = 0.1f, Fade = 1.2f, Decay = 2f
        };

        [TestCase(2f)]
        [TestCase(3.5f)]
        [TestCase(5f)]
        public void SmallMotionIsStableAndLargeReversalsAreImmediate(float range)
        {
            var filter = new GazeFocusFilter();
            var anchor = Vector3.forward * range;
            float radius = range * Mathf.Tan(0.35f * Mathf.Deg2Rad);
            filter.Advance(0, 0.01f, anchor, range, Timing, radius);
            for (int frame = 1; frame <= 90; frame++)
            {
                float displacement = (frame % 2 == 0 ? 0.9f : -0.9f) * radius;
                filter.Advance(frame, 0.01f, anchor + Vector3.right * displacement, range, Timing, radius);
                Assert.That(filter.Point, Is.EqualTo(anchor));
            }
            var left = anchor - Vector3.right * (3f * radius);
            var right = anchor + Vector3.right * (3f * radius);
            filter.Advance(91, 0.01f, left, range, Timing, radius);
            Assert.That(filter.Point, Is.EqualTo(left));
            filter.Advance(92, 0.01f, right, range, Timing, radius);
            Assert.That(filter.Point, Is.EqualTo(right));
            filter.Advance(93, 0.01f, right, range, Timing, radius);
            Assert.That(filter.Point, Is.EqualTo(right));
        }

        [Test]
        public void ASteadyScanDoesNotAlternateBetweenJumpingAndStopping()
        {
            const float radius = 0.02f;
            foreach (float step in new[] { 0.15f, 0.5f, 1f, 1.5f, 2f })
            {
                Vector3 anchor = Center;
                for (int i = 1; i <= 120; ++i)
                {
                    var sample = Center + Vector3.right * (step * radius * i);
                    var next = GazeGeometry.StablePoint(anchor, sample, radius);
                    Assert.That(next.x, Is.InRange(anchor.x, sample.x));
                    if (i > 50)
                        Assert.That(next.x - anchor.x, Is.EqualTo(step * radius).Within(0.00001f));
                    anchor = next;
                }
            }
        }

        [TestCase(72)]
        [TestCase(90)]
        [TestCase(120)]
        public void PassingGlancesDoNotAddUpOrDelayABlinkRecovery(int hz)
        {
            var filter = new GazeFocusFilter();
            var timing = Timing;
            timing.AcquisitionDwell = 0.05f;
            float dt = 1f / hz;
            int frame = 0;
            for (int pass = 0; pass < 4; pass++)
            {
                for (int i = 0; i < 3; i++) filter.Advance(frame++, dt, Center, 4f, timing);
                Assert.That(filter.HasFixation, Is.False);
                filter.Advance(frame++, dt, null, 0f, timing, lookingAway: true);
            }
            for (int i = 0; i < hz / 2; i++) filter.Advance(frame++, dt, Center, 4f, timing);
            // A 500 ms look leaves exactly 450 ms of ramp time after qualification.
            Assert.That(filter.Engagement, Is.EqualTo(0.42525f).Within(0.0001f));
            float before = filter.Engagement;
            filter.Advance(frame++, 0.15f, null, 0f, timing);
            Assert.That(filter.Engagement, Is.EqualTo(before));
            filter.Advance(frame, dt, Center, 4f, timing);
            Assert.That(filter.Engagement, Is.GreaterThan(before));
        }

        [Test]
        public void TransitionDoesNotCreepAfterTheEyeStops()
        {
            const float radius = 0.02f;
            for (int i = 0; i <= 200; i++)
            {
                var sample = Center + Vector3.up * (i * 0.00025f);
                var result = GazeGeometry.StablePoint(Center, sample, radius);
                Assert.That(result.y, Is.InRange(0f, sample.y));
                Assert.That((sample - result).magnitude, Is.LessThanOrEqualTo(radius + 1e-6f));
                var repeated = GazeGeometry.StablePoint(result, sample, radius);
                Assert.That((repeated - result).magnitude, Is.LessThan(1e-6f));
            }
        }

        [TestCase(72)]
        [TestCase(90)]
        [TestCase(120)]
        public void BlinkHoldsButSustainedLookAwayReleasesSooner(int hz)
        {
            var blink = new GazeFocusFilter();
            var away = new GazeFocusFilter();
            float dt = 1f / hz;
            for (int i = 0; i < hz; i++)
            {
                blink.Advance(i, dt, Center, 4f, Timing);
                away.Advance(i, dt, Center, 4f, Timing);
            }
            float full = blink.Engagement;
            Assert.That(full, Is.EqualTo(1f).Within(1e-5f));
            for (int i = hz; i < hz + hz / 4; i++)
            {
                blink.Advance(i, dt, null, 0f, Timing);
                away.Advance(i, dt, null, 0f, Timing, lookingAway: true);
            }
            Assert.That(blink.Engagement, Is.EqualTo(full));
            Assert.That(away.Engagement, Is.LessThan(full));

            // An interrupted eye signal cannot restore a fading effect. An
            // actual new fixation must immediately reverse the release.
            float fading = away.Engagement;
            away.Advance(2 * hz, dt, null, 0f, Timing);
            Assert.That(away.Engagement, Is.LessThan(fading));
            float before = away.Engagement;
            away.Advance(2 * hz + 1, dt, Center, 4f, Timing);
            Assert.That(away.Engagement, Is.GreaterThan(before).And.LessThan(1f));
        }

        [Test]
        public void EdgeMissesDoNotAccumulateAcrossBlinks()
        {
            var filter = new GazeFocusFilter();
            filter.Advance(0, 0.5f, Center, 4f, Timing);
            float level = filter.Engagement;
            filter.Advance(1, 0.08f, null, 0f, Timing, lookingAway: true);
            filter.Advance(2, 0.10f, null, 0f, Timing);
            filter.Advance(3, 0.08f, null, 0f, Timing, lookingAway: true);
            Assert.That(filter.Engagement, Is.EqualTo(level));
        }

        [Test]
        public void EmptyRayUsesTheSameContinuousTransitionAsABackgroundHit()
        {
            const float radius = 0.45f;
            const float target = 4.75f;
            const float fallback = 3f;
            float last = target;
            for (int i = 0; i <= 100; i++)
            {
                float next = GazeGeometry.CursorRange(fallback, target, radius * (1f + i / 200f),
                    radius, hasSurface: false);
                Assert.That(next, Is.InRange(fallback, last));
                Assert.That(1f / next - 1f / last, Is.LessThan(0.002f));
                last = next;
            }
            Assert.That(last, Is.EqualTo(fallback).Within(1e-4f));
        }

        [Test]
        public void CursorUsesTheNearerSurfaceAndSmoothlyReturnsToTheWall()
        {
            const float radius = 0.45f;
            Assert.That(GazeGeometry.CursorRange(25f, 4f, 0.4f, radius), Is.EqualTo(4f));
            Assert.That(GazeGeometry.CursorRange(2f, 4f, 0.1f, radius), Is.EqualTo(2f));
            Assert.That(GazeGeometry.CursorRange(25f, -1f, 0f, radius), Is.EqualTo(25f));
            float last = 4f;
            for (int i = 0; i <= 100; i++)
            {
                float distance = GazeGeometry.CursorRange(25f, 4f, radius * (1f + i / 200f), radius);
                Assert.That(distance, Is.InRange(last, 25f));
                Assert.That(1f / last - 1f / distance, Is.LessThan(0.0032f));
                last = distance;
            }
            Assert.That(last, Is.EqualTo(25f).Within(1e-4f));
        }
    }
}
