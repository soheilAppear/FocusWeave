# FocusWeave

**How does peripheral blur affect a person's judgment of distance in VR?** FocusWeave is a Unity experiment for Meta Quest Pro. A participant looks at a floor target, then estimates its distance after the target disappears. The operator can compare a sharp image, uniform blur across color channels, and separate blur for red, green and blue.

[See the demos](#demos) · [Run the experiment](#quick-start) · [Controls](#controls) · [How it works](#how-focus-stays-stable) · [Tests](#testing)

## Live blur controls · December 18, 2026

![The live grip guide highlights each mode and steps through the blur strengths](docs/media/grip-guide.gif)

Squeeze and release a **side grip** on the Quest Touch controller. The highlighted mode and intensity update above the floor target, so you can compare conditions during the same trial.

| Control | What changes in the headset |
| --- | --- |
| **Left grip** | Cycle through **Normal → Monochrome → Chromatic → Normal**. Normal gives a sharp reference. |
| **Right grip** | Step the selected blur from **0.5× to 4.0×** in 0.5× increments, then return to 0.5×. Each blur mode remembers its own value. Normal ignores this grip. |
| **F8** on the PC | Hide or restore the guide, gaze dot and tracking messages. For a session that starts with them hidden, launch with `-participant`. |

The number is the **selected strength multiplier**. The amount of blur at each pixel also depends on gaze, depth and time spent looking at the target. The [guide](Assets/pseudoVarifocal/FocusGripGuide.cs) draws after the image effect, so the labels stay sharp even at 4.0×. It disappears during the black walking view.

## Demos

| Compare blur modes in the lab | Test gaze response in the hallway |
| --- | --- |
| [![Lab floor target and the live focus guide](docs/media/lab-controls.jpg)](docs/media/lab-controls.mp4) | [![Hallway target with peripheral blur and the gaze marker](docs/media/hallway-gaze.jpg)](docs/media/hallway-gaze.mp4) |
| **[Watch the lab demo · 15 s](docs/media/lab-controls.mp4)** | **[Watch the hallway demo · 12 s](docs/media/hallway-gaze.mp4)** |
| Watch the shelves as the left grip changes modes. The right grip steps through the meter and wraps back to 0.5×. | Watch the ceiling rails during a brief blink, a longer look away and a return to the target. The last two seconds show the participant view. |

Both clips are single-camera Unity renders with **simulated gaze, head movement and controller input**. The captions describe the scripted actions. The guide and focus effects come from the running project. [Earlier project recordings](#earlier-demo-videos) are also available.

## Quick start

Clone the December 18 branch to get the in-headset controls shown above.

```sh
git clone --branch 2026-12-18-live-blur-controls --single-branch https://github.com/soheilAppear/FocusWeave.git
```

Open the repository root in Unity Hub with **Unity 6000.4.5f1** and let Unity restore [the packages](Packages/manifest.json). Open [SampleScene](Assets/Scenes/SampleScene.unity) for the **3DLab** environment and Chromatic mode. Unity Play mode uses the open scene. The scene list enables the lab for builds and keeps [HallwayScene](Assets/Scenes/HallwayScene.unity) available for comparison.

### Windows PC VR with Quest Link

1. Open **Meta Horizon Link** on the PC and connect the Quest Pro by USB.
2. In the headset, press the Meta button, open **Quick controls → Link**, choose the connected PC and select **Launch**. Wait for the PC VR dashboard to appear. [Meta’s wired Link guide](https://www.meta.com/help/quest/509273027107091/) shows how to enable Link if the control is missing.
3. Press **Play** in the Unity Editor, or choose **File → Build Profiles → Windows → Build and Run** to create a Windows player. If you already built it, launch the resulting `.exe` after connecting Link. The Windows profile uses the Oculus loader with XR initialized at startup.
4. Confirm that turning your head changes the view in the headset. A mirror window on the PC is normal.

**If the app opens only on the monitor**, close the player, start Link inside the headset, then reopen the same `.exe`. A USB connection alone does not start a PC VR session. No rebuild is needed. In the Windows player log at `%USERPROFILE%\AppData\LocalLow\DefaultCompany\VR_Beta_12_28_2024\Player.log`, look for `Oculus XR Plugin Display Start` and `HMDMounted`. If you see `OVRPlugin failed to initialize`, check the Link session before relaunching.

**For Quest Pro eye tracking over Link**, open **Settings → Developer** in Meta Horizon Link on the PC. Enable **Developer Runtime Features** and **Eye tracking over Meta Horizon Link**. See [Meta’s developer settings for Link](https://developers.meta.com/vr/documentation/unity/unity-link/).

The [Windows player](Assets/pseudoVarifocal/Focus/QuestLinkRuntime.cs) selects the Meta OpenXR runtime for its own process if installed in the standard location. It respects an existing `XR_RUNTIME_JSON` override and leaves the Windows default alone. Unity Editor Play mode uses the Editor’s runtime. If it uses SteamVR and cannot get eye data, select **Settings → General → OpenXR Runtime → Set Meta Horizon Link as active** in the PC app and restart the Editor. This changes the default for other OpenXR apps too.

### Standalone Quest Pro

Install Android Build Support for the Unity version above. Select **Android** in Build Profiles, confirm that the Oculus loader is enabled under XR Plug-in Management, then build and run on Quest Pro.

### Check the effect

Enable and calibrate eye tracking on the headset and grant permission if prompted. Before pressing **A**, hold your head still and look around the lab. The red dot should follow your eyes even between targets. Check the player log for `First valid eye gaze sample received` to confirm real eye data.

Press **A** once and keep looking at the target for about **1.5 seconds**. Watch the edges of furniture in your peripheral vision while keeping your gaze on the target. The target stays sharp. The dot disappears during a blink, but the blur holds steady. A longer glance away clears the blur.

While the target is visible, press and release the left grip to cycle **Chromatic → Normal → Monochrome → Chromatic**. From the lab default, one press gives the sharp baseline. On first reaching half engagement the player should log `Target blur active. Mode Chromatic, sampling mip.` The RGB path uses a different sampling level for each channel. If Chromatic reports `sampling direct`, the driver fell back to uniform blur. The red dot alone confirms gaze tracking.

Both scenes request eye tracking through `OVRManager`. The raycaster can request permission on its own in a custom rig. Choose one requester to avoid duplicate prompts.

### Scene defaults

| Setting | [SampleScene](Assets/Scenes/SampleScene.unity) | [HallwayScene](Assets/Scenes/HallwayScene.unity) |
| --- | --- | --- |
| Environment | 3DLab (default) | Hallway |
| Starting focus mode | Chromatic | Monochrome |
| Gaze source | Eye only | Eye preferred with head fallback |
| Real eye gaze required for blur | Yes | Yes |
| Fixation tolerance / optional temporal half-life | 0.35° / 0 ms | 0.35° / 0 ms |
| Hold after tracking loss | 450 ms | 400 ms |
| Hold during a continuous look away | 100 ms | 100 ms |
| Fade after the hold | 1.5 s | 1.2 s |
| Starting strength for each blur mode | 0.5 | 0.5 |
| Initial fixation required | 50 ms | 50 ms |
| Time from first valid sample to half / full engagement | 0.75 s / 1.45 s | 0.55 s / 1.05 s |

To build the hallway, enable `HallwayScene` and disable `SampleScene` in **Build Profiles → Scene List**, then rebuild. For a **head-direction preview** without eye tracking, set `GazeFixationDepthRaycast.gazeMode` to `HeadOnly` and clear `GazeDrivenDepthOfFieldPPv2.requireEyeGazeForEngagement`. The red dot stays hidden during head fallback. Restore both settings before collecting eye-tracked data.

## Running a trial

The experiment has two practice trials followed by 15 randomized trials. The practice distances are 3.5 and 4.5 m. The main distances range from 2 to 5 m. Target identity is randomized separately.

| State | What the participant sees or does |
| --- | --- |
| `EXP_START` | Start in the virtual environment. Advance to display the first target. |
| `EXP_SHOW_TARGET` | Inspect the target. Advance when ready to judge the distance. |
| `EXP_WALK` | The supplied scenes hide the target and show an opaque black view. Advance when the response is complete. |
| `EXP_RECORDED` | The response has been logged. Advance to show the next target or finish. |
| `EXP_FINISHED` | The session is complete. |

**The black walking view is intentional.** Verify the trial sequence while stationary before using a supervised, unobstructed walking area. The right thumbstick also moves the rig virtually.

### Recording

`TargetAppear` appends a row to `Application.persistentDataPath/trial_log.csv` when the trial moves from walking to recorded. The columns are `trial_id`, `target_distance`, `focus_mode`, and `response_time_s`. Trial IDs start at zero. Distance is the requested placement in meters. Response time runs from target presentation through response confirmation. The logger captures the distance and mode before the walking view clears the target. A mode entry records the selection even if eye tracking never engaged the effect. The CSV omits the strength multiplier, so keep it fixed within a condition or record changes separately.

## Controls

| Action | Touch controller | Hand gesture |
| --- | --- | --- |
| Advance | A | Right index pinch |
| Back | B | Right middle pinch |
| Reset rig | Right index trigger | Left index pinch |
| Virtual view | X | Left pinky pinch |
| Passthrough view | Y | Left ring pinch |
| Blank view | Left index trigger | Left middle pinch |
| Restore current trial view | — | Left index and middle pinch together |
| Move relative to head direction | Right thumbstick | — |
| Cycle Normal (Off) → Monochrome → Chromatic | Left grip | — |
| Step active strength from 0.5 to 4.0 in 0.5 increments | Right grip | — |

The side grips control focus while the normal camera is active. Release the grip between presses. The index triggers control the rig and viewing state.

### Participant view on Windows

Check the red dot during setup. With the player window focused, press **F8** to hide the grip guide, dot and tracking messages. Press **F8** again to restore them. To start with the guides hidden, run `FocusWeave.exe -participant`. These controls leave eye tracking, focus mode, trial timing and logging unchanged. A regular launch always starts with the guides visible.

In `Auto`, hand gestures are active when Touch controllers are disconnected. Hold a pinch for 120 ms and release before the next action. The supplied scenes require high hand confidence and use a 350 ms cooldown. `HandOnly` and `ControllerOnly` control gesture detection on `HandTrackingTrialInput`. Set `TargetAppear.enableControllerInput` separately for controller trial navigation.

## How focus stays stable

1. [GazeFixationDepthRaycast](Assets/pseudoVarifocal/GazeFixationDepthRaycast.cs) validates each eye, combines usable samples, and raycasts in world space. Raw hit and tracking validity remain available to other scripts.
2. [GazeFocusFilter](Assets/pseudoVarifocal/Focus/GazeFocusFilter.cs) checks the active target against the actual eye-to-target range. Near an edge, a soft hit uses the closest point on the gaze ray to the target. This keeps a background wall from pulling the focus point away.
3. [GazeGeometry](Assets/pseudoVarifocal/Focus/GazeGeometry.cs) converts a small angular tolerance into a distance at the fixation. Within that radius the focus stays still. Beyond three times the radius it moves immediately. In between it takes one partial step and stops if the eye stops. Both eyes share one world point, projected separately as the head moves.
4. A new fixation requires 50 ms of continuous on-target gaze. Brief passes leave the scene clear. Once the effect starts, a blink holds the accepted point, depth and blend level. A valid look away starts a fade sooner. Looking back reverses the fade without residual velocity or another wait. Switching trials, disabling the camera, removing the headset or selecting Off clears the previous fixation.
5. The live red dot follows the eye ray independently. Just beyond the target edge, it moves gradually toward background depth using inverse distance. This avoids a sudden change in stereo disparity when the ray misses the collider.
6. The [camera driver](Assets/pseudoVarifocal/GazeDrivenDepthOfFieldPPv2.cs) skips blur work when clear. During a fade the [shader](Assets/pseudoVarifocal/GazeDepthAwareFoveatedBlur.shader) keeps the sampling radius fixed for each stationary pixel and changes only the blend. Fine details no longer move between samples as blur builds. The source alpha stays unchanged for passthrough.

### Focus modes

FocusWeave simulates focus cues by changing the rendered image. The physical focal distance of the headset stays fixed. This approach is often called **pseudo-varifocal rendering**.

| Mode | Rendering behavior |
| --- | --- |
| Normal (`Off` in the Inspector and trial log) | The camera image passes through unchanged. |
| Monochrome | Both scenes use the original direct sampling kernel with a 9 px radius limit. All color channels share the same blur. Clearing `useDirectBlurFallback` selects the optional mip path. |
| Chromatic | Red, green, and blue sample different levels of a downsampled texture according to signed dioptric defocus. See [ChromaBlur implementation and references](docs/CHROMABLUR.md). |

To prescribe modes per trial, assign the camera driver to `TargetAppear.dofDriver` **and populate** `trialFocusModes`. Every unconfigured enum entry is Off. The supplied scenes leave the override unassigned so the starting mode and grip controls govern the session.

## Focus tuning

Adjust the camera’s `GazeDrivenDepthOfFieldPPv2` component. Change one setting at a time and compare the same trial in both eyes.

| Control | What to adjust |
| --- | --- |
| `fixationStabilityDegrees` | Sets the spatial tolerance. At 0.35°, the radius is about 6 mm per meter of eye-to-point range. Set to zero to pass through all movement. |
| `fixationHalfLifeSeconds` | Adds optional time smoothing to position and depth. Both scenes use zero for an immediate response outside the stability band. |
| `acquisitionDwellSeconds` | Continuous on-target time before blur first starts. Set to zero to allow brief passes. |
| `smoothTimeAttack` | Seconds after the first fixation qualifies to reach half engagement. Full engagement takes twice as long. |
| `disengageGraceSeconds`, `lookAwayGraceSeconds` | The first limits the hold for any gap. The second shortens it for continuous, valid gaze away from the target. |
| `disengageFadeSeconds`, `smoothTimeDecay` | The first sets the time to clear after the hold. The second shapes the fade. |
| `requireHitTargetCollider`, `sustainRadiusMeters` | Enable strict collider hits or allow a near miss within the radius. Both scenes permit a 0.45 m radius. |
| `targetDepthToleranceMeters` | Sets the allowed range error relative to the target’s position from the eyes. |
| `snapFocusToTargetDistance` | Use the trial’s placement distance. Disable to follow the filtered range to the accepted point. |
| `monochromeBlurStrength`, `chromaticOverallStrength` | Set the blend strength for each mode independently. |
| `varifocalOpticalFocusMeters`, `driveByVarifocalMismatch` | Provide an optional optical distance. Without a positive input, the driver applies a distance-based bias. |
| `enableNearDistanceBoost`, `nearBoostPower` | Tune the extra strength near the lower distance reference. |
| `downsampleBlurTexture`, `maxMip`, `maxChromaticMip` | Control texture resolution and the maximum blur level available to each mip path. |

### Diagnostics

- **No blur** — Check for `First valid eye gaze sample received` in the log, then confirm a target is visible and the mode is Monochrome or Chromatic. Look at the target and check for `Target blur active`. If the effect still does not engage, check the camera’s shader, `gazeSource` and `targetAppear` references. Head fallback alone cannot engage blur in the supplied scenes.
- **Gaze offset or hitting the rig** — Assign `trackingSpace` to `OVRCameraRig/TrackingSpace`, `headFallbackCamera` to the HMD camera, and `ignoreRoot` to the rig root. Rebuild the ignore cache after adding rig colliders.
- **Tracking status** — Both scenes show a message after 350 ms of continuous eye loss. It clears when tracking returns. Disable `showWorldDebugStatus` to hide it or enable `showOnScreenDebug` for detailed status.
- **Checking fixation** — Both scenes use one live eye-only cursor, `GazeHitMarker`. To inspect the filtered blur center, disable that object and enable `drawRedDotWhenOnTarget`. The filtered point holds during a blink. On Windows, **F8** hides both types of marker and the tracking messages.
- **Unexpected blank view** — Check `TargetAppear.state`, the normal and blank camera references, and the selected view mode. Passthrough also requires a configured Meta passthrough layer and runtime support.

## Testing

The December 18 build passed **35 of 35 Unity EditMode tests** on Windows with Unity 6000.4.5f1. The graphics checks ran on an NVIDIA RTX 5090. Stereo alignment, tracking quality and controller feel still need a headset check.

[FocusGripGuideTests](Assets/Tests/Editor/FocusGripGuideTests.cs) simulates analog presses and releases, checks that holding a grip changes the setting once, cycles all eight strengths, and verifies that restoring the guide adds exactly one draw to the camera.

Run **Window → General → Test Runner → EditMode** and select `FocusWeave.Focus.Tests`. The [tests](Assets/Tests/Editor) cover target edges and empty rays, small movements and abrupt reversals, release at 72/90/120 Hz, repeated stereo renders, blink recovery, trial resets and held pinches. [SceneFocusTests](Assets/Tests/Editor/SceneFocusTests.cs) opens a temporary preview of each scene, checks the optical defaults and shared gaze source, and applies the scene’s own timing to a 200 ms fixation followed by a blink.

Run the Editor with graphics enabled for [FocusBlendTests](Assets/Tests/Editor/FocusBlendTests.cs). This test renders a high-frequency pattern at five blend levels. It checks that the fovea stays sharp, source alpha survives and every intermediate frame tracks the same two endpoints. It skips when Unity has no graphics device.

Before a participant session, check the following on the target headset.

- Inspect a near and a far target in all three modes. Blink and slowly trace the target edge. Watch for a moving sharp region, a one-eye flash, or a diagnostic overlay.
- On Windows, toggle **F8** while the target is visible. Confirm that the grip guide and dot disappear, the trial stays active and the effect continues to follow gaze. Restore the guides for troubleshooting.
- Turn your head while keeping the target in view. Look away longer than the hold and fade, then return. The effect should clear fully and rebuild without a jump.
- Remove the headset during a fixation, then put it back on facing a different part of the room. Confirm that the old focus does not flash on return.
- Hold a pinch for a full second. Confirm a single transition. Advance to walking and back, then check that the old trial’s focus does not carry over.
- Compare scene frame times with blur Off and enabled. Test both scenes separately. In the hallway, look up along the ceiling rails during a slow turn.
- Verify that the logged distance and focus mode match what was shown.

## Earlier demo videos

<details>
<summary>Watch the original nine-part demo</summary>

### Part 1

https://github.com/user-attachments/assets/390d2034-c4d7-41c2-8a8c-a8b9b05ec7f7

### Part 2

https://github.com/user-attachments/assets/f5c0bc25-02a3-4405-86d7-eef35e9f946f

### Part 3

https://github.com/user-attachments/assets/fba88f59-2bbf-49c4-8a3a-8f9b7a8797cb

### Part 4

https://github.com/user-attachments/assets/c33d84ce-f9b3-4ba3-adb9-1e7fa1dc6550

### Part 5

https://github.com/user-attachments/assets/b46a530e-66f5-412f-ae68-f94d1f19b8ec

### Part 6

https://github.com/user-attachments/assets/e94d3239-c14c-4fa7-8a57-3b399c059fa0

### Part 7

https://github.com/user-attachments/assets/1c714702-6c2c-44f6-9c8f-d5a97b64b73a

### Part 8

https://github.com/user-attachments/assets/2119b48e-7bcb-43ae-8b2e-d8786174ef35

### Part 9

https://github.com/user-attachments/assets/f7941096-7c4c-4c06-b43a-007dff961e70

</details>

## Project files

- [Trial controller](Assets/DistanceJudgmentMaterial/TargetAppear.cs) and [target pool](Assets/DistanceJudgmentMaterial/BochaoTargets.prefab)
- [Hand input](Assets/pseudoVarifocal/HandTrackingTrialInput.cs) and [optional world marker](Assets/pseudoVarifocal/CurrentTargetOnlyWorldDot.cs)
- [XR settings](Assets/XR/Settings/OculusSettings.asset) and [Unity version](ProjectSettings/ProjectVersion.txt)
- [Included ONNX model](Assets/pretrained_model/GazeFixationGate.onnx). The runtime focus filter uses deterministic gaze and geometry checks.

## Credits and license

The lab environment belongs to Michigan Technological University. Scott Kuhl provided it with permission for use in this research prototype.

FocusWeave’s original code is released under the [MIT License](LICENSE). Third-party assets, including the lab model, retain their original ownership and licensing terms.
