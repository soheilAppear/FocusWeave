using NUnit.Framework;
using Gesture = FocusWeave.PinchGestureFilter.Gesture;

namespace FocusWeave.Tests
{
    public class PinchGestureFilterTests
    {
        private PinchGestureFilter _filter;

        private Gesture Sample(float time, float index, float middle = 0f, bool allowed = true)
        {
            return _filter.Sample(index, middle, 0f, 0f, true, 0.75f, 0.12f, time, allowed);
        }

        [Test]
        public void LongPinchFiresOnceUntilARealRelease()
        {
            _filter = default;
            Assert.That(Sample(0f, 1f), Is.EqualTo(Gesture.None));
            Assert.That(Sample(0.13f, 1f), Is.EqualTo(Gesture.Index));
            _filter.CancelDwell(); // A tracking dropout while still holding the pinch.
            Assert.That(Sample(0.6f, 0.7f), Is.EqualTo(Gesture.None));
            Assert.That(Sample(0.8f, 1f), Is.EqualTo(Gesture.None));
            Assert.That(Sample(2f, 1f), Is.EqualTo(Gesture.None));
            Sample(2.1f, 0f);
            Sample(2.2f, 1f);
            Assert.That(Sample(2.33f, 1f), Is.EqualTo(Gesture.Index));
        }

        [Test]
        public void ChordRestoresViewWithoutBlankingOnPartialRelease()
        {
            _filter = default;
            Sample(0f, 1f);
            Sample(0.08f, 1f, 1f);
            Assert.That(Sample(0.14f, 1f, 1f), Is.EqualTo(Gesture.None));
            Assert.That(Sample(0.22f, 1f, 1f), Is.EqualTo(Gesture.IndexAndMiddle));
            Assert.That(Sample(0.3f, 0f, 1f, false), Is.EqualTo(Gesture.None));
            Assert.That(Sample(0.9f, 0f, 1f), Is.EqualTo(Gesture.None));
            Assert.That(Sample(1.2f, 0f, 1f), Is.EqualTo(Gesture.None));
        }

        [Test]
        public void MissingFramesCancelDwellAndReleaseDuringCooldownRearms()
        {
            _filter = default;
            Sample(0f, 0f, 1f);
            _filter.CancelDwell();
            Assert.That(Sample(1f, 0f, 1f), Is.EqualTo(Gesture.None));
            Assert.That(Sample(1.15f, 0f, 1f), Is.EqualTo(Gesture.Middle));
            Sample(1.2f, 0f, 0f, false);
            Sample(1.3f, 1f, 0f, false);
            Assert.That(Sample(1.55f, 1f), Is.EqualTo(Gesture.None));
            Assert.That(Sample(1.7f, 1f), Is.EqualTo(Gesture.Index));
        }
    }
}
