using NUnit.Framework;
using UnityEngine;

namespace FocusWeave.Tests
{
    public class GazeFocusFilterTests
    {
        private static readonly Vector3 Near = new Vector3(0f, 0f, 2f);
        private static readonly Vector3 Far = new Vector3(1f, 0f, 4f);
        private static readonly GazeFocusFilter.Timing Timing = new GazeFocusFilter.Timing
        {
            PositionHalfLife = 0.1f, Attack = 0.25f, Grace = 0.1f, Decay = 0.25f, Fade = 0.3f
        };

        [Test]
        public void FloorTargetUsesSlantRangeForTheColliderGate()
        {
            var eye = new Vector3(0f, 1.65f, 0f);
            var ray = new Ray(eye, Near - eye);
            float range = (Near - eye).magnitude;

            // The 2 m trial is more than 2.5 m from the participant's eyes.
            var point = GazeFocusFilter.TargetPoint(ray, Near, true, range, true, 0.45f, 0.5f);
            Assert.That(point.HasValue, Is.True);
            Assert.That((point.Value - Near).magnitude, Is.LessThan(0.0001f));
            Assert.That(GazeFocusFilter.TargetPoint(ray, Near, true, 2f, true, 0.45f, 0.5f), Is.Null);
        }

        [Test]
        public void SoftEdgeMissProjectsNearTargetInsteadOfOntoTheBackground()
        {
            var ray = new Ray(new Vector3(0.125f, 0f, 0f), Vector3.forward);
            Assert.That(GazeFocusFilter.TargetPoint(ray, Near, false, 8f, true, 0.2f, 0.1f), Is.Null);
            var point = GazeFocusFilter.TargetPoint(ray, Near, false, 8f, false, 0.2f, 0.1f);
            Assert.That(point, Is.EqualTo(ray.GetPoint(2f)));
            Assert.That(GazeFocusFilter.TargetPoint(ray, Near, false, 8f, false, 0.1f, 0.1f), Is.Null);
            Assert.That(GazeFocusFilter.TargetPoint(ray, Near, false, 8f, false, 0.2f, 0.001f), Is.Null);
        }

        [Test]
        public void UnusableOrBackwardRaysCannotAcquire()
        {
            var rays = new[]
            {
                default(Ray),
                new Ray(Vector3.zero, Vector3.back),
                new Ray(new Vector3(float.NaN, 0f, 0f), Vector3.forward),
                new Ray(Vector3.zero, new Vector3(0f, 0f, float.PositiveInfinity))
            };
            foreach (var ray in rays)
                Assert.That(GazeFocusFilter.TargetPoint(ray, Near, true, 2f, false, 0.45f, 0.5f), Is.Null);
        }

        [Test]
        public void SecondEyeCannotAdvanceTheFilterTwice()
        {
            var filter = new GazeFocusFilter();
            Assert.That(filter.Advance(1, 0.01f, Near, 2f, Timing), Is.True);
            filter.Advance(2, Timing.PositionHalfLife, Far, 4f, Timing);
            float level = filter.Engagement;
            Assert.That(filter.Advance(2, Timing.PositionHalfLife, Far, 4f, Timing), Is.False);
            Assert.That(filter.Engagement, Is.EqualTo(level));
            Assert.That(filter.Point.x, Is.EqualTo(0.5f).Within(0.0001f));
            Assert.That(filter.FocusMeters, Is.EqualTo(3f).Within(0.0001f));
        }

        [Test]
        public void BlinkHoldsPartialAttackThenReleasesAndReseeds()
        {
            var filter = new GazeFocusFilter();
            filter.Advance(1, 0.02f, Near, 2f, Timing);
            float partial = filter.Engagement;
            Assert.That(partial, Is.InRange(0.001f, 0.5f));
            filter.Advance(2, 0.08f, null, 8f, Timing);
            Assert.That(filter.Engagement, Is.EqualTo(partial));
            filter.Advance(3, 0.12f, null, 8f, Timing);
            Assert.That(filter.Engagement, Is.GreaterThan(0f).And.LessThan(partial));
            Assert.That(filter.Point, Is.EqualTo(Near));
            Assert.That(filter.FocusMeters, Is.EqualTo(2f));
            filter.Advance(4, 0.21f, null, 8f, Timing);
            Assert.That(filter.Engagement, Is.Zero);
            Assert.That(filter.HasFixation, Is.False);
            filter.Advance(5, 0.01f, Far, 4f, Timing);
            Assert.That(filter.Point, Is.EqualTo(Far));
            Assert.That(filter.FocusMeters, Is.EqualTo(4f));
        }

