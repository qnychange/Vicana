using NUnit.Framework;
using UnityEngine;

namespace Vicana.Tests
{
    public class GameSettingsTests
    {
        [Test] public void TouchLanesFollowProjectedCentersAboveAndBelowLine()
        {
            foreach (float y in new[]{-420f,-365f,-275f,-120f,-25f})
            for(int lane=0;lane<5;lane++)
                Assert.AreEqual(lane,VicanaGameplay.TouchLane(new Vector2((lane-2)*248*VicanaGameplay.DepthScale(y),y)));
            Assert.AreEqual(-1,VicanaGameplay.TouchLane(new Vector2(0,-421)));
            Assert.AreEqual(-1,VicanaGameplay.TouchLane(new Vector2(0,-24)));
            Assert.AreEqual(-1,VicanaGameplay.TouchLane(new Vector2(620*VicanaGameplay.DepthScale(-25)+1,-25)));
            Assert.AreEqual(0,VicanaGameplay.TouchLane(new Vector2(-610*VicanaGameplay.DepthScale(-25),-25)));
        }

        [TestCase(0f)] [TestCase(6f)] [TestCase(10f)]
        public void ScrollHasNonzeroEntrySpeedAndStrongerAccelerationTowardLine(float setting)
        {
            float approach = 2 * new GameSettings { NoteSpeed = setting }.ApproachMultiplier;
            double noteTime = 100;
            float previousY = VicanaGameplay.ScrollY(noteTime, noteTime - approach, approach);
            Assert.That(previousY, Is.EqualTo(275).Within(0.001));
            float previousStep = 0;
            // Includes the late window below the line.
            for (int i = 1; i <= 12; i++)
            {
                float y = VicanaGameplay.ScrollY(noteTime, noteTime - approach + i * approach / 10.0, approach);
                float step = previousY - y;
                Assert.Greater(step, 0);
                if (i > 1) Assert.Greater(step, previousStep);
                if (i == 1) Assert.That(step, Is.InRange(35f, 40f));
                if (i == 10) Assert.Greater(step, 75f);
                previousStep = step; previousY = y;
            }
            Assert.That(VicanaGameplay.ScrollY(noteTime, noteTime, approach), Is.EqualTo(-275).Within(0.001));
        }

        [TestCase(0f)] [TestCase(6f)] [TestCase(10f)]
        public void AdjacentNotesStayOrderedWithBoundedPerspectiveSpacing(float setting)
        {
            float approach = 2 * new GameSettings { NoteSpeed = setting }.ApproachMultiplier;
            // Sample several chart densities; compare each pair while both are visible.
            foreach (double separation in new[] { 0.03, 0.1, 0.25, 0.5 })
            {
                double gapTime = approach * separation;
                float min = float.MaxValue, max = 0;
                for (int i = 0; i <= 100; i++)
                {
                    double time = 100 - approach + gapTime + (approach - gapTime) * i / 100;
                    float gap = VicanaGameplay.ScrollY(100 + gapTime, time, approach) - VicanaGameplay.ScrollY(100, time, approach);
                    Assert.Greater(gap, 0);
                    min = Mathf.Min(min, gap); max = Mathf.Max(max, gap);
                }
                Assert.Less(max / min, 2.367f);
            }
        }

        [TestCase(0f)] [TestCase(6f)] [TestCase(10f)]
        public void FutureNotesStayAboveHorizonAndHoldEndpointsStayOrdered(float setting)
        {
            float approach = 2 * new GameSettings { NoteSpeed = setting }.ApproachMultiplier;
            for (int i = 1; i <= 200; i++)
                Assert.Greater(VicanaGameplay.ScrollY(i * approach + 100, 100, approach), 275 - 0.001);
            for (int i = 0; i <= 12; i++)
            {
                double time = 100 - approach + i * approach / 10.0;
                Assert.Greater(VicanaGameplay.ScrollY(100.5, time, approach), VicanaGameplay.ScrollY(100, time, approach));
            }
        }

