using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FocusWeave.Tests
{
    public class SceneFocusTests
    {
        [TestCase("HallwayScene", "Monochrome")]
        [TestCase("SampleScene", "Chromatic")]
        public void OriginalOpticsStartGentlyAndHoldThroughABlink(string sceneName, string expectedMode)
        {
            // Read the saved component values so a scene override cannot silently
            // undo the tuning. Preview scenes leave the user's open scene alone.
            var scene = EditorSceneManager.OpenPreviewScene($"Assets/Scenes/{sceneName}.unity");
            try
            {
                var scripts = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>())
                    .Where(component => component != null && component.enabled).ToArray();
                // The scene components are in Assembly-CSharp. Read their serialized
                // references without adding a runtime dependency on the test assembly.
                var driver = scripts.Single(s => s.GetType().Name == "GazeDrivenDepthOfFieldPPv2");
                var marker = scripts.Single(s => s.GetType().Name == "CurrentTargetOnlyWorldDot");
                using var settings = new SerializedObject(driver);
                using var cursor = new SerializedObject(marker);
                var source = settings.FindProperty("gazeSource").objectReferenceValue;
                Assert.That(source, Is.Not.Null);
                Assert.That(cursor.FindProperty("gaze").objectReferenceValue, Is.EqualTo(source));
                Assert.That(cursor.FindProperty("showWithHeadFallback").boolValue, Is.False);
                Assert.That(settings.FindProperty("blurShader").objectReferenceValue, Is.Not.Null);
                Assert.That(settings.FindProperty("targetAppear").objectReferenceValue, Is.Not.Null);

                float Read(string property) => settings.FindProperty(property).floatValue;
                // The lab starts in RGB mode. The hallway remains the uniform
                // blur comparison, even though both use the same overall strength.
                var mode = settings.FindProperty("focusMode");
                Assert.That(mode.enumNames[mode.enumValueIndex], Is.EqualTo(expectedMode));
                if (expectedMode == "Chromatic")
                {
                    Assert.That(Read("chromaticBlurStrength"), Is.Positive);
                    Assert.That(Read("chromaticOffsetR"), Is.LessThan(Read("chromaticOffsetG")));
                    Assert.That(Read("chromaticOffsetB"), Is.GreaterThan(Read("chromaticOffsetG")));
                }

                // Protect the original optical baseline against accidental preview settings.
                Assert.That(Read("monochromeBlurStrength"), Is.EqualTo(0.5f));
                Assert.That(Read("chromaticOverallStrength"), Is.EqualTo(0.5f));
                Assert.That(settings.FindProperty("useDirectBlurFallback").boolValue, Is.True);
                Assert.That(Read("directBlurRadiusPixels"), Is.EqualTo(9f));
                Assert.That(Read("innerDegNear"), Is.EqualTo(14f));
                Assert.That(Read("outerDegNear"), Is.EqualTo(26f));
                Assert.That(Read("innerDegFar"), Is.EqualTo(6.5f));
                Assert.That(Read("outerDegFar"), Is.EqualTo(13.5f));
                Assert.That(Read("fixationHalfLifeSeconds"), Is.Zero);
                Assert.That(Read("fixationStabilityDegrees"), Is.Positive);
                Assert.That(Read("acquisitionDwellSeconds"), Is.EqualTo(0.05f));
                Assert.That(Read("lookAwayGraceSeconds"), Is.LessThan(Read("disengageGraceSeconds")));
                var timing = new GazeFocusFilter.Timing
                {
                    AcquisitionDwell = Read("acquisitionDwellSeconds"),
                    Attack = Read("smoothTimeAttack"),
                    Grace = Read("disengageGraceSeconds"),
                    LookAwayGrace = Read("lookAwayGraceSeconds"),
                    Fade = Read("disengageFadeSeconds"),
                    Decay = Read("smoothTimeDecay"),
                    PositionHalfLife = Read("fixationHalfLifeSeconds")
                };
                var filter = new GazeFocusFilter();
                var point = new Vector3(0f, 0f, 4.5f);
                // 200 ms of gaze followed by 167 ms of invalid eye samples at 90 Hz.
                for (int frame = 0; frame < 18; frame++)
                    filter.Advance(frame, 1f / 90f, point, 4.5f, timing);
                float level = filter.Engagement;
                Assert.That(level, Is.InRange(0.025f, 0.075f));
                for (int frame = 18; frame < 33; frame++)
                    filter.Advance(frame, 1f / 90f, null, 4.5f, timing);
                Assert.That(filter.Engagement, Is.EqualTo(level));
                Assert.That(filter.Point, Is.EqualTo(point));
                for (int frame = 33; frame < 180; frame++)
                    filter.Advance(frame, 1f / 90f, point, 4.5f, timing);
                Assert.That(filter.Engagement, Is.EqualTo(1f));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
