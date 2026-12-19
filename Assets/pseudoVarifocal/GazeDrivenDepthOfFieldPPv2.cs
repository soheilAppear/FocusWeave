using FocusWeave;
using OculusSampleFramework;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Applies one target-gated fixation to both eyes. Only the presentation is filtered.
/// The experiment and the gaze raycaster continue to receive raw tracking data.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public class GazeDrivenDepthOfFieldPPv2 : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Your working gaze ray + hit script.")]
    public GazeFixationDepthRaycast gazeSource;

    [Tooltip("Your working experiment controller (TargetAppear).")]
    public TargetAppear targetAppear;

    [Header("Shader")]
    [Tooltip("Assign: Hidden/GazeDepthAwareFoveatedBlur")]
    public Shader blurShader;

    [Header("Engagement Trigger")]
    [Tooltip("If true, gaze must hit the CURRENT target collider. If false, the soft sustain radius can also acquire blur.")]
    public bool requireHitTargetCollider = true;

    [Tooltip("If gaze ray passes within this radius (m) of target center, blur sustains to reduce flicker.")]
    [Range(0.01f, 1.0f)]
    public float sustainRadiusMeters = 0.45f;

    [Tooltip("Allowed depth error (m) between gaze hit/projection and target distance.")]
    [Range(0.01f, 2.0f)]
    public float targetDepthToleranceMeters = 0.50f;

    [Header("Engagement Smoothing")]
    [Tooltip("Optional temporal smoothing for custom rigs. Leave at zero for immediate movement without a trailing focus point.")]
    [Range(0f, 0.15f)]
    public float fixationHalfLifeSeconds = 0f;

    [Tooltip("Hold the sharp region steady inside this visual angle. A shift exceeding three times this angle moves it immediately.")]
    [Range(0f, 1f)]
    public float fixationStabilityDegrees = 0.35f;

    [Tooltip("Ignore quick passes over the target before the first fixation. Does not delay gaze movement or blink recovery.")]
    [Range(0f, 0.2f)]
    public float acquisitionDwellSeconds = 0.05f;

    [Tooltip("Seconds after the first fixation qualifies to reach half strength. Full strength takes twice this time.")]
    [Range(0.1f, 2.0f)]
    public float smoothTimeAttack = 0.7f;

    [Tooltip("Damping time (s) during release. The fade duration still sets a hard end time.")]
    [Range(0.1f, 3.0f)]
    public float smoothTimeDecay = 2.50f;

    [Tooltip("Hold the last target point and blur amount through brief tracking gaps (s).")]
    [Range(0f, 1.0f)]
    public float disengageGraceSeconds = 0.45f;

    [Tooltip("Seconds of continuous valid gaze away from the target before release. A blink uses the longer tracking-loss hold.")]
    [Range(0f, 1f)]
    public float lookAwayGraceSeconds = 0.1f;

    [Tooltip("After grace ends, fade from blur to clear over this time (s). Larger = slower clearing, less pop.")]
    [Range(0.10f, 5.0f)]
    public float disengageFadeSeconds = 1.50f;

    [Tooltip("If true, blur can only engage when REAL eye gaze is used this frame.")]
    public bool requireEyeGazeForEngagement = true;

    [Tooltip("Use the trial distance. Disable to follow the filtered range to the accepted gaze point.")]
    public bool snapFocusToTargetDistance = true;

    [Header("Foveation (Degrees) - Reset Defaults")]
    [Range(0.1f, 30f)]
    public float foveaInnerDeg = 9.0f;

    [Range(0.5f, 60f)]
    public float foveaOuterDeg = 14.0f;

    [Header("Blur Appearance - Reset Defaults")]
    [Range(0f, 1f)]
    public float basePeripheryBlur = 0.35f;

    [Range(0f, 2f)]
    public float depthBlurWeight = 0.85f;

    [Range(0.05f, 2.0f)]
    public float defocusDioptersAtMaxBlur = 0.65f;

    [Range(0f, 3f)]
    public float blurStrength = 1.10f;

    [Header("Varifocal Input")]
    [Tooltip("Optional: current optical focus distance (m). If <= 0, mismatch uses fallback bias.")]
    public float varifocalOpticalFocusMeters = -1f;

    [Tooltip("If true, drive dynamic response by diopter mismatch when varifocalOpticalFocusMeters > 0.")]
    public bool driveByVarifocalMismatch = true;

    [Tooltip("Mismatch (diopters) that maps to full mismatch response. Lower = ramps sooner.")]
    [Range(0.1f, 3f)]
    public float maxMismatchDiopters = 0.50f;

    [Tooltip("If varifocal focus is not provided, apply distance-based mismatch bias. 0 = none, 1 = old dist01 behavior.")]
    [Range(0f, 1f)]
    public float fallbackDistanceMismatchBias = 0.40f;

    [Header("Dynamic Distance References")]
    [Tooltip("Distance considered very near (m).")]
    public float nearDistanceRef = 0.40f;

    [Tooltip("Distance considered very far (m).")]
    public float farDistanceRef = 8.00f;

    [Header("Dynamic Fovea Window (Degrees)")]
    [Tooltip("Inner deg when near (bigger reduces tunnel at close).")]
    public float innerDegNear = 14f;

    [Tooltip("Outer deg when near.")]
    public float outerDegNear = 26f;

    [Tooltip("Inner deg when far.")]
    public float innerDegFar = 6.5f;

    [Tooltip("Outer deg when far.")]
    public float outerDegFar = 13.5f;

    [Tooltip("Minimum gap between outer and inner (deg). Prevents harsh ring transition.")]
    [Range(0.5f, 20f)]
    public float minFoveaBandDeg = 5f;

    [Header("Dynamic Blur Multipliers (Comfort First)")]
    [Tooltip("Strength multiplier when matched (low mismatch). Lower reduces tunnel.")]
    public float strengthMultWhenMatched = 0.55f;

    [Tooltip("Strength multiplier when mismatched (high mismatch). Higher adds blur cues.")]
    public float strengthMultWhenMismatched = 1.65f;

    [Tooltip("Base blur multiplier when matched.")]
    public float baseBlurMultMatched = 0.75f;

    [Tooltip("Base blur multiplier when mismatched.")]
    public float baseBlurMultMismatched = 1.25f;

    [Header("Near Distance Boost (Make close targets blur more)")]
    [Tooltip("If true, increase blur for closer target distances while keeping far behavior mostly unchanged.")]
    public bool enableNearDistanceBoost = true;

    [Tooltip("Extra multiplier applied to strength when very near (after other logic). 1 = no change.")]
    [Range(1.0f, 3.0f)]
    public float nearStrengthBoostAtMinDistance = 1.35f;

    [Tooltip("Extra multiplier applied to base blur when very near (after other logic). 1 = no change.")]
    [Range(1.0f, 3.0f)]
    public float nearBaseBlurBoostAtMinDistance = 1.25f;

    [Tooltip("Curve power for near boost. Higher makes the boost concentrate more at very near.")]
    [Range(0.25f, 4.0f)]
    public float nearBoostPower = 1.6f;

    [Tooltip("If true, near boost applies mostly when clarity is high (matched). This preserves your far look.")]
    public bool nearBoostPreferMatched = true;

    [Header("Dynamic Visual Param Smoothing")]
    [Tooltip("Time constant for changing depth or optical input. The first sample uses its final window immediately.")]
    [Range(0.05f, 1.5f)]
    public float visualParamSmoothTime = 0.20f;

    [Header("Blur Quality")]
    [Range(1, 10)]
    public int maxMip = 4;

    [Range(1, 4)]
    public int downsampleBlurTexture = 2;

    [Tooltip("Use direct taps for Monochrome. Chromatic always needs the per-channel mip chain.")]
    public bool useDirectBlurFallback = true;

    [Range(1f, 32f)]
    public float directBlurRadiusPixels = 9f;

    [Header("Red Dot Marker")]
    [Tooltip("Diagnostic only. The dot follows the filtered fixation and fades with the effect.")]
    public bool drawRedDotWhenOnTarget = false;

    [Range(0.001f, 0.02f)]
    public float dotRadiusUV = 0.004f;

    [Header("Debug")]
    public bool debugLog = false;

    public enum FocusMode { Off, Monochrome, Chromatic }

    [Header("Focus Mode")]
    [Tooltip("Off = pass-through. Monochrome = existing blur. Chromatic = LCA simulation.")]
    public FocusMode focusMode = FocusMode.Monochrome;

    [Tooltip("Blur strength multiplier applied only in Monochrome mode. Increase to make the uniform blur more visible.")]
    [Range(0f, 4f)]
    public float monochromeBlurStrength = 0.5f;

    [Tooltip("Overall blend strength multiplier applied only in Chromatic mode. Controls how strongly the chromatic blur is blended over the sharp image (independent of per-channel colour fringing).")]
    [Range(0f, 4f)]
    public float chromaticOverallStrength = 0.5f;

    [Header("Chromatic Aberration (Thibos LCA)")]
    [Tooltip("Dioptric offset added to defocus for the RED channel (Thibos: -0.4 D). Negative = red focuses behind retina.")]
    [SerializeField] float chromaticOffsetR = -0.4f;

    [Tooltip("Dioptric offset added to defocus for the GREEN channel (reference wavelength ~550 nm, 0 D).")]
    [SerializeField] float chromaticOffsetG = 0.0f;

    [Tooltip("Dioptric offset added to defocus for the BLUE channel (Thibos: +1.0 D). Positive = blue focuses in front of retina.")]
    [SerializeField] float chromaticOffsetB = 1.0f;

    [Tooltip("Scales |effective_defocus_diopters| into a mip level. Higher = more colour blur per diopter.")]
    [Range(0f, 4f)]
    [SerializeField] float chromaticBlurStrength = 1.0f;

    [Tooltip("Chromatic blur weight at the foveal centre (0 = no chroma at centre, 1 = full). Blends to 1.0 in the periphery.")]
    [Range(0f, 1f)]
    [SerializeField] float chromaticFovealWeight = 0.5f;

    [Tooltip("Upper mip clamp for per-channel chromatic samples.")]
    [Range(1, 12)]
    [SerializeField] int maxChromaticMip = 6;

    private Camera _cam;
    private Material _mat;
    private RenderTexture _blurMipRT;
    private RenderTextureDescriptor _blurDescriptor;
    private bool _allocationFailed;
    private bool _reportedFirstBlur;
    private readonly GazeFocusFilter _focus = new GazeFocusFilter();
    private int _lastTargetStamp = -1;
    private Vector2 _lastLeftUV, _lastRightUV;

    private FocusGripGuide _gripGuide;
    private float ActiveStrength => focusMode == FocusMode.Monochrome ? monochromeBlurStrength : chromaticOverallStrength;
    private bool _leftGripWasDown;
    private bool _rightGripWasDown;
    private float _rtInnerDeg, _rtOuterDeg, _rtStrengthMult, _rtBaseBlurMult;

    private void Update()
    {
        ApplyGripInput(OVRInput.Get(OVRInput.RawAxis1D.LHandTrigger, OVRInput.Controller.Touch),
            OVRInput.Get(OVRInput.RawAxis1D.RHandTrigger, OVRInput.Controller.Touch));
    }

    private void ApplyGripInput(float left, float right)
    {
        // Only the camera consumes grip input. Separate press/release thresholds
        // prevent an analog grip hovering near halfway from cycling multiple modes.
        if (GripPressed(left, ref _leftGripWasDown))
        {
            focusMode = (FocusMode)(((int)focusMode + 1) % 3);
            if (debugLog) Debug.Log($"[FocusWeave] Focus mode {focusMode}");
        }

        if (GripPressed(right, ref _rightGripWasDown) && focusMode != FocusMode.Off)
        {
            // Start at the active mode's actual Inspector value, including after a mode switch.
            float next = NextStrength(ActiveStrength);
            if (focusMode == FocusMode.Monochrome) monochromeBlurStrength = next;
            else chromaticOverallStrength = next;
            if (debugLog) Debug.Log($"[FocusWeave] {focusMode} strength {next:F1}");
        }
    }

    internal static float NextStrength(float current) =>
        current >= 4f ? 0.5f : (Mathf.Floor(current * 2f) + 1f) * 0.5f;

    private static bool GripPressed(float grip, ref bool wasDown)
    {
        bool down = grip > (wasDown ? 0.35f : 0.55f);
        bool pressed = down && !wasDown;
        wasDown = down;
        return pressed;
    }

    private void OnPreRender()
    {
        // Read the final trial mode and F8 state after all Update handlers.
        if (gazeSource == null || !gazeSource.GazeGuidesVisible)
        {
            ReleaseGripGuide();
            return;
        }

        _gripGuide ??= new FocusGripGuide(_cam);
        _gripGuide.Draw(focusMode, ActiveStrength);
    }

    private void ReleaseGripGuide()
    {
        _gripGuide?.Dispose();
        _gripGuide = null;
    }

    private void OnEnable()
    {
        // Link can stop rendering without pausing Unity. Never carry a
        // pre-removal fixation into the first frame after the headset returns.
        OVRManager.HMDUnmounted += ResetEngagementState;
        OVRManager.HMDMounted += ResetEngagementState;
        _cam = GetComponent<Camera>();
        _cam.depthTextureMode |= DepthTextureMode.Depth;
        CreateOrUpdateMaterial();
        ResetEngagementState();
    }

    private void OnDisable()
    {
        ReleaseGripGuide();
        OVRManager.HMDUnmounted -= ResetEngagementState;
        OVRManager.HMDMounted -= ResetEngagementState;
        ReleaseBlurRT();
        DestroyMaterialSafe();
        ResetEngagementState();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) ResetEngagementState();
    }

    private void ResetEngagementState()
    {
        _focus.Reset();
        _lastTargetStamp = -1;
        _allocationFailed = false;
        _lastLeftUV = _lastRightUV = new Vector2(0.5f, 0.5f);
        _rtInnerDeg = foveaInnerDeg;
        _rtOuterDeg = foveaOuterDeg;
        _rtStrengthMult = _rtBaseBlurMult = 1f;
    }

    private void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        // A null destination is Unity's backbuffer. Every path must write to it.
        if (src == null) return;
        if (focusMode == FocusMode.Off || blurShader == null || !blurShader.isSupported ||
            gazeSource == null || targetAppear == null || !targetAppear.IsInShowTargetState ||
            !targetAppear.IsTargetVisibleForGaze || !targetAppear.HasCurrentTarget)
        {
            if (_lastTargetStamp != -1) ResetEngagementState();
            Graphics.Blit(src, dst);
            return;
        }

        if (targetAppear.TargetChangeStamp != _lastTargetStamp)
        {
            ResetEngagementState();
            _lastTargetStamp = targetAppear.TargetChangeStamp;
        }

        UpdateFixation();
        if (!_focus.HasFixation || _focus.Engagement <= 0f)
        {
            // Skip all blur work before acquisition and after the fade reaches zero.
            Graphics.Blit(src, dst);
            return;
        }

        CreateOrUpdateMaterial();
        GetGazeUVs(out Vector2 leftUV, out Vector2 rightUV);
        SetShaderGlobals(leftUV, rightUV, _focus.FocusMeters);

        bool chromatic = focusMode == FocusMode.Chromatic;
        if (chromatic) _mat.EnableKeyword("CHROMABLUR_ON");
        else _mat.DisableKeyword("CHROMABLUR_ON");

        _mat.SetFloat("_Engage01", _focus.Engagement);
        _mat.SetFloat("_DebugGazeDot", drawRedDotWhenOnTarget && gazeSource.GazeGuidesVisible ? _focus.Engagement : 0f);

        // The direct kernel has no wavelength separation. It must not silently
        // bypass Chromatic mode when selected for the monochrome comparison.
        bool direct = !chromatic && useDirectBlurFallback;
        if (!direct) direct = !BuildBlurPyramid(src);
        _mat.SetFloat("_UseDirectBlur", direct ? 1f : 0f);
        _mat.SetTexture("_BlurTex", direct ? src : _blurMipRT);
        Graphics.Blit(src, dst, _mat, 0);
        // Distinguish a rendered effect from eye data alone without logging
        // gaze coordinates or allocating a diagnostic string on every frame.
        if (!_reportedFirstBlur && _focus.Engagement >= 0.5f && _mat.GetFloat("_BlurStrength") > 0f)
        {
            _reportedFirstBlur = true;
            Debug.Log($"[FocusWeave] Target blur active. Mode {focusMode}, sampling {(direct ? "direct" : "mip")}.", this);
        }
    }

    private void UpdateFixation()
    {
        bool trackingAllowed = gazeSource.isActiveAndEnabled &&
            (!requireEyeGazeForEngagement || (gazeSource.UsedEyeGazeThisFrame && gazeSource.HasValidEyeGazeThisFrame));

        Vector3? point = null;
        if (trackingAllowed)
        {
            bool hitTarget = gazeSource.HasHit && targetAppear.IsColliderFromCurrentTarget(gazeSource.HitCollider);
            point = GazeFocusFilter.TargetPoint(gazeSource.GazeRayWorld, targetAppear.CurrentTargetTransform.position,
                hitTarget, gazeSource.HitDistanceMeters, requireHitTargetCollider, sustainRadiusMeters, targetDepthToleranceMeters);
        }

        // Soft misses can hit a wall behind the target. Use the accepted point
        // for range as well as position so that wall cannot drive a focus pulse.
        float focusMeters = targetAppear.CurrentTargetDistanceMeters;
        float stabilityRadius = 0f;
        if (point.HasValue)
        {
            // Convert visual angle at the eye-to-fixation range. A fixed world
            // tolerance would suppress much larger eye movements on near trials.
            float range = Vector3.Distance(gazeSource.GazeOriginWorld, point.Value);
            stabilityRadius = range * Mathf.Tan(fixationStabilityDegrees * Mathf.Deg2Rad);
            if (!snapFocusToTargetDistance) focusMeters = range;
        }
        var timing = new GazeFocusFilter.Timing
        {
            PositionHalfLife = fixationHalfLifeSeconds,
            AcquisitionDwell = acquisitionDwellSeconds,
            Attack = smoothTimeAttack,
            Decay = smoothTimeDecay,
            Grace = disengageGraceSeconds,
            LookAwayGrace = lookAwayGraceSeconds,
            Fade = disengageFadeSeconds
        };

        // Re-rendering an eye must not advance the temporal filters twice.
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        bool firstSample = !_focus.HasFixation;
        bool lookingAway = trackingAllowed && !point.HasValue && gazeSource.GazeRayWorld.direction.sqrMagnitude > 0f;
        if (!_focus.Advance(Time.frameCount, dt, point, focusMeters, timing, stabilityRadius, lookingAway)) return;
        if (point.HasValue && _focus.HasFixation)
            UpdateDynamicVisualParams(_focus.FocusMeters, dt, firstSample);

        if (debugLog && Time.frameCount % 30 == 0)
            Debug.Log($"[FocusWeave] On target {point.HasValue}, engagement {_focus.Engagement:F3}, focus {_focus.FocusMeters:F2} m");
    }

    private void GetGazeUVs(out Vector2 left, out Vector2 right)
    {
        // Reproject a shared world point at render time, even during a blink.
        // Caching screen UVs would glue the focus window to the user's head.
        if (!_cam.stereoEnabled)
        {
            left = right = ProjectFixation(Camera.MonoOrStereoscopicEye.Mono, ref _lastLeftUV);
            return;
        }

        left = ProjectFixation(Camera.MonoOrStereoscopicEye.Left, ref _lastLeftUV);
        right = ProjectFixation(Camera.MonoOrStereoscopicEye.Right, ref _lastRightUV);
        // Multipass variants read xy for both passes. Array variants select xy/zw in the shader.
        if (_cam.stereoActiveEye == Camera.MonoOrStereoscopicEye.Right) left = right;
    }

    private Vector2 ProjectFixation(Camera.MonoOrStereoscopicEye eye, ref Vector2 lastUV)
    {
        Vector3 vp = _cam.WorldToViewportPoint(_focus.Point, eye);
        // During release the participant may turn past the retained point.
        // Keep the last edge position instead of jumping to screen center.
        if (vp.z > 0f && !float.IsNaN(vp.sqrMagnitude) && !float.IsInfinity(vp.sqrMagnitude))
            lastUV = new Vector2(Mathf.Clamp01(vp.x), Mathf.Clamp01(vp.y));
        return lastUV;
    }

    private void UpdateDynamicVisualParams(float focusMetersUsed, float dt, bool firstSample)
    {
        float dist01 = Mathf.InverseLerp(nearDistanceRef, farDistanceRef, focusMetersUsed);
        dist01 = Mathf.Clamp01(dist01);

        float innerTarget = Mathf.Lerp(innerDegNear, innerDegFar, dist01);
        float outerTarget = Mathf.Lerp(outerDegNear, outerDegFar, dist01);

        // A known optical focus drives the response in diopters. Otherwise the
        // distance curve supplies a weaker bias, preserving the original trial tuning.
        float mismatch01;
        bool hasVarifocal = varifocalOpticalFocusMeters > 0.01f;

        if (driveByVarifocalMismatch && hasVarifocal)
        {
            float gazeD = 1f / Mathf.Max(0.01f, focusMetersUsed);
            float optD  = 1f / Mathf.Max(0.01f, varifocalOpticalFocusMeters);
            float mismatchD = Mathf.Abs(gazeD - optD);
            mismatch01 = Mathf.InverseLerp(0f, maxMismatchDiopters, mismatchD);
        }
        else
        {
            mismatch01 = dist01 * fallbackDistanceMismatchBias;
        }

        mismatch01 = Mathf.Clamp01(mismatch01);
        float clarity01 = 1f - mismatch01;

        float widen = Mathf.Lerp(0.85f, 1.20f, clarity01);
        innerTarget *= widen;
        outerTarget *= widen;

        innerTarget = Mathf.Clamp(innerTarget, 0.5f, 30f);
        outerTarget = Mathf.Max(outerTarget, innerTarget + minFoveaBandDeg);

        float strengthMultTarget =
            Mathf.Lerp(strengthMultWhenMismatched, strengthMultWhenMatched, clarity01);

        float baseBlurMultTarget =
            Mathf.Lerp(baseBlurMultMismatched, baseBlurMultMatched, clarity01);

        if (enableNearDistanceBoost)
        {
            float near01 = 1f - dist01;
            float nearCurve = Mathf.Pow(near01, nearBoostPower);

            if (nearBoostPreferMatched)
            {
                float matchedWeight = Mathf.SmoothStep(0f, 1f, clarity01);
                nearCurve *= matchedWeight;
            }

            float nearStrengthBoost = Mathf.Lerp(1f, nearStrengthBoostAtMinDistance, nearCurve);
            float nearBaseBoost = Mathf.Lerp(1f, nearBaseBlurBoostAtMinDistance, nearCurve);

            strengthMultTarget *= nearStrengthBoost;
            baseBlurMultTarget *= nearBaseBoost;
        }

        // Seed the actual optics on acquisition. Ramping the window size and
        // strength separately while the blend was rising made the scene breathe.
        float mix = firstSample || visualParamSmoothTime <= 0f
            ? 1f : 1f - Mathf.Exp(-dt / visualParamSmoothTime);
        _rtInnerDeg = Mathf.Lerp(_rtInnerDeg, innerTarget, mix);
        _rtOuterDeg = Mathf.Lerp(_rtOuterDeg, outerTarget, mix);
        _rtStrengthMult = Mathf.Lerp(_rtStrengthMult, strengthMultTarget, mix);
        _rtBaseBlurMult = Mathf.Lerp(_rtBaseBlurMult, baseBlurMultTarget, mix);
    }

    private void SetShaderGlobals(Vector2 leftGazeUV, Vector2 rightGazeUV, float focusDist)
    {
        // XR supplies the projection for each eye. The camera's serialized
        // desktop field of view can be much narrower and leave the whole eye sharp.
        Matrix4x4 projection = _cam.stereoEnabled
            ? _cam.GetStereoProjectionMatrix(_cam.stereoActiveEye == Camera.MonoOrStereoscopicEye.Right
                ? Camera.StereoscopicEye.Right : Camera.StereoscopicEye.Left)
            : _cam.projectionMatrix;
        float tanHalfFovX = 1f / Mathf.Max(0.0001f, Mathf.Abs(projection.m00));
        float tanHalfFovY = 1f / Mathf.Max(0.0001f, Mathf.Abs(projection.m11));

        _mat.SetVector("_GazeUV", new Vector4(leftGazeUV.x, leftGazeUV.y, rightGazeUV.x, rightGazeUV.y));
        _mat.SetFloat("_FocusMeters", Mathf.Max(0.01f, focusDist));

        float inner = Mathf.Max(0.01f, _rtInnerDeg);
        float outer = Mathf.Max(inner + 0.01f, _rtOuterDeg);

        _mat.SetFloat("_FoveaInnerDeg", inner);
        _mat.SetFloat("_FoveaOuterDeg", outer);

        _mat.SetFloat("_TanHalfFovX", tanHalfFovX);
        _mat.SetFloat("_TanHalfFovY", tanHalfFovY);

        float baseBlur = Mathf.Clamp01(basePeripheryBlur * _rtBaseBlurMult);
        float depthW = Mathf.Max(0f, depthBlurWeight * _rtBaseBlurMult);

        _mat.SetFloat("_BasePeripheryBlur", baseBlur);
        _mat.SetFloat("_DepthBlurWeight", depthW);
        _mat.SetFloat("_DefocusAtMaxBlurDiopters", Mathf.Max(0.01f, defocusDioptersAtMaxBlur));

        float modeMult = focusMode == FocusMode.Monochrome ? Mathf.Max(0f, monochromeBlurStrength)
                       : focusMode == FocusMode.Chromatic  ? Mathf.Max(0f, chromaticOverallStrength)
                       : 1f;
        _mat.SetFloat("_BlurStrength", Mathf.Max(0f, blurStrength * _rtStrengthMult * modeMult));

        _mat.SetFloat("_DotRadiusUV", Mathf.Max(0.0001f, dotRadiusUV));
        _mat.SetFloat("_DirectBlurRadiusPixels", Mathf.Max(1f, directBlurRadiusPixels));

        _mat.SetFloat("_ChromaticOffsetR", chromaticOffsetR);
        _mat.SetFloat("_ChromaticOffsetG", chromaticOffsetG);
        _mat.SetFloat("_ChromaticOffsetB", chromaticOffsetB);
        _mat.SetFloat("_ChromaticBlurStrength", Mathf.Max(0f, chromaticBlurStrength));
        _mat.SetFloat("_ChromaticFovealWeight", Mathf.Clamp01(chromaticFovealWeight));
    }

    private void CreateOrUpdateMaterial()
    {
        if (blurShader == null) return;
        if (_mat == null || _mat.shader != blurShader)
        {
            DestroyMaterialSafe();
            _mat = new Material(blurShader);
            _mat.hideFlags = HideFlags.HideAndDontSave;
        }
    }

    private void DestroyMaterialSafe()
    {
        if (_mat == null) return;
        if (Application.isPlaying) Destroy(_mat);
        else DestroyImmediate(_mat);
        _mat = null;
    }

    private bool BuildBlurPyramid(RenderTexture src)
    {
        // Inherit color format, dynamic resolution and the XR array layout. A
        // plain 2D temporary would alias the left and right eye in multiview.
        RenderTextureDescriptor desc = src.descriptor;
        int ds = Mathf.Max(1, downsampleBlurTexture);
        desc.width = Mathf.Max(1, desc.width / ds);
        desc.height = Mathf.Max(1, desc.height / ds);
        desc.depthBufferBits = 0;
        desc.msaaSamples = 1;
        desc.bindMS = false;
        desc.memoryless = RenderTextureMemoryless.None;
        desc.useMipMap = true;
        desc.autoGenerateMips = false;
        int lastMip = Mathf.FloorToInt(Mathf.Log(Mathf.Max(desc.width, desc.height), 2f));
        desc.mipCount = 1 + Mathf.Clamp(Mathf.Max(maxMip, maxChromaticMip), 0, lastMip);

        // Compare requests, since a graphics backend may adjust the allocated
        // format or mip count. Comparing those results can recreate the RT every frame.
        if (_blurMipRT == null || _blurDescriptor.width != desc.width || _blurDescriptor.height != desc.height ||
            _blurDescriptor.dimension != desc.dimension || _blurDescriptor.volumeDepth != desc.volumeDepth ||
            _blurDescriptor.graphicsFormat != desc.graphicsFormat || _blurDescriptor.mipCount != desc.mipCount ||
            _blurDescriptor.vrUsage != desc.vrUsage || _blurDescriptor.useDynamicScale != desc.useDynamicScale)
        {
            ReleaseBlurRT();
            _blurDescriptor = desc;
            _allocationFailed = false;
            _blurMipRT = new RenderTexture(desc)
            {
                name = "FocusWeave Blur",
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp
            };
        }

        // A lost GPU resource can be recreated on resume. After a failed
        // allocation, keep the fallback stable until the next trial or resize.
        if (_allocationFailed) return false;
        if (!_blurMipRT.IsCreated() && !_blurMipRT.Create())
        {
            _allocationFailed = true;
            Debug.LogWarning("[FocusWeave] Blur texture unavailable. Using direct monochrome sampling.", this);
            return false;
        }

        if (desc.dimension == TextureDimension.Tex2DArray)
        {
            for (int slice = 0; slice < desc.volumeDepth; slice++)
                Graphics.Blit(src, _blurMipRT, slice, slice);
        }
        else
        {
            Graphics.Blit(src, _blurMipRT);
        }

        int availableMip = _blurMipRT.mipmapCount - 1;
        if (availableMip > 0) _blurMipRT.GenerateMips();
        _mat.SetFloat("_MaxMip", Mathf.Clamp(maxMip, 0, availableMip));
        _mat.SetFloat("_MaxChromaticMip", Mathf.Clamp(maxChromaticMip, 0, availableMip));
        return true;
    }

    private void ReleaseBlurRT()
    {
        if (_blurMipRT == null) return;
        _blurMipRT.Release();
        if (Application.isPlaying) Destroy(_blurMipRT);
        else DestroyImmediate(_blurMipRT);
        _blurMipRT = null;
    }
}
