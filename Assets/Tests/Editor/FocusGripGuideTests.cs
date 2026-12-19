using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace FocusWeave.Tests
{
    public class FocusGripGuideTests
    {
        [Test]
        public void GripEdgesSelectTheDisplayedModeAndRememberEachStrength()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/SampleScene.unity");
            try
            {
                // The scene driver lives in Assembly-CSharp. Exercise the same
                // analog input path as Touch, without requiring the headset.
                var driver = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>())
                    .Single(component => component != null && component.GetType().Name == "GazeDrivenDepthOfFieldPPv2");
                var camera = driver.GetComponent<Camera>();
                var type = driver.GetType();
                const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Instance;
                var input = type.GetMethod("ApplyGripInput", hidden);
                void Press(float left, float right) => input.Invoke(driver, new object[] { left, right });
                string Mode() => type.GetField("focusMode").GetValue(driver).ToString();
                float Strength(string field) => (float)type.GetField(field).GetValue(driver);

                Assert.That(Mode(), Is.EqualTo("Chromatic"));
                Press(0f, 0.7f);
                Press(0f, 0.5f);
                Press(0f, 0.8f);
                Assert.That(Strength("chromaticOverallStrength"), Is.EqualTo(1f));
                Press(1f, 0f);
                Press(1f, 0f);
                Assert.That(Mode(), Is.EqualTo("Off"));
                Press(0f, 1f);
                Press(0f, 0f);
                Assert.That(Strength("chromaticOverallStrength"), Is.EqualTo(1f));
                Press(1f, 0f);
                Assert.That(Mode(), Is.EqualTo("Monochrome"));
                Assert.That(Strength("monochromeBlurStrength"), Is.EqualTo(0.5f));
                for (int step = 1; step <= 8; step++)
                {
                    Press(0f, 1f);
                    Press(0f, 0f);
                    Assert.That(Strength("monochromeBlurStrength"), Is.EqualTo(0.5f + step % 8 * 0.5f));
                }
                Press(1f, 0f);
                Assert.That(Mode(), Is.EqualTo("Chromatic"));
                Assert.That(Strength("chromaticOverallStrength"), Is.EqualTo(1f));

                // Simulate a render and the F8 visibility toggle on this preview
                // camera only. There must never be two copies or a stale draw.
                var gaze = type.GetField("gazeSource").GetValue(driver);
                var visibility = gaze.GetType().GetProperty("GazeGuidesVisible");
                type.GetField("_cam", hidden).SetValue(driver, camera);
                var render = type.GetMethod("OnPreRender", hidden);
                int Passes() => camera.GetCommandBuffers(CameraEvent.AfterImageEffects)
                    .Count(buffer => buffer.name == "FocusWeave grip guide");
                try
                {
                    foreach (bool visible in new[] { true, true, false, true })
                    {
                        visibility.SetValue(gaze, visible);
                        render.Invoke(driver, null);
                        Assert.That(Passes(), Is.EqualTo(visible ? 1 : 0));
                    }
                }
                finally
                {
                    type.GetMethod("ReleaseGripGuide", hidden).Invoke(driver, null);
                }
                Assert.That(Passes(), Is.Zero);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
