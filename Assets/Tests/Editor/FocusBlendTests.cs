using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FocusWeave.Tests
{
    public class FocusBlendTests
    {
        [Test]
        public void StationaryDirectBlurOnlyChangesTheMixThroughoutAFade()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("The pixel test needs a graphics device. Run the Editor without -nographics.");

            // Fine, irregular detail reveals taps sliding across a texture. A flat
            // image would hide that failure even if the kernel moved every frame.
            const int size = 32;
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(
                "Assets/pseudoVarifocal/GazeDepthAwareFoveatedBlur.shader");
            Assert.That(shader, Is.Not.Null);
            Assert.That(shader.isSupported, Is.True);
            var material = new Material(shader);
            var source = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            var readback = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            var previous = RenderTexture.active;
            var output = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Linear);
            try
            {
                var pattern = new Color32[size * size];
                for (int i = 0; i < pattern.Length; i++)
                {
                    byte gray = (byte)((i * 73 + i / size * 31) % 256);
                    pattern[i] = new Color32(gray, gray, gray, (byte)(255 - gray));
                }
                source.SetPixels32(pattern);
                source.Apply();
                source.wrapMode = TextureWrapMode.Clamp;
                material.SetFloat("_UseDirectBlur", 1f);
                material.SetFloat("_DirectBlurRadiusPixels", 9f);
                material.SetFloat("_BlurStrength", 0.5f);
                material.SetFloat("_BasePeripheryBlur", 1f);
                material.SetFloat("_DepthBlurWeight", 0f);
                material.SetFloat("_DefocusAtMaxBlurDiopters", 1f);
                material.SetFloat("_FocusMeters", 4.5f);
                material.SetVector("_GazeUV", new Vector4(0.5f, 0.5f, 0.5f, 0.5f));
                material.SetFloat("_TanHalfFovX", 1f);
                material.SetFloat("_TanHalfFovY", 1f);
                material.SetFloat("_FoveaInnerDeg", 10f);
                material.SetFloat("_FoveaOuterDeg", 20f);

                Color32[] Render(float level)
                {
                    material.SetFloat("_Engage01", level);
                    Graphics.Blit(source, output, material);
                    RenderTexture.active = output;
                    readback.ReadPixels(new Rect(0, 0, size, size), 0, 0, false);
                    return readback.GetPixels32();
                }

                var off = Render(0f);
                var on = Render(1f);
                int center = (size / 2) * size + size / 2;
                Assert.That(on[center], Is.EqualTo(off[center]), "The fovea must stay sharp.");
                Assert.That(Mathf.Abs(on[0].r - off[0].r), Is.GreaterThan(10),
                    "A missing shader or pass-through must not count as a steady image.");
                foreach (float level in new[] { 0.25f, 0.5f, 0.75f })
                {
                    var frame = Render(level);
                    float maxError = 0f;
                    for (int i = 0; i < frame.Length; i++)
                    {
                        float expected = Mathf.Lerp(off[i].r, on[i].r, level);
                        maxError = Mathf.Max(maxError, Mathf.Abs(frame[i].r - expected));
                        if (frame[i].a != off[i].a || on[i].a != off[i].a)
                            Assert.Fail($"The fade changed source alpha at pixel {i}.");
                    }
                    // The two endpoint captures are also quantized to 8 bits.
                    Assert.That(maxError, Is.LessThanOrEqualTo(1.1f), $"Blend at {level}");
                }
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(output);
                Object.DestroyImmediate(readback);
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(material);
            }
        }
    }
}