        [TestCase(0f)] [TestCase(6f)] [TestCase(10f)]
        public void CrossingJudgeLineDoesNotSlowOrStop(float setting)
        {
            float approach = 2 * new GameSettings { NoteSpeed = setting }.ApproachMultiplier;
            double dt = approach * 0.0001;
            float before = VicanaGameplay.ScrollY(100, 100 - dt, approach);
            float atLine = VicanaGameplay.ScrollY(100, 100, approach);
            float after = VicanaGameplay.ScrollY(100, 100 + dt, approach);
            Assert.That(before - atLine, Is.EqualTo(atLine - after).Within(0.001));
            Assert.Greater((atLine - after) / dt, 1.5 * 550 / approach);
            Assert.Less(VicanaGameplay.ScrollY(100, 100 + 10 * approach, approach), after);
        }

        [Test] public void DefaultsPreserveMixAndUseRetunedSpeedDial()
        {
            var s = new GameSettings();
            Assert.AreEqual(10, s.MusicLevel); Assert.AreEqual(10, s.EffectsLevel);
            Assert.AreEqual(6, s.NoteSpeed);
            Assert.That(s.ApproachMultiplier, Is.EqualTo(Mathf.Pow(2, -2f / 3)).Within(0.000001));
            Assert.AreEqual(1, s.MusicGain); Assert.AreEqual(1, s.EffectsGain);
        }
        [Test] public void NewSevenPointFiveMatchesPreviousTenAndNewTenIsFaster()
        {
            float previousTen = Mathf.Pow(2, (6 - 10f) / 3);
            var reference = new GameSettings { NoteSpeed = 7.5f };
            var maximum = new GameSettings { NoteSpeed = 10 };
            Assert.That(reference.ApproachMultiplier, Is.EqualTo(previousTen).Within(0.000001));
            Assert.Less(maximum.ApproachMultiplier, reference.ApproachMultiplier);
            Assert.AreEqual(10, maximum.NoteSpeed);
        }
        [TestCase(-5, 0)] [TestCase(0, 0)] [TestCase(7, 7)] [TestCase(15, 10)]
        public void VolumeLevelsClampToRange(int input, int expected)
        {
            var s = new GameSettings { MusicLevel = input, EffectsLevel = input };
            Assert.AreEqual(expected, s.MusicLevel); Assert.AreEqual(expected, s.EffectsLevel);
        }
        [TestCase(-1f, 0f)] [TestCase(6.14f, 6.1f)] [TestCase(6.16f, 6.2f)] [TestCase(12f, 10f)]
        public void SpeedQuantizesToTenthsAndClamps(float input, float expected)
        {
            var s = new GameSettings { NoteSpeed = input };
            Assert.That(s.NoteSpeed, Is.EqualTo(expected).Within(0.0001));
        }
        [Test] public void EntireSpeedRangeIsFiniteAndMonotonic()
        {
            float previous = float.PositiveInfinity;
            for (int step = 0; step <= 100; step++)
            {
                var s = new GameSettings { NoteSpeed = step / 10f };
                Assert.Greater(s.ApproachMultiplier, 0);
                Assert.Less(s.ApproachMultiplier, previous);
                previous = s.ApproachMultiplier;
            }
        }
        [Test] public void InvalidSavedSpeedFallsBackToDefault()
        {
            var s = new GameSettings { NoteSpeed = float.NaN }; Assert.AreEqual(6, s.NoteSpeed);
            s.NoteSpeed = float.PositiveInfinity; Assert.AreEqual(6, s.NoteSpeed);
        }
        [Test] public void VolumesAreIndependent()
        {
            var s = new GameSettings { MusicLevel = 0, EffectsLevel = 7 };
            Assert.AreEqual(0, s.MusicGain); Assert.That(s.EffectsGain, Is.EqualTo(0.7).Within(0.0001));
            s.EffectsLevel = 0; s.MusicLevel = 5;
            Assert.That(s.MusicGain, Is.EqualTo(0.5)); Assert.AreEqual(0, s.EffectsGain);
        }
    }
}
