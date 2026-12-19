namespace FocusWeave
{
    /// <summary>One trial action per deliberate pinch, even through short tracking gaps.</summary>
    public struct PinchGestureFilter
    {
        public enum Gesture { None, Index, Middle, Ring, Pinky, IndexAndMiddle }

        private Gesture _pending;
        private float _startedAt;
        private bool _waitingForRelease;

        // Lost hand confidence interrupts dwell. It is not evidence of a release.
        public void CancelDwell() => _pending = Gesture.None;

        public Gesture Sample(float index, float middle, float ring, float pinky, bool allowChord,
            float threshold, float dwell, float now, bool allowAction)
        {
            // Re-arm below the activation threshold so one jittery sample cannot
            // turn a long pinch into two presses, or a chord into a single pinch.
            if (_waitingForRelease)
            {
                float release = threshold * 0.75f;
                if (index <= release && middle <= release && ring <= release && pinky <= release)
                    _waitingForRelease = false;
                return Gesture.None;
            }

            Gesture candidate = Gesture.None;
            if (allowAction)
            {
                if (allowChord && index >= threshold && middle >= threshold) candidate = Gesture.IndexAndMiddle;
                else if (index >= threshold) candidate = Gesture.Index;
                else if (middle >= threshold) candidate = Gesture.Middle;
                else if (ring >= threshold) candidate = Gesture.Ring;
                else if (pinky >= threshold) candidate = Gesture.Pinky;
            }

            if (candidate != _pending)
            {
                _pending = candidate;
                _startedAt = now;
            }
            if (candidate == Gesture.None || now - _startedAt < dwell) return Gesture.None;

            _waitingForRelease = true;
            CancelDwell();
            return candidate;
        }
    }
}