        [Test]
        public void AlternatingEdgeMissesHoldLevelWithoutStallingAcquisition()
        {
            var filter = new GazeFocusFilter();
            for (int i = 0; i < 90; i += 2)
            {
                filter.Advance(i, 1f / 90f, Near, 2f, Timing);
                float level = filter.Engagement;
                filter.Advance(i + 1, 1f / 90f, null, 8f, Timing);
                Assert.That(filter.Engagement, Is.EqualTo(level));
            }
            // Half a second of valid samples should still complete most of the attack.
            Assert.That(filter.Engagement, Is.GreaterThan(0.85f));
        }

        [Test]
        public void RecoveryRestartsGraceAndResetClearsPriorTrialEvenWithinAFrame()
        {
            var filter = new GazeFocusFilter();
            filter.Advance(1, 0.1f, Near, 2f, Timing);
            filter.Advance(2, 0.2f, null, 2f, Timing);
            float fading = filter.Engagement;
            filter.Advance(3, 0.01f, Near, 2f, Timing);
            float recovering = filter.Engagement;
            Assert.That(recovering, Is.GreaterThan(fading).And.LessThan(1f));
            filter.Advance(4, 0.08f, null, 2f, Timing);
            Assert.That(filter.Engagement, Is.EqualTo(recovering));

            filter.Reset();
            Assert.That(filter.HasFixation, Is.False);
            Assert.That(filter.Engagement, Is.Zero);
            Assert.That(filter.Advance(4, 0.01f, Far, 4f, Timing), Is.True);
            Assert.That(filter.Point, Is.EqualTo(Far));
        }

        [Test]
        public void InvalidPositionsAndDepthsAreMissingSamples()
        {
            var filter = new GazeFocusFilter();
            filter.Advance(1, 0.02f, new Vector3(float.NaN, 0f, 2f), 2f, Timing);
            filter.Advance(2, 0.02f, new Vector3(0f, float.PositiveInfinity, 2f), 2f, Timing);
            Assert.That(filter.HasFixation, Is.False);
            filter.Advance(3, 0.02f, Near, 2f, Timing);
            float level = filter.Engagement;
            filter.Advance(4, 0.02f, Far, 0f, Timing);
            filter.Advance(5, 0.02f, Far, float.NaN, Timing);
            filter.Advance(6, 0.02f, Far, float.PositiveInfinity, Timing);
            Assert.That(filter.Engagement, Is.EqualTo(level));
            Assert.That(filter.Point, Is.EqualTo(Near));
            Assert.That(filter.FocusMeters, Is.EqualTo(2f));
        }

        [TestCase(72)]
        [TestCase(90)]
        [TestCase(120)]
        public void OptionalHalfLifeDampsJitterAndFollowsADeliberateStep(int hz)
        {
            var timing = Timing;
            timing.PositionHalfLife = 0.035f;
            var filter = new GazeFocusFilter();
            float dt = 1f / hz;

            // Alternate by ±1 cm to reproduce a worst-case frame-to-frame
            // wobble, then move 10 cm and check the filter responds promptly.
            for (int i = 0; i < hz; i++)
            {
                float x = (i % 2 == 0) ? -0.01f : 0.01f;
                filter.Advance(i, dt, new Vector3(x, 0f, 2f), 2f, timing);
                if (i >= hz / 2) Assert.That(Mathf.Abs(filter.Point.x), Is.LessThan(0.0015f));
            }

            for (int i = 0; i < Mathf.CeilToInt(0.15f * hz); i++)
                filter.Advance(hz + i, dt, new Vector3(0.1f, 0f, 2f), 2f, timing);
            Assert.That(filter.Point.x, Is.InRange(0.094f, 0.1f));
        }

        [TestCase(72)]
        [TestCase(90)]
        [TestCase(120)]
        public void FilteringAndReleaseFollowElapsedTime(int hz)
        {
            var filter = new GazeFocusFilter();
            float dt = 1f / hz;
            filter.Advance(0, dt, Near, 2f, Timing);
            for (int i = 1; i <= hz / 2; ++i)
                filter.Advance(i, dt, Far, 4f, Timing);

            // Five half-lives leave 1/32 of the initial position error.
            Assert.That(filter.Point.x, Is.EqualTo(1f - 1f / 32f).Within(0.0001f));
            float duration = Timing.Grace + Timing.Fade;
            for (int i = 1; i <= hz / 2; ++i)
            {
                float previous = filter.Engagement;
                filter.Advance(hz / 2 + i, dt, null, 0f, Timing);
                Assert.That(filter.Engagement, Is.InRange(0f, previous));
                if (i * dt < duration - 0.0001f) Assert.That(filter.Engagement, Is.Positive);
                if (i * dt > duration + 0.0001f) Assert.That(filter.Engagement, Is.Zero);
            }
        }
    }
}
