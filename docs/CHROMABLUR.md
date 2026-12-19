# Chromatic focus in FocusWeave

The Chromatic mode is a real-time approximation of longitudinal chromatic aberration. It changes how much detail survives in each color channel outside the sharp central window. The effect is inspired by the [ChromaBlur paper](https://doi.org/10.1145/3130800.3130815) and the [reduced-eye model of Thibos and colleagues](https://doi.org/10.1364/AO.31.003594). The RGB offsets and blur strengths below are project parameters. They have no participant-specific optical calibration.

## From a gaze sample to a pixel

The [gaze filter](../Assets/pseudoVarifocal/Focus/GazeFocusFilter.cs) retains one world-space point and one focus distance for both eyes. After 50 ms of continuous on-target gaze, the [camera driver](../Assets/pseudoVarifocal/GazeDrivenDepthOfFieldPPv2.cs) projects that point for each eye and selects `CHROMABLUR_ON` in Chromatic mode. A blink holds the accepted point and strength for the configured grace period. During a longer gap the same point is reprojected while the effect fades out.

The [shader](../Assets/pseudoVarifocal/GazeDepthAwareFoveatedBlur.shader) samples the current eye’s depth texture and converts the sampled value to linear eye depth in meters. Signed defocus in diopters is

```text
D = 1 / pixelDepthMeters - 1 / focusMeters
```

A positive value places the pixel nearer than the focus plane. A negative value places it farther away. By default, `focusMeters` is the trial placement distance. Turning off `snapFocusToTargetDistance` uses the filtered range to the accepted gaze point.

The shader adds a separate offset to each channel. For channel `c` the mip calculation is

```text
scale  = lerp(chromaticFovealWeight, 1, foveaMask)
mip[c] = clamp(abs(D + offset[c]) * chromaticBlurStrength * scale, 0, lastChromaticMip)
```

A mip is a progressively lower-resolution copy of the image. Each channel is sampled at its own level at the current pixel. Trilinear filtering blends neighboring levels. Even level zero uses the resolution set by `downsampleBlurTexture`.

The blend back to the sharp image uses the same angular and depth weighting as Monochrome mode.

```text
defocus = saturate(abs(D) / defocusDioptersAtMaxBlur)
weight  = saturate(basePeripheryBlur + depthBlurWeight * defocus)
blend   = saturate(foveaMask * weight * effectiveStrength) * engagement
rgb     = lerp(sharp.rgb, float3(sampleR.r, sampleG.g, sampleB.b), blend)
alpha   = sharp.a
```

The driver adjusts the effective strength, base blur, and depth weight using its distance and optical mismatch controls. The inner fovea has a zero mask and stays sharp. `chromaticFovealWeight` affects the transition band. Setting it to one does not force color separation at the center. Keeping the source alpha unchanged prevents blur strength from altering passthrough coverage.

### Worked example

At a focus of 2 m and a pixel depth of 1 m, signed defocus is +0.5 D. With the supplied scenes’ offsets, strength of 4, and a full peripheral mask, the three requested levels before clamping are

| Channel | Offset | Effective defocus | Requested mip |
| --- | ---: | ---: | ---: |
| Red | −0.4 D | +0.1 D | 0.4 |
| Green | 0 D | +0.5 D | 2.0 |
| Blue | +1.0 D | +1.5 D | 6.0 |

Here the red channel retains more detail than blue. Which channel retains the most detail depends on the magnitude and sign of the defocus.

## Settings and rendering paths

| Inspector field | New component | Both supplied scenes |
| --- | ---: | ---: |
| `chromaticOffsetR/G/B` | −0.4 / 0 / +1.0 D | −0.4 / 0 / +1.0 D |
| `chromaticBlurStrength` | 1 | 4 |
| `chromaticOverallStrength` | 0.5 | 0.5 |
| `chromaticFovealWeight` | 0.5 | 1 |
| `maxChromaticMip` | 6 | 12 |
| `maxMip` | 4 | 4 |
| `downsampleBlurTexture` | 2 | 2 |

- **Chromatic** builds a mip chain and samples it three times. The driver limits both mip controls to the levels available at the current texture size. It preserves the XR array layout and copies each eye to the matching slice.
- **Monochrome** uses the original direct kernel at a starting strength of 0.5 in both scenes. The shader scales its 9 px radius setting by the local blur weight. Only the final blend changes with engagement. Keeping the sample positions fixed during a fade avoids sweeping across textured edges. Clearing `useDirectBlurFallback` opts into a shared RGB mip level with four symmetric samples.
- **Resource failure** falls back to the direct kernel, which has no color separation. If the shader is missing or unsupported, the source image passes through.
- **Off, outside a target trial, or fully faded** skips blur work. The first accepted fixation of a new trial starts with a fresh history.

## Checking a scene

1. Confirm the driver references the scene’s gaze source, trial controller, and `Hidden/GazeDepthAwareFoveatedBlur` shader.
2. Start a trial with **A**. The lab (`SampleScene`) starts in Chromatic. In the hallway, squeeze the left grip once to switch from Monochrome to Chromatic. Keep looking at the target for about 1.5 seconds and compare textured edges outside the fovea. Check both eyes, then repeat in Monochrome.
3. In Frame Debugger, check that Chromatic builds the blur texture and selects `CHROMABLUR_ON`. The default direct Monochrome path skips mip generation. The two modes should differ on peripheral edges even at the same overall strength.
4. Watch the edge while blinking and turning slowly. Compare the time to clear against the scene’s configured hold and fade. Repeat after putting the headset to sleep and resuming.
5. Profile on the intended device and refresh rate. Software-renderer checks cannot establish Quest frame time or perceived comfort.

For optional per-trial mode overrides and the head-direction preview, see the [README](../README.md).

## Further reading

- Cholewiak, Love, Srinivasan, Ng and Banks (2017). [ChromaBlur](https://doi.org/10.1145/3130800.3130815).
- Cholewiak, Love and Banks (2018). [Creating correct blur and its effect on accommodation](https://doi.org/10.1167/18.9.1).
- Thibos, Ye, Zhang and Bradley (1992). [The chromatic eye](https://doi.org/10.1364/AO.31.003594).
- Marimont and Wandell (1994). [Matching color images](https://doi.org/10.1364/JOSAA.11.003113).
