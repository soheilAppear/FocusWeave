using FocusWeave;
using OculusSampleFramework;
using UnityEngine;
using Gesture = FocusWeave.PinchGestureFilter.Gesture;

/// <summary>Maps deliberate pinches to trial and view actions when hand input is active.</summary>
public class HandTrackingTrialInput : MonoBehaviour
{
    [Header("References")]
    public TargetAppear target;
    public OVRHand leftHand;
    public OVRHand rightHand;

    [Header("Activation")]
    [Tooltip("Auto = hands only when controllers are not connected. HandOnly = always hands. ControllerOnly = never hands.")]
    public InputMode inputMode = InputMode.Auto;

    public enum InputMode
    {
        Auto,
        HandOnly,
        ControllerOnly
    }

    [Header("Pinch Detection")]
    [Range(0.01f, 1.0f)]
    public float pinchStrengthThreshold = 0.75f;

    [Tooltip("How long the pinch must be held before firing the action (seconds).")]
    public float dwellSeconds = 0.12f;

    [Tooltip("Cooldown after an action fires (seconds).")]
    public float cooldownSeconds = 0.35f;

    [Header("Optional Safety")]
    [Tooltip("If true, requires hand tracking confidence to be High before accepting gestures.")]
    public bool requireHighConfidence = true;

    private PinchGestureFilter _right, _left;
    private float _cooldownUntil;

    private void Reset()
    {
        if (target == null) target = FindAnyObjectByType<TargetAppear>();
    }

    private void OnApplicationPause(bool paused)
    {
        // Time spent in a permission dialog or with the headset asleep must
        // not complete a gesture that had only just started.
        if (paused) CancelPendingGestures();
    }

    private void OnDisable() => CancelPendingGestures();

    private void CancelPendingGestures()
    {
        _right.CancelDwell();
        _left.CancelDwell();
    }

    private void Update()
    {
        if (target == null || !ShouldUseHandsNow())
        {
            CancelPendingGestures();
            return;
        }

        // Still observe releases during cooldown. A long pinch must never
        // advance past the target into the blank view without another press.
        float now = Time.unscaledTime;
        Gesture right = ReadHand(rightHand, ref _right, false, now, now >= _cooldownUntil);
        Gesture left = ReadHand(leftHand, ref _left, true, now, now >= _cooldownUntil && right == Gesture.None);
        if (right == Gesture.None && left == Gesture.None) return;

        _cooldownUntil = now + cooldownSeconds;
        if (right == Gesture.Index) target.Advance();
        else if (right == Gesture.Middle) target.Back();
        else
        {
            switch (left)
            {
                case Gesture.Index: target.ResetRigToPreferred(); break;
                case Gesture.Middle: target.ForceView(TargetAppear.ViewMode.Blank); break;
                case Gesture.Ring: target.ForceView(TargetAppear.ViewMode.Passthrough); break;
                case Gesture.Pinky: target.ForceView(TargetAppear.ViewMode.VirtualOnly); break;
                case Gesture.IndexAndMiddle: target.RestoreViewForCurrentState(); break;
            }
        }
    }

    private Gesture ReadHand(OVRHand hand, ref PinchGestureFilter filter, bool left, float now, bool allowAction)
    {
        if (hand == null || !hand.IsTracked ||
            (requireHighConfidence && hand.HandConfidence != OVRHand.TrackingConfidence.High))
        {
            filter.CancelDwell();
            return Gesture.None;
        }

        return filter.Sample(
            hand.GetFingerPinchStrength(OVRHand.HandFinger.Index),
            hand.GetFingerPinchStrength(OVRHand.HandFinger.Middle),
            left ? hand.GetFingerPinchStrength(OVRHand.HandFinger.Ring) : 0f,
            left ? hand.GetFingerPinchStrength(OVRHand.HandFinger.Pinky) : 0f,
            left, Mathf.Max(0.01f, pinchStrengthThreshold), dwellSeconds, now, allowAction);
    }

    private bool ShouldUseHandsNow()
    {
        if (inputMode == InputMode.ControllerOnly) return false;
        if (inputMode == InputMode.HandOnly) return true;

        // Auto: use hands when Touch controllers are not connected
        bool lConnected = OVRInput.IsControllerConnected(OVRInput.Controller.LTouch);
        bool rConnected = OVRInput.IsControllerConnected(OVRInput.Controller.RTouch);
        bool anyController = lConnected || rConnected;

        return !anyController;
    }
}
